using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>A port city at night: towers with lit windows and neon, a quay on the bay, and a container yard.</summary>
    public static class NeonHarbourScenery
    {
        private const float QuayFrom = 2890f;
        private const float QuayTo = 3440f;
        private const float YardFrom = 3480f;
        private const float YardTo = 4660f;
        private const float QuayEdge = 27f;
        private const float LampSpacing = 37f;

        private static readonly SceneryColor[] Neon =
        {
            SceneryColor.NeonPink, SceneryColor.NeonBlue, SceneryColor.NeonAmber, SceneryColor.NeonPurple,
            SceneryColor.NeonGreen
        };

        private static readonly SceneryColor[] Containers =
        {
            SceneryColor.ContainerRed, SceneryColor.ContainerBlue, SceneryColor.ContainerYellow,
            SceneryColor.ContainerGreen, SceneryColor.ContainerGrey, SceneryColor.ContainerPurple
        };

        private static readonly SceneryPart[] Signs =
        {
            SceneryPart.SignGrip, SceneryPart.SignDrift, SceneryPart.SignNitro, SceneryPart.SignHoldTheLine
        };

        public static void Build(ScenerySite site)
        {
            site.AddGround(10f);
            site.AddCornerBoards(SceneryColor.NeonAmber, true);
            AddBarrierLights(site);
            AddBay(site);
            AddCranes(site);
            AddContainers(site);
            AddStreets(site);
            AddCity(site);
            AddFarShore(site);
            AddLamps(site);
        }

        private static bool IsQuay(TrackProjection at) =>
            at.LateralOffset < 0f && at.Distance > QuayFrom - 40f && at.Distance < QuayTo + 60f;

        /// <summary>A line of light along the top of each Barrier: pink on the left, blue on the right.</summary>
        private static void AddBarrierLights(ScenerySite site)
        {
            float middle = (site.Shape.BarrierOffset + site.OuterFace) * 0.5f;
            float height = site.Shape.BarrierHeight + 0.02f;
            foreach (int side in new[] { -1, 1 })
            {
                SceneryColor color = side < 0 ? SceneryColor.NeonPink : SceneryColor.NeonBlue;
                site.AddStrip(SceneryPart.Glow, 0f, site.Path.Length, side * (middle - 0.1f), height,
                    side * (middle - 0.1f), height + 0.14f, color);
                site.AddStrip(SceneryPart.Glow, 0f, site.Path.Length, side * (middle - 0.1f), height + 0.14f,
                    side * (middle + 0.1f), height + 0.14f, color);
            }
        }

        private static void AddBay(ScenerySite site)
        {
            SceneryMesh mesh = site.Mesh;
            site.AddStrip(SceneryPart.Solid, QuayFrom, QuayTo, -(site.OuterFace + 0.05f), 0.1f, -QuayEdge, 0.3f,
                SceneryColor.Steel);
            site.AddStrip(SceneryPart.Water, QuayFrom, QuayTo, -QuayEdge, 0.12f, -300f, 0.12f, SceneryColor.White, 24f);
            site.AddStrip(SceneryPart.Water, QuayFrom, QuayTo, -300f, 0.12f, -2600f, 0.12f, SceneryColor.White, 24f);

            for (float distance = QuayFrom + 5f; distance < QuayTo; distance += 14f)
            {
                SceneryMesh.Place bollard = site.Beside(distance, -(QuayEdge - 1f));
                mesh.Box(SceneryPart.Solid, bollard, 0.3f, 0.9f, 0.3f, SceneryColor.DarkGrey);
                mesh.Box(SceneryPart.Glow, bollard.Moved(0f, 0.9f, 0f), 0.34f, 0.3f, 0.34f, SceneryColor.LampWarm);
            }

            for (float distance = QuayFrom + 40f; distance < QuayTo - 130f; distance += 52f)
            {
                SceneryMesh.Place boat = site.Beside(distance, -site.Range(46f, 66f)).Turned(site.Range(-0.12f, 0.12f));
                mesh.Box(SceneryPart.Solid, boat, 6f, 2.4f, 22f, SceneryColor.White);
                mesh.Box(SceneryPart.Solid, boat.Moved(0f, 2.4f, -2f), 4.4f, 2.4f, 11f, SceneryColor.Navy);
                mesh.Box(SceneryPart.Glow, boat.Moved(0f, 3.3f, -2f), 4.5f, 0.5f, 11.1f, SceneryColor.LampWarm);
                mesh.Box(SceneryPart.Solid, boat.Moved(0f, 4.8f, -2f), 0.2f, 8f, 0.2f, SceneryColor.White);
            }
        }

        private static void AddCranes(ScenerySite site)
        {
            foreach ((float distance, float lateral) in new[]
                         { (3440f, -46f), (3535f, -48f), (3650f, -54f), (3800f, -58f) })
            {
                Vector3 at = site.Point(distance, lateral);
                if (site.IsClear(at, 16f))
                {
                    site.Take(at, 15f);
                    AddCrane(site.Mesh, site.Beside(distance, lateral).Turned(Mathf.PI * 0.5f));
                }
            }
        }

        /// <summary>A gantry crane on four legs, its boom out over the water.</summary>
        private static void AddCrane(SceneryMesh mesh, SceneryMesh.Place place)
        {
            void Beam(float x, float y, float z, float width, float height, float depth) =>
                mesh.Box(SceneryPart.Solid, place.Moved(x, y, z), width, height, depth, SceneryColor.CraneRed);

            foreach (int x in new[] { -8, 8 })
            {
                foreach (int z in new[] { -10, 10 })
                {
                    Beam(x, 0f, z, 1.5f, 46f, 1.5f);
                    mesh.Box(SceneryPart.Glow, place.Moved(x, 43f, z + 0.9f), 1.3f, 0.7f, 0.3f, SceneryColor.LampWarm);
                }

                Beam(x, 25f, 0f, 1.3f, 1.5f, 20f);
                Beam(x, 46f, 0f, 1.3f, 1.5f, 22f);
            }

            Beam(0f, 45f, 10f, 17f, 1.5f, 1.3f);
            Beam(0f, 45f, -10f, 17f, 1.5f, 1.3f);
            Beam(0f, 47.5f, -18f, 4f, 2.6f, 84f);
            Beam(0f, 50f, 0f, 1.3f, 18f, 1.3f);
            for (float z = -56f; z <= 20f; z += 12f)
            {
                mesh.Box(SceneryPart.Glow, place.Moved(0f, 50.2f, z), 0.8f, 0.8f, 0.8f, SceneryColor.LampRed);
            }
        }

        private static void AddContainers(ScenerySite site)
        {
            const float length = 12.2f;
            const float width = 2.6f;
            const float height = 2.7f;
            for (float distance = YardFrom; distance < YardTo; distance += 13.6f)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    for (int row = 0; row < 3; row++)
                    {
                        SceneryMesh.Place place = site.Beside(distance, side * (23.5f + row * 8f));
                        if (!site.IsClear(place, width, length, 0.8f) || !site.IsFree(place.Origin, 3.5f) ||
                            site.Chance(0.14f))
                        {
                            continue;
                        }

                        site.Take(place.Origin, 3.5f);
                        int stacked = 1 + (int)site.Range(0f, 3.99f);
                        for (int level = 0; level < stacked; level++)
                        {
                            site.Mesh.Box(SceneryPart.Solid,
                                place.Moved(site.Range(-0.1f, 0.1f), level * height, site.Range(-0.2f, 0.2f)), width, height,
                                length, site.Pick(Containers));
                        }
                    }
                }
            }
        }

        /// <summary>The buildings that line the streets, wall to wall, with neon on their fronts.</summary>
        private static void AddStreets(ScenerySite site)
        {
            for (float distance = 0f; distance < site.Path.Length; distance += 6f)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    if (distance > YardFrom - 20f && distance < YardTo)
                    {
                        continue;
                    }

                    float width = site.Range(20f, 30f);
                    float depth = site.Range(17f, 26f);
                    float front = site.OuterFace + 3.6f;
                    SceneryMesh.Place place = site.Beside(distance, side * (front + depth * 0.5f));
                    float round = Mathf.Max(width, depth) * 0.52f;
                    if (IsQuay(site.Path.Project(place.Origin)) || !site.IsFree(place.Origin, round) ||
                        !site.IsClear(place, depth, width, 1f))
                    {
                        continue;
                    }

                    site.Take(place.Origin, round);
                    float height = 3f * Mathf.Round(site.Chance(0.25f) ? site.Range(20f, 36f) : site.Range(6f, 15f));
                    AddBuilding(site, place, depth, height, width);
                    AddStreetFront(site, place, side, depth, height, width);
                }
            }
        }

        private static void AddBuilding(ScenerySite site, SceneryMesh.Place place, float width, float height, float depth)
        {
            const float street = 3.6f;
            SceneryMesh mesh = site.Mesh;
            SceneryPart windows = site.Chance(0.55f) ? SceneryPart.WarmWindows : SceneryPart.CoolWindows;
            var start = new Vector2(Mathf.Floor(site.Range(0f, 16f)), Mathf.Floor(site.Range(0f, 16f))) / 16f;
            mesh.Box(SceneryPart.Solid, place, width, street, depth, SceneryColor.Roof);
            mesh.Walls(windows, place.Moved(0f, street, 0f), width, height, depth, start);

            float top = street + height;
            mesh.Box(SceneryPart.Solid, place.Moved(0f, top - 0.1f, 0f), width + 0.3f, 1.1f, depth + 0.3f, SceneryColor.Roof);
            mesh.Box(SceneryPart.Solid, place.Moved(site.Range(-3f, 3f), top + 1f, site.Range(-3f, 3f)), 5f, 2.6f, 4f,
                SceneryColor.DarkGrey);
            if (height > 85f)
            {
                mesh.Box(SceneryPart.Solid, place.Moved(0f, top + 1f, 0f), 0.5f, 16f, 0.5f, SceneryColor.DarkGrey);
                mesh.Box(SceneryPart.Glow, place.Moved(0f, top + 17f, 0f), 0.8f, 0.8f, 0.8f, SceneryColor.LampRed);
            }
        }

        private static void AddStreetFront(ScenerySite site, SceneryMesh.Place place, int side, float depth, float height,
            float width)
        {
            SceneryMesh mesh = site.Mesh;
            float face = -side * (depth * 0.5f + 0.06f);
            Vector3 outward = place.Right * -side;
            SceneryColor neon = site.Pick(Neon);

            // Shop windows, some of them dark.
            int shops = Mathf.FloorToInt(width / 4f);
            for (int i = 0; i < shops; i++)
            {
                if (site.Chance(0.35f))
                {
                    continue;
                }

                float z = (i + 0.5f) * width / shops - width * 0.5f;
                mesh.Quad(SceneryPart.WarmWindows, place.Origin, place.At(face, 0.6f, z - 1.4f), place.At(face, 0.6f, z + 1.4f),
                    place.At(face, 2.9f, z + 1.4f), place.At(face, 2.9f, z - 1.4f), outward, ShopWindow, ShopWindow,
                    ShopWindow, ShopWindow);
            }

            void Tube(float y, float z, float tall, float wide) =>
                mesh.Box(SceneryPart.Glow, place.Moved(face, y, z), 0.24f, tall, wide, neon);

            switch ((int)site.Range(0f, 4f))
            {
                case 0:
                    Tube(4.2f, 0f, 0.3f, width * 0.9f);
                    break;
                case 1:
                    Tube(3.8f, width * 0.5f - 0.3f, height, 0.3f);
                    Tube(3.8f, -width * 0.5f + 0.3f, height, 0.3f);
                    break;
                case 2:
                    AddSign(site, place, face, side, neon);
                    break;
            }
        }

        /// <summary>The one window in the texture that is always lit.</summary>
        private static readonly Vector2 ShopWindow = new Vector2(0.5f / 16f, 0.5f / 16f);

        /// <summary>A lit sign on a wall, with a neon frame.</summary>
        private static void AddSign(ScenerySite site, SceneryMesh.Place place, float face, int side, SceneryColor neon)
        {
            const float halfWidth = 6f;
            const float bottom = 7f;
            const float top = 13f;
            float off = face - side * 0.25f;
            SceneryMesh mesh = site.Mesh;

            // The reader's right is towards the back of the place on the left
            // side of the Road, and towards its front on the other.
            float left = side * halfWidth;
            mesh.Quad(site.Pick(Signs), place.Origin, place.At(off, bottom, left), place.At(off, bottom, -left),
                place.At(off, top, -left), place.At(off, top, left), place.Right * -side, Vector2.zero, Vector2.right,
                Vector2.one, Vector2.up);
            foreach (float y in new[] { bottom - 0.3f, top })
            {
                mesh.Box(SceneryPart.Glow, place.Moved(off, y, 0f), 0.24f, 0.3f, halfWidth * 2f + 0.6f, neon);
            }

            foreach (int end in new[] { -1, 1 })
            {
                mesh.Box(SceneryPart.Glow, place.Moved(off, bottom, end * (halfWidth + 0.15f)), 0.24f, top - bottom, 0.3f, neon);
            }
        }

        /// <summary>The blocks behind the streets, taller the further in they are.</summary>
        private static void AddCity(ScenerySite site)
        {
            for (float x = -420f; x < 1000f; x += 44f)
            {
                for (float z = -860f; z < 980f; z += 44f)
                {
                    var at = new Vector3(x, 0f, z);
                    TrackProjection nearest = site.Path.Project(at);
                    float away = Mathf.Abs(nearest.LateralOffset);
                    bool yard = nearest.Distance > YardFrom - 20f && nearest.Distance < YardTo && away < 62f;
                    float width = site.Range(24f, 34f);
                    float depth = site.Range(24f, 34f);
                    var place = new SceneryMesh.Place(at, Vector3.forward);
                    if (away > 320f || yard || IsQuay(nearest) || !site.IsFree(at, Mathf.Max(width, depth) * 0.56f) ||
                        !site.IsClear(place, width, depth, 3f))
                    {
                        continue;
                    }

                    site.Take(at, Mathf.Max(width, depth) * 0.5f);
                    float height = site.Chance(0.14f) ? site.Range(95f, 165f)
                        : site.Chance(0.5f) ? site.Range(45f, 85f) : site.Range(21f, 42f);
                    AddBuilding(site, place, width, 3f * Mathf.Round(height / 3f), depth);
                }
            }
        }

        /// <summary>The skyline on the other side of the bay.</summary>
        private static void AddFarShore(ScenerySite site)
        {
            for (int i = 0; i < 80; i++)
            {
                var at = new Vector3(site.Range(1350f, 1850f), 0f, site.Range(-1000f, 600f));
                var start = new Vector2(Mathf.Floor(site.Range(0f, 16f)), Mathf.Floor(site.Range(0f, 16f))) / 16f;
                site.Mesh.Walls(site.Chance(0.5f) ? SceneryPart.WarmWindows : SceneryPart.CoolWindows,
                    new SceneryMesh.Place(at, Vector3.forward), site.Range(30f, 60f), 3f * Mathf.Round(site.Range(10f, 62f)),
                    site.Range(30f, 60f), start);
            }
        }

        /// <summary>Lamps reach over the Barrier on alternate sides, each with its pool of light on the Road.</summary>
        private static void AddLamps(ScenerySite site)
        {
            SceneryMesh mesh = site.Mesh;
            int index = 0;
            for (float distance = 10f; distance < site.Path.Length - 10f; distance += LampSpacing)
            {
                int side = index++ % 2 == 0 ? 1 : -1;
                SceneryMesh.Place post = site.Beside(distance, side * (site.OuterFace + 1.6f));
                if (!site.IsClear(post.Origin, 0.3f))
                {
                    // Another stretch of Road, or the paddock.
                    post = site.Beside(distance, side * (site.OuterFace + 0.45f));
                }

                float arm = site.OuterFace + 1.6f - 14.6f;
                mesh.Box(SceneryPart.Solid, post, 0.26f, 9.5f, 0.26f, SceneryColor.Steel);
                mesh.Box(SceneryPart.Solid, post.Moved(-side * arm * 0.5f, 9.3f, 0f), arm, 0.18f, 0.22f, SceneryColor.Steel);
                SceneryMesh.Place lamp = post.Moved(-side * arm, 9.1f, 0f);
                mesh.Box(SceneryPart.Glow, lamp, 1.9f, 0.16f, 0.5f, SceneryColor.LampWarm);
                mesh.Quad(SceneryPart.Glow, lamp.Origin, lamp.At(-0.95f, -0.01f, -0.25f), lamp.At(0.95f, -0.01f, -0.25f),
                    lamp.At(0.95f, -0.01f, 0.25f), lamp.At(-0.95f, -0.01f, 0.25f), Vector3.down, SceneryColor.LampWarm);

                mesh.Pool(site.Point(distance, side * 9f, 0.14f), 18f, new Color(1f, 0.72f, 0.42f, 0.34f));
            }
        }
    }
}
