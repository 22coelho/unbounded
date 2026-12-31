using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.Track;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// Measures the scenery saved in the generated Main scene against the whole
    /// Track. Scenery has no colliders, so a car drives straight through
    /// anything that stands where it can reach. A failure here after changing
    /// MainSceneBuilder means the scene has to be built again.
    /// </summary>
    public sealed class SceneryClearanceTests
    {
        /// <summary>The start gantry spans the Road on purpose.</summary>
        private const string Gantry = "overhead";

        private static readonly string[] NaturePrefixes = { "tree_", "rock_", "plant_" };

        private Scene _scene;
        private TrackRoot _track;
        private Transform[] _scenery;

        [OneTimeSetUp]
        public void OpenMainScene()
        {
            _scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Additive);
            GameObject[] roots = _scene.GetRootGameObjects();
            _track = roots.Select(root => root.GetComponent<TrackRoot>()).Single(track => track != null);
            _scenery = roots.Single(root => root.name == "Circuit").transform.Cast<Transform>().ToArray();
        }

        [OneTimeTearDown]
        public void CloseMainScene()
        {
            EditorSceneManager.CloseScene(_scene, true);
        }

        [Test]
        public void NothingButTheGantryReachesTheRoad()
        {
            AssertClear(_scenery.Where(item => item.name != Gantry), _track.Shape.HalfWidth, "Road");
        }

        [Test]
        public void TreesRocksAndBushesStayOutsideTheBarriers()
        {
            foreach (string prefix in NaturePrefixes)
            {
                Assert.That(_scenery.Any(item => item.name.StartsWith(prefix)), Is.True,
                    "The scene has no " + prefix + " models to measure.");
            }

            AssertClear(
                _scenery.Where(item => NaturePrefixes.Any(prefix => item.name.StartsWith(prefix))),
                _track.Shape.BarrierOffset + _track.Shape.BarrierThickness, "Barriers");
        }

        private void AssertClear(IEnumerable<Transform> items, float limit, string what)
        {
            var offenders = new List<string>();
            foreach (Transform item in items)
            {
                if (IsFarFromTheTrack(item, limit))
                {
                    continue;
                }

                TrackProjection nearest = NearestToCentreline(item);
                if (Mathf.Abs(nearest.LateralOffset) <= limit)
                {
                    offenders.Add(item.name + " at " + nearest.Distance.ToString("0") + " m, " +
                                  nearest.LateralOffset.ToString("0.00") + " m from the Centreline");
                }
            }

            Assert.That(offenders, Is.Empty,
                "Scenery reaches the " + what + " (within " + limit.ToString("0.0") + " m of the Centreline).");
        }

        /// <summary>A cheap test on whole bounding spheres, so only nearby scenery is measured point by point.</summary>
        private bool IsFarFromTheTrack(Transform item, float limit)
        {
            return item.GetComponentsInChildren<Renderer>().All(renderer =>
            {
                Vector3 centre = renderer.bounds.center;
                centre.y = 0f;
                return Mathf.Abs(_track.Project(centre).LateralOffset) > limit + renderer.bounds.extents.magnitude;
            });
        }

        /// <summary>The point of a model's own bounds, turned with it, that is nearest the Centreline.</summary>
        private TrackProjection NearestToCentreline(Transform item)
        {
            const int steps = 8;
            var nearest = new TrackProjection(0f, float.MaxValue, Vector3.zero);

            foreach (MeshFilter filter in item.GetComponentsInChildren<MeshFilter>())
            {
                Bounds bounds = filter.sharedMesh.bounds;
                for (int i = 0; i < (steps + 1) * (steps + 1) * (steps + 1); i++)
                {
                    var step = new Vector3(i % (steps + 1), i / (steps + 1) % (steps + 1), i / ((steps + 1) * (steps + 1)));
                    Vector3 point = filter.transform.TransformPoint(
                        bounds.min + Vector3.Scale(bounds.size, step / steps));
                    point.y = 0f;

                    TrackProjection projection = _track.Project(point);
                    if (Mathf.Abs(projection.LateralOffset) < Mathf.Abs(nearest.LateralOffset))
                    {
                        nearest = projection;
                    }
                }
            }

            return nearest;
        }
    }
}
