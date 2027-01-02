using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>A desert of red rock: two gorges with the Road on their floor, a stone arch, mesas, and cacti.</summary>
    public static class RedCanyonScenery
    {
        private const float ArchDistance = 3080f;

        private static readonly (float From, float To)[] Gorges = { (1250f, 1820f), (2680f, 3420f) };

        // The layers of the rock, from the bottom up and round again.
        private static readonly SceneryColor[] Layers =
        {
            SceneryColor.Rust, SceneryColor.Brick, SceneryColor.Orange, SceneryColor.Brick, SceneryColor.Sand,
            SceneryColor.Clay, SceneryColor.Orange, SceneryColor.DeepRed, SceneryColor.Amber
        };

        /// <summary>Whether rock stands right beside the Road here.</summary>
        public static bool IsGorge(float distance, float margin)
        {
            foreach ((float from, float to) in Gorges)
            {
                if (distance > from - margin && distance < to + margin)
                {
                    return true;
                }
            }

            return false;
        }

        public static void Build(ScenerySite site)
        {
            site.AddGround(12f);
            site.AddCornerBoards(SceneryColor.Cream, false);
            AddArch(site);
            AddGorges(site);
            AddMesas(site);
            AddDesert(site);
        }

        private static void AddGorges(ScenerySite site)
        {
            foreach ((float from, float to) in Gorges)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    for (float distance = from; distance < to; distance += 19f)
                    {
                        float near = site.Range(13f, 18f);
                        TryMesa(site, site.Point(distance, side * (22f + near * 1.2f + site.Range(0f, 4f))), near,
                            site.Range(24f, 46f), 24, 0);
                        float far = site.Range(26f, 38f);
                        TryMesa(site, site.Point(distance, side * (84f + site.Range(0f, 14f))), far,
                            site.Range(48f, 82f), 28, 0);
                    }
                }
            }
        }

        private static void AddMesas(ScenerySite site)
        {
            for (int i = 0; i < 46; i++)
            {
                var at = new Vector3(site.Range(-1800f, 700f), 0f, site.Range(-1300f, 1400f));
                float radius = site.Range(28f, 80f);
                if (site.IsClear(at, radius * 1.3f + 14f) && site.IsFree(at, radius))
                {
                    site.Take(at, radius);
                    AddMesa(site, at, radius, site.Range(35f, 120f), 32, (int)site.Range(0f, Layers.Length));
                }
            }

            for (int i = 0; i < 46; i++)
            {
                float angle = i * Mathf.PI * 2f / 46f + site.Range(-0.05f, 0.05f);
                float away = site.Range(1500f, 2400f);
                var at = new Vector3(-600f + Mathf.Sin(angle) * away, 0f, 50f + Mathf.Cos(angle) * away);
                AddMesa(site, at, site.Range(70f, 220f), site.Range(80f, 230f), 32,
                    (int)site.Range(0f, Layers.Length));
            }
        }

        private static void TryMesa(ScenerySite site, Vector3 at, float radius, float height, int around, int first)
        {
            if (site.IsClear(at, radius * 1.2f))
            {
                site.Take(at, radius);
                AddMesa(site, at, radius, height, around, first);
            }
        }

        /// <summary>Layered rock: an uneven outline that steps in towards the top. Rock that starts on the same
        /// layer lines up, so the walls of a gorge read as one.</summary>
        private static void AddMesa(ScenerySite site, Vector3 at, float radius, float height, int around, int first)
        {
            int rings = Mathf.Clamp(Mathf.RoundToInt(height / 4.5f), 7, 18);
            var outline = site.Outline(0.11f, 0.05f, 0.03f);
            var steps = new float[rings + 1];
            for (int ring = 0; ring <= rings; ring++)
            {
                float up = (float)ring / rings;
                steps[ring] = 0.8f * (1f - 0.14f * Mathf.Floor(up * 3.3f) / 3f) +
                              0.18f * Mathf.Pow(1f - up, 3f) + site.Range(-0.015f, 0.015f);
            }

            site.AddMass(at, around, rings,
                (ring, i) => new Vector2(radius * steps[ring] * outline(i, around), height * ring / rings),
                (ring, normal, up) => Layers[(ring + first) % Layers.Length]);
        }

        /// <summary>One banded span from wall to wall. Its underside is well above the cars.</summary>
        private static void AddArch(ScenerySite site)
        {
            const float half = 36f;
            const int along = 30;
            const int around = 12;
            SceneryMesh.Place place = site.Beside(ArchDistance, 0f);
            var points = new Vector3[along + 1, around];
            for (int i = 0; i <= along; i++)
            {
                float u = (float)i / along * 2f - 1f;
                float top = 33f - 5f * u * u * u * u + site.Range(-0.5f, 0.5f);
                float bottom = 24.5f - 15f * Mathf.Pow(Mathf.Abs(u), 3.2f) + site.Range(-0.5f, 0.5f);
                for (int j = 0; j < around; j++)
                {
                    float angle = j * Mathf.PI * 2f / around;
                    float sin = Mathf.Sin(angle);
                    float cos = Mathf.Cos(angle);
                    float up = (top + bottom) * 0.5f +
                               (top - bottom) * 0.5f * Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 0.6f);
                    float thick = 6.5f * Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 0.5f) * site.Range(0.94f, 1.06f);
                    points[i, j] = place.At(u * half, up, thick);
                }
            }

            for (int i = 0; i < along; i++)
            {
                Vector3 core = place.At(((i + 0.5f) / along * 2f - 1f) * half, 0f, 0f);
                core.y = (points[i, 3].y + points[i, 9].y) * 0.5f;
                for (int j = 0; j < around; j++)
                {
                    int k = (j + 1) % around;
                    Vector3 middle = (points[i, j] + points[i + 1, k]) * 0.5f;
                    SceneryColor color = Layers[(int)(middle.y / 2.6f) % Layers.Length];
                    site.Mesh.Triangle(SceneryPart.Solid, core, points[i, j], points[i + 1, j], points[i + 1, k],
                        middle - core, color);
                    site.Mesh.Triangle(SceneryPart.Solid, core, points[i, j], points[i + 1, k], points[i, k],
                        middle - core, color);
                }
            }

            foreach (int side in new[] { -1, 1 })
            {
                AddMesa(site, site.Point(ArchDistance, side * 30.5f), 10f, 30f, 20, 0);
                site.Take(site.Point(ArchDistance, side * 30.5f), 6f);
            }
        }

        private static void AddDesert(ScenerySite site)
        {
            for (int i = 0; i < 900; i++)
            {
                Vector3 cactus = site.Point(site.Range(0f, site.Path.Length), site.Side() * site.Range(21f, 85f));
                if (i % 2 == 0 && site.IsClear(cactus, 2f) && site.IsFree(cactus, 2f))
                {
                    AddCactus(site, cactus, site.Range(3f, 6.5f));
                }

                Vector3 rock = site.Point(site.Range(0f, site.Path.Length), site.Side() * site.Range(20f, 75f));
                float radius = site.Range(0.5f, 2.8f);
                if (site.IsClear(rock, radius + 0.5f) && site.IsFree(rock, radius))
                {
                    site.AddRock(rock, radius, site.Pick(Layers));
                }

                Vector3 bush = site.Point(site.Range(0f, site.Path.Length), site.Side() * site.Range(19.5f, 70f));
                if (site.IsClear(bush, 1.4f) && site.IsFree(bush, 1f))
                {
                    site.AddRock(bush, site.Range(0.5f, 1.2f), SceneryColor.DryBush);
                }
            }
        }

        private static void AddCactus(ScenerySite site, Vector3 at, float height)
        {
            const SceneryColor green = SceneryColor.Cactus;
            SceneryMesh mesh = site.Mesh;
            float turn = site.Range(0f, 6f);
            var across = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
            mesh.Taper(SceneryPart.Solid, at, at + Vector3.up * height, 0.38f, 0.3f, 7, green, turn, true);
            for (int arm = -1; arm <= 1; arm += 2)
            {
                float from = height * (arm < 0 ? 0.36f : 0.5f);
                float length = height * (arm < 0 ? 0.24f : 0.32f);
                Vector3 elbow = at + across * (arm * 1.05f) + Vector3.up * from;
                mesh.Box(SceneryPart.Solid,
                    new SceneryMesh.Place(at + across * (arm * 0.6f) + Vector3.up * (from - 0.2f), across), 0.42f, 0.42f,
                    1.1f, green);
                mesh.Taper(SceneryPart.Solid, elbow - Vector3.up * 0.2f, elbow + Vector3.up * length, 0.25f, 0.2f, 6,
                    green, turn, true);
            }
        }
    }
}
