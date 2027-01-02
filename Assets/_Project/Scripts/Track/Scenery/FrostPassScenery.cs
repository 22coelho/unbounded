using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>A snowy pass: peaks all round, fir forest, two villages with lit windows, and a cable car.</summary>
    public static class FrostPassScenery
    {
        public static void Build(ScenerySite site)
        {
            site.AddGround(14f);
            AddSnowBanks(site);
            site.AddCornerBoards(SceneryColor.Orange, false);
            AddPeaks(site);
            AddCableCar(site);
            AddVillage(site, 190f, 800f, 70);
            AddVillage(site, 5050f, 6000f, 34);
            AddForest(site);
            AddSnowPoles(site);
        }

        /// <summary>Snow cleared off the Road, heaped against the outside of the Barriers.</summary>
        private static void AddSnowBanks(ScenerySite site)
        {
            float crest = site.OuterFace + 1.6f;
            foreach (int side in new[] { -1, 1 })
            {
                float from = side > 0 ? ScenerySite.PaddockLength + 5f : 0f;
                float to = side > 0 ? site.Path.Length - 25f : site.Path.Length;
                site.AddStrip(SceneryPart.Solid, from, to, side * (site.OuterFace + 0.05f), 0.8f, side * crest, 1.15f,
                    SceneryColor.Snow);
                site.AddStrip(SceneryPart.Solid, from, to, side * crest, 1.15f, side * (crest + 5f), 0f,
                    SceneryColor.Snow);
            }
        }

        private static void AddPeaks(ScenerySite site)
        {
            for (int i = 0; i < 32; i++)
            {
                float angle = i * Mathf.PI * 2f / 32f + site.Range(-0.08f, 0.08f);
                float away = site.Range(1350f, 2200f);
                var at = new Vector3(-520f + Mathf.Sin(angle) * away, 0f, -40f + Mathf.Cos(angle) * away);
                float radius = site.Range(330f, 620f);
                if (site.IsClear(at, radius * 1.25f + 40f))
                {
                    AddPeak(site, at, radius, site.Range(260f, 620f), 34, 14);
                }
            }

            for (int i = 0; i < 46; i++)
            {
                var at = new Vector3(site.Range(-1500f, 500f), 0f, site.Range(-1200f, 1100f));
                float radius = site.Range(45f, 105f);
                if (site.IsClear(at, radius * 1.3f + 12f) && site.IsFree(at, radius))
                {
                    site.Take(at, radius * 0.9f);
                    AddPeak(site, at, radius, site.Range(32f, 85f), 24, 9);
                }
            }
        }

        private static void AddPeak(ScenerySite site, Vector3 at, float radius, float height, int around, int rings)
        {
            var outline = site.Outline(0.12f, 0.08f, 0.05f);
            site.AddMass(at, around, rings,
                (ring, i) =>
                {
                    float up = (float)ring / rings;
                    float spur = 1f + (outline(i, around) - 1f) * 1.2f;
                    return new Vector2(
                        radius * (1f - up) * spur * site.Range(0.97f, 1.03f) + 0.02f * radius * up,
                        height * Mathf.Pow(up, 1.25f) * (ring == 0 ? 1f : site.Range(0.96f, 1.04f)));
                },
                (ring, normal, up) => normal.y > 0.66f - 0.22f * up && !site.Chance(0.06f)
                    ? site.Chance(0.75f) ? SceneryColor.Snow : SceneryColor.SnowShade
                    : site.Chance(0.5f) ? SceneryColor.Rock : SceneryColor.DarkRock);
        }

        private static void AddVillage(ScenerySite site, float from, float to, int tries)
        {
            for (int i = 0; i < tries; i++)
            {
                float distance = site.Range(from, to);
                SceneryMesh.Place place = site.Beside(distance, site.Side() * site.Range(34f, 64f))
                    .Turned(Mathf.PI * 0.5f + site.Range(-0.3f, 0.3f));
                float width = site.Range(9f, 12f);
                float depth = site.Range(10f, 14f);
                if (site.IsClear(place, width + 2f, depth + 2f, 2f) && site.IsFree(place.Origin, 10f))
                {
                    site.Take(place.Origin, 9f);
                    AddChalet(site, place, width, depth, site.Range(4f, 7.5f));
                }
            }
        }

        private static void AddChalet(ScenerySite site, SceneryMesh.Place place, float width, float depth, float height)
        {
            SceneryMesh mesh = site.Mesh;
            float rise = site.Range(4f, 5.5f);
            mesh.Box(SceneryPart.Solid, place, width, height, depth, SceneryColor.Wood);
            mesh.Gable(place.Moved(0f, height, 0f), width, rise, depth, SceneryColor.Wood, SceneryColor.Wood);
            mesh.Gable(place.Moved(0f, height + 0.1f, 0f), width + 2f, rise + 0.7f, depth + 1.8f, SceneryColor.Snow,
                SceneryColor.Snow);
            HouseWindows(mesh, place, width, depth, height, SceneryPart.Glow, SceneryColor.WindowGlow);
        }

        /// <summary>Three windows on every wall of every floor.</summary>
        internal static void HouseWindows(SceneryMesh mesh, SceneryMesh.Place place, float width, float depth, float height,
            SceneryPart part, SceneryColor color)
        {
            const float off = 0.04f;
            for (float sill = 1.1f; sill + 1.4f < height; sill += 3f)
            {
                for (int i = -1; i <= 1; i++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * (width * 0.5f + off);
                        float z = i * depth * 0.3f;
                        mesh.Quad(part, place.Origin, place.At(x, sill, z - 0.55f), place.At(x, sill, z + 0.55f),
                            place.At(x, sill + 1.3f, z + 0.55f), place.At(x, sill + 1.3f, z - 0.55f), place.Right * side,
                            color);
                        x = i * width * 0.3f;
                        z = side * (depth * 0.5f + off);
                        mesh.Quad(part, place.Origin, place.At(x - 0.55f, sill, z), place.At(x + 0.55f, sill, z),
                            place.At(x + 0.55f, sill + 1.3f, z), place.At(x - 0.55f, sill + 1.3f, z), place.Forward * side,
                            color);
                    }
                }
            }
        }

        private static void AddForest(ScenerySite site)
        {
            int planted = 0;
            for (int i = 0; i < 9000 && planted < 2300; i++)
            {
                Vector3 at = site.Point(site.Range(0f, site.Path.Length), site.Side() * site.Range(24f, 150f));
                float height = site.Range(8f, 17f);
                if (site.IsClear(at, height * 0.24f + 0.6f) && site.IsFree(at, 1.8f))
                {
                    site.Take(at, 1.2f);
                    AddFir(site, at, height);
                    planted++;
                }
            }
        }

        private static void AddFir(ScenerySite site, Vector3 at, float height)
        {
            const int sides = 6;
            SceneryMesh mesh = site.Mesh;
            float turn = site.Range(0f, 6f);
            mesh.Taper(SceneryPart.Solid, at, at + Vector3.up * (height * 0.2f), height * 0.03f, height * 0.025f, 4,
                SceneryColor.DarkWood, turn);
            for (int layer = 0; layer < 3; layer++)
            {
                float bottom = height * (0.13f + layer * 0.23f);
                float radius = height * (0.235f - 0.06f * layer);
                float rise = height * (layer == 2 ? 0.41f : 0.34f);

                // Snow lies on the branches and leaves a green rim under it.
                mesh.Taper(SceneryPart.Solid, at + Vector3.up * bottom, at + Vector3.up * (bottom + rise * 0.3f), radius,
                    radius * 0.74f, sides, SceneryColor.Pine, turn + layer);
                mesh.Taper(SceneryPart.Solid, at + Vector3.up * (bottom + rise * 0.28f), at + Vector3.up * (bottom + rise),
                    radius * 0.78f, 0f, sides, SceneryColor.Snow, turn + layer);
            }
        }

        /// <summary>Across the switchbacks, its pylons between the stretches of Road and its cabins high over them.</summary>
        private static void AddCableCar(ScenerySite site)
        {
            const int spans = 8;
            const float top = 30f;
            SceneryMesh mesh = site.Mesh;
            var start = new Vector3(-1120f, 0f, 250f);
            var end = new Vector3(-170f, 0f, -380f);
            Vector3 forward = (end - start).normalized;

            for (int i = 0; i <= spans; i++)
            {
                var pylon = new SceneryMesh.Place(Vector3.Lerp(start, end, (float)i / spans), forward);
                if (site.IsClear(pylon.Origin, 1.5f))
                {
                    mesh.Box(SceneryPart.Solid, pylon, 1.2f, top, 1.2f, SceneryColor.Steel);
                    site.Take(pylon.Origin, 2f);
                }

                mesh.Box(SceneryPart.Solid, pylon.Moved(0f, top, 0f), 7.4f, 0.6f, 0.9f, SceneryColor.Steel);
                if (i == spans)
                {
                    break;
                }

                float span = Vector3.Distance(start, end) / spans;
                foreach (int side in new[] { -1, 1 })
                {
                    AddCable(mesh, pylon.Moved(side * 3.2f, top + 0.6f, 0f), span);
                    AddCabin(mesh, pylon.Moved(side * 3.2f, top + 0.6f, 0f), span, site.Range(0.25f, 0.75f));
                }
            }
        }

        private static float Sag(float along) => -3.2f * 4f * along * (1f - along);

        private static void AddCable(SceneryMesh mesh, SceneryMesh.Place from, float span)
        {
            const int pieces = 8;
            for (int i = 0; i < pieces; i++)
            {
                float a = (float)i / pieces;
                float b = (float)(i + 1) / pieces;
                mesh.Quad(SceneryPart.Solid, from.Origin, from.At(-0.07f, Sag(a), a * span), from.At(0.07f, Sag(a), a * span),
                    from.At(0.07f, Sag(b), b * span), from.At(-0.07f, Sag(b), b * span), Vector3.down, SceneryColor.DarkGrey);
                mesh.Quad(SceneryPart.Solid, from.Origin, from.At(0f, Sag(a) - 0.07f, a * span),
                    from.At(0f, Sag(a) + 0.07f, a * span), from.At(0f, Sag(b) + 0.07f, b * span),
                    from.At(0f, Sag(b) - 0.07f, b * span), from.Right, SceneryColor.DarkGrey);
            }
        }

        private static void AddCabin(SceneryMesh mesh, SceneryMesh.Place from, float span, float along)
        {
            SceneryMesh.Place cabin = from.Moved(0f, Sag(along) - 5.2f, along * span);
            mesh.Box(SceneryPart.Solid, cabin, 3f, 1.3f, 4.2f, SceneryColor.Red);
            mesh.Box(SceneryPart.Solid, cabin.Moved(0f, 1.3f, 0f), 2.9f, 1.1f, 4.1f, SceneryColor.Night);
            mesh.Box(SceneryPart.Solid, cabin.Moved(0f, 2.4f, 0f), 3.1f, 0.4f, 4.3f, SceneryColor.Red);
            mesh.Box(SceneryPart.Solid, cabin.Moved(0f, 2.8f, 0f), 0.16f, 2.4f, 0.16f, SceneryColor.DarkGrey);

            // The floor, which is what the drivers see.
            mesh.Quad(SceneryPart.Solid, cabin.Origin, cabin.At(-1.5f, 0f, -2.1f), cabin.At(1.5f, 0f, -2.1f),
                cabin.At(1.5f, 0f, 2.1f), cabin.At(-1.5f, 0f, 2.1f), Vector3.down, SceneryColor.DeepRed);
        }

        private static void AddSnowPoles(ScenerySite site)
        {
            int index = 0;
            for (float distance = 10f; distance < site.Path.Length; distance += 24f)
            {
                SceneryMesh.Place pole = site.Beside(distance, (index++ % 2 == 0 ? 1 : -1) * (site.OuterFace + 0.5f));
                if (!site.IsClear(pole.Origin, 0.2f))
                {
                    continue;
                }

                site.Mesh.Box(SceneryPart.Solid, pole, 0.14f, 2.5f, 0.14f, SceneryColor.Red);
                site.Mesh.Box(SceneryPart.Solid, pole.Moved(0f, 2.5f, 0f), 0.14f, 0.8f, 0.14f, SceneryColor.White);
            }
        }
    }
}
