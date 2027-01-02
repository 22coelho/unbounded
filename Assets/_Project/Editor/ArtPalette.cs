using System.IO;
using Unbounded.Core;
using Unbounded.Track;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Unbounded.Editor
{
    /// <summary>
    /// The Race's palette and its post-processing. Every material the build
    /// creates comes from here, so the track, the kit props, and the cars share
    /// one set of colours instead of drifting apart asset by asset. Colours are
    /// authored in sRGB and converted to linear once, which is what makes the
    /// palette on screen match the palette in this file.
    /// </summary>
    internal static class ArtPalette
    {
        public const string MaterialsFolder = "Assets/_Project/Art/Materials";
        public const string TexturesFolder = "Assets/_Project/Art/Textures";
        public const string SkyFolder = "Assets/_Project/Art/Sky";
        public const string PostFolder = "Assets/_Project/Art/PostProcessing";

        // Track. The road is a cool, dark surface so the warm Kerbs and the
        // cars painted in the accents below read against it from a distance.
        public static readonly Color KerbRed = Linear(0xD9, 0x35, 0x28);
        public static readonly Color KerbWhite = Linear(0xF2, 0xEE, 0xE2);
        public static readonly Color BarrierWhite = Linear(0xE8, 0xE3, 0xD6);
        public static readonly Color BarrierRed = Linear(0xC8, 0x33, 0x29);
        public static readonly Color EdgeWhite = Linear(0xF4, 0xF1, 0xE7);
        public static readonly Color Grass = Linear(0x4C, 0x6B, 0x33);
        public static readonly Color GrassDark = Linear(0x39, 0x53, 0x26);

        // Kit props. The Racing Kit and the Nature Kit both name their materials,
        // so the mapping below is the one place their flat colours are decided.
        public static readonly Color KitWhite = Linear(0xE9, 0xE5, 0xDA);
        public static readonly Color KitRed = Linear(0xD9, 0x37, 0x2A);
        public static readonly Color KitGlass = Linear(0x2E, 0x44, 0x55);
        public static readonly Color KitBark = Linear(0x6B, 0x4B, 0x33);
        public static readonly Color KitDirt = Linear(0x8A, 0x7A, 0x5F);
        public static readonly Color TreeTrunk = Linear(0x5C, 0x40, 0x2C);
        public static readonly Color TreeTrunkDark = Linear(0x46, 0x32, 0x23);
        public static readonly Color LeavesGreen = Linear(0x4E, 0x7A, 0x36);
        public static readonly Color LeavesDark = Linear(0x35, 0x5B, 0x2E);
        public static readonly Color Tyre = Linear(0x1B, 0x1C, 0x1F);

        // Cars. The player is the one teal car on the Grid, so their silhouette
        // separates from the field and from the red Kerbs at a glance.
        // The other colours on offer are listed in CarChoice.
        public static readonly Color PlayerPaint = CarChoice.Default.Color.linear;
        public static readonly Color[] OpponentPaint =
        {
            Linear(0xE0, 0x43, 0x30),
            Linear(0xEF, 0xB1, 0x3B),
            Linear(0xEC, 0xE4, 0xD2),
            Linear(0x6F, 0xBF, 0x5A),
            Linear(0x9B, 0x6C, 0xD0)
        };

        // The parts of a car that never take its paint. The bodies are hollow, so
        // their glass is opaque and dark.
        public static readonly Color CarGlassDark = Linear(0x12, 0x16, 0x1B);
        public static readonly Color CarTrimDark = Linear(0x0E, 0x10, 0x13);
        public static readonly Color CarRim = Linear(0xB4, 0xB8, 0xBE);
        public static readonly Color CarLamp = Linear(0xF4, 0xF2, 0xE6);
        public static readonly Color CarTailLamp = Linear(0xC8, 0x14, 0x12);

        /// <summary>A tail lamp switched off: dark enough that low sun on it never passes for the brake.</summary>
        public static readonly Color CarTailLampOff = Linear(0x8A, 0x0E, 0x0C);

        public static readonly Color CarAmberLamp = Linear(0xF0, 0x8A, 0x1E);
        public static readonly Color CarBadge = Linear(0xE0, 0xE0, 0xE4);
        public static readonly Color CarStripe = Linear(0xEC, 0xEA, 0xE2);

        // Light and air. The sun sits low and warm, the sky answers with a
        // cooler zenith, and the fog takes the horizon colour so the ground
        // edge dissolves instead of ending.
        public static readonly Color Sun = Linear(0xFF, 0xDD, 0xB8);
        public static readonly Color Fill = Linear(0x8F, 0xB6, 0xE0);
        public static readonly Color SkyHorizon = Linear(0xF2, 0xBE, 0x8E);
        public static readonly Color SkyZenith = Linear(0x24, 0x4C, 0x78);

        // Averages of the imported panorama's upper half, horizon band, and
        // lower half. They drive a trilight ambient so the built player is lit
        // by the sky it shows instead of a probe that only exists in the editor.
        public static readonly Color AmbientSky = Linear(0x8F, 0x93, 0xBA);
        public static readonly Color AmbientHorizon = Linear(0xBC, 0xAA, 0xBE);
        public static readonly Color AmbientGround = Linear(0x5F, 0x4C, 0x61);
        public static readonly Color Fog = Linear(0xD9, 0xB5, 0x95);
        public static readonly Color NitroFlame = Linear(0xFF, 0x8A, 0x2E);

        public static Color Linear(byte r, byte g, byte b) =>
            new Color(r / 255f, g / 255f, b / 255f, 1f).linear;

        public static Color Srgb(byte r, byte g, byte b) =>
            new Color(r / 255f, g / 255f, b / 255f, 1f);

        public static void EnsureFolders()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(TexturesFolder);
            EnsureFolder(SkyFolder);
            EnsureFolder(PostFolder);
        }

        /// <summary>
        /// The physically based shader, and the palette default. A mesh drawn
        /// with it must carry tangents: without them it renders black in a built
        /// player when it is batched beside the kit's compressed meshes.
        /// </summary>
        public const string LitShader = "Universal Render Pipeline/Lit";

        /// <summary>
        /// The Blinn-Phong shader. It still takes the sun, its shadows, and the
        /// trilight ambient. The Road, Grass, and Barrier are tuned on it.
        /// </summary>
        public const string SimpleLitShader = "Universal Render Pipeline/Simple Lit";

        /// <summary>A URP Lit material, reused across builds so the scene keeps its references.</summary>
        public static Material Lit(
            string name,
            Color color,
            float smoothness,
            float metallic = 0f,
            Texture2D map = null,
            Vector2 tiling = default,
            Vector2 offset = default,
            string shaderName = LitShader)
        {
            Material material = LoadOrCreate(name);
            Shader shader = Shader.Find(shaderName);
            if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            material.color = map != null ? Color.white : color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_AlphaClip", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = -1;

            if (map != null)
            {
                material.SetTexture("_BaseMap", map);
                material.SetTextureScale("_BaseMap", tiling == default ? Vector2.one : tiling);
                material.SetTextureOffset("_BaseMap", offset);
            }
            else
            {
                material.SetTexture("_BaseMap", null);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A Lit material that punches through the tonemap, for Nitro and marker lights.</summary>
        public static Material Emissive(string name, Color color, float intensity)
        {
            Material material = LoadOrCreate(name);

            material.color = color;
            material.SetFloat("_Smoothness", 0.1f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Surface", 0f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A lamp that gives off its own colour; a glow of zero is switched off.
        /// Both states use the emissive shader, so the first time a lamp lights
        /// up there is nothing new to build and the picture does not stall.
        /// </summary>
        public static Material Lamp(string name, Color color, float smoothness, float glow)
        {
            Material material = Lit(name, color, smoothness);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return material;
        }

        /// <summary>An alpha-clipped material, for the Kit's checkered flags and mesh fencing.</summary>
        public static Material Cutout(string name, Color tint, Texture2D map)
        {
            Material material = Lit(name, Color.white, 0.25f, 0f, map);
            material.color = tint;
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.35f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = 2450;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A transparent particle material. It uses URP's unlit particle shader,
        /// so the smoke is lit by its own colour and fades with its vertex alpha
        /// instead of picking up an opaque quad's shading.
        /// </summary>
        public static Material Particle(string name, Color color, Texture2D map)
        {
            Material material = LoadOrCreate(name);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", map);
            SetTransparent(material);
            return material;
        }

        /// <summary>
        /// A transparent unlit material, for the dark strips a locked tyre leaves
        /// on the Road. Unlit keeps the mark the same darkness under the low sun
        /// as it is at noon.
        /// </summary>
        public static Material TransparentUnlit(string name, Color color)
        {
            Material material = LoadOrCreate(name);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetColor("_BaseColor", color);
            SetTransparent(material);
            return material;
        }

        /// <summary>Flat light: it shows its colours whatever shines on it, brighter than white if asked to.</summary>
        /// <param name="brightness">In linear light, where one leaves the texture as it is.</param>
        public static Material Unlit(string name, Texture2D map, float brightness)
        {
            Material material = LoadOrCreate(name);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", map);
            material.SetColor("_BaseColor", Brightness(brightness));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A grey that multiplies linear light by an amount, which may be more than one.</summary>
        public static Color Brightness(float amount)
        {
            float value = Mathf.LinearToGammaSpace(amount);
            return new Color(value, value, value, 1f);
        }

        /// <summary>A particle material that only adds light, for the pools under street lamps.</summary>
        public static Material AddedLight(string name, Texture2D map)
        {
            Material material = Particle(name, Color.white, map);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_AlphaClip", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
        }

        /// <summary>A soft white disc, so a particle is a puff rather than a hard quad.</summary>
        public static Texture2D SoftCircle(string name, int size = 96)
        {
            EnsureFolder(TexturesFolder);
            string path = Path.Combine(TexturesFolder, name + ".png");

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - radius) / radius;
                    float dy = (y + 0.5f - radius) / radius;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - distance);
                    alpha *= alpha;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return Save(texture, path, TextureWrapMode.Clamp);
        }

        /// <summary>A few torn blades fanned from one point, white so the particle's colour tints them.</summary>
        public static Texture2D GrassBlades(string name, int size = 64)
        {
            EnsureFolder(TexturesFolder);
            string path = Path.Combine(TexturesFolder, name + ".png");

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float[] leans = { -38f, -14f, 9f, 33f };
            float[] lengths = { 0.66f, 0.9f, 0.78f, 0.58f };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var point = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.05f);
                    float alpha = 0f;
                    for (int i = 0; i < leans.Length; i++)
                    {
                        Vector2 along = Quaternion.Euler(0f, 0f, -leans[i]) * Vector2.up;
                        float up = Vector2.Dot(point, along) / lengths[i];
                        float aside = Mathf.Abs(point.x * along.y - point.y * along.x);
                        float halfWidth = 0.06f * (1f - up);
                        if (up > 0f && up < 1f)
                        {
                            alpha = Mathf.Max(alpha, Mathf.Clamp01((halfWidth - aside) * size + 0.5f));
                        }
                    }

                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return Save(texture, path, TextureWrapMode.Clamp);
        }

        /// <summary>
        /// The Road, Grass, and sky are imported photographs rather than
        /// generated textures, so their import settings are part of the look:
        /// big enough to hold up at speed, repeating where the Track tiles them,
        /// and clamped where the sky must not wrap.
        /// </summary>
        public static void PrepareImports()
        {
            RepaintEdgeLines(Path.Combine(TexturesFolder, "Asphalt.png"), 30, 36);
            ConfigureTexture(Path.Combine(TexturesFolder, "Asphalt.png"), 2048, TextureWrapMode.Repeat);
            ConfigureTexture(Path.Combine(TexturesFolder, "Grass.png"), 2048, TextureWrapMode.Repeat);
            foreach (string sky in Directory.GetFiles(SkyFolder, "*.png"))
            {
                ConfigureTexture(sky, 4096, TextureWrapMode.Clamp);
            }
        }

        /// <summary>
        /// The imported asphalt has a painted line down its left and right
        /// edges. The Track runs the texture's U along the Road, so the lines
        /// would become stripes across it, and no tiling can crop a texture
        /// that repeats. The two strips meet where the texture wraps, so they
        /// are repainted as one: the asphalt on either side is mirrored into
        /// it and cross-faded, which also leaves the wrap without a seam. The
        /// strip is made only from the columns around it, so painting it again
        /// changes nothing and the file is left alone.
        /// </summary>
        private static void RepaintEdgeLines(string path, int leftColumns, int rightColumns)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));

            int width = texture.width;
            int strip = leftColumns + rightColumns;
            int start = width - rightColumns;
            Color32[] pixels = texture.GetPixels32();
            bool changed = false;

            for (int row = 0; row < pixels.Length; row += width)
            {
                for (int i = 0; i < strip; i++)
                {
                    Color32 before = pixels[row + start - 1 - i];
                    Color32 after = pixels[row + leftColumns + strip - 1 - i];
                    Color32 painted = Color32.Lerp(before, after, (i + 1f) / (strip + 1f));

                    int target = row + (start + i) % width;
                    changed |= !pixels[target].Equals(painted);
                    pixels[target] = painted;
                }
            }

            if (changed)
            {
                var repainted = new Texture2D(width, texture.height, TextureFormat.RGB24, false);
                repainted.SetPixels32(pixels);
                File.WriteAllBytes(path, repainted.EncodeToPNG());
                Object.DestroyImmediate(repainted);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            Object.DestroyImmediate(texture);
        }

        private static void ConfigureTexture(string path, int maxSize, TextureWrapMode wrap)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new IOException("Missing imported texture at " + path);
            }

            bool dirty = false;
            if (importer.maxTextureSize < maxSize)
            {
                importer.maxTextureSize = maxSize;
                dirty = true;
            }

            if (importer.wrapMode != wrap)
            {
                importer.wrapMode = wrap;
                dirty = true;
            }

            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                dirty = true;
            }

            if (!importer.sRGBTexture)
            {
                importer.sRGBTexture = true;
                dirty = true;
            }

            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        /// <summary>The palette of the generated scenery. Its squares must not run into each other.</summary>
        public static Texture2D Scenery(string name)
        {
            const int square = 8;
            const int size = SceneryPalette.Side * square;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, SceneryPalette.ColorAt(y / square * SceneryPalette.Side + x / square));
                }
            }

            string path = Path.Combine(TexturesFolder, name + ".png");
            Save(texture, path, TextureWrapMode.Clamp, mipmaps: false);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Soft lighter and darker patches on one colour. It repeats without a seam.</summary>
        public static Texture2D Mottled(string name, Color body, Color light, Color dark, int seed)
        {
            const int size = 512;
            const int patches = 420;
            var random = new System.Random(seed);
            var shade = new float[size * size];

            for (int i = 0; i < patches; i++)
            {
                float amount = (i % 2 == 0 ? 1f : -1f) * (0.25f + 0.35f * (float)random.NextDouble());
                float width = 6f + 54f * (float)random.NextDouble();
                float height = 4f + 26f * (float)random.NextDouble();
                int centreX = random.Next(size);
                int centreY = random.Next(size);
                for (int y = -(int)height; y <= height; y++)
                {
                    for (int x = -(int)width; x <= width; x++)
                    {
                        float near = 1f - (x * x / (width * width) + y * y / (height * height));
                        if (near > 0f)
                        {
                            int pixel = (centreY + y + size) % size * size + (centreX + x + size) % size;
                            shade[pixel] += amount * near;
                        }
                    }
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int i = 0; i < shade.Length; i++)
            {
                float grain = shade[i] + ((float)random.NextDouble() - 0.5f) * 0.3f;
                texture.SetPixel(i % size, i / size,
                    Color.Lerp(body, grain > 0f ? light : dark, Mathf.Clamp01(Mathf.Abs(grain))));
            }

            texture.Apply();
            return Save(texture, Path.Combine(TexturesFolder, name + ".png"));
        }

        /// <summary>
        /// The light from sixteen floors of sixteen windows, three metres each.
        /// The first window is always lit: the shop fronts take their light from it.
        /// </summary>
        public static Texture2D Windows(string name, Color lit, Color pale, int seed)
        {
            const int windows = 16;
            const int cell = 32;
            const int size = windows * cell;
            var random = new System.Random(seed);
            var light = new Color[windows * windows];
            for (int i = 0; i < light.Length; i++)
            {
                bool on = i == 0 || random.NextDouble() < 0.4;
                float strength = i == 0 ? 0.9f : 0.45f + 0.5f * (float)random.NextDouble();
                light[i] = on
                    ? Color.Lerp(lit, pale, i == 0 ? 0.4f : (float)random.NextDouble()) * strength
                    : Color.Lerp(Color.black, lit, 0.03f);
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int inX = x % cell;
                    int inY = y % cell;
                    bool glass = inX >= 7 && inX < 25 && inY >= 8 && inY < 25 && (inX < 15 || inX >= 17);
                    Color color = glass || (x < cell && y < cell)
                        ? light[y / cell * windows + x / cell]
                        : Color.black;
                    color.a = 1f;
                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply();
            return Save(texture, Path.Combine(TexturesFolder, name + ".png"));
        }

        /// <summary>The normals of small waves, which repeat without a seam.</summary>
        public static Texture2D Ripples(string name)
        {
            const int size = 256;
            const int waves = 22;
            var random = new System.Random(311);
            var slope = new Vector2[size * size];
            for (int i = 0; i < waves; i++)
            {
                int across = random.Next(-9, 10);
                int along = random.Next(3, 16);
                float phase = (float)random.NextDouble() * Mathf.PI * 2f;
                float steepness = 0.05f + 0.04f * (float)random.NextDouble();
                Vector2 towards = new Vector2(across, along).normalized;
                for (int pixel = 0; pixel < slope.Length; pixel++)
                {
                    float turn = (across * (pixel % size) + along * (pixel / size)) * Mathf.PI * 2f / size + phase;
                    slope[pixel] += towards * (steepness * Mathf.Cos(turn));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int i = 0; i < slope.Length; i++)
            {
                Vector3 normal = new Vector3(-slope[i].x, -slope[i].y, 1f).normalized;
                texture.SetPixel(i % size, i / size,
                    new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f));
            }

            texture.Apply();
            string path = Path.Combine(TexturesFolder, name + ".png");
            Save(texture, path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Stripes that run around the Track, which is how a Kerb reads at speed.</summary>
        public static Texture2D Stripes(string name, Color stripe, Color body, int count, bool mipmaps = true)
        {
            EnsureFolder(TexturesFolder);
            string path = Path.Combine(TexturesFolder, name + ".png");

            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool painted = (x * count / size) % 2 == 0;
                    texture.SetPixel(x, y, painted ? stripe : body);
                }
            }

            texture.Apply();
            return Save(texture, path, mipmaps: mipmaps);
        }

        /// <summary>The start/finish line: two rows of squares across the Road.</summary>
        public static Texture2D Checkers(string name, int columns, int rows)
        {
            EnsureFolder(TexturesFolder);
            string path = Path.Combine(TexturesFolder, name + ".png");

            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool painted = (x * columns / size + y * rows / size) % 2 == 0;
                    texture.SetPixel(x, y, painted ? Srgb(0x12, 0x12, 0x14) : Srgb(0xF2, 0xEE, 0xE2));
                }
            }

            texture.Apply();
            return Save(texture, path);
        }

        /// <summary>
        /// The imported sunset panorama, rotated so its painted sun sits on the
        /// same azimuth as the directional light the Track is lit by.
        /// </summary>
        public static Material Sky(Vector3 sunDirection, string name = "GoldenHour")
        {
            EnsureFolders();
            string texturePath = Path.Combine(SkyFolder, name + ".png");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                throw new IOException("Missing imported sky at " + texturePath);
            }

            Shader shader = Shader.Find("Skybox/Panoramic");
            if (shader == null)
            {
                throw new IOException("The panoramic skybox shader is unavailable.");
            }

            string materialPath = Path.Combine(SkyFolder, name + ".mat");
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.shader = shader;
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_Mapping", 1f);
            material.SetFloat("_ImageType", 0f);
            material.SetFloat("_Exposure", 1f);
            material.SetFloat("_Rotation", SkyRotation(sunDirection));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The panorama paints its sun at the centre column, which is the
        /// panoramic shader's zero azimuth, so the light's own azimuth becomes
        /// the sky's rotation and the painted disc sits behind the sun light.
        /// </summary>
        private static float SkyRotation(Vector3 sunDirection)
        {
            return Mathf.Repeat(Mathf.Atan2(sunDirection.x, sunDirection.z) * Mathf.Rad2Deg, 360f);
        }

        /// <summary>
        /// The global Volume: bloom for the Kerbs and paint, a light camera
        /// motion blur for speed, and a warm/cool grade that ties the frame
        /// together. Weak by design; the Race has to stay readable at speed.
        /// </summary>
        public static VolumeProfile PostProcessing(string name = "Race Volume")
        {
            EnsureFolder(PostFolder);
            string path = Path.Combine(PostFolder, name + ".asset");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            // Components have to become sub-assets, or the profile saves a list
            // of nulls and the scene renders with no post-processing at all.
            profile.components.RemoveAll(component => component == null);

            Tonemapping tonemapping = AddVolumeComponent<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            Bloom bloom = AddVolumeComponent<Bloom>(profile);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(Srgb(0xFF, 0xE4, 0xC4));
            bloom.highQualityFiltering.Override(true);

            MotionBlur motionBlur = AddVolumeComponent<MotionBlur>(profile);
            motionBlur.mode.Override(MotionBlurMode.CameraOnly);
            motionBlur.quality.Override(MotionBlurQuality.Medium);
            motionBlur.intensity.Override(0.35f);

            ColorAdjustments grade = AddVolumeComponent<ColorAdjustments>(profile);
            grade.postExposure.Override(0.6f);
            grade.contrast.Override(4f);
            grade.saturation.Override(12f);
            grade.colorFilter.Override(Srgb(0xFF, 0xF0, 0xE0));

            WhiteBalance balance = AddVolumeComponent<WhiteBalance>(profile);
            balance.temperature.Override(7f);
            balance.tint.Override(-3f);

            SplitToning split = AddVolumeComponent<SplitToning>(profile);
            split.shadows.Override(Srgb(0x4C, 0x7A, 0x94));
            split.highlights.Override(Srgb(0xFF, 0xD9, 0xB0));
            split.balance.Override(-8f);

            Vignette vignette = AddVolumeComponent<Vignette>(profile);
            vignette.color.Override(Srgb(0x0B, 0x0D, 0x12));
            vignette.intensity.Override(0.05f);
            vignette.smoothness.Override(0.5f);
            vignette.rounded.Override(false);

            ChromaticAberration aberration = AddVolumeComponent<ChromaticAberration>(profile);
            aberration.intensity.Override(0.06f);

            FilmGrain grain = AddVolumeComponent<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Medium2);
            grain.intensity.Override(0.12f);
            grain.response.Override(0.75f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>The lens of a Track with a theme: the first Track's, with the light and tones of its own.</summary>
        public static VolumeProfile PostProcessing(TrackTheme theme)
        {
            VolumeProfile profile = PostProcessing(theme.Track.Scene + " Volume");

            Bloom bloom = AddVolumeComponent<Bloom>(profile);
            bloom.threshold.Override(theme.BloomThreshold);
            bloom.intensity.Override(theme.BloomIntensity);
            bloom.tint.Override(Color.white);

            ColorAdjustments grade = AddVolumeComponent<ColorAdjustments>(profile);
            grade.postExposure.Override(theme.Exposure);
            grade.contrast.Override(theme.Contrast);
            grade.saturation.Override(theme.Saturation);
            grade.colorFilter.Override(Color.white);

            WhiteBalance balance = AddVolumeComponent<WhiteBalance>(profile);
            balance.temperature.Override(theme.Warmth);
            balance.tint.Override(0f);

            SplitToning split = AddVolumeComponent<SplitToning>(profile);
            split.shadows.Override(theme.ShadowTone);
            split.highlights.Override(theme.HighlightTone);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>
        /// Finds a component on the profile or creates it as a persisted
        /// sub-asset, so rebuilding the scene does not stack duplicates or
        /// lose the overrides when the editor reloads.
        /// </summary>
        private static T AddVolumeComponent<T>(VolumeProfile profile)
            where T : VolumeComponent
        {
            foreach (VolumeComponent component in profile.components)
            {
                if (component is T existing)
                {
                    return existing;
                }
            }

            T created = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(created, profile);
            return created;
        }

        private static Material LoadOrCreate(string name)
        {
            EnsureFolder(MaterialsFolder);
            string path = Path.Combine(MaterialsFolder, name + ".mat");

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new IOException("URP Lit shader is unavailable.");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            return material;
        }

        /// <summary>
        /// Saves a drawn sign. It is read from a distance and at an angle, so it
        /// keeps its mips and is compressed at high quality.
        /// </summary>
        public static Texture2D SaveSign(Texture2D texture, string name)
        {
            EnsureFolder(TexturesFolder);
            string path = Path.Combine(TexturesFolder, name + ".png");
            Save(texture, path, TextureWrapMode.Clamp);
            ConfigureTexture(path, 2048, TextureWrapMode.Clamp);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D Save(
            Texture2D texture,
            string path,
            TextureWrapMode wrap = TextureWrapMode.Repeat,
            bool mipmaps = true)
        {
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = mipmaps;
            // Striped surfaces are viewed almost edge-on along the Barriers and
            // Kerbs; stronger anisotropy keeps the bands from mip-averaging to
            // a flat pink at grazing angles.
            importer.anisoLevel = 8;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                Directory.CreateDirectory(path);
                AssetDatabase.Refresh();
            }
        }
    }
}
