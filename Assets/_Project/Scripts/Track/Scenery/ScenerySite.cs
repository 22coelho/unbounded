using System;
using System.Collections.Generic;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// The ground round one Track while its scenery is being placed. It knows
    /// what is already standing where, and keeps everything clear of the
    /// Barriers, the paddock beside the start, and the billboards. Placement is
    /// seeded, so a Track looks the same every time it is opened.
    /// </summary>
    public sealed class ScenerySite
    {
        /// <summary>The paddock lies to the right of the opening straight, this far along it and out from the Barrier.</summary>
        public const float PaddockLength = 150f;

        public const float PaddockDepth = 38f;

        private const float BillboardSpacing = 145f;
        private const float BillboardRoom = 7f;
        private const float CellSize = 30f;

        private readonly Dictionary<(int, int), List<(Vector3 At, float Radius)>> _taken =
            new Dictionary<(int, int), List<(Vector3, float)>>();

        private readonly System.Random _random;

        public ScenerySite(TrackPath path, TrackShape shape, int seed)
        {
            Path = path;
            Shape = shape;
            _random = new System.Random(seed);
        }

        public TrackPath Path { get; }

        public TrackShape Shape { get; }

        public SceneryMesh Mesh { get; } = new SceneryMesh();

        /// <summary>The far side of the Barriers. Nothing that stands up may come closer to the Centreline.</summary>
        public float OuterFace => Shape.BarrierOffset + Shape.BarrierThickness;

        public float Range(float from, float to) => from + (to - from) * (float)_random.NextDouble();

        public bool Chance(float share) => _random.NextDouble() < share;

        public int Side() => Chance(0.5f) ? -1 : 1;

        public T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

        public Vector3 Point(float distance, float lateral, float height = 0f) =>
            Path.SamplePosition(distance) + Path.SampleRight(distance) * lateral + Vector3.up * height;

        /// <summary>A place beside the Track that faces along it.</summary>
        public SceneryMesh.Place Beside(float distance, float lateral) =>
            new SceneryMesh.Place(Point(distance, lateral), Path.SampleDirection(distance));

        /// <summary>Where the billboards of a Track stand. The scene builder puts them there.</summary>
        public static IEnumerable<(float Distance, int Side)> Billboards(TrackChoice track, float length)
        {
            if (track.Equals(TrackChoice.NeonHarbour))
            {
                // Its buildings carry lit signs instead.
                yield break;
            }

            int index = 0;
            for (float distance = 175f; distance < length - 40f; distance += BillboardSpacing)
            {
                int side = index++ % 2 == 0 ? 1 : -1;
                bool blocked = track.Equals(TrackChoice.RedCanyon) && RedCanyonScenery.IsGorge(distance, 25f) ||
                               track.Equals(TrackChoice.PalmCoast) && PalmCoastScenery.IsBeach(distance, side);
                if (!blocked)
                {
                    yield return (distance, side);
                }
            }
        }

        /// <summary>Keeps the places free of what the scene builder puts beside the Track itself.</summary>
        public void ReserveFurniture(TrackChoice track)
        {
            // The flag and the banner tower left of the start; the paddock has the other side.
            Take(Point(26f, -(Shape.BarrierOffset + 5.2f)), 3f);
            Take(Point(118f, -(Shape.BarrierOffset + 6.3f)), 3.5f);

            foreach ((float distance, int side) in Billboards(track, Path.Length))
            {
                Take(Point(distance, side * (Shape.BarrierOffset + 5.5f)), BillboardRoom);
            }
        }

        /// <summary>Whether a circle on the ground is clear of the Barriers and of the paddock.</summary>
        public bool IsClear(Vector3 at, float radius)
        {
            TrackProjection nearest = Path.Project(at);
            if (Mathf.Abs(nearest.LateralOffset) < OuterFace + radius)
            {
                return false;
            }

            bool besideStart = nearest.Distance < PaddockLength + radius || nearest.Distance > Path.Length - 25f;
            return !besideStart || nearest.LateralOffset < 0f ||
                   nearest.LateralOffset > Shape.BarrierOffset + PaddockDepth + radius;
        }

        /// <summary>Whether a turned rectangle is clear of the Barriers all along its edge.</summary>
        public bool IsClear(SceneryMesh.Place place, float width, float depth, float margin = 0.5f)
        {
            const int steps = 4;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps - 0.5f;
                if (!IsClear(place.At(t * width, 0f, depth * 0.5f), margin) ||
                    !IsClear(place.At(t * width, 0f, -depth * 0.5f), margin) ||
                    !IsClear(place.At(width * 0.5f, 0f, t * depth), margin) ||
                    !IsClear(place.At(-width * 0.5f, 0f, t * depth), margin))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether nothing that was placed before stands within a circle.</summary>
        public bool IsFree(Vector3 at, float radius)
        {
            foreach ((int, int) cell in Cells(at, radius))
            {
                if (!_taken.TryGetValue(cell, out List<(Vector3 At, float Radius)> here))
                {
                    continue;
                }

                foreach ((Vector3 other, float room) in here)
                {
                    float gap = radius + room;
                    if ((other - at).sqrMagnitude < gap * gap)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public void Take(Vector3 at, float radius)
        {
            foreach ((int, int) cell in Cells(at, radius))
            {
                if (!_taken.TryGetValue(cell, out List<(Vector3 At, float Radius)> here))
                {
                    here = new List<(Vector3, float)>();
                    _taken.Add(cell, here);
                }

                here.Add((at, radius));
            }
        }

        private static IEnumerable<(int, int)> Cells(Vector3 at, float radius)
        {
            for (int x = Mathf.FloorToInt((at.x - radius) / CellSize); x <= Mathf.FloorToInt((at.x + radius) / CellSize); x++)
            {
                for (int z = Mathf.FloorToInt((at.z - radius) / CellSize); z <= Mathf.FloorToInt((at.z + radius) / CellSize); z++)
                {
                    yield return (x, z);
                }
            }
        }

        /// <summary>Spectators on the steps of the five stands: a coloured body and a head each.</summary>
        public void AddCrowd()
        {
            float[] steps = { 2.7f, 3.75f, 5.05f, 5.7f, 6.95f };
            SceneryColor[] shirts =
            {
                SceneryColor.Red, SceneryColor.Amber, SceneryColor.Cream, SceneryColor.WindowBlue,
                SceneryColor.PalmLight, SceneryColor.NeonPurple
            };

            for (int seat = 0; seat < 5 * 10 * steps.Length; seat++)
            {
                int row = seat % steps.Length;
                int along = seat / steps.Length;
                float distance = 34.9f + along / 10 * 12f + along % 10 * 1.12f;
                SceneryMesh.Place place = Beside(distance, Shape.BarrierOffset + 3.35f + row * 1.1f)
                    .Moved(0f, steps[row], 0f).Turned(Range(-0.4f, 0.4f));
                Mesh.Box(SceneryPart.Solid, place, 0.3f, 0.62f, 0.34f, Pick(shirts));
                Mesh.Box(SceneryPart.Solid, place.Moved(0f, 0.62f, 0f), 0.23f, 0.23f, 0.23f, SceneryColor.Peach);
            }
        }

        /// <summary>A flat sheet to the horizon, its texture repeating every so many metres.</summary>
        public void AddGround(float repeat)
        {
            const float half = 4500f;
            const int cells = 30;
            const float cell = half * 2f / cells;
            for (int x = 0; x < cells; x++)
            {
                for (int z = 0; z < cells; z++)
                {
                    var a = new Vector3(-half + x * cell, 0f, -half + z * cell);
                    Vector3 b = a + new Vector3(0f, 0f, cell);
                    Vector3 c = a + new Vector3(cell, 0f, cell);
                    Vector3 d = a + new Vector3(cell, 0f, 0f);

                    // From the corner of the cell, as large coordinates lose their fine steps.
                    float tiles = Mathf.Round(cell / repeat);
                    Mesh.Quad(SceneryPart.Ground, Vector3.zero, a, b, c, d, Vector3.up, Vector2.zero,
                        new Vector2(0f, tiles), new Vector2(tiles, tiles), new Vector2(tiles, 0f));
                }
            }
        }

        /// <summary>A strip along part of the Track, between two offsets from the Centreline.</summary>
        public void AddStrip(SceneryPart part, float from, float to, float inner, float innerHeight, float outer,
            float outerHeight, SceneryColor color = SceneryColor.White, float repeat = 0f)
        {
            float step = Shape.MeshSpacing;
            int count = Mathf.CeilToInt((to - from) / step);
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(from, to, (float)i / count);
                float b = Mathf.Lerp(from, to, (float)(i + 1) / count);
                Vector3 innerA = Point(a, inner, innerHeight);
                Vector3 innerB = Point(b, inner, innerHeight);
                Vector3 outerA = Point(a, outer, outerHeight);
                Vector3 outerB = Point(b, outer, outerHeight);
                Vector3 outward = Mathf.Abs(outer - inner) < 0.01f
                    ? -Mathf.Sign(inner) * Path.SampleRight(a)
                    : Vector3.up;
                Vector3 home = Point(a, Mathf.Sign(inner) * 25f);
                if (repeat > 0f)
                {
                    Vector2 Uv(Vector3 at) => new Vector2(at.x, at.z) / repeat;
                    Mesh.Quad(part, home, innerA, innerB, outerB, outerA, outward, Uv(innerA), Uv(innerB), Uv(outerB),
                        Uv(outerA));
                }
                else
                {
                    Mesh.Quad(part, home, innerA, innerB, outerB, outerA, outward, color);
                }
            }
        }

        /// <summary>
        /// Water on one side of the Track, from a shore beside the Road out to the
        /// horizon, or to a far bank where the Track comes round again.
        /// </summary>
        public void AddWater(float from, float to, float shore, float height, float furthest)
        {
            const float repeat = 24f;
            const float farBank = 90f;
            int count = Mathf.CeilToInt((to - from) / Shape.MeshSpacing);
            float side = Mathf.Sign(shore);
            var reach = new float[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float distance = Mathf.Lerp(from, to, (float)i / count);
                float reached = Mathf.Abs(shore);
                while (reached < furthest)
                {
                    TrackProjection nearest = Path.Project(Point(distance, side * reached));
                    bool besideShore = nearest.Distance > from - farBank && nearest.Distance < to + farBank;
                    float room = Mathf.Abs(nearest.LateralOffset) - (besideShore ? 0f : farBank);
                    if (room <= 0f)
                    {
                        break;
                    }

                    reached += Mathf.Max(room * 0.5f, 2f);
                }

                reach[i] = Mathf.Min(reached, furthest);
            }

            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(from, to, (float)i / count);
                float b = Mathf.Lerp(from, to, (float)(i + 1) / count);
                float far = Mathf.Min(reach[i], reach[i + 1]);
                float near = Mathf.Abs(shore);
                // Near the Road in a strip of its own, so its faces stay small where they are seen.
                float middle = Mathf.Min(far, 300f);
                AddFace(a, b, near, middle);
                if (far > middle)
                {
                    AddFace(a, b, middle, far);
                }
            }

            void AddFace(float a, float b, float inner, float outer)
            {
                Vector3 innerA = Point(a, side * inner, height);
                Vector3 innerB = Point(b, side * inner, height);
                Vector3 outerA = Point(a, side * outer, height);
                Vector3 outerB = Point(b, side * outer, height);
                Vector2 Uv(Vector3 at) => new Vector2(at.x, at.z) / repeat;
                Mesh.Quad(SceneryPart.Water, Point(a, side * 25f), innerA, innerB, outerB, outerA, Vector3.up,
                    Uv(innerA), Uv(innerB), Uv(outerB), Uv(outerA));
            }
        }

        /// <summary>
        /// Boards with arrows on the outside of every tight corner. They stand just
        /// behind the Barrier and point the way the Road goes.
        /// </summary>
        public void AddCornerBoards(SceneryColor arrow, bool lit)
        {
            const float tightest = 64f;
            const float reach = 10f;
            const float spacing = 8.5f;
            const float width = 3.6f;
            float next = 0f;

            for (float distance = PaddockLength + 20f; distance < Path.Length; distance += 2.5f)
            {
                Vector3 before = Path.SampleDirection(distance - reach);
                Vector3 after = Path.SampleDirection(distance + reach);
                float turn = Mathf.Atan2(Vector3.Cross(before, after).y, Vector3.Dot(before, after));
                if (Mathf.Abs(turn) < 2f * reach / tightest || distance < next)
                {
                    continue;
                }

                next = distance + spacing;
                float side = -Mathf.Sign(turn);
                SceneryMesh.Place at = Beside(distance, side * (OuterFace + 0.9f));
                AddCornerBoard(at, side, width, arrow, lit ? SceneryPart.Glow : SceneryPart.Solid);
                Take(at.Origin, 1.5f);
            }
        }

        private void AddCornerBoard(SceneryMesh.Place at, float side, float width, SceneryColor arrow, SceneryPart part)
        {
            const float bottom = 1.25f;
            const float height = 1.5f;
            Mesh.Box(SceneryPart.Solid, at.Moved(0f, bottom, 0f), 0.14f, height, width, SceneryColor.Night);
            Mesh.Box(SceneryPart.Solid, at, 0.12f, bottom, 0.14f, SceneryColor.DarkGrey);

            // Towards the Road, and just off the board.
            Vector3 inward = at.Right * -side;
            Vector3 P(float along, float up) =>
                at.At(-side * 0.09f, bottom + height * (0.5f + up * 0.4f), along);
            for (float start = -1.5f; start < 1f; start += 1f)
            {
                Mesh.Quad(part, at.Origin, P(start, 1f), P(start + 0.45f, 1f), P(start + 0.95f, 0f), P(start + 0.5f, 0f),
                    inward, arrow);
                Mesh.Quad(part, at.Origin, P(start, -1f), P(start + 0.45f, -1f), P(start + 0.95f, 0f), P(start + 0.5f, 0f),
                    inward, arrow);
            }
        }

        /// <summary>A boulder with a few flat faces, half sunk in the ground.</summary>
        public void AddRock(Vector3 at, float radius, SceneryColor color)
        {
            const int sides = 6;
            float turn = Range(0f, 6f);
            var middle = new Vector3[sides];
            var upper = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = turn + i * Mathf.PI * 2f / sides;
                var towards = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                middle[i] = at + towards * (radius * Range(0.82f, 1f));
                upper[i] = at + towards * (radius * Range(0.5f, 0.68f)) + Vector3.up * (radius * Range(0.5f, 0.66f));
            }

            Vector3 top = at + Vector3.up * (radius * 0.75f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Vector3 outward = middle[i] + middle[j] - 2f * at;
                Mesh.Triangle(SceneryPart.Solid, at, middle[i], middle[j], upper[j], outward + Vector3.up, color);
                Mesh.Triangle(SceneryPart.Solid, at, middle[i], upper[j], upper[i], outward + Vector3.up, color);
                Mesh.Triangle(SceneryPart.Solid, at, upper[i], upper[j], top, Vector3.up, color);
            }
        }

        /// <summary>
        /// A mass of rings on top of each other. The caller says how far out each
        /// point of a ring is, how high it is, and what colour each face gets.
        /// </summary>
        public void AddMass(Vector3 at, int around, int rings, Func<int, int, Vector2> outAndUp,
            Func<int, Vector3, float, SceneryColor> colorOf)
        {
            var points = new Vector3[rings + 1, around];
            float top = 0f;
            for (int ring = 0; ring <= rings; ring++)
            {
                for (int i = 0; i < around; i++)
                {
                    float angle = i * Mathf.PI * 2f / around;
                    Vector2 point = outAndUp(ring, i);
                    points[ring, i] = at + new Vector3(Mathf.Sin(angle) * point.x, point.y, Mathf.Cos(angle) * point.x);
                    top = Mathf.Max(top, point.y);
                }
            }

            void Face(int ring, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 middle = (a + b + c) / 3f;
                Vector3 outward = middle - at;
                outward.y = Mathf.Max(0.3f * outward.magnitude, 0.01f);
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    normal = -normal;
                }

                Mesh.Triangle(SceneryPart.Solid, at, a, b, c, outward, colorOf(ring, normal, (middle.y - at.y) / top));
            }

            for (int ring = 0; ring < rings; ring++)
            {
                for (int i = 0; i < around; i++)
                {
                    int j = (i + 1) % around;
                    Face(ring, points[ring, i], points[ring, j], points[ring + 1, j]);
                    Face(ring, points[ring, i], points[ring + 1, j], points[ring + 1, i]);
                }
            }

            // The lid, from the middle of the last ring.
            Vector3 lid = Vector3.zero;
            for (int i = 0; i < around; i++)
            {
                lid += points[rings, i] / around;
            }

            for (int i = 0; i < around; i++)
            {
                Face(rings - 1, points[rings, i], points[rings, (i + 1) % around], lid);
            }
        }

        /// <summary>How far the outline of something natural goes in and out, round a circle.</summary>
        public Func<int, int, float> Outline(float coarse, float middle, float fine)
        {
            float a = Range(0f, 7f);
            float b = Range(0f, 7f);
            float c = Range(0f, 7f);
            return (i, around) =>
            {
                float angle = i * Mathf.PI * 2f / around;
                return 1f + coarse * Mathf.Sin(2f * angle + a) + middle * Mathf.Sin(5f * angle + b) +
                       fine * Mathf.Sin(9f * angle + c);
            };
        }
    }
}
