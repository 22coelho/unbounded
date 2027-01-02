using System.Collections.Generic;
using System.IO;
using Unbounded.AI;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Track;
using Unbounded.UI;
using Unbounded.Vehicle;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Unbounded.Editor
{
    /// <summary>
    /// Builds the scene of every Track. Each is the same game: the circuit, one
    /// drivable car on the start line, its opponents, the menus, and a chase
    /// camera that keeps the barriers out of the lens. Every material, the sky,
    /// and the post-processing stack come from <see cref="ArtPalette"/>, so the
    /// look is one deliberate choice rather than a pile of asset defaults.
    /// The first Track, Main.unity, is dressed here with the free Racing and
    /// Nature kits. The others take their light and colours from a
    /// <see cref="TrackTheme"/>, and <see cref="TrackScenery"/> builds what stands
    /// beside the Road when the scene opens.
    /// The scene files are generated: change this builder, never a scene by hand.
    /// Run from the menu or in batch mode:
    /// Unity -batchmode -quit -projectPath . -executeMethod Unbounded.Editor.MainSceneBuilder.Build
    /// </summary>
    public static class MainSceneBuilder
    {
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string DrivingActionsPath = "Assets/_Project/Input/Driving.inputactions";
        private const string PhysicsFolder = "Assets/_Project/Art/Physics";
        private const string MeshFolder = "Assets/_Project/Art/Meshes";

        private const float GroundSize = 1400f;
        private const float FlatCorridor = 55f;
        private const float TerrainBlend = 90f;
        private static readonly Vector3 GroundCentre = new Vector3(-325f, 0f, 45f);

        /// <summary>How far behind the car's centre every body ends, so the Nitro flames leave its tail.</summary>
        private const float CarTail = 1.775f;

        [MenuItem("Unbounded/Build Scenes")]
        public static void Build()
        {
            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(DrivingActionsPath);
            if (actions == null)
            {
                throw new IOException("Missing input actions at " + DrivingActionsPath);
            }

            ArtPalette.EnsureFolders();
            ArtPalette.EnsureFolder(PhysicsFolder);
            ArtPalette.EnsureFolder(MeshFolder);
            ArtPalette.PrepareImports();
            KitAssets.PrepareImports();

            PhysicsMaterial frictionless = CreateFrictionlessMaterial(
                Path.Combine(PhysicsFolder, "Frictionless.physicMaterial"));

            var scenes = new List<EditorBuildSettingsScene>();
            foreach (TrackChoice choice in TrackChoice.All)
            {
                scenes.Add(new EditorBuildSettingsScene(BuildScene(choice, actions, frictionless), true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();

            // Leave the editor on the scene the game opens with.
            EditorSceneManager.OpenScene(scenes[0].path, OpenSceneMode.Single);
        }

        /// <summary>Builds and saves the scene of one Track, and returns its path.</summary>
        private static string BuildScene(TrackChoice choice, InputActionAsset actions, PhysicsMaterial frictionless)
        {
            TrackTheme theme = TrackTheme.For(choice);
            Materials materials = CreateMaterials();
            if (theme != null)
            {
                ApplyTheme(materials, theme);
            }

            KitPalette palette = CreateKitPalette(materials, theme);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            if (theme == null)
            {
                CreateLighting();
            }
            else
            {
                CreateLighting(theme);
            }

            TrackRoot track = CreateTrack(
                choice,
                materials.Asphalt,
                materials.Kerb,
                materials.Barrier,
                materials.StartLine,
                materials.EdgeLine,
                frictionless);

            if (theme == null)
            {
                CreateGround(track, materials.Grass, frictionless);
                CreateEnvironment(track, palette, materials);
            }
            else
            {
                CreateThemedEnvironment(track, palette, materials, theme, frictionless);
            }

            GameObject car = CreatePlayerCar(
                materials,
                actions,
                frictionless,
                track);
            CreateChaseCamera(car.GetComponent<CarController>(), theme == null ? 900f : ThemedView);

            var lapProgress = car.GetComponent<LapProgressTracker>();
            var input = car.GetComponent<PlayerInputReader>();
            RaceHud hud = CreateHud(lapProgress, car.GetComponent<CarController>());
            AiDriver[] opponents = CreateOpponents(
                materials,
                frictionless,
                track,
                choice,
                lapProgress);
            if (theme != null)
            {
                ThemeCars(car, opponents, theme);
            }

            FillTrackMap(hud.GetComponentInChildren<TrackMap>(true), track, car, opponents);

            var raceObject = new GameObject("Race Controller");
            var race = raceObject.AddComponent<RaceController>();
            race.Configure(lapProgress, input, hud, opponents: opponents);
            race.ConfigureTrack(choice);
            CarPreviewCamera preview = CreateCarPreview();
            race.ConfigureCar(car.GetComponent<PlayerCarLook>(), CreateCarScreen(preview));
            race.ConfigureMainScreen(CreateMainScreen(preview));
            EditorUtility.SetDirty(race);

            string path = SceneFolder + "/" + choice.Scene + ".unity";
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new IOException("Failed to save " + path);
            }

            Debug.Log("Built " + choice.Name + " with a " + track.Path.Length.ToString("0") + " metre circuit.");
            return path;
        }

        private sealed class Materials
        {
            public Material Asphalt;
            public Material Kerb;
            public Material Barrier;
            public Material StartLine;
            public Material EdgeLine;
            public Material Grass;
            public Material Tyre;
            public Material Trim;
            public Material Glass;
            public Material GlassDark;
            public Material TrimDark;

            /// <summary>What covers each part of a car except its paint, by the name its model uses.</summary>
            public Dictionary<string, Material> Car;

            /// <summary>A tail lamp while the car brakes.</summary>
            public Material TailLampLit;
            public Material Nitro;
            public Material PlayerPaint;
            public Material[] OpponentPaint;
            public Material Smoke;
            public Material Skid;
            public Material GrassBlades;
            public Material BrakeBoard;
            public Material ArchBanner;
            public Material[] Billboards;
            public Material CrowdSkin;
            public Material[] CrowdShirts;

            /// <summary>One for each <see cref="SceneryPart"/>, on a Track with a theme.</summary>
            public Material[] Scenery;
        }

        /// <summary>How far the lens reaches on a Track with a theme: to the last of its mountains.</summary>
        private const float ThemedView = 3600f;

        /// <summary>Recolours the Road and its edges, and adds what covers the generated scenery.</summary>
        private static void ApplyTheme(Materials materials, TrackTheme theme)
        {
            string track = theme.Track.Scene;
            materials.Asphalt = ArtPalette.Lit("Asphalt " + track, Color.white, theme.RoadSmoothness,
                map: LoadSurface("Asphalt"), shaderName: ArtPalette.SimpleLitShader);
            materials.Asphalt.SetColor("_BaseColor", theme.RoadTint * theme.RoadBrightness);
            materials.Asphalt.SetColor("_SpecColor", Color.white * (theme.Night ? 0.35f : 0f));
            materials.Kerb = ArtPalette.Lit("Kerb " + track, Color.white, 0.22f,
                map: ArtPalette.Stripes("Kerb" + track, theme.KerbStripe, theme.KerbBody, 8));
            materials.Barrier = ArtPalette.Lit("Barrier " + track, Color.white, 0.2f,
                map: ArtPalette.Stripes("Barrier" + track, theme.BarrierStripe, theme.BarrierBody, 8, mipmaps: false),
                shaderName: ArtPalette.SimpleLitShader);

            if (theme.Night)
            {
                materials.Car["lamp"] = ArtPalette.Lamp("CarLampOn", ArtPalette.CarLamp, 0.9f, 3.5f);
                materials.Car["tail"] = ArtPalette.Lamp("CarTailLampNight", ArtPalette.CarTailLamp, 0.85f, 1.1f);
                materials.TailLampLit = ArtPalette.Lamp("CarTailLampNightLit", ArtPalette.CarTailLamp, 0.85f, 5f);
            }

            materials.Scenery = CreateSceneryMaterials(theme, materials);
        }

        private static Material[] CreateSceneryMaterials(TrackTheme theme, Materials materials)
        {
            string track = theme.Track.Scene;
            Texture2D palette = ArtPalette.Scenery("SceneryPalette");

            Material Patches(SceneryPart part, Color body, Color light, Color dark, int seed) =>
                ArtPalette.Lit(part + " " + track, Color.white, 0.06f,
                    map: ArtPalette.Mottled(part + track, body, light, dark, seed),
                    shaderName: ArtPalette.SimpleLitShader);

            Material Building(SceneryPart part, Color lit, Color pale, int seed)
            {
                Material walls = ArtPalette.Lit(part.ToString(), ArtPalette.Srgb(0x3A, 0x42, 0x5C), 0.35f);
                walls.EnableKeyword("_EMISSION");
                walls.SetTexture("_EmissionMap", ArtPalette.Windows(part.ToString(), lit, pale, seed));
                walls.SetColor("_EmissionColor", Color.white * 1.5f);
                walls.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(walls);
                return walls;
            }

            var covers = new Material[System.Enum.GetValues(typeof(SceneryPart)).Length];
            covers[(int)SceneryPart.Ground] =
                Patches(SceneryPart.Ground, theme.Ground, theme.GroundLight, theme.GroundDark, 21);
            covers[(int)SceneryPart.Solid] = ArtPalette.Lit("Scenery", Color.white, 0.1f, map: palette,
                shaderName: ArtPalette.SimpleLitShader);
            covers[(int)SceneryPart.Glow] = ArtPalette.Unlit("SceneryGlow", palette, 2.4f);

            if (theme.Track.Equals(TrackChoice.PalmCoast))
            {
                covers[(int)SceneryPart.Shore] =
                    Patches(SceneryPart.Shore, theme.Shore, theme.ShoreLight, theme.ShoreDark, 22);
            }

            if (theme.Track.Equals(TrackChoice.PalmCoast) || theme.Track.Equals(TrackChoice.NeonHarbour))
            {
                Material water = ArtPalette.Lit("Water " + track, theme.Water, 0f, theme.Night ? 0.3f : 0f);
                water.SetTexture("_BumpMap", ArtPalette.Ripples("Ripples"));
                water.SetFloat("_BumpScale", 0.6f);
                water.EnableKeyword("_NORMALMAP");
                // Seen this low, any shine at all turns the whole of it as pale as the sky.
                foreach (string shine in new[] { "_SpecularHighlights", "_EnvironmentReflections" })
                {
                    water.SetFloat(shine, 0f);
                    water.EnableKeyword(shine.ToUpperInvariant() + "_OFF");
                }
                covers[(int)SceneryPart.Water] = water;
            }

            if (theme.Night)
            {
                covers[(int)SceneryPart.WarmWindows] = Building(SceneryPart.WarmWindows,
                    ArtPalette.Srgb(0xFF, 0xB0, 0x4A), ArtPalette.Srgb(0xFF, 0xE2, 0xB0), 23);
                covers[(int)SceneryPart.CoolWindows] = Building(SceneryPart.CoolWindows,
                    ArtPalette.Srgb(0x58, 0xC4, 0xF0), ArtPalette.Srgb(0xC4, 0xEC, 0xFF), 24);
                covers[(int)SceneryPart.LightPool] =
                    ArtPalette.AddedLight("LightPool", ArtPalette.SoftCircle("SmokePuff"));

                SceneryPart[] signs =
                {
                    SceneryPart.SignGrip, SceneryPart.SignDrift, SceneryPart.SignNitro, SceneryPart.SignHoldTheLine
                };
                for (int i = 0; i < signs.Length; i++)
                {
                    covers[(int)signs[i]] = ArtPalette.Unlit(
                        signs[i].ToString(), (Texture2D)materials.Billboards[i].mainTexture, 1.1f);
                }
            }

            return covers;
        }

        /// <summary>The paddock by the start, the billboards, and the scenery that is built when the scene opens.</summary>
        private static void CreateThemedEnvironment(
            TrackRoot track, KitPalette palette, Materials materials, TrackTheme theme, PhysicsMaterial physicMaterial)
        {
            var furniture = new GameObject("Circuit").transform;
            AddPaddock(track, furniture, palette, materials);

            int design = 0;
            foreach ((float distance, int side) in ScenerySite.Billboards(theme.Track, track.Path.Length))
            {
                AddBillboard(track, furniture, palette, distance, side, 0.95f,
                    materials.Billboards[design++ % materials.Billboards.Length]);
            }

            var scenery = new GameObject("Scenery").AddComponent<TrackScenery>();
            scenery.Configure(track, theme.Track, materials.Scenery, physicMaterial);
            EditorUtility.SetDirty(scenery);
        }

        /// <summary>What the wheels throw up, and at night the player's headlights.</summary>
        private static void ThemeCars(GameObject player, AiDriver[] opponents, TrackTheme theme)
        {
            var cars = new List<GameObject> { player };
            foreach (AiDriver opponent in opponents)
            {
                cars.Add(opponent.gameObject);
            }

            foreach (GameObject car in cars)
            {
                var effects = car.GetComponent<GrassEffects>();
                effects.ConfigureColours(theme.DustLight, theme.DustDark, theme.BitsDark, theme.BitsLight);
                EditorUtility.SetDirty(effects);
            }

            if (!theme.Night)
            {
                return;
            }

            var lamps = new GameObject("Headlights");
            lamps.transform.SetParent(player.transform, false);
            lamps.transform.localPosition = new Vector3(0f, 0.75f, 2.1f);
            lamps.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
            var beam = lamps.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = ArtPalette.Srgb(0xFF, 0xF0, 0xD8);
            beam.intensity = 60f;
            beam.range = 60f;
            beam.spotAngle = 70f;
            beam.innerSpotAngle = 25f;
            beam.shadows = LightShadows.None;
        }

        private static void CreateLighting(TrackTheme theme)
        {
            Light sun = CreateSun("Sun", theme.SunAngles, theme.Sun, theme.SunIntensity);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = theme.ShadowStrength;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            // From the other side, as on the first Track.
            CreateSun("Fill Light", new Vector3(34f, theme.SunAngles.y + 180f, 0f), theme.Fill, theme.FillIntensity);

            RenderSettings.skybox = ArtPalette.Sky(-sun.transform.forward, theme.Sky);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = theme.AmbientSky;
            RenderSettings.ambientEquatorColor = theme.AmbientHorizon;
            RenderSettings.ambientGroundColor = theme.AmbientGround;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = theme.FogDensity;
            RenderSettings.fogColor = theme.Fog;

            Volume volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = ArtPalette.PostProcessing(theme);
        }

        private static Light CreateSun(string name, Vector3 angles, Color color, float intensity)
        {
            var lightObject = new GameObject(name);
            lightObject.transform.rotation = Quaternion.Euler(angles);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        private static Materials CreateMaterials()
        {
            Texture2D asphalt = LoadSurface("Asphalt");
            Texture2D grass = LoadSurface("Grass");
            Texture2D kerbStripes = ArtPalette.Stripes(
                "Kerb", ArtPalette.Srgb(0xD9, 0x35, 0x28), ArtPalette.Srgb(0xF2, 0xEE, 0xE2), 8);
            // The Barrier is viewed almost edge-on for its whole length. Drop the
            // mips, so the bands survive the grazing angle, and keep the blocks
            // short (one metre at the Barrier's UV scale) so a single block never
            // fills the lens and reads as one flat colour.
            Texture2D barrierStripes = ArtPalette.Stripes(
                "Barrier", ArtPalette.Srgb(0x9E, 0x11, 0x0B), ArtPalette.Srgb(0xFF, 0xF6, 0xE8), 8,
                mipmaps: false);
            Texture2D startLineCheckers = ArtPalette.Checkers("StartLine", 16, 2);
            Texture2D smokePuff = ArtPalette.SoftCircle("SmokePuff");
            Texture2D brakeStripes = ArtPalette.Stripes(
                "BrakeBoard", ArtPalette.Srgb(0xF4, 0xC5, 0x1C), ArtPalette.Srgb(0x16, 0x16, 0x18), 6);

            var materials = new Materials
            {
                // The Track's UVs run length along U, so the whole texture
                // repeats every 8 m. ArtPalette repaints the lines the import
                // carried at its edges; the generated edge lines are the only
                // ones on the Road. The base colour lifts the asphalt, which is
                // a daylight texture and reads almost black under a 16 degree sun.
                Asphalt = Lift(
                    ArtPalette.Lit("Asphalt", Color.white, 0.18f, map: asphalt,
                        shaderName: ArtPalette.SimpleLitShader),
                    1.45f),
                Kerb = ArtPalette.Lit("Kerb", Color.white, 0.22f, map: kerbStripes),
                Barrier = ArtPalette.Lit("Barrier", Color.white, 0.2f, map: barrierStripes,
                    shaderName: ArtPalette.SimpleLitShader),
                StartLine = ArtPalette.Lit("StartLine", Color.white, 0.25f, map: startLineCheckers,
                    tiling: new Vector2(1f / 13f, 1f / 1.5f)),
                EdgeLine = ArtPalette.Lit("EdgeLine", ArtPalette.EdgeWhite, 0.3f),
                Grass = Lift(
                    ArtPalette.Lit("Grass", Color.white, 0.06f, map: grass,
                        tiling: new Vector2(GroundSize / 8f, GroundSize / 8f),
                        shaderName: ArtPalette.SimpleLitShader),
                    1.25f),
                Tyre = ArtPalette.Lit("CarTyre", ArtPalette.Tyre, 0.12f),
                Trim = ArtPalette.Lit("CarTrim", ArtPalette.KitWhite, 0.45f, 0.1f),
                Glass = ArtPalette.Lit("CarGlass", ArtPalette.KitGlass, 0.9f, 0.35f),
                GlassDark = ArtPalette.Lit("CarGlassDark", ArtPalette.CarGlassDark, 0.9f, 0.1f),
                TrimDark = ArtPalette.Lit("CarTrimDark", ArtPalette.CarTrimDark, 0.93f, 0.35f),
                Nitro = ArtPalette.Emissive("NitroFlame", ArtPalette.NitroFlame, 5f),
                PlayerPaint = ArtPalette.Lit("CarPaintPlayer", ArtPalette.PlayerPaint, 0.72f, 0.2f),
                OpponentPaint = new Material[ArtPalette.OpponentPaint.Length],
                Smoke = ArtPalette.Particle("TyreSmoke", Color.white, smokePuff),
                Skid = ArtPalette.TransparentUnlit(
                    "SkidMark", new Color(0.035f, 0.035f, 0.04f, 0.6f)),
                GrassBlades = ArtPalette.Particle(
                    "GrassBlades", Color.white, ArtPalette.GrassBlades("GrassBlades")),
                BrakeBoard = ArtPalette.Lit("BrakeBoard", Color.white, 0.25f, map: brakeStripes),
                ArchBanner = ArtPalette.Lit("ArchBanner", Color.white, 0.2f, map: SignArt.Banner("ArchBanner")),
                CrowdSkin = ArtPalette.Lit("CrowdSkin", ArtPalette.Linear(0xD8, 0xAE, 0x8E), 0.15f),
                CrowdShirts = new Material[6]
            };

            // The Kit's billboard face runs from one to two up the texture, so
            // the map is shifted down onto it.
            materials.Billboards = System.Array.ConvertAll(SignArt.Billboards(), design =>
                ArtPalette.Lit(design.name, Color.white, 0.2f, map: design,
                    tiling: Vector2.one, offset: new Vector2(0f, -1f)));

            Color[] shirtColours =
            {
                ArtPalette.Linear(0xE0, 0x43, 0x30),
                ArtPalette.Linear(0xEF, 0xB1, 0x3B),
                ArtPalette.Linear(0xEE, 0xE7, 0xD6),
                ArtPalette.Linear(0x4E, 0x8A, 0xC8),
                ArtPalette.Linear(0x6F, 0xBF, 0x5A),
                ArtPalette.Linear(0x9B, 0x6C, 0xD0)
            };

            for (int i = 0; i < materials.CrowdShirts.Length; i++)
            {
                materials.CrowdShirts[i] = ArtPalette.Lit(
                    "CrowdShirt" + (i + 1), shirtColours[i], 0.15f);
            }

            for (int i = 0; i < materials.OpponentPaint.Length; i++)
            {
                materials.OpponentPaint[i] = ArtPalette.Lit(
                    "CarPaintOpponent" + (i + 1), ArtPalette.OpponentPaint[i], 0.72f, 0.2f);
            }

            materials.Car = new Dictionary<string, Material>
            {
                ["glass"] = materials.GlassDark,
                ["trim"] = materials.TrimDark,
                ["tyre"] = materials.Tyre,
                ["rim"] = ArtPalette.Lit("CarRim", ArtPalette.CarRim, 0.7f, 0.75f),
                ["lamp"] = ArtPalette.Lit("CarLamp", ArtPalette.CarLamp, 0.9f),
                ["tail"] = ArtPalette.Lamp("CarTailLamp", ArtPalette.CarTailLampOff, 0.85f, 0f),
                ["amber"] = ArtPalette.Lit("CarAmberLamp", ArtPalette.CarAmberLamp, 0.85f),
                ["badge"] = ArtPalette.Lit("CarBadge", ArtPalette.CarBadge, 0.85f, 0.8f),
                ["stripe"] = ArtPalette.Lit("CarStripe", ArtPalette.CarStripe, 0.72f, 0.1f)
            };
            // A skid mark lies on the Road and must show whichever way the ribbon faces.
            materials.Skid.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(materials.Skid);

            materials.TailLampLit = ArtPalette.Lamp("CarTailLampLit", ArtPalette.CarTailLamp, 0.85f, 2f);

            return materials;
        }

        private static Texture2D LoadSurface(string name)
        {
            string path = Path.Combine(ArtPalette.TexturesFolder, name + ".png");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new IOException("Missing imported surface at " + path);
            }

            return texture;
        }

        /// <summary>
        /// Scales a surface material's base colour. The colour is allowed to go
        /// above one: URP multiplies it into the sampled map, which is how the
        /// imported daylight textures are brought back into a sunset's range
        /// without editing the textures themselves.
        /// </summary>
        private static Material Lift(Material material, float scale)
        {
            material.SetColor("_BaseColor", new Color(scale, scale, scale, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Both kits name their materials, so one dictionary decides every flat
        /// colour in the environment: props, trees, rocks, and signage.
        /// </summary>
        private static KitPalette CreateKitPalette(Materials materials, TrackTheme theme)
        {
            Texture2D tankco = AssetDatabase.LoadAssetAtPath<Texture2D>(
                Path.Combine(KitAssets.RacingTextures, "tankco.png"));
            Texture2D checkers = AssetDatabase.LoadAssetAtPath<Texture2D>(
                Path.Combine(KitAssets.RacingTextures, "checkers.png"));
            Texture2D net = AssetDatabase.LoadAssetAtPath<Texture2D>(
                Path.Combine(KitAssets.RacingTextures, "net.png"));

            var palette = new KitPalette();
            palette.Add("grey", ArtPalette.Lit("KitWhite", ArtPalette.KitWhite, 0.35f));
            palette.Add("_defaultMat", ArtPalette.Lit("KitWhite", ArtPalette.KitWhite, 0.35f));
            palette.Add("red", theme == null
                ? ArtPalette.Lit("KitRed", ArtPalette.KitRed, 0.4f)
                : ArtPalette.Lit("KitRed " + theme.Track.Scene, theme.Accent, 0.4f));
            palette.Add("road", materials.Asphalt);
            palette.Add("glass", materials.Glass);
            palette.Add("carTire", materials.Tyre);
            palette.Add("tankco", ArtPalette.Lit("KitTankco", Color.white, 0.35f, map: tankco));
            palette.Add("checkers", ArtPalette.Cutout("KitCheckers", Color.white, checkers));
            palette.Add("net", ArtPalette.Cutout("KitNet", Color.white, net));
            palette.Add("bark", ArtPalette.Lit("KitBark", ArtPalette.KitBark, 0.2f));
            palette.Add("grass", ArtPalette.Lit("KitGrass", ArtPalette.Grass, 0.12f));
            palette.Add("dirt", ArtPalette.Lit("KitDirt", ArtPalette.KitDirt, 0.15f));
            palette.Add("woodBark", ArtPalette.Lit("TreeTrunk", ArtPalette.TreeTrunk, 0.12f));
            palette.Add("woodBarkDark", ArtPalette.Lit("TreeTrunkDark", ArtPalette.TreeTrunkDark, 0.12f));
            palette.Add("leafsGreen", ArtPalette.Lit("LeavesGreen", ArtPalette.LeavesGreen, 0.1f));
            palette.Add("leafsDark", ArtPalette.Lit("LeavesDark", ArtPalette.LeavesDark, 0.1f));
            return palette;
        }

        private static void CreateLighting()
        {
            var lightObject = new GameObject("Sun");
            // The imported panorama paints its sun about 16 degrees above the
            // horizon, so the light is pitched to match rather than left at the
            // old 9 degree placeholder.
            lightObject.transform.rotation = Quaternion.Euler(16f, -24f, 0f);
            var sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = ArtPalette.Sun;
            // A 16 degree sun grazes the Track, so its contribution to a flat
            // road is only sin(16) of the intensity. The light is raised to
            // compensate or the road reads as a black hole under the fog.
            sun.intensity = 3.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            // A cool fill from the opposite side keeps the shadowed flanks of
            // the cars and the barriers from going black.
            var fillObject = new GameObject("Fill Light");
            fillObject.transform.rotation = Quaternion.Euler(34f, 156f, 0f);
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = ArtPalette.Fill;
            fill.intensity = 0.38f;
            fill.shadows = LightShadows.None;

            Vector3 sunDirection = -(lightObject.transform.rotation * Vector3.forward);
            RenderSettings.skybox = ArtPalette.Sky(sunDirection);
            RenderSettings.sun = sun;

            // Skybox ambient lives in a probe that only the editor computes, so
            // a built player fell back to black and the Road and Grass went
            // unlit. A trilight ambient sampled from the same panorama is
            // serialized with the scene and survives the build.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Trilight ignores RenderSettings.ambientIntensity, so the sampled
            // panorama colours are lifted toward white instead: the imported
            // sky's lower half is nearly black and the ground read as unlit.
            RenderSettings.ambientSkyColor = Color.Lerp(ArtPalette.AmbientSky, Color.white, 0.35f);
            RenderSettings.ambientEquatorColor = Color.Lerp(ArtPalette.AmbientHorizon, Color.white, 0.3f);
            RenderSettings.ambientGroundColor = Color.Lerp(ArtPalette.AmbientGround, Color.white, 0.25f);
            RenderSettings.ambientIntensity = 1.3f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0032f;
            RenderSettings.fogColor = ArtPalette.Fog;

            var volumeObject = new GameObject("Post Processing");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = ArtPalette.PostProcessing();
        }

        /// <summary>
        /// The grass the whole circuit sits on. It is a generated mesh, not a
        /// primitive, so the ground can carry the palette's tiling and an exact
        /// collider without a scale trick. The circuit's corridor stays flat;
        /// beyond the paddock the ground rolls, so the horizon has relief
        /// instead of the flat billiard table the first builds shipped.
        /// </summary>
        private static void CreateGround(TrackRoot track, Material material, PhysicsMaterial physicMaterial)
        {
            GameObject ground = new GameObject("Ground");
            ground.transform.position = GroundCentre;

            Mesh mesh = CreateGroundMesh(track);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            // A 1400 m plane at runtime shadow distance only shadows itself, and
            // the acne it produces darkens the grass it is drawn on.
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var collider = ground.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.sharedMaterial = physicMaterial;

            GameObjectUtility.SetStaticEditorFlags(ground,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>
        /// The build-time height field. Everything within the flat corridor and
        /// the paddock is zero, so the Road, Kerbs, Barriers, grid, and props
        /// keep the exact heights they were authored with. The rolling starts
        /// outside that, where only scattered trees and rocks live.
        /// </summary>
        private static float TerrainHeight(Vector3 worldPoint, TrackRoot track)
        {
            TrackProjection projection = track.Project(worldPoint);
            float lateral = Mathf.Abs(projection.LateralOffset);

            if (lateral <= FlatCorridor)
            {
                return 0f;
            }

            // The paddock on the right of the opening straight is flat too:
            // grandstands, garages, and tents sit there on the authored plane.
            if (projection.Distance < 200f && projection.LateralOffset > 0f)
            {
                return 0f;
            }

            float blend = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(FlatCorridor, FlatCorridor + TerrainBlend, lateral));
            float waves = Mathf.PerlinNoise(
                (worldPoint.x + 431f) * 0.0075f, (worldPoint.z + 277f) * 0.0075f) * 2f - 1f;
            float broad = Mathf.Sin(worldPoint.x * 0.011f) * Mathf.Cos(worldPoint.z * 0.009f);
            return blend * (5f + waves * 3.2f + broad * 1.8f);
        }

        private static Mesh CreateGroundMesh(TrackRoot track)
        {
            const int resolution = 192;
            float half = GroundSize * 0.5f;
            float step = GroundSize / resolution;
            int count = resolution + 1;

            var heights = new float[count * count];
            var vertices = new Vector3[count * count];
            var normals = new Vector3[count * count];
            var uvs = new Vector2[count * count];
            var triangles = new int[resolution * resolution * 6];

            for (int z = 0; z < count; z++)
            {
                for (int x = 0; x < count; x++)
                {
                    int index = z * count + x;
                    var local = new Vector3(-half + x * step, 0f, -half + z * step);
                    float height = TerrainHeight(GroundCentre + local, track);
                    heights[index] = height;
                    vertices[index] = new Vector3(local.x, height, local.z);
                    uvs[index] = new Vector2((float)x / resolution, (float)z / resolution);
                }
            }

            for (int z = 0; z < count; z++)
            {
                for (int x = 0; x < count; x++)
                {
                    int index = z * count + x;
                    float left = heights[z * count + Mathf.Max(0, x - 1)];
                    float right = heights[z * count + Mathf.Min(count - 1, x + 1)];
                    float down = heights[Mathf.Max(0, z - 1) * count + x];
                    float up = heights[Mathf.Min(count - 1, z + 1) * count + x];
                    normals[index] = new Vector3(left - right, 2f * step, down - up).normalized;
                }
            }

            int triangle = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int a = z * count + x;
                    int b = (z + 1) * count + x;
                    int c = (z + 1) * count + x + 1;
                    int d = z * count + x + 1;

                    triangles[triangle++] = a;
                    triangles[triangle++] = b;
                    triangles[triangle++] = c;
                    triangles[triangle++] = a;
                    triangles[triangle++] = c;
                    triangles[triangle++] = d;
                }
            }

            return SaveMesh("Ground", vertices, normals, uvs, triangles);
        }

        private static TrackRoot CreateTrack(
            TrackChoice choice,
            Material roadMaterial,
            Material kerbMaterial,
            Material barrierMaterial,
            Material startLineMaterial,
            Material edgeLineMaterial,
            PhysicsMaterial physicMaterial)
        {
            var trackObject = new GameObject("Track");
            trackObject.transform.position = Vector3.zero;

            var track = trackObject.AddComponent<TrackRoot>();
            track.Configure(
                TrackLayout.For(choice),
                TrackShape.Default,
                roadMaterial,
                kerbMaterial,
                barrierMaterial,
                startLineMaterial,
                physicMaterial,
                edgeLineMaterial);

            if (track.Path == null)
            {
                throw new IOException("The circuit failed to build from its control points.");
            }

            return track;
        }

        /// <summary>
        /// Dresses the circuit from the kits: a start gantry and flags, a
        /// grandstand and pit lane along the opening straight, light posts
        /// around the lap, signage at the corners, and the treeline beyond.
        /// Everything sits outside the Barriers so the Race never drives
        /// through scenery.
        /// </summary>
        private static void CreateEnvironment(TrackRoot track, KitPalette palette, Materials materials)
        {
            var furniture = new GameObject("Circuit").transform;
            TrackShape shape = track.Shape;
            AddPaddock(track, furniture, palette, materials);

            // Light posts march down both sides of the whole lap.
            float step = 74f;
            for (float distance = 20f; distance < track.Path.Length; distance += step)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Pose post = track.SamplePose(distance + (side > 0 ? 0f : step * 0.5f),
                        side * (shape.BarrierOffset + 2.2f));
                    KitAssets.Spawn(KitAssets.Racing, "lightPostModern", palette, furniture, post.position,
                        post.rotation * Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f), 0.9f);
                }
            }

            // Billboards face the approach to the big corners.
            float[] corners = { 345f, 1020f, 1630f, 2450f, 2660f, 3175f };
            // Never the same design as the sponsor board before or after it.
            int[] cornerDesigns = { 3, 0, 0, 2, 3, 3 };
            for (int i = 0; i < corners.Length; i++)
            {
                AddBillboard(track, furniture, palette, corners[i], i % 2 == 0 ? 1 : -1, 1f,
                    materials.Billboards[cornerDesigns[i]]);
            }

            for (int i = 0; i < 6; i++)
            {
                Pose fence = track.SamplePose(150f + i * 10f, shape.BarrierOffset + 1.4f);
                KitAssets.Spawn(KitAssets.Racing, "fenceStraight", palette, furniture, fence.position,
                    fence.rotation * Quaternion.Euler(0f, 90f, 0f), 1f);
            }

            AddSponsorBoards(track, furniture, palette, materials);
            AddTyreStacks(track, furniture, materials);
            AddMarshalPosts(track, furniture, palette, materials);
            AddBrakingBoards(track, furniture, materials);
            AddCrowd(track, furniture, materials);

            ScatterNature(track, furniture, palette);
        }

        /// <summary>The start gantry and its flags, and the stands and garages on the right of the opening straight.</summary>
        private static void AddPaddock(
            TrackRoot track, Transform furniture, KitPalette palette, Materials materials)
        {
            TrackShape shape = track.Shape;

            // The gantry spans the opening straight just past the Grid, so the
            // field launches under it instead of the chase camera starting
            // inside its frame. It is wide enough for both legs to stand
            // outside the Barriers.
            Pose gantry = track.SamplePose(26f);
            GameObject arch = KitAssets.Spawn(KitAssets.Racing, "overhead", palette, furniture,
                gantry.position, gantry.rotation, new Vector3(3.75f, 1.05f, 1f));
            AddArchBanner(arch.transform, gantry, materials);

            foreach (int side in new[] { -1, 1 })
            {
                Pose flag = track.SamplePose(26f, side * (shape.BarrierOffset + 5.2f));
                KitAssets.Spawn(KitAssets.Racing, "flagCheckers", palette, furniture, flag.position,
                    flag.rotation * Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f), 0.72f);
            }

            // The pits and grandstands run down the right of the opening
            // straight, outside the Barriers.
            for (int i = 0; i < 5; i++)
            {
                Pose stand = track.SamplePose(40f + i * 12f, shape.BarrierOffset + 8.3f);
                KitAssets.Spawn(KitAssets.Racing, i % 2 == 0 ? "grandStand" : "grandStandCovered", palette,
                    furniture, stand.position, stand.rotation * Quaternion.Euler(0f, 90f, 0f), 1.1f);
            }

            for (int i = 0; i < 7; i++)
            {
                Pose garage = track.SamplePose(16f + i * 11.5f, shape.BarrierOffset + 17.3f);
                KitAssets.Spawn(KitAssets.Racing, "pitsGarage", palette, furniture, garage.position,
                    garage.rotation * Quaternion.Euler(0f, 90f, 0f), 1.05f);
            }

            Pose office = track.SamplePose(96f, shape.BarrierOffset + 18.3f);
            KitAssets.Spawn(KitAssets.Racing, "pitsOffice", palette, furniture, office.position,
                office.rotation * Quaternion.Euler(0f, 90f, 0f), 1.05f);

            for (int i = 0; i < 3; i++)
            {
                Pose tent = track.SamplePose(30f + i * 24f, shape.BarrierOffset + 27.3f);
                KitAssets.Spawn(KitAssets.Racing, "tentLong", palette, furniture, tent.position,
                    tent.rotation * Quaternion.Euler(0f, 90f, 0f), 1f);
            }

            foreach (int side in new[] { -1, 1 })
            {
                Pose tower = track.SamplePose(118f, side * (shape.BarrierOffset + 6.3f));
                KitAssets.Spawn(KitAssets.Racing, "bannerTowerRed", palette, furniture, tower.position,
                    tower.rotation * Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f), 0.8f);
            }
        }

        /// <summary>Sponsor boards down both sides, so the barriers read as a venue.</summary>
        private static void AddSponsorBoards(
            TrackRoot track, Transform parent, KitPalette palette, Materials materials)
        {
            float length = track.Path.Length;
            int index = 0;

            for (float distance = 101f; distance < length - 20f; distance += 145f)
            {
                AddBillboard(track, parent, palette, distance, index % 2 == 0 ? 1 : -1, 0.95f,
                    materials.Billboards[index % materials.Billboards.Length]);
                index++;
            }
        }

        /// <summary>
        /// A billboard turned toward the cars coming at it, as close to the
        /// Barrier as it can stand without any part reaching over it.
        /// </summary>
        private static void AddBillboard(
            TrackRoot track, Transform parent, KitPalette palette,
            float distance, int side, float scale, Material design)
        {
            const float turnToRoad = 38f;
            const float nudge = 0.25f;

            // The Kit's board faces its own back, so unturned it already faces
            // the traffic; the turn swings it toward the near side of the Road.
            Pose edge = track.SamplePose(distance, side * (track.Shape.BarrierOffset + 5f));
            GameObject board = KitAssets.Spawn(KitAssets.Racing, "billboard", palette, parent,
                edge.position, edge.rotation * Quaternion.Euler(0f, side * turnToRoad, 0f), scale);
            for (int i = 0; i < 40 && ReachesBarrier(track, board); i++)
            {
                board.transform.position += edge.rotation * Vector3.right * (side * nudge);
            }

            Material blank = palette.Resolve("tankco");
            foreach (MeshRenderer renderer in board.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterials = System.Array.ConvertAll(
                    renderer.sharedMaterials, material => material == blank ? design : material);
            }
        }

        /// <summary>
        /// The sign on the start arch: a dark box round the beam with the banner
        /// on both faces, so it reads the right way round from either side.
        /// </summary>
        private static void AddArchBanner(Transform arch, Pose pose, Materials materials)
        {
            const float height = 2.3f;
            const float depth = 1.5f;
            var centre = new Vector3(0f, 6.15f, 0.3f);
            var size = new Vector2(height * SignArt.BannerAspect, height);

            GameObject box = CreateBox(null, "Arch Sign",
                pose.position + pose.rotation * centre, pose.rotation,
                new Vector3(size.x + 0.2f, size.y + 0.2f, depth), materials.TrimDark);
            box.transform.SetParent(arch, true);

            foreach (float turn in new[] { 0f, 180f })
            {
                Quaternion rotation = pose.rotation * Quaternion.Euler(0f, turn, 0f);
                GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                face.name = "Arch Banner";
                Object.DestroyImmediate(face.GetComponent<Collider>());
                PlacePrimitive(face, null,
                    pose.position + pose.rotation * centre + rotation * Vector3.back * (depth * 0.5f + 0.02f),
                    rotation, new Vector3(size.x, size.y, 1f), materials.ArchBanner);
                face.transform.SetParent(arch, true);
            }
        }

        /// <summary>Stacks of spare tyres at the corners, where a marshal would set them out.</summary>
        private static void AddTyreStacks(TrackRoot track, Transform parent, Materials materials)
        {
            TrackShape shape = track.Shape;
            float[] corners = { 370f, 785f, 1045f, 1650f, 1755f, 2475f, 2725f, 3035f, 3330f };

            for (int i = 0; i < corners.Length; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                Pose pose = track.SamplePose(corners[i], side * (shape.BarrierOffset + 1.5f));

                for (int stack = 0; stack < 2; stack++)
                {
                    Vector3 basePosition = pose.position +
                                           pose.rotation * Vector3.forward * (stack * 1.1f);
                    for (int tyre = 0; tyre < 3; tyre++)
                    {
                        CreateCylinder(parent, "Tyre Stack", basePosition + Vector3.up * (0.12f + tyre * 0.23f),
                            pose.rotation, 0.36f, 0.22f, materials.Tyre);
                    }
                }
            }
        }

        /// <summary>A marshal hut and a checkered flag at each of the big corners.</summary>
        private static void AddMarshalPosts(
            TrackRoot track, Transform parent, KitPalette palette, Materials materials)
        {
            TrackShape shape = track.Shape;
            float[] posts = { 375f, 1050f, 1655f, 2480f, 2730f, 3195f };

            for (int i = 0; i < posts.Length; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                Pose pose = track.SamplePose(posts[i], side * (shape.BarrierOffset + 5.2f));

                CreateBox(parent, "Marshal Hut", pose.position + Vector3.up * 0.7f, pose.rotation,
                    new Vector3(1.7f, 1.4f, 1.5f), materials.Trim);
                CreateBox(parent, "Marshal Roof", pose.position + Vector3.up * 1.48f, pose.rotation,
                    new Vector3(1.95f, 0.12f, 1.75f), materials.Kerb);

                KitAssets.Spawn(KitAssets.Racing, "flagCheckers", palette, parent, pose.position,
                    pose.rotation * Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f), 0.62f);
            }
        }

        /// <summary>Yellow and black braking boards on the approach to each corner.</summary>
        private static void AddBrakingBoards(TrackRoot track, Transform parent, Materials materials)
        {
            TrackShape shape = track.Shape;
            float[] boards = { 285f, 960f, 1560f, 2385f, 2640f, 2955f, 3125f };

            for (int i = 0; i < boards.Length; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                Pose pose = track.SamplePose(boards[i], side * (shape.BarrierOffset + 1.7f));

                CreateBox(parent, "Braking Post", pose.position + Vector3.up * 0.65f,
                    pose.rotation, new Vector3(0.1f, 1.3f, 0.1f), materials.Trim);
                CreateBox(parent, "Braking Board", pose.position + Vector3.up * 1.55f,
                    pose.rotation, new Vector3(1.9f, 0.85f, 0.09f), materials.BrakeBoard);
            }
        }

        /// <summary>
        /// A home crowd in the opening-straight grandstands. The kit has no
        /// spectator model, so each person is two small boxes: a coloured body
        /// and a head. They are static-batched with the rest of the circuit, so
        /// the cost is geometry, not draw calls.
        /// </summary>
        private static void AddCrowd(TrackRoot track, Transform parent, Materials materials)
        {
            var random = new System.Random(8123);

            // The kit grandstand rises along its depth: its seating runs from
            // 2.8 m outside the Barrier (low) to 8.3 m (high), then the back
            // wall. The kit is spawned at 1.1x, so the probe's step heights are
            // scaled with it. Each row sits on a tread, so the spectator has to
            // climb with the step instead of standing inside the base.
            float[] treads = { 2.7f, 3.75f, 5.05f, 5.7f, 6.95f };

            for (int stand = 0; stand < 5; stand++)
            {
                float centre = 40f + stand * 12f;
                for (int row = 0; row < treads.Length; row++)
                {
                    for (int seat = 0; seat < 10; seat++)
                    {
                        float distance = centre - 5.1f + seat * 1.12f;
                        float lateral = track.Shape.BarrierOffset + 3.35f + row * 1.1f;
                        Pose pose = track.SamplePose(distance, lateral);
                        // The body box is centred on its transform, so lift it
                        // by half its height to stand the spectator on the step.
                        Vector3 torso = pose.position + Vector3.up * (treads[row] + 0.31f);
                        Quaternion facing = pose.rotation * Quaternion.Euler(
                            0f, -90f + ((float)random.NextDouble() - 0.5f) * 50f, 0f);

                        CreateBox(parent, "Spectator", torso, facing,
                            new Vector3(0.34f, 0.62f, 0.3f),
                            materials.CrowdShirts[random.Next(materials.CrowdShirts.Length)]);
                        CreateBox(parent, "Spectator Head", torso + Vector3.up * 0.43f,
                            facing, new Vector3(0.23f, 0.23f, 0.23f), materials.CrowdSkin);
                    }
                }
            }
        }

        private static GameObject CreateBox(
            Transform parent, string name, Vector3 position, Quaternion rotation,
            Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            PlacePrimitive(box, parent, position, rotation, scale, material);
            return box;
        }

        private static GameObject CreateCylinder(
            Transform parent, string name, Vector3 position, Quaternion rotation,
            float radius, float height, Material material)
        {
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            PlacePrimitive(cylinder, parent, position, rotation,
                new Vector3(radius * 2f, height * 0.5f, radius * 2f), material);
            return cylinder;
        }

        private static void PlacePrimitive(
            GameObject instance, Transform parent, Vector3 position, Quaternion rotation,
            Vector3 scale, Material material)
        {
            instance.transform.SetParent(parent, true);
            instance.transform.position = position;
            instance.transform.rotation = rotation;
            instance.transform.localScale = scale;

            var renderer = instance.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            GameObjectUtility.SetStaticEditorFlags(instance,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>
        /// The treeline and the rocks. Placement is seeded, so the same
        /// circuit comes back every build, and every sample is kept clear of the
        /// Barriers, everything between them, and the paddock.
        /// </summary>
        private static void ScatterNature(TrackRoot track, Transform parent, KitPalette palette)
        {
            var random = new System.Random(4177);
            TrackShape shape = track.Shape;
            float length = track.Path.Length;
            float paddock = shape.BarrierOffset + 35.3f;

            string[] trees = { "tree_pineTallA", "tree_pineTallB", "tree_default", "tree_detailed", "tree_fat", "tree_cone" };
            string[] rocks = { "rock_largeA", "rock_largeB", "rock_tallC", "rock_smallA", "rock_smallC" };

            int planted = 0;
            int attempts = 0;
            while (planted < 1020 && attempts < 21000)
            {
                attempts++;
                float distance = (float)random.NextDouble() * length;
                int side = random.Next(2) == 0 ? -1 : 1;
                float lateral = side * (shape.BarrierOffset + 9.3f + (float)random.NextDouble() * 75f);

                // Leave room for the paddock on the right of the opening straight.
                if (side > 0 && distance < 150f && lateral < paddock)
                {
                    continue;
                }

                Pose pose = track.SamplePose(distance, lateral);
                float scale = 4.2f + (float)random.NextDouble() * 4.2f;
                Quaternion rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                string tree = trees[random.Next(trees.Length)];
                SpawnOutsideBarriers(track, tree, palette, parent,
                    GroundedPoint(track, pose.position.x, pose.position.z, 0.25f), rotation, scale);
                planted++;
            }

            // A fuller wood wherever the Track is far away, out past the horizon the
            // fog leaves, so it reads as forest.
            for (int i = 0; i < 450; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 100f + (float)random.NextDouble() * 580f;
                var point = new Vector3(
                    GroundCentre.x + Mathf.Cos(angle) * radius,
                    0f,
                    GroundCentre.z + Mathf.Sin(angle) * radius);

                if (Mathf.Abs(track.Project(point).LateralOffset) < 62f)
                {
                    continue;
                }

                float scale = 8f + (float)random.NextDouble() * 5f;
                SpawnOutsideBarriers(track, trees[random.Next(trees.Length)], palette, parent,
                    GroundedPoint(track, point.x, point.z, 0.4f),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), scale);
            }

            for (int i = 0; i < 285; i++)
            {
                float distance = (float)random.NextDouble() * length;
                int side = random.Next(2) == 0 ? -1 : 1;
                float lateral = side * (shape.BarrierOffset + 3.3f + (float)random.NextDouble() * 26f);
                if (side > 0 && distance < 150f && lateral < paddock)
                {
                    continue;
                }

                Pose pose = track.SamplePose(distance, lateral);
                float scale = 3f + (float)random.NextDouble() * 5f;
                SpawnOutsideBarriers(track, rocks[random.Next(rocks.Length)], palette, parent,
                    GroundedPoint(track, pose.position.x, pose.position.z, 0.45f),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), scale);
            }

            for (int i = 0; i < 240; i++)
            {
                float distance = (float)random.NextDouble() * length;
                int side = random.Next(2) == 0 ? -1 : 1;
                float lateral = side * (shape.BarrierOffset + 1.8f + (float)random.NextDouble() * 18f);
                if (side > 0 && distance < 150f && lateral < paddock)
                {
                    continue;
                }

                Pose pose = track.SamplePose(distance, lateral);
                SpawnOutsideBarriers(track,
                    random.Next(2) == 0 ? "plant_bushLarge" : "plant_bushDetailed", palette, parent,
                    GroundedPoint(track, pose.position.x, pose.position.z, 0.2f),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), 3.5f);
            }
        }

        /// <summary>
        /// Spawns a Nature Kit model, unless it would reach a Barrier. A point
        /// placed well to the side of one part of the Track can land on another
        /// part, so the finished model is measured against the whole Track. It
        /// is removed after it is placed, so leaving one out draws the same
        /// random numbers and every other model keeps its place.
        /// </summary>
        private static void SpawnOutsideBarriers(
            TrackRoot track, string model, KitPalette palette, Transform parent,
            Vector3 position, Quaternion rotation, float scale)
        {
            GameObject instance = KitAssets.Spawn(
                KitAssets.Nature, model, palette, parent, position, rotation, scale);
            if (ReachesBarrier(track, instance))
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>
        /// Whether any part of a model's bounds is on a Barrier or inside it. The
        /// bounds are the mesh's own, turned with the model: a world-aligned box
        /// around a turned model is wider than the model.
        /// </summary>
        private static bool ReachesBarrier(TrackRoot track, GameObject instance)
        {
            const int steps = 4;
            float outerFace = track.Shape.BarrierOffset + track.Shape.BarrierThickness;

            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                Bounds bounds = filter.sharedMesh.bounds;
                for (int x = 0; x <= steps; x++)
                {
                    for (int y = 0; y <= steps; y++)
                    {
                        for (int z = 0; z <= steps; z++)
                        {
                            Vector3 point = filter.transform.TransformPoint(bounds.min +
                                Vector3.Scale(bounds.size, new Vector3(x, y, z) / steps));
                            point.y = 0f;
                            if (Mathf.Abs(track.Project(point).LateralOffset) <= outerFace)
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        private static Vector3 GroundedPoint(TrackRoot track, float x, float z, float sink)
        {
            float y = TerrainHeight(new Vector3(x, 0f, z), track) - sink;
            return new Vector3(x, y, z);
        }

        private static GameObject CreatePlayerCar(
            Materials materials,
            InputActionAsset actions,
            PhysicsMaterial physicMaterial,
            TrackRoot track)
        {
            GameObject car = CreateCar(
                "Player Car",
                track.SamplePose(LapProgressTracker.StartDistance),
                materials,
                materials.PlayerPaint,
                CarModels.All,
                physicMaterial,
                track,
                out CarController controller);
            car.tag = "Player";
            AddNitroEffect(car, materials.Nitro, isPlayer: true);
            AddGrassEffects(car, track, materials);
            AddCarAudio(car, isPlayer: true);
            AddDriftEffects(car, materials);

            var look = car.AddComponent<PlayerCarLook>();
            look.Configure(car.GetComponentsInChildren<WheelVisuals>(true), materials.PlayerPaint,
                car.GetComponent<GrassEffects>());
            EditorUtility.SetDirty(look);

            var lapProgress = car.AddComponent<LapProgressTracker>();
            lapProgress.Configure(track, car.GetComponent<Rigidbody>());

            var input = car.AddComponent<PlayerInputReader>();
            input.Configure(actions, controller, lapProgress);
            EditorUtility.SetDirty(input);

            return car;
        }

        /// <summary>
        /// Fills the Grid ahead of the player with opponents. Each has its
        /// own usual pace and livery, so the field spreads over a Race and stays
        /// readable in the mirror. The form drawn for each Race comes on top.
        /// </summary>
        private static AiDriver[] CreateOpponents(
            Materials materials,
            PhysicsMaterial physicMaterial,
            TrackRoot track,
            TrackChoice choice,
            LapProgressTracker player)
        {
            var opponents = new AiDriver[RaceGrid.OpponentCount];

            for (int slot = 0; slot < opponents.Length; slot++)
            {
                float distance = RaceGrid.DistanceFor(slot);
                float lateral = RaceGrid.LateralFor(slot);

                GameObject car = CreateCar(
                    "Opponent " + (slot + 1),
                    track.SamplePose(distance, lateral),
                    materials,
                    materials.OpponentPaint[slot],
                    new[] { CarModels.All[RaceGrid.CarFor(slot).Body] },
                    physicMaterial,
                    track,
                    out CarController controller);

                AddNitroEffect(car, materials.Nitro, isPlayer: false);
                AddGrassEffects(car, track, materials);
                AddCarAudio(car, isPlayer: false);

                controller.Config = CarStats.For(RaceGrid.CarFor(slot)).ToHandling();

                var driver = car.AddComponent<AiDriver>();
                driver.Configure(track, controller, car.GetComponent<Rigidbody>(), player, RaceGrid.DriverFor(slot, choice), distance, lateral);
                EditorUtility.SetDirty(driver);

                opponents[slot] = driver;
            }

            return opponents;
        }

        private static GameObject CreateCar(
            string name,
            Pose spawn,
            Materials materials,
            Material paint,
            CarModels.CarBody[] bodies,
            PhysicsMaterial physicMaterial,
            TrackRoot track,
            out CarController controller)
        {
            var car = new GameObject(name);
            car.transform.SetPositionAndRotation(spawn.position + Vector3.up * 0.05f, spawn.rotation);

            var body = car.AddComponent<Rigidbody>();
            body.mass = 1200f;
            body.linearDamping = 0.02f;
            body.angularDamping = 0.05f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = new Vector3(0f, 0.35f, 0f);
            body.maxAngularVelocity = 20f;

            var collider = car.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.5f, 0f);
            collider.size = new Vector3(1.8f, 1f, 4f);
            collider.sharedMaterial = physicMaterial;

            controller = car.AddComponent<CarController>();
            controller.Config = CarStats.For(CarChoice.Default).ToHandling();

            var surface = car.AddComponent<CarSurfaceAdapter>();
            surface.Configure(track);
            car.AddComponent<BarrierScrape>().Configure(track);

            var carMaterials = new Dictionary<string, Material>(materials.Car) { ["paint"] = paint };

            // Each body has its wheels beneath it, so hiding one hides all of it.
            for (int i = 0; i < bodies.Length; i++)
            {
                var root = new GameObject("Body " + bodies[i].Name);
                root.transform.SetParent(car.transform, false);
                GameObject visual = AddCarVisual(root, bodies[i], carMaterials);
                AddWheelVisuals(root, bodies[i].Name, visual.transform);
                root.SetActive(i == 0);
            }

            var brakeLights = car.AddComponent<BrakeLights>();
            brakeLights.Configure(controller, materials.Car["tail"], materials.TailLampLit);
            EditorUtility.SetDirty(brakeLights);

            return car;
        }

        /// <summary>
        /// A body at its drawn length, laid on the Track with its tail where the
        /// Nitro flames start.
        /// </summary>
        private static GameObject AddCarVisual(
            GameObject car,
            CarModels.CarBody body,
            IReadOnlyDictionary<string, Material> materials)
        {
            GameObject visual = CarModels.Spawn(body, car.transform, materials);

            Bounds bounds = KitAssets.BoundsIn(visual, car.transform);
            float scale = bounds.size.z > 0.001f ? body.Length / bounds.size.z : 1f;
            visual.transform.localScale = Vector3.one * scale;

            Bounds scaled = KitAssets.BoundsIn(visual, car.transform);
            visual.transform.localPosition -= new Vector3(scaled.center.x, scaled.min.y, scaled.min.z + CarTail);
            return visual;
        }

        /// <summary>
        /// Mounts the four wheels on car-space pivots. Steering turns
        /// the front pivots around the car's up axis, and every wheel's spin
        /// pivot turns around the car's right axis, so the model's import
        /// rotation never leaks into the animation. The left pair is yawed to
        /// face its rim outward, and the right-front wheel's measured radius is
        /// serialized on the component for the runtime roll.
        /// </summary>
        private static void AddWheelVisuals(GameObject car, string carName, Transform visual)
        {
            bool[] steers = { true, true, false, false };
            bool[] mirrors = { true, false, true, false };
            string[] labels = { "LF", "RF", "LB", "RB" };
            var wheels = new WheelVisuals.Wheel[CarModels.WheelDummies.Length];
            var mounts = new Transform[CarModels.WheelDummies.Length];

            for (int i = 0; i < CarModels.WheelDummies.Length; i++)
            {
                Transform dummy = CarModels.FindWheelDummy(
                    visual, CarModels.WheelDummies[i], carName);
                Transform steer = CreateWheelPivot(
                    car.transform, "Wheel " + labels[i] + " Steer", dummy.position);
                Transform spin = CreateWheelPivot(
                    steer, "Wheel " + labels[i] + " Spin", dummy.position);

                var mountObject = new GameObject("Wheel " + labels[i] + " Mount");
                Transform mount = mountObject.transform;
                mount.SetParent(spin, false);
                mount.localPosition = Vector3.zero;
                mount.localRotation = Quaternion.identity;
                mount.localScale = Vector3.one;

                while (dummy.childCount > 0)
                {
                    dummy.GetChild(0).SetParent(mount, true);
                }

                if (mirrors[i])
                {
                    mount.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }

                wheels[i] = new WheelVisuals.Wheel(steer, spin, steers[i]);
                mounts[i] = mount;
            }

            Bounds wheelBounds = KitAssets.BoundsIn(mounts[1].gameObject, car.transform);
            float radius = Mathf.Max(wheelBounds.size.y, wheelBounds.size.z) * 0.5f;
            float diameter = Mathf.Max(wheelBounds.size.y, wheelBounds.size.z);

            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < WheelRoll.MinRadius)
            {
                throw new IOException(
                    "The " + carName + " has no measurable wheel (radius " + radius + ").");
            }

            if (wheelBounds.size.x >= diameter)
            {
                throw new IOException(
                    "The " + carName + " wheel's axle is not along the car's right axis.");
            }

            var visuals = car.AddComponent<WheelVisuals>();
            visuals.Configure(
                car.GetComponentInParent<CarController>(),
                car.GetComponentInParent<Rigidbody>(),
                wheels,
                radius);
            EditorUtility.SetDirty(visuals);
        }

        private static Transform CreateWheelPivot(Transform parent, string name, Vector3 worldPosition)
        {
            var pivotObject = new GameObject(name);
            Transform pivot = pivotObject.transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = parent.InverseTransformPoint(worldPosition);
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            return pivot;
        }

        /// <summary>
        /// Two emissive exhaust jets and a glow light that switch on with the
        /// burst, plus a looping hiss. The player hears their own Nitro dry;
        /// opponents are placed in the world.
        /// </summary>
        private static void AddNitroEffect(GameObject car, Material flameMaterial, bool isPlayer)
        {
            Mesh jet = CreateJetMesh();
            var flames = new GameObject("Nitro Flames");
            flames.transform.SetParent(car.transform, false);
            AddJet(flames.transform, "Flame L", new Vector3(-0.42f, 0.46f, -1.72f), jet, flameMaterial);
            AddJet(flames.transform, "Flame R", new Vector3(0.42f, 0.46f, -1.72f), jet, flameMaterial);
            flames.SetActive(false);

            var glowObject = new GameObject("Nitro Glow");
            glowObject.transform.SetParent(car.transform, false);
            glowObject.transform.localPosition = new Vector3(0f, 0.55f, -2.2f);
            var glow = glowObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.5f, 0.12f);
            glow.range = 7f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;

            var audio = car.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.spatialBlend = isPlayer ? 0f : 0.7f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 3f;
            audio.maxDistance = 60f;

            var effect = car.AddComponent<NitroBoostEffect>();
            effect.Configure(car.GetComponent<CarController>(), flames, glow, audio);
        }

        private static void AddJet(Transform parent, string name, Vector3 localPosition, Mesh mesh, Material material)
        {
            var jet = new GameObject(name);
            jet.transform.SetParent(parent, false);
            jet.transform.localPosition = localPosition;
            jet.AddComponent<MeshFilter>().sharedMesh = mesh;
            jet.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>A tapered jet that points down the car's -Z, built once and shared.</summary>
        private static Mesh CreateJetMesh()
        {
            const int segments = 8;
            const float radius = 0.17f;
            const float length = 0.95f;

            var vertices = new Vector3[segments + 2];
            vertices[0] = Vector3.zero;
            vertices[segments + 1] = new Vector3(0f, 0f, -length);
            for (int i = 0; i < segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            }

            var triangles = new System.Collections.Generic.List<int>();
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                triangles.Add(0);
                triangles.Add(i + 2);
                triangles.Add(i + 1);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
                triangles.Add(segments + 1);
            }

            var mesh = new Mesh { name = "Nitro Jet" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string path = Path.Combine(MeshFolder, "NitroJet.asset");
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh SaveMesh(
            string name,
            Vector3[] vertices,
            Vector3[] normals,
            Vector2[] uvs,
            int[] triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            string path = Path.Combine(MeshFolder, name + ".asset");
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// Gives a car its engine, tyre, grass, and impact sources. The player's own
        /// car is centred; opponents are fully spatialised with a low-pass
        /// filter that closes as they get further from the listener, so five
        /// engines around the Track stay a field rather than a wall of noise.
        /// </summary>
        /// <summary>
        /// The drift's visual feedback: a particle system at the rear axle and
        /// two world-space trails under the rear tyres. Both are switched on by
        /// the car's own slip and lock state, so the smoke cannot claim a drift
        /// the handling model is not doing.
        /// </summary>
        private static void AddDriftEffects(GameObject car, Materials materials)
        {
            var smokeObject = new GameObject("Drift Smoke");
            smokeObject.transform.SetParent(car.transform, false);
            smokeObject.transform.localPosition = new Vector3(0f, 0.12f, -1.35f);

            var smoke = smokeObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = smoke.main;
            main.playOnAwake = false;
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var smokeRenderer = smokeObject.GetComponent<ParticleSystemRenderer>();
            smokeRenderer.sharedMaterial = materials.Smoke;
            smokeRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            smokeRenderer.sortMode = ParticleSystemSortMode.Distance;
            smokeRenderer.maxParticleSize = 2f;
            smokeRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Under the rear tyres. The bodies' axles sit up to 0.25 m apart, and
            // here the tyre of each one covers the end of its mark.
            TrailRenderer left = CreateSkidMark(car.transform, "Skid L",
                new Vector3(-0.62f, 0.04f, -1f), materials.Skid);
            TrailRenderer right = CreateSkidMark(car.transform, "Skid R",
                new Vector3(0.62f, 0.04f, -1f), materials.Skid);

            var effects = car.AddComponent<DriftEffects>();
            effects.Configure(car.GetComponent<CarController>(), smoke, left, right);
            EditorUtility.SetDirty(effects);
        }

        /// <summary>
        /// Dust and torn blades from the wheels on the Grass. Every car has it,
        /// because every car can be pushed off the Road.
        /// </summary>
        private static void AddGrassEffects(GameObject car, TrackRoot track, Materials materials)
        {
            var wheels = new List<Transform>();
            foreach (WheelVisuals.Wheel wheel in car.GetComponentInChildren<WheelVisuals>().Wheels)
            {
                wheels.Add(wheel.SteerPivot);
            }

            var effects = car.AddComponent<GrassEffects>();
            effects.Configure(
                car.GetComponent<Rigidbody>(),
                track,
                wheels.ToArray(),
                CreateGrassParticles(car.transform, "Grass Dust", materials.Smoke),
                CreateGrassParticles(car.transform, "Grass Blades", materials.GrassBlades));
            EditorUtility.SetDirty(effects);
        }

        private static ParticleSystem CreateGrassParticles(Transform parent, string name, Material material)
        {
            var particleObject = new GameObject(name);
            particleObject.transform.SetParent(parent, false);

            var particles = particleObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var renderer = particleObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            // Dust close to the lens must not cover the Road ahead.
            renderer.maxParticleSize = 0.18f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        private static TrailRenderer CreateSkidMark(
            Transform parent,
            string name,
            Vector3 localPosition,
            Material material)
        {
            var markObject = new GameObject(name);
            markObject.transform.SetParent(parent, false);
            markObject.transform.localPosition = localPosition;
            markObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var mark = markObject.AddComponent<TrailRenderer>();
            mark.sharedMaterial = material;
            mark.textureMode = LineTextureMode.Stretch;
            // Lay the ribbon flat on the Road: TransformZ faces it along this
            // object's Z, which the rotation above points up. Unrotated, Z is
            // the car's forward and the mark stands upright in a drift.
            mark.alignment = LineAlignment.TransformZ;
            mark.numCapVertices = 2;
            mark.shadowCastingMode = ShadowCastingMode.Off;
            mark.receiveShadows = false;
            return mark;
        }

        private static void AddCarAudio(GameObject car, bool isPlayer)
        {
            AudioSource engine = CreateCarAudioSource(
                car.transform,
                "Engine Audio",
                loop: true,
                spatialBlend: isPlayer ? 0f : 1f,
                priority: isPlayer ? 0 : 160,
                out AudioLowPassFilter engineFilter);
            AudioSource tyre = CreateCarAudioSource(
                car.transform,
                "Tyre Audio",
                loop: true,
                spatialBlend: isPlayer ? 0f : 1f,
                priority: isPlayer ? 32 : 180,
                out AudioLowPassFilter tyreFilter);
            AudioSource impact = CreateCarAudioSource(
                car.transform,
                "Impact Audio",
                loop: false,
                spatialBlend: isPlayer ? 0.35f : 1f,
                priority: isPlayer ? 16 : 170,
                out AudioLowPassFilter impactFilter);
            AudioSource grass = CreateCarAudioSource(
                car.transform,
                "Grass Audio",
                loop: true,
                spatialBlend: isPlayer ? 0f : 1f,
                priority: isPlayer ? 40 : 190,
                out AudioLowPassFilter grassFilter);

            var audio = car.AddComponent<CarAudio>();
            audio.Configure(
                car.GetComponent<CarController>(),
                car.GetComponent<Rigidbody>(),
                engine,
                tyre,
                impact,
                new[] { engineFilter, tyreFilter, impactFilter, grassFilter },
                isPlayer);
            audio.ConfigureGrass(grass, car.GetComponent<GrassEffects>());
            EditorUtility.SetDirty(audio);
        }

        private static AudioSource CreateCarAudioSource(
            Transform parent,
            string name,
            bool loop,
            float spatialBlend,
            int priority,
            out AudioLowPassFilter distanceFilter)
        {
            var audioObject = new GameObject(name);
            audioObject.transform.SetParent(parent, false);
            audioObject.transform.localPosition = new Vector3(0f, 0.6f, 0f);

            var source = audioObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = spatialBlend;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 3f;
            source.maxDistance = 60f;
            source.dopplerLevel = 0f;
            source.priority = priority;
            source.volume = loop ? 0f : 1f;

            distanceFilter = audioObject.AddComponent<AudioLowPassFilter>();
            distanceFilter.cutoffFrequency = 22000f;

            return source;
        }

        private static void CreateChaseCamera(CarController car, float view)
        {
            // The rig turns this towards the car's travel, so in a drift the camera
            // looks down the Road and the car shows its side.
            Transform target = new GameObject("Chase View").transform;
            target.SetParent(car.transform, false);
            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(0f, 1.8f, -4.5f);
                cameraObject.transform.rotation = Quaternion.Euler(9f, 0f, 0f);
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
                CinemachineBrain brain = cameraObject.AddComponent<CinemachineBrain>();

                // The car is a Rigidbody with interpolation on, so its transform
                // moves on the render clock. Sample the follow rig on that same
                // clock: a fixed-rate camera would stand still between physics
                // ticks and make the car slide in frame and then snap.
                brain.UpdateMethod = CinemachineBrain.UpdateMethods.SmartUpdate;

                // The only other camera shows the car on its own screen, and a
                // blend would fly through the scenery to get there.
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            }

            camera.fieldOfView = ChaseCameraFeedback.DefaultFieldOfView;
            camera.nearClipPlane = 0.25f;
            camera.farClipPlane = view;
            camera.allowHDR = true;
            camera.allowMSAA = true;

            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.volumeLayerMask = ~0;
            data.volumeTrigger = camera.transform;

            var cameraObjectRoot = new GameObject("Chase Camera");
            var virtualCamera = cameraObjectRoot.AddComponent<CinemachineCamera>();
            virtualCamera.Target = new CameraTarget
            {
                TrackingTarget = target,
                LookAtTarget = target
            };
            virtualCamera.Lens.FieldOfView = ChaseCameraFeedback.DefaultFieldOfView;
            virtualCamera.Priority = 10;

            // It waits exactly where it is while the car screen is open.
            virtualCamera.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Never;

            // The body keeps its distance; the composer is what actually points
            // the lens at the car, so the view swings through the corners. It aims
            // over the roof, which puts the car low in the picture and the Road above it.
            var aim = cameraObjectRoot.AddComponent<CinemachineRotationComposer>();
            aim.TargetOffset = new Vector3(0f, 1.1f, 0f);
            aim.Damping = new Vector2(0.12f, 0.22f);

            var follow = cameraObjectRoot.AddComponent<CinemachineThirdPersonFollow>();
            follow.CameraDistance = 4.8f;
            follow.ShoulderOffset = new Vector3(0f, 1.05f, 0f);
            follow.VerticalArmLength = 0.75f;
            follow.CameraSide = 0.5f;

            // Any more along the Road and the car runs away from the camera at speed.
            follow.Damping = new Vector3(0.08f, 0.2f, 0.05f);

            // Pull the camera in instead of letting a Barrier come between it and
            // the car. The car carries the Player tag so it never occludes itself.
            follow.AvoidObstacles = new CinemachineThirdPersonFollow.ObstacleSettings
            {
                Enabled = true,
                CollisionFilter = ~0,
                IgnoreTag = "Player",
                CameraRadius = 0.3f,
                DampingIntoCollision = 0.05f,
                DampingFromCollision = 0.35f
            };

            // The drift feedback reads the car's slip angle and speed and writes
            // the final lens state: a roll into the slide and a wider view with
            // speed.
            var feedback = cameraObjectRoot.AddComponent<ChaseCameraFeedbackRig>();
            feedback.Configure(car);
            feedback.ConfigureView(target);
            feedback.ConfigureStreaks(CreateSpeedStreaks());
            EditorUtility.SetDirty(feedback);

            // The car reports its own collisions to the same rig, so a barrier
            // hit shakes the lens without the Vehicle assembly knowing about
            // Cinemachine.
            var impact = car.gameObject.AddComponent<CarImpactFeedback>();
            impact.Configure(feedback);
            EditorUtility.SetDirty(impact);
        }

        /// <summary>
        /// The streaks have a canvas of their own under the HUD's, so redrawing
        /// them every frame never rebuilds the HUD and they never cover it.
        /// </summary>
        private static SpeedStreaks CreateSpeedStreaks()
        {
            var canvasObject = new GameObject("Speed Streaks");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1;

            var streaksObject = new GameObject("Streaks");
            streaksObject.transform.SetParent(canvasObject.transform, false);
            var streaks = streaksObject.AddComponent<SpeedStreaks>();
            streaks.color = ArtPalette.Srgb(0xFF, 0xF3, 0xDE);
            RectTransform rect = streaks.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return streaks;
        }

        private static RaceHud CreateHud(LapProgressTracker lapProgress, CarController car)
        {
            var hudObject = new GameObject("HUD");
            var canvas = hudObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = hudObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                throw new IOException("The legacy UI font is unavailable.");
            }

            // The map needs the cars, which are added to it later. It is drawn
            // first, so the overlays cover it.
            GameObject trackMap = CreateTrackMapRoot(hudObject.transform);

            Text lap = CreateText(hudObject.transform, "Lap Counter", font, 56, TextAnchor.MiddleLeft);
            RectTransform lapRect = lap.rectTransform;
            lapRect.anchorMin = new Vector2(0f, 1f);
            lapRect.anchorMax = new Vector2(0f, 1f);
            lapRect.pivot = new Vector2(0f, 1f);
            lapRect.anchoredPosition = new Vector2(36f, -22f);
            lapRect.sizeDelta = new Vector2(420f, 64f);
            lap.text = "LAP 1/3";

            Text position = CreateText(hudObject.transform, "Position", font, 62, TextAnchor.MiddleLeft);
            RectTransform positionRect = position.rectTransform;
            positionRect.anchorMin = new Vector2(0f, 1f);
            positionRect.anchorMax = new Vector2(0f, 1f);
            positionRect.pivot = new Vector2(0f, 1f);
            positionRect.anchoredPosition = new Vector2(36f, -88f);
            positionRect.sizeDelta = new Vector2(420f, 72f);
            position.text = "POS 6/6";
            position.fontStyle = FontStyle.Bold;

            Text gapAhead = CreateGapText(hudObject.transform, "Gap Ahead", font, -174f);
            Text gapBehind = CreateGapText(hudObject.transform, "Gap Behind", font, -216f);

            Text timer = CreateText(hudObject.transform, "Race Timer", font, 34, TextAnchor.MiddleRight);
            RectTransform timerRect = timer.rectTransform;
            timerRect.anchorMin = new Vector2(1f, 1f);
            timerRect.anchorMax = new Vector2(1f, 1f);
            timerRect.pivot = new Vector2(1f, 1f);
            timerRect.anchoredPosition = new Vector2(-36f, -28f);
            timerRect.sizeDelta = new Vector2(420f, 64f);
            timer.text = "TIME 0:00.00";

            Text lapTime = CreateText(hudObject.transform, "Lap Time", font, 34, TextAnchor.MiddleRight);
            RectTransform lapTimeRect = lapTime.rectTransform;
            lapTimeRect.anchorMin = new Vector2(1f, 1f);
            lapTimeRect.anchorMax = new Vector2(1f, 1f);
            lapTimeRect.pivot = new Vector2(1f, 1f);
            lapTimeRect.anchoredPosition = new Vector2(-36f, -84f);
            lapTimeRect.sizeDelta = new Vector2(420f, 48f);
            lapTime.text = "LAP 0:00.0";

            Text bestLap = CreateText(hudObject.transform, "Best Lap", font, 26, TextAnchor.MiddleRight);
            RectTransform bestLapRect = bestLap.rectTransform;
            bestLapRect.anchorMin = new Vector2(1f, 1f);
            bestLapRect.anchorMax = new Vector2(1f, 1f);
            bestLapRect.pivot = new Vector2(1f, 1f);
            bestLapRect.anchoredPosition = new Vector2(-36f, -134f);
            bestLapRect.sizeDelta = new Vector2(420f, 44f);
            bestLap.text = "BEST --:--.--";
            bestLap.color = new Color(1f, 0.93f, 0.55f);

            // The split sits high in the middle, where a glance from the Road finds it.
            Text split = CreateText(hudObject.transform, "Split", font, 60, TextAnchor.MiddleCenter);
            RectTransform splitRect = split.rectTransform;
            splitRect.anchorMin = new Vector2(0.5f, 1f);
            splitRect.anchorMax = new Vector2(0.5f, 1f);
            splitRect.pivot = new Vector2(0.5f, 1f);
            splitRect.anchoredPosition = new Vector2(0f, -20f);
            splitRect.sizeDelta = new Vector2(480f, 72f);
            split.text = "-0.00";
            split.fontStyle = FontStyle.Bold;
            split.gameObject.SetActive(false);

            Text speedValue = CreateText(hudObject.transform, "Speed Value", font, 78, TextAnchor.LowerRight);
            RectTransform speedValueRect = speedValue.rectTransform;
            speedValueRect.anchorMin = new Vector2(1f, 0f);
            speedValueRect.anchorMax = new Vector2(1f, 0f);
            speedValueRect.pivot = new Vector2(1f, 0f);
            speedValueRect.anchoredPosition = new Vector2(-36f, 26f);
            speedValueRect.sizeDelta = new Vector2(360f, 92f);
            speedValue.text = "0";
            speedValue.fontStyle = FontStyle.Bold;
            speedValue.color = new Color(0.96f, 0.97f, 1f);

            Text speedUnit = CreateText(hudObject.transform, "Speed Unit", font, 24, TextAnchor.LowerRight);
            RectTransform speedUnitRect = speedUnit.rectTransform;
            speedUnitRect.anchorMin = new Vector2(1f, 0f);
            speedUnitRect.anchorMax = new Vector2(1f, 0f);
            speedUnitRect.pivot = new Vector2(1f, 0f);
            speedUnitRect.anchoredPosition = new Vector2(-38f, 4f);
            speedUnitRect.sizeDelta = new Vector2(360f, 28f);
            speedUnit.text = "KM/H";
            speedUnit.color = new Color(0.72f, 0.78f, 0.84f);

            CreateNitroMeter(hudObject.transform, font, out RectTransform nitroFill,
                out Image nitroFillImage, out Text nitroLabel);

            Image[] startLights = CreateStartLights(hudObject.transform);

            Text hint = CreateText(hudObject.transform, "Control Hint", font, 28, TextAnchor.MiddleCenter);
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = new Vector2(0.5f, 0f);
            hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 106f);
            hintRect.sizeDelta = new Vector2(1000f, 42f);
            hint.text = "SPACE / B  DRIFT    |    R / Y  RESET";
            hint.color = new Color(0.92f, 0.95f, 1f, 0.9f);
            hint.gameObject.SetActive(false);

            Text wrongWay = CreateText(hudObject.transform, "Wrong Way", font, 44, TextAnchor.MiddleCenter);
            RectTransform wrongWayRect = wrongWay.rectTransform;
            wrongWayRect.anchorMin = new Vector2(0.5f, 1f);
            wrongWayRect.anchorMax = new Vector2(0.5f, 1f);
            wrongWayRect.pivot = new Vector2(0.5f, 1f);
            wrongWayRect.anchoredPosition = new Vector2(0f, -96f);
            wrongWayRect.sizeDelta = new Vector2(640f, 64f);
            wrongWay.text = "WRONG WAY";
            wrongWay.fontStyle = FontStyle.Bold;
            wrongWay.color = new Color(1f, 0.27f, 0.22f);
            wrongWay.gameObject.SetActive(false);

            Text countdown = CreateText(hudObject.transform, "Countdown", font, 150, TextAnchor.MiddleCenter);
            RectTransform countdownRect = countdown.rectTransform;
            countdownRect.anchorMin = new Vector2(0.5f, 0.5f);
            countdownRect.anchorMax = new Vector2(0.5f, 0.5f);
            countdownRect.pivot = new Vector2(0.5f, 0.5f);
            countdownRect.anchoredPosition = new Vector2(0f, 20f);
            countdownRect.sizeDelta = new Vector2(720f, 240f);
            countdown.text = "3";
            countdown.fontStyle = FontStyle.Bold;
            countdown.color = new Color(1f, 0.93f, 0.55f);
            countdown.gameObject.SetActive(false);

            GameObject finishScreen = CreatePanel(hudObject.transform, "Finish Screen", font,
                "RACE COMPLETE", 86, out Text finishSummary);
            finishSummary.text = "TIME   0:00.00";
            ResultsTable results = LayOutFinishScreen(finishScreen, finishSummary, font);

            GameObject pauseScreen = CreatePanel(hudObject.transform, "Pause Screen", font,
                "PAUSED", 86, out Text pauseSummary);
            pauseSummary.text =
                "  MASTER VOLUME   [########--]   80%\n" +
                "> STEERING        [#####-----]   1.00x\n" +
                "  RESTART RACE\n" +
                "  MAIN MENU\n\n" +
                "BEST LAP   --:--.--\n\n" +
                "UP / DOWN SELECT    LEFT / RIGHT ADJUST    ENTER / A CONFIRM\n" +
                "R / Y RESTART RACE    BACKSPACE / X CLEAR BEST LAP\n" +
                "ESC / START RESUME    Q / SELECT QUIT";

            var hud = hudObject.AddComponent<RaceHud>();
            hud.Configure(lap, position, wrongWay);
            hud.ConfigureGaps(gapAhead, gapBehind);
            hud.ConfigureRace(countdown, timer, finishScreen, finishSummary, pauseScreen, pauseSummary);
            hud.ConfigureResults(results, new[] { gapAhead.gameObject, gapBehind.gameObject, trackMap });
            hud.ConfigureNitro(nitroFill, nitroFillImage, nitroLabel, car);
            hud.ConfigureSpeed(speedValue, speedUnit, car);
            hud.ConfigureStartLights(startLights);
            hud.ConfigureHint(hint);
            hud.ConfigureLapTimes(lapTime, bestLap, split);
            hud.Bind(lapProgress);
            return hud;
        }

        /// <summary>The camera that circles the player's car beside the menus.</summary>
        private static CarPreviewCamera CreateCarPreview()
        {
            var cameraObject = new GameObject("Car Camera");
            cameraObject.AddComponent<CinemachineCamera>().Priority = 100;
            var preview = cameraObject.AddComponent<CarPreviewCamera>();
            cameraObject.SetActive(false);
            return preview;
        }

        private static CarScreen CreateCarScreen(CarPreviewCamera preview)
        {
            var screen = new GameObject("Car Screen").AddComponent<CarScreen>();
            var side = new SideMenu(screen.transform, "Car Menu", 730f);
            side.Title("CHOOSE YOUR CAR", 48);

            string[] names = { "CAR", "COLOUR", "DONE" };
            var labels = new Text[names.Length];
            var values = new Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                labels[i] = side.Line(names[i], 34, 32f, 138f + i * 66f, 180f);
                labels[i].text = names[i];
                values[i] = side.Line(names[i] + " Value", 34, 214f, 138f + i * 66f, 330f);
            }

            Image swatch = side.Swatch(484f, 210f);

            var bars = new RectTransform[CarStats.Count];
            for (int i = 0; i < bars.Length; i++)
            {
                float y = 342f + i * 38f;
                side.Line(CarStats.Names[i], 26, 32f, y, 230f).text = CarStats.Names[i];
                bars[i] = side.Bar(CarStats.Names[i] + " Bar", 270f, y + 19f, 258f);
            }

            side.Hint(594f).text = "UP / DOWN SELECT\nLEFT / RIGHT CHANGE\nENTER / A CONFIRM    ESC / B BACK";

            var menu = side.Canvas.AddComponent<CarScreenPanel>();
            menu.Configure(side.Panel, labels, values, swatch, bars);
            side.Canvas.SetActive(false);

            screen.Configure(menu, preview);
            EditorUtility.SetDirty(screen);
            return screen;
        }

        private static MainScreen CreateMainScreen(CarPreviewCamera preview)
        {
            var screen = new GameObject("Main Screen").AddComponent<MainScreen>();
            var side = new SideMenu(screen.transform, "Main Menu", 666f);
            Text title = side.Title("UNBOUNDED", 60);

            var labels = new Text[MainScreenPanel.Rows];
            var values = new Text[MainScreenPanel.Rows];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = side.Line("Row " + i, 34, 32f, 138f + i * 66f, 210f);
                // The names of the Tracks are long, and get arrows around them.
                int size = i == MainScreenPanel.TrackRow ? 28 : 34;
                values[i] = side.Line("Row " + i + " Value", size, 252f, 138f + i * 66f, 290f);
            }

            Image swatch = side.Swatch(500f, 214f);
            Text bestLap = side.Line("Best Lap", 28, 32f, 480f, 500f);
            Text hint = side.Hint(556f);

            var menu = side.Canvas.AddComponent<MainScreenPanel>();
            menu.Configure(side.Panel, title, labels, values, swatch, bestLap, hint);
            side.Canvas.SetActive(false);

            screen.Configure(menu, preview);
            EditorUtility.SetDirty(screen);
            return screen;
        }

        /// <summary>A menu panel at the left edge, on a canvas of its own. Places are from the panel's top left corner.</summary>
        private sealed class SideMenu
        {
            private readonly Font _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            public readonly GameObject Canvas;
            public readonly RectTransform Panel;

            public SideMenu(Transform parent, string name, float height)
            {
                Canvas = new GameObject(name);
                Canvas.transform.SetParent(parent, false);
                Canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = Canvas.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                var background = new GameObject("Panel", typeof(RectTransform)).AddComponent<Image>();
                background.transform.SetParent(Canvas.transform, false);
                background.color = new Color(0.01f, 0.01f, 0.02f, 0.82f);
                background.raycastTarget = false;
                Panel = background.rectTransform;
                Panel.anchorMin = new Vector2(0f, 0.5f);
                Panel.anchorMax = new Vector2(0f, 0.5f);
                Panel.pivot = new Vector2(0f, 0.5f);
                Panel.anchoredPosition = new Vector2(48f, 0f);
                Panel.sizeDelta = new Vector2(560f, height);
            }

            public Text Title(string text, int size)
            {
                Text title = Line("Title", size, 32f, 36f, 500f);
                title.text = text;
                title.fontStyle = FontStyle.Bold;
                return title;
            }

            public Text Line(string name, int size, float x, float y, float width)
            {
                Text line = CreateText(Panel, name, _font, size, TextAnchor.MiddleLeft);
                Place(line.rectTransform, x, y, width, 52f);
                return line;
            }

            public Text Hint(float y)
            {
                Text hint = Line("Hint", 24, 32f, y, 500f);
                hint.rectTransform.sizeDelta = new Vector2(500f, 120f);
                hint.alignment = TextAnchor.UpperLeft;
                hint.color = new Color(0.92f, 0.95f, 1f, 0.9f);
                return hint;
            }

            public Image Swatch(float x, float y)
            {
                var swatch = new GameObject("Swatch", typeof(RectTransform)).AddComponent<Image>();
                swatch.transform.SetParent(Panel, false);
                swatch.raycastTarget = false;
                Place(swatch.rectTransform, x, y, 40f, 32f);
                return swatch;
            }

            /// <summary>A bar whose returned fill is as long as its anchors say.</summary>
            public RectTransform Bar(string name, float x, float y, float width)
            {
                var track = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
                track.transform.SetParent(Panel, false);
                track.color = new Color(1f, 1f, 1f, 0.14f);
                track.raycastTarget = false;
                Place(track.rectTransform, x, y, width, 14f);

                var fill = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
                fill.transform.SetParent(track.transform, false);
                fill.color = new Color(0.28f, 0.82f, 1f);
                fill.raycastTarget = false;
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = Vector2.zero;
                fill.rectTransform.offsetMax = Vector2.zero;
                return fill.rectTransform;
            }

            private static void Place(RectTransform rect, float x, float y, float width, float height)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(x, -y);
                rect.sizeDelta = new Vector2(width, height);
            }
        }

        /// <summary>
        /// The Track map, above the Nitro meter on the left, where the Road and
        /// the car never are at any screen shape.
        /// </summary>
        private static GameObject CreateTrackMapRoot(Transform parent)
        {
            var mapObject = new GameObject("Track Map", typeof(RectTransform));
            mapObject.transform.SetParent(parent, false);
            var mapRect = mapObject.GetComponent<RectTransform>();
            mapRect.anchorMin = Vector2.zero;
            mapRect.anchorMax = Vector2.zero;
            mapRect.pivot = Vector2.zero;
            mapRect.anchoredPosition = new Vector2(36f, 118f);
            mapRect.sizeDelta = new Vector2(208f, 300f);

            // The Kerbs run behind the map, and the outline is lost on them.
            var background = mapObject.AddComponent<Image>();
            background.color = new Color(0.02f, 0.03f, 0.05f, 0.5f);
            background.raycastTarget = false;

            mapObject.AddComponent<TrackMap>();
            return mapObject;
        }

        private static void FillTrackMap(TrackMap map, TrackRoot track, GameObject player, AiDriver[] opponents)
        {
            var outline = CreateMapPart<TrackOutline>(map.transform, "Outline", 208f);
            outline.color = new Color(0.93f, 0.95f, 1f);

            // The player's dot comes last, on top of any car beside it.
            var cars = new Transform[opponents.Length + 1];
            var dots = new MapDot[cars.Length];
            for (int i = 0; i < opponents.Length; i++)
            {
                cars[i] = opponents[i].transform;
                dots[i] = CreateMapPart<MapDot>(map.transform, opponents[i].name, 19f);
                dots[i].Configure(ArtPalette.OpponentPaint[i].gamma, new Color(0.02f, 0.03f, 0.05f), 2.5f);
            }

            cars[opponents.Length] = player.transform;
            dots[opponents.Length] = CreateMapPart<MapDot>(map.transform, "Player", 30f);
            dots[opponents.Length].Configure(ArtPalette.PlayerPaint.gamma, Color.white, 4.5f);

            map.Configure(track, outline, cars, dots);
            EditorUtility.SetDirty(map);
        }

        private static T CreateMapPart<T>(Transform parent, string name, float size) where T : Graphic
        {
            var part = new GameObject(name, typeof(RectTransform));
            part.transform.SetParent(parent, false);
            var graphic = part.AddComponent<T>();
            graphic.raycastTarget = false;
            graphic.rectTransform.sizeDelta = new Vector2(size, size);
            return graphic;
        }

        /// <summary>
        /// One line under the position for the car ahead or behind. It starts
        /// empty: the gaps mean nothing before the Race runs.
        /// </summary>
        private static Text CreateGapText(Transform parent, string name, Font font, float y)
        {
            Text gap = CreateText(parent, name, font, 32, TextAnchor.MiddleLeft);
            RectTransform rect = gap.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(36f, y);
            rect.sizeDelta = new Vector2(420f, 42f);
            gap.text = string.Empty;
            gap.color = new Color(0.92f, 0.95f, 1f);
            return gap;
        }

        /// <summary>
        /// The Nitro meter: a label over a dark bar whose fill is anchored
        /// across the charge left. Anchoring avoids needing a sprite for a
        /// filled image, so the whole HUD stays generated from code.
        /// </summary>
        private static void CreateNitroMeter(
            Transform parent,
            Font font,
            out RectTransform fill,
            out Image fillImage,
            out Text label)
        {
            label = CreateText(parent, "Nitro Label", font, 30, TextAnchor.LowerLeft);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.zero;
            labelRect.pivot = Vector2.zero;
            labelRect.anchoredPosition = new Vector2(36f, 64f);
            labelRect.sizeDelta = new Vector2(440f, 38f);
            label.text = "NITRO";
            label.color = new Color(0.28f, 0.82f, 1f);

            var bar = new GameObject("Nitro Meter", typeof(RectTransform));
            bar.transform.SetParent(parent, false);
            var barRect = bar.GetComponent<RectTransform>();
            barRect.anchorMin = Vector2.zero;
            barRect.anchorMax = Vector2.zero;
            barRect.pivot = Vector2.zero;
            barRect.anchoredPosition = new Vector2(36f, 24f);
            barRect.sizeDelta = new Vector2(440f, 34f);

            var background = bar.AddComponent<Image>();
            background.color = new Color(0.02f, 0.03f, 0.05f, 0.8f);
            background.raycastTarget = false;

            var fillObject = new GameObject("Fill", typeof(RectTransform));
            fillObject.transform.SetParent(bar.transform, false);
            fill = fillObject.GetComponent<RectTransform>();
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(3f, 3f);
            fill.offsetMax = new Vector2(-3f, -3f);

            fillImage = fillObject.AddComponent<Image>();
            fillImage.color = new Color(0.28f, 0.82f, 1f);
            fillImage.raycastTarget = false;
        }

        /// <summary>
        /// Five start lights in a row above the road. They are plain Images, so
        /// the generated HUD needs no sprites: the Race flow fills them red
        /// during the Countdown and turns them green for the release.
        /// </summary>
        private static Image[] CreateStartLights(Transform parent)
        {
            var row = new GameObject("Start Lights", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0.5f, 0.5f);
            rowRect.anchorMax = new Vector2(0.5f, 0.5f);
            rowRect.pivot = new Vector2(0.5f, 0.5f);
            rowRect.anchoredPosition = new Vector2(0f, 170f);
            rowRect.sizeDelta = new Vector2(412f, 64f);

            var lights = new Image[5];
            for (int i = 0; i < lights.Length; i++)
            {
                var lightObject = new GameObject("Light " + (i + 1), typeof(RectTransform));
                lightObject.transform.SetParent(row.transform, false);

                var rect = lightObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(-164f + i * 82f, 0f);
                rect.sizeDelta = new Vector2(60f, 60f);

                var image = lightObject.AddComponent<Image>();
                image.color = new Color(0.07f, 0.07f, 0.08f, 0.72f);
                image.raycastTarget = false;
                lights[i] = image;
                lightObject.SetActive(false);
            }

            return lights;
        }

        /// <summary>
        /// A full-screen dark panel with a title and a body, for the finish and
        /// pause screens. It blocks nothing: there is no EventSystem, and the
        /// panels are toggled from the Race flow.
        /// </summary>
        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Font font,
            string titleText,
            int titleSize,
            out Text body)
        {
            var panel = new GameObject(name, typeof(RectTransform));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var background = panel.AddComponent<Image>();
            background.color = new Color(0.01f, 0.01f, 0.02f, 0.82f);
            background.raycastTarget = false;

            Text title = CreateText(panel.transform, "Title", font, titleSize, TextAnchor.MiddleCenter);
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 0.5f);
            titleRect.anchorMax = new Vector2(0.5f, 0.5f);
            titleRect.pivot = new Vector2(0.5f, 0.5f);
            titleRect.anchoredPosition = new Vector2(0f, 110f);
            titleRect.sizeDelta = new Vector2(1400f, 180f);
            title.text = titleText;
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.93f, 0.55f);

            body = CreateText(panel.transform, "Summary", font, 36, TextAnchor.UpperCenter);
            RectTransform bodyRect = body.rectTransform;
            bodyRect.anchorMin = new Vector2(0.5f, 0.5f);
            bodyRect.anchorMax = new Vector2(0.5f, 0.5f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.anchoredPosition = new Vector2(0f, -10f);
            bodyRect.sizeDelta = new Vector2(1400f, 520f);

            panel.SetActive(false);
            return panel;
        }

        /// <summary>
        /// Lays the finish card out from the centre: the title, the results
        /// table, the player's own times, and the prompt. Its height fits the
        /// 1080 units that every screen shape has at least, and its width the
        /// 1660 of a 4:3 screen.
        /// </summary>
        private static ResultsTable LayOutFinishScreen(GameObject screen, Text summary, Font font)
        {
            var title = (RectTransform)screen.transform.Find("Title");
            title.anchoredPosition = new Vector2(0f, 400f);
            title.sizeDelta = new Vector2(1400f, 110f);
            title.GetComponent<Text>().fontSize = 76;

            summary.fontSize = 30;
            summary.rectTransform.anchoredPosition = new Vector2(0f, -56f);
            summary.rectTransform.sizeDelta = new Vector2(1400f, 270f);

            Text prompt = CreateText(screen.transform, "Prompt", font, 32, TextAnchor.MiddleCenter);
            prompt.rectTransform.anchoredPosition = new Vector2(0f, -396f);
            prompt.rectTransform.sizeDelta = new Vector2(1400f, 84f);
            prompt.text = "PRESS R / Y TO RESTART\n" +
                          "ESC / START FOR MAIN MENU    Q / SELECT TO QUIT";
            prompt.color = new Color(1f, 0.93f, 0.55f);

            var tableObject = new GameObject("Results", typeof(RectTransform));
            tableObject.transform.SetParent(screen.transform, false);
            var tableRect = (RectTransform)tableObject.transform;
            tableRect.anchoredPosition = new Vector2(0f, 148f);
            tableRect.sizeDelta = new Vector2(1180f, 360f);

            ResultsTable.Row header = CreateResultsRow(tableObject.transform, "Header", font, 26, 158f);
            header.Background.enabled = false;
            header.Place.text = "POS";
            header.Driver.text = "DRIVER";
            header.Time.text = "TIME";
            header.BestLap.text = "BEST LAP";
            foreach (Text label in header.Background.GetComponentsInChildren<Text>())
            {
                label.color = new Color(0.72f, 0.78f, 0.84f);
            }

            var rows = new ResultsTable.Row[RaceGrid.OpponentCount + 1];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = CreateResultsRow(tableObject.transform, "Row " + (i + 1), font, 34, 108f - i * 52f);
            }

            var table = tableObject.AddComponent<ResultsTable>();
            table.Configure(rows);
            return table;
        }

        /// <summary>
        /// One line of the table. Every column is its own text, because the font
        /// is not monospaced and spaces would not line the columns up.
        /// </summary>
        private static ResultsTable.Row CreateResultsRow(Transform parent, string name, Font font, int size, float y)
        {
            var rowObject = new GameObject(name, typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            var rect = (RectTransform)rowObject.transform;
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(1180f, 48f);
            var background = rowObject.AddComponent<Image>();
            background.raycastTarget = false;

            return new ResultsTable.Row
            {
                Background = background,
                Place = CreateCell("Place", -530f, 80f, TextAnchor.MiddleCenter),
                Driver = CreateCell("Driver", -290f, 340f, TextAnchor.MiddleLeft),
                Time = CreateCell("Time", 110f, 360f, TextAnchor.MiddleRight),
                BestLap = CreateCell("Best Lap", 440f, 260f, TextAnchor.MiddleRight)
            };

            Text CreateCell(string column, float x, float width, TextAnchor alignment)
            {
                Text cell = CreateText(rowObject.transform, column, font, size, alignment);
                cell.rectTransform.anchoredPosition = new Vector2(x, 0f);
                cell.rectTransform.sizeDelta = new Vector2(width, 48f);
                return cell;
            }
        }

        private static Text CreateText(
            Transform parent,
            string name,
            Font font,
            int size,
            TextAnchor alignment)
        {
            var textObject = new GameObject(name, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);

            var text = textObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            var outline = textObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            return text;
        }

        private static PhysicsMaterial CreateFrictionlessMaterial(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null)
            {
                material = new PhysicsMaterial("Frictionless");
                AssetDatabase.CreateAsset(material, path);
            }

            material.dynamicFriction = 0f;
            material.staticFriction = 0f;
            material.bounciness = 0f;
            material.frictionCombine = PhysicsMaterialCombine.Minimum;
            material.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
