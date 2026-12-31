using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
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

        [Test]
        public void TheGantryStandsOutsideTheBarriersAndClearsTheCars()
        {
            const float clearHeight = 4.5f;
            float outerFace = _track.Shape.BarrierOffset + _track.Shape.BarrierThickness;

            foreach (MeshFilter filter in GantryParts<MeshFilter>())
            {
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = filter.transform.TransformPoint(vertex);
                    float lateral = Mathf.Abs(_track.Project(new Vector3(point.x, 0f, point.z)).LateralOffset);
                    Assert.That(point.y > clearHeight || lateral > outerFace, Is.True,
                        filter.name + " comes down to " + point.y.ToString("0.0") + " m, " +
                        lateral.ToString("0.0") + " m from the Centreline.");
                }
            }
        }

        [Test]
        public void TheGantryNamesTheGameTheRightWayRoundForTheGrid()
        {
            Vector3 travel = _track.SamplePose(LapProgressTracker.StartDistance).forward;
            Sign[] faces = GantryParts<MeshRenderer>()
                .Where(part => part.sharedMaterial.name == "ArchBanner")
                .Select(part => new Sign(part, "ArchBanner")).ToArray();

            Assert.That(faces.Count(face => Vector3.Dot(face.Facing, travel) < -0.99f), Is.EqualTo(1),
                "One face of the banner must look back at the Grid.");
            foreach (Sign face in faces)
            {
                face.AssertReadable();
            }
        }

        [Test]
        public void EveryBillboardShowsADesignToTheCarsComingAtIt()
        {
            Transform[] boards = _scenery.Where(item => item.name == "billboard").ToArray();
            Assert.That(boards, Is.Not.Empty);
            var designs = new HashSet<string>();

            foreach (Transform board in boards)
            {
                var face = new Sign(board.GetComponentInChildren<MeshRenderer>(), "Billboard");
                face.AssertReadable();
                designs.Add(face.Material.name);

                Vector3 centre = face.Centre;
                centre.y = 0f;
                float distance = _track.Project(centre).Distance;
                Vector3 driver = _track.SamplePose(distance - 30f).position;
                Assert.That(Vector3.Dot(face.Facing, (driver - centre).normalized), Is.GreaterThan(0.7f),
                    "The billboard at " + distance.ToString("0") + " m faces away from the cars.");
            }

            Assert.That(designs.Count, Is.GreaterThanOrEqualTo(3));
            AssertClear(boards, _track.Shape.BarrierOffset + _track.Shape.BarrierThickness, "Barriers");
        }

        private IEnumerable<T> GantryParts<T>() where T : Component =>
            _scenery.Single(item => item.name == Gantry).GetComponentsInChildren<T>();

        /// <summary>
        /// The painted face of a sign, measured from its triangles and texture
        /// coordinates, so a turned or mirrored picture cannot pass.
        /// </summary>
        private sealed class Sign
        {
            private readonly string _name;
            private readonly Vector3 _pictureRight;
            private readonly Vector3 _pictureUp;
            private readonly Rect _shown;

            public Sign(MeshRenderer renderer, string design)
            {
                _name = renderer.name;
                int part = System.Array.FindIndex(renderer.sharedMaterials, m => m.name.StartsWith(design));
                Assert.That(part, Is.GreaterThanOrEqualTo(0), _name + " is blank.");
                Material = renderer.sharedMaterials[part];

                Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                int[] corners = mesh.GetTriangles(part);
                Vector2[] uvs = mesh.uv;
                Vector3 a = renderer.transform.TransformPoint(mesh.vertices[corners[0]]);
                Vector3 ab = renderer.transform.TransformPoint(mesh.vertices[corners[1]]) - a;
                Vector3 ac = renderer.transform.TransformPoint(mesh.vertices[corners[2]]) - a;
                Vector2 uvB = uvs[corners[1]] - uvs[corners[0]];
                Vector2 uvC = uvs[corners[2]] - uvs[corners[0]];
                float area = uvB.x * uvC.y - uvC.x * uvB.y;

                Facing = Vector3.Cross(ab, ac).normalized;
                _pictureRight = ((ab * uvC.y - ac * uvB.y) / area).normalized;
                _pictureUp = ((ac * uvB.x - ab * uvC.x) / area).normalized;

                Vector2[] shown = corners.Select(i => Vector2.Scale(uvs[i], Material.mainTextureScale) +
                                                      Material.mainTextureOffset).ToArray();
                _shown = Rect.MinMaxRect(shown.Min(p => p.x), shown.Min(p => p.y),
                    shown.Max(p => p.x), shown.Max(p => p.y));
                Centre = corners.Select(i => renderer.transform.TransformPoint(mesh.vertices[i]))
                    .Aggregate((sum, p) => sum + p) / corners.Length;
            }

            public Material Material { get; }

            public Vector3 Facing { get; }

            public Vector3 Centre { get; }

            public void AssertReadable()
            {
                Assert.That(Material.mainTexture, Is.Not.Null, _name + " has no picture.");
                Vector3 readersRight = Vector3.Cross(Vector3.up, -Facing);
                Assert.That(Vector3.Dot(_pictureRight, readersRight), Is.GreaterThan(0.99f),
                    _name + " is mirrored.");
                Assert.That(Vector3.Dot(_pictureUp, Vector3.up), Is.GreaterThan(0.99f), _name + " is not upright.");
                Assert.That(_shown.min.magnitude + (_shown.max - Vector2.one).magnitude, Is.LessThan(0.01f),
                    _name + " does not show its whole picture: " + _shown);
            }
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
