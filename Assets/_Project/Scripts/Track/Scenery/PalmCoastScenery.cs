using System;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>A sunny coast: a beach with the sea behind it, a white town, palm groves, and green hills inland.</summary>
    public static class PalmCoastScenery
    {
        private const float BeachFrom = 2890f;
        private const float BeachTo = 3370f;
        private const float WaterLine = 36f;

        private static readonly SceneryColor[] Walls =
        {
            SceneryColor.White, SceneryColor.Cream, SceneryColor.Peach, SceneryColor.White, SceneryColor.Sky
        };

        private static readonly SceneryColor[] Parasols =
        {
            SceneryColor.Red, SceneryColor.NeonAmber, SceneryColor.WindowBlue, SceneryColor.White
        };

        /// <summary>Whether the sand and the sea are on this side of the Road here.</summary>
        public static bool IsBeach(float distance, float lateral) =>
            lateral < 0f && distance > BeachFrom - 30f && distance < BeachTo + 30f;

        public static void Build(ScenerySite site)
        {
            site.AddGround(14f);
            site.AddCornerBoards(SceneryColor.Terracotta, false);
            AddSea(site);
            AddLighthouse(site);
            AddHills(site);
            AddTown(site, 1900f, 2860f, 620, 78f);
            AddTown(site, 3000f, 3360f, 60, 72f);
            AddTown(site, 300f, 620f, 30, 60f);
            AddPalms(site);
            AddBushes(site);
        }

        private static bool IsOnBeach(ScenerySite site, Vector3 at)
        {
            TrackProjection nearest = site.Path.Project(at);
            return IsBeach(nearest.Distance, nearest.LateralOffset);
        }

        private static void AddSea(ScenerySite site)
        {
            site.AddStrip(SceneryPart.Shore, BeachFrom, BeachTo, -(site.OuterFace + 0.05f), 0.06f, -(WaterLine + 6f), 0.06f,
                SceneryColor.White, 10f);
            site.AddStrip(SceneryPart.Solid, BeachFrom, BeachTo, -WaterLine, 0.2f, -(WaterLine + 2.5f), 0.2f,
                SceneryColor.Foam);
            site.AddStrip(SceneryPart.Water, BeachFrom, BeachTo, -(WaterLine + 2f), 0.15f, -300f, 0.15f,
                SceneryColor.White, 24f);
            site.AddStrip(SceneryPart.Water, BeachFrom, BeachTo, -300f, 0.15f, -3200f, 0.15f, SceneryColor.White, 24f);

            SceneryMesh mesh = site.Mesh;
            for (int i = 0; i < 18; i++)
            {
                float distance = site.Range(BeachFrom + 25f, BeachTo - 25f);
                Vector3 at = site.Point(distance, -site.Range(26f, 33f));
                if (!site.IsFree(at, 2.5f))
                {
                    continue;
                }

                site.Take(at, 2f);
                mesh.Taper(SceneryPart.Solid, at, at + Vector3.up * 2.3f, 0.05f, 0.05f, 4, SceneryColor.White);
                mesh.Taper(SceneryPart.Solid, at + Vector3.up * 2f, at + Vector3.up * 2.8f, 1.9f, 0f, 9, Parasols[i % 4]);
                SceneryMesh.Place bed = new SceneryMesh.Place(at, site.Path.SampleRight(distance)).Moved(1.2f, 0.06f, 0f);
                mesh.Box(SceneryPart.Solid, bed, 0.8f, 0.35f, 2f, SceneryColor.White);
            }

            for (int i = 0; i < 18; i++)
            {
                float turn = site.Range(0f, 6f);
                var boat = new SceneryMesh.Place(
                    site.Point(site.Range(BeachFrom + 20f, BeachTo - 20f), -site.Range(130f, 560f), 0.1f),
                    new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)));
                SceneryColor sail = i % 3 == 1 ? SceneryColor.Orange : SceneryColor.White;
                mesh.Box(SceneryPart.Solid, boat, 2.6f, 1.2f, 9f, SceneryColor.White);
                foreach (int side in new[] { -1, 1 })
                {
                    mesh.Triangle(SceneryPart.Solid, boat.Origin, boat.At(0f, 1.6f, -3.6f), boat.At(0f, 1.6f, 2.6f),
                        boat.At(0f, 13f, 0f), boat.Right * side, sail);
                }
            }
        }

        private static void AddLighthouse(ScenerySite site)
        {
            Vector3 at = site.Point(3345f, -66f);
            SceneryMesh mesh = site.Mesh;
            mesh.Taper(SceneryPart.Solid, at, at + Vector3.up * 1.4f, 13f, 9f, 12, SceneryColor.Sand, 0f, true);
            for (int i = 0; i < 6; i++)
            {
                Vector3 from = at + Vector3.up * (1.4f + i * 5f);
                mesh.Taper(SceneryPart.Solid, from, from + Vector3.up * 5f, 3.1f - 0.28f * i, 2.82f - 0.28f * i, 14,
                    i % 2 == 0 ? SceneryColor.White : SceneryColor.Red, 0f, true);
            }

            Vector3 lamp = at + Vector3.up * 31.4f;
            mesh.Taper(SceneryPart.Glow, lamp, lamp + Vector3.up * 2.4f, 1.1f, 1.1f, 10, SceneryColor.LampWarm);
            mesh.Taper(SceneryPart.Solid, lamp + Vector3.up * 2.4f, lamp + Vector3.up * 4.2f, 1.8f, 0f, 10,
                SceneryColor.Red);
        }

        private static void AddHills(ScenerySite site)
        {
            for (int i = 0; i < 30; i++)
            {
                // Inland only: the sea is to the east.
                float angle = Mathf.Lerp(3.5f, 6.9f, i / 29f);
                float away = site.Range(1350f, 2300f);
                var at = new Vector3(480f + Mathf.Sin(angle) * away, 0f, 50f + Mathf.Cos(angle) * away);
                float radius = site.Range(260f, 520f);
                if (!site.IsClear(at, radius * 1.15f + 40f))
                {
                    continue;
                }

                float height = site.Range(70f, 200f);
                Func<int, int, float> outline = site.Outline(0.07f, 0.04f, 0.02f);
                site.AddMass(at, 26, 9,
                    (ring, j) => new Vector2(radius * (1f - ring / 9f) * outline(j, 26) + 1f,
                        height * Mathf.Sin(ring / 9f * Mathf.PI * 0.5f)),
                    (ring, normal, up) => site.Chance(0.5f) ? SceneryColor.Hill : SceneryColor.HillLight);
            }
        }

        private static void AddTown(ScenerySite site, float from, float to, int tries, float deepest)
        {
            for (int i = 0; i < tries; i++)
            {
                float distance = site.Range(from, to);
                SceneryMesh.Place place = site.Beside(distance, site.Side() * site.Range(28f, deepest))
                    .Turned(Mathf.Floor(site.Range(0f, 4f)) * Mathf.PI * 0.5f);
                float width = site.Range(9f, 13f);
                float depth = site.Range(9f, 13f);
                if (!site.IsClear(place, width + 1.6f, depth + 1.6f, 1.5f) || !site.IsFree(place.Origin, 8f) ||
                    IsOnBeach(site, place.Origin))
                {
                    continue;
                }

                site.Take(place.Origin, 7.5f);
                float height = 3.4f + 3f * Mathf.Floor(site.Range(0f, 3f));
                SceneryColor wall = site.Pick(Walls);
                site.Mesh.Box(SceneryPart.Solid, place, width, height, depth, wall);
                site.Mesh.Gable(place.Moved(0f, height, 0f), width, 2f, depth, wall, wall);
                site.Mesh.Gable(place.Moved(0f, height + 0.05f, 0f), width + 1.4f, 2.5f, depth + 1.2f, SceneryColor.Terracotta,
                    SceneryColor.Terracotta);
                FrostPassScenery.HouseWindows(site.Mesh, place, width, depth, height, SceneryPart.Solid,
                    SceneryColor.WindowBlue);
            }
        }

        private static void AddPalms(ScenerySite site)
        {
            int planted = 0;
            for (int i = 0; i < 4000 && planted < 1100; i++)
            {
                float distance = site.Range(0f, site.Path.Length);
                int side = site.Side();

                // On the beach they stand in one row, so the sea stays in view.
                float lateral = IsBeach(distance, side) ? site.Range(22f, 27f) : site.Range(22.5f, 95f);
                Vector3 at = site.Point(distance, side * lateral);
                if ((IsBeach(distance, side) && site.Chance(0.6f)) || (lateral > 30f && IsOnBeach(site, at)) ||
                    !site.IsClear(at, 2.6f) || !site.IsFree(at, 1.6f))
                {
                    continue;
                }

                site.Take(at, 1.4f);
                AddPalm(site, at, site.Range(7f, 13f));
                planted++;
            }
        }

        /// <summary>A leaning trunk under a crown of drooping leaves.</summary>
        private static void AddPalm(ScenerySite site, Vector3 at, float height)
        {
            const int leaves = 9;
            const int pieces = 4;
            SceneryMesh mesh = site.Mesh;
            Vector3 crown = at + new Vector3(site.Range(-0.1f, 0.1f) * height, height, site.Range(-0.1f, 0.1f) * height);
            mesh.Taper(SceneryPart.Solid, at, crown, 0.34f, 0.2f, 6, SceneryColor.PalmTrunk);

            for (int i = 0; i < leaves; i++)
            {
                float turn = (i + site.Range(-0.2f, 0.2f)) * Mathf.PI * 2f / leaves;
                float length = site.Range(3.9f, 5.2f);
                float lift = site.Range(0.5f, 1.3f);
                var leaf = new SceneryMesh.Place(crown, new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)));
                SceneryColor color = i % 2 == 0 ? SceneryColor.Palm : SceneryColor.PalmLight;

                float HalfWidth(int piece) => piece == pieces ? 0.04f : 0.25f + 0.42f * Mathf.Sin(Mathf.PI * (piece + 0.6f) / 5f);
                float Up(float u) => lift * u - 3f * u * u;
                for (int piece = 0; piece < pieces; piece++)
                {
                    float a = (float)piece / pieces;
                    float b = (float)(piece + 1) / pieces;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 ridgeA = leaf.At(0f, Up(a) + 0.12f, a * length);
                        Vector3 ridgeB = leaf.At(0f, Up(b) + 0.12f, b * length);
                        Vector3 edgeA = leaf.At(side * HalfWidth(piece), Up(a) - 0.12f, a * length);
                        Vector3 edgeB = leaf.At(side * HalfWidth(piece + 1), Up(b) - 0.12f, b * length);

                        // Both faces, as a leaf is as often seen from below.
                        mesh.Quad(SceneryPart.Solid, crown, ridgeA, ridgeB, edgeB, edgeA, Vector3.up, color);
                        mesh.Quad(SceneryPart.Solid, crown, ridgeA, ridgeB, edgeB, edgeA, Vector3.down, color);
                    }
                }
            }
        }

        private static void AddBushes(ScenerySite site)
        {
            for (int i = 0; i < 800; i++)
            {
                Vector3 at = site.Point(site.Range(0f, site.Path.Length), site.Side() * site.Range(20.5f, 62f));
                float radius = site.Range(0.8f, 1.8f);
                if (site.IsClear(at, radius + 0.4f) && site.IsFree(at, radius) && !IsOnBeach(site, at))
                {
                    site.AddRock(at, radius, SceneryColor.Bush);
                }
            }
        }
    }
}
