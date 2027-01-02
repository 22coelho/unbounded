using System.Collections.Generic;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// Collects the triangles of the generated scenery. They are kept apart by
    /// what covers them and by where on the map they stand, so a whole part of
    /// the scenery is one mesh, and the camera skips the parts it cannot see.
    /// </summary>
    public sealed class SceneryMesh
    {
        /// <summary>The side of the square that shares a mesh, in metres.</summary>
        private const float ChunkSize = 280f;

        /// <summary>One mesh of the scenery.</summary>
        public sealed class Chunk
        {
            public readonly SceneryPart Part;
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();

            public Chunk(SceneryPart part) => Part = part;
        }

        /// <summary>A place on the map and the way it is turned about the vertical.</summary>
        public readonly struct Place
        {
            public Place(Vector3 origin, Vector3 forward)
            {
                Origin = origin;
                Forward = forward;
                Right = new Vector3(forward.z, 0f, -forward.x);
            }

            public Vector3 Origin { get; }

            public Vector3 Forward { get; }

            public Vector3 Right { get; }

            public Vector3 At(float right, float up, float forward) =>
                Origin + Right * right + Vector3.up * up + Forward * forward;

            /// <summary>The same place turned clockwise, seen from above.</summary>
            public Place Turned(float radians) => new Place(Origin,
                Forward * Mathf.Cos(radians) + Right * Mathf.Sin(radians));

            public Place Moved(float right, float up, float forward) => new Place(At(right, up, forward), Forward);
        }

        private readonly Dictionary<(SceneryPart, int, int), Chunk> _chunks =
            new Dictionary<(SceneryPart, int, int), Chunk>();

        private Chunk _last;
        private (SceneryPart, int, int) _lastKey;

        public IEnumerable<Chunk> Chunks => _chunks.Values;

        private Chunk ChunkFor(SceneryPart part, Vector3 at)
        {
            var key = (part, Mathf.FloorToInt(at.x / ChunkSize), Mathf.FloorToInt(at.z / ChunkSize));
            if (_last != null && key == _lastKey)
            {
                return _last;
            }

            if (!_chunks.TryGetValue(key, out Chunk chunk))
            {
                chunk = new Chunk(part);
                _chunks.Add(key, chunk);
            }

            _last = chunk;
            _lastKey = key;
            return chunk;
        }

        /// <summary>A flat triangle that is seen from the side its outward direction points to.</summary>
        public void Triangle(SceneryPart part, Vector3 home, Vector3 a, Vector3 b, Vector3 c, Vector3 outward,
            SceneryColor color)
        {
            Vector2 uv = SceneryPalette.UvOf(color);
            Triangle(ChunkFor(part, home), a, b, c, outward, uv, uv, uv);
        }

        private static void Triangle(Chunk chunk, Vector3 a, Vector3 b, Vector3 c, Vector3 outward,
            Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-10f)
            {
                return;
            }

            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, c) = (c, b);
                (uvB, uvC) = (uvC, uvB);
                normal = -normal;
            }

            normal.Normalize();
            int first = chunk.Vertices.Count;
            chunk.Vertices.Add(a);
            chunk.Vertices.Add(b);
            chunk.Vertices.Add(c);
            chunk.Uvs.Add(uvA);
            chunk.Uvs.Add(uvB);
            chunk.Uvs.Add(uvC);
            for (int i = 0; i < 3; i++)
            {
                chunk.Normals.Add(normal);
                chunk.Triangles.Add(first + i);
            }
        }

        /// <summary>A flat four-sided face, its corners in order round it.</summary>
        public void Quad(SceneryPart part, Vector3 home, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward,
            SceneryColor color)
        {
            Vector2 uv = SceneryPalette.UvOf(color);
            Quad(part, home, a, b, c, d, outward, uv, uv, uv, uv);
        }

        /// <summary>A flat four-sided face with its own piece of a texture.</summary>
        public void Quad(SceneryPart part, Vector3 home, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD, Color? tint = null)
        {
            Chunk chunk = ChunkFor(part, home);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            bool flip = Vector3.Dot(normal, outward) < 0f;
            int first = chunk.Vertices.Count;
            chunk.Vertices.Add(a);
            chunk.Vertices.Add(b);
            chunk.Vertices.Add(c);
            chunk.Vertices.Add(d);
            chunk.Uvs.Add(uvA);
            chunk.Uvs.Add(uvB);
            chunk.Uvs.Add(uvC);
            chunk.Uvs.Add(uvD);
            for (int i = 0; i < 4; i++)
            {
                chunk.Normals.Add(flip ? -normal : normal);
                if (tint.HasValue)
                {
                    chunk.Colors.Add(tint.Value);
                }
            }

            chunk.Triangles.Add(first);
            chunk.Triangles.Add(first + (flip ? 2 : 1));
            chunk.Triangles.Add(first + (flip ? 1 : 2));
            chunk.Triangles.Add(first);
            chunk.Triangles.Add(first + (flip ? 3 : 2));
            chunk.Triangles.Add(first + (flip ? 2 : 3));
        }

        /// <summary>A box that stands on a place. Its underside is left out.</summary>
        public void Box(SceneryPart part, Place place, float width, float height, float depth, SceneryColor color)
        {
            float x = width * 0.5f;
            float z = depth * 0.5f;
            Vector3 home = place.Origin;
            Vector3 P(float sx, float y, float sz) => place.At(sx * x, y, sz * z);
            Quad(part, home, P(-1, 0, 1), P(1, 0, 1), P(1, height, 1), P(-1, height, 1), place.Forward, color);
            Quad(part, home, P(-1, 0, -1), P(1, 0, -1), P(1, height, -1), P(-1, height, -1), -place.Forward, color);
            Quad(part, home, P(1, 0, -1), P(1, 0, 1), P(1, height, 1), P(1, height, -1), place.Right, color);
            Quad(part, home, P(-1, 0, -1), P(-1, 0, 1), P(-1, height, 1), P(-1, height, -1), -place.Right, color);
            Quad(part, home, P(-1, height, -1), P(1, height, -1), P(1, height, 1), P(-1, height, 1), Vector3.up, color);
        }

        /// <summary>
        /// The four walls of a block whose face texture repeats. The texture holds
        /// sixteen floors, and starts on a different one for each block.
        /// </summary>
        public void Walls(SceneryPart part, Place place, float width, float height, float depth, Vector2 start)
        {
            const float tile = 48f;
            float x = width * 0.5f;
            float z = depth * 0.5f;
            Vector3 home = place.Origin;

            void Wall(Vector3 a, Vector3 b, Vector3 outward, float length)
            {
                // Whole windows only, so none is cut at a corner.
                float across = Mathf.Max(1f, Mathf.Round(length / 3f)) / 16f;
                float up = height / tile;
                Vector3 rise = Vector3.up * height;
                Quad(part, home, a, b, b + rise, a + rise, outward, start, start + new Vector2(across, 0f),
                    start + new Vector2(across, up), start + new Vector2(0f, up));
            }

            Wall(place.At(-x, 0f, z), place.At(x, 0f, z), place.Forward, width);
            Wall(place.At(-x, 0f, -z), place.At(x, 0f, -z), -place.Forward, width);
            Wall(place.At(x, 0f, -z), place.At(x, 0f, z), place.Right, depth);
            Wall(place.At(-x, 0f, -z), place.At(-x, 0f, z), -place.Right, depth);
        }

        /// <summary>A roof of two slopes over a rectangle, its ridge along the place's forward.</summary>
        public void Gable(Place place, float width, float rise, float depth, SceneryColor roof, SceneryColor wall)
        {
            float x = width * 0.5f;
            float z = depth * 0.5f;
            Vector3 home = place.Origin;
            Vector3 front = place.At(0f, rise, z);
            Vector3 back = place.At(0f, rise, -z);
            foreach (int side in new[] { -1, 1 })
            {
                Quad(SceneryPart.Solid, home, place.At(side * x, 0f, -z), place.At(side * x, 0f, z), front, back,
                    place.Right * side + Vector3.up, roof);
            }

            Triangle(SceneryPart.Solid, home, place.At(-x, 0f, z), place.At(x, 0f, z), front, place.Forward, wall);
            Triangle(SceneryPart.Solid, home, place.At(-x, 0f, -z), place.At(x, 0f, -z), back, -place.Forward, wall);
        }

        /// <summary>A cone or a cylinder between two points that need not be above each other.</summary>
        public void Taper(SceneryPart part, Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides,
            SceneryColor color, float turn = 0f, bool cap = false)
        {
            Vector3 home = from;
            for (int i = 0; i < sides; i++)
            {
                float a = turn + i * Mathf.PI * 2f / sides;
                float b = turn + (i + 1) * Mathf.PI * 2f / sides;
                var towardsA = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var towardsB = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b));
                Vector3 outward = towardsA + towardsB;
                if (toRadius <= 0f)
                {
                    Triangle(part, home, from + towardsA * fromRadius, from + towardsB * fromRadius, to, outward, color);
                }
                else
                {
                    Quad(part, home, from + towardsA * fromRadius, from + towardsB * fromRadius,
                        to + towardsB * toRadius, to + towardsA * toRadius, outward, color);
                    if (cap)
                    {
                        Triangle(part, home, to + towardsA * toRadius, to + towardsB * toRadius, to, Vector3.up, color);
                    }
                }
            }
        }

        /// <summary>A disc of light on the ground.</summary>
        public void Pool(Vector3 at, float radius, Color tint)
        {
            Quad(SceneryPart.LightPool, at, at + new Vector3(-radius, 0f, -radius), at + new Vector3(radius, 0f, -radius),
                at + new Vector3(radius, 0f, radius), at + new Vector3(-radius, 0f, radius), Vector3.up,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up, tint);
        }
    }
}
