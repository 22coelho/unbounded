using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.Core;
using Unbounded.Track;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// Measures the scenery that is generated when a Track's scene opens. It has
    /// no colliders, so a car drives straight through anything in its way.
    /// </summary>
    public sealed class TrackSceneryTests
    {
        private readonly Dictionary<int, ScenerySite> _sites = new Dictionary<int, ScenerySite>();

        private ScenerySite SiteOf(int track)
        {
            if (!_sites.TryGetValue(track, out ScenerySite site))
            {
                var choice = new TrackChoice(track);
                site = TrackScenery.Create(
                    choice, TrackPath.FromControlPoints(TrackLayout.For(choice), 32), TrackShape.Default);
                _sites.Add(track, site);
            }

            return site;
        }

        [Test]
        public void TheFirstTrackKeepsTheSceneryInItsScene()
        {
            Assert.That(TrackScenery.Create(default, null, default), Is.Null);
        }

        [TestCaseSource(typeof(EveryTrack), nameof(EveryTrack.WithScenery))]
        public void NothingStandsInsideTheBarriers(int track)
        {
            // Up to well over the chase camera. Only the ground and the pools of light may lie on the Road.
            const float high = 7f;
            const float spacing = 2f;
            const float large = 60f;
            ScenerySite site = SiteOf(track);
            Vector3[] road = RoadPoints(site).ToArray();
            float inside = site.Shape.BarrierOffset - 0.02f;

            foreach (SceneryMesh.Chunk chunk in site.Mesh.Chunks)
            {
                if (chunk.Part == SceneryPart.Ground || chunk.Part == SceneryPart.LightPool)
                {
                    continue;
                }

                for (int i = 0; i < chunk.Triangles.Count; i += 3)
                {
                    Vector3 a = chunk.Vertices[chunk.Triangles[i]];
                    Vector3 b = chunk.Vertices[chunk.Triangles[i + 1]];
                    Vector3 c = chunk.Vertices[chunk.Triangles[i + 2]];
                    if (Mathf.Min(a.y, b.y, c.y) > high)
                    {
                        continue;
                    }

                    // Far from the Track one look is enough.
                    float size = Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude);
                    if (Mathf.Abs(site.Path.Project(a).LateralOffset) > inside + size)
                    {
                        continue;
                    }

                    if (size > large)
                    {
                        foreach (Vector3 point in road)
                        {
                            if (IsOver(point, a, b, c))
                            {
                                Assert.Fail(chunk.Part + " scenery lies over the Road at " +
                                            site.Path.Project(point).Distance.ToString("0") + " m.");
                            }
                        }

                        continue;
                    }

                    int steps = Mathf.Clamp(Mathf.CeilToInt(size / spacing), 1, 60);
                    for (int j = 0; j <= steps; j++)
                    {
                        for (int k = 0; k <= steps - j; k++)
                        {
                            Vector3 point = a + (b - a) * ((float)j / steps) + (c - a) * ((float)k / steps);
                            if (point.y > high)
                            {
                                continue;
                            }

                            TrackProjection nearest = site.Path.Project(point);
                            if (Mathf.Abs(nearest.LateralOffset) < inside)
                            {
                                Assert.Fail(chunk.Part + " scenery at " + nearest.Distance.ToString("0") + " m is " +
                                            nearest.LateralOffset.ToString("0.0") + " m from the Centreline, " +
                                            point.y.ToString("0.0") + " m up.");
                            }
                        }
                    }
                }
            }
        }

        private static IEnumerable<Vector3> RoadPoints(ScenerySite site)
        {
            for (float distance = 0f; distance < site.Path.Length; distance += 4f)
            {
                for (float side = -1f; side <= 1f; side += 0.25f)
                {
                    yield return site.Point(distance, side * (site.Shape.BarrierOffset - 0.02f));
                }
            }
        }

        /// <summary>Whether a triangle covers a point, seen from straight above.</summary>
        private static bool IsOver(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
        {
            float Turn(Vector3 from, Vector3 to) =>
                (to.x - from.x) * (point.z - from.z) - (to.z - from.z) * (point.x - from.x);

            float ab = Turn(a, b);
            float bc = Turn(b, c);
            float ca = Turn(c, a);
            return ab > 0f && bc > 0f && ca > 0f || ab < 0f && bc < 0f && ca < 0f;
        }

        [TestCaseSource(typeof(EveryTrack), nameof(EveryTrack.WithScenery))]
        public void TheSameSceneryComesBackEveryTime(int track)
        {
            var choice = new TrackChoice(track);
            SceneryMesh.Chunk[] first = SiteOf(track).Mesh.Chunks.ToArray();
            SceneryMesh.Chunk[] again = TrackScenery.Create(
                choice, SiteOf(track).Path, TrackShape.Default).Mesh.Chunks.ToArray();

            Assert.That(again.Length, Is.EqualTo(first.Length));
            for (int i = 0; i < first.Length; i++)
            {
                Assert.That(again[i].Part, Is.EqualTo(first[i].Part));
                Assert.That(again[i].Vertices.SequenceEqual(first[i].Vertices), Is.True);
            }
        }

        [TestCaseSource(typeof(EveryTrack), nameof(EveryTrack.WithScenery))]
        public void TheMeshesAreWholeAndLight(int track)
        {
            int total = 0;
            foreach (SceneryMesh.Chunk chunk in SiteOf(track).Mesh.Chunks)
            {
                int count = chunk.Vertices.Count;
                total += count;
                Assert.That(chunk.Normals.Count, Is.EqualTo(count));
                Assert.That(chunk.Uvs.Count, Is.EqualTo(count));
                Assert.That(chunk.Colors.Count, Is.EqualTo(0).Or.EqualTo(count));
                Assert.That(chunk.Triangles.All(index => index >= 0 && index < count), Is.True);
                Assert.That(chunk.Normals.All(normal => Mathf.Abs(normal.sqrMagnitude - 1f) < 0.01f), Is.True,
                    chunk.Part + " has a face without a direction.");
            }

            Assert.That(total, Is.InRange(50000, 1200000));
        }

        [Test]
        public void TheCornerBoardsPointTheWayTheRoadTurns([Values(1, 2, 3, 4)] int track)
        {
            // Only the boards, on their own site.
            TrackPath path = SiteOf(track).Path;
            var site = new ScenerySite(path, TrackShape.Default, 1);
            site.AddCornerBoards(SceneryColor.Orange, true);
            SceneryMesh.Chunk[] arrows = site.Mesh.Chunks.Where(chunk => chunk.Part == SceneryPart.Glow).ToArray();
            Assert.That(arrows, Is.Not.Empty);

            foreach (SceneryMesh.Chunk chunk in arrows)
            {
                for (int face = 0; face < chunk.Vertices.Count; face += 4)
                {
                    // The tip of an arrow is the edge at half the board's height.
                    Vector3 tip = chunk.Vertices[face + 2];
                    Vector3 tail = chunk.Vertices[face];
                    TrackProjection at = path.Project(tail);
                    Assert.That(Vector3.Dot(tip - tail, path.SampleDirection(at.Distance)), Is.GreaterThan(0.5f));
                    Assert.That(Vector3.Dot(chunk.Normals[face], path.SampleRight(at.Distance) * at.LateralOffset),
                        Is.LessThan(0f), "The board must face the Road.");
                }
            }
        }
    }
}
