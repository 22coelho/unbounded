using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Track;
using Unbounded.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Allocation = UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>The Track map of the real Main scene, against the real Track and cars.</summary>
    public sealed class TrackMapTests
    {
        private TrackRoot _track;
        private TrackMap _map;
        private TrackOutline _outline;

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _track = Object.FindAnyObjectByType<TrackRoot>();
            _map = Object.FindAnyObjectByType<TrackMap>();
            _outline = _map.GetComponentInChildren<TrackOutline>();
        }

        private MapDot DotOf(string name) => _map.transform.Find(name).GetComponent<MapDot>();

        [UnityTest]
        public IEnumerator TheOutlineIsTheCentrelineSeenFromAbove()
        {
            yield return Load();
            Vector2[] points = _outline.Points;
            Rect room = ((RectTransform)_map.transform).rect;
            float spacing = _track.Path.Length / points.Length;
            Assert.That(spacing, Is.LessThan(10f));

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 world = _track.SamplePose(i * spacing).position;
                Assert.That(Vector2.Distance(points[i], _map.PointOf(world)), Is.LessThan(0.1f), "Point " + i);
                Assert.That(Mathf.Abs(points[i].x) <= room.width / 2f && Mathf.Abs(points[i].y) <= room.height / 2f,
                    Is.True, "Point " + i + " leaves the map.");
            }

            // To scale, and not a mirror image.
            Vector2 east = _map.PointOf(Vector3.right * 100f) - _map.PointOf(Vector3.zero);
            Vector2 north = _map.PointOf(Vector3.forward * 100f) - _map.PointOf(Vector3.zero);
            Assert.That(east.x, Is.GreaterThan(1f));
            Assert.That(north.y, Is.EqualTo(east.x).Within(0.001f));
            Assert.That(new Vector2(east.y, north.x).magnitude, Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator EveryCarHasADotInItsOwnColour()
        {
            yield return Load();
            var colours = new HashSet<Color>();
            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                MapDot dot = DotOf(driver.name);
                Color paint = PaintOf(driver.gameObject);
                Assert.That(Difference(dot.color, paint), Is.LessThan(0.02f), driver.name);
                Assert.That(colours.Add(dot.color), Is.True, "Two cars share a colour.");
            }

            Assert.That(colours.Count, Is.EqualTo(RaceGrid.OpponentCount));
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            Assert.That(Difference(DotOf("Player").color, PaintOf(player)), Is.LessThan(0.02f));
            Assert.That(DotOf("Player").rectTransform.rect.width,
                Is.GreaterThan(DotOf("Opponent 1").rectTransform.rect.width * 1.4f), "The player must stand out.");
            Assert.That(DotOf("Player").transform.GetSiblingIndex(),
                Is.EqualTo(_map.transform.childCount - 1), "Nobody may hide the player.");
        }

        [UnityTest]
        public IEnumerator TheDotsFollowTheCars()
        {
            yield return Load();
            AiDriver[] field = Object.FindObjectsByType<AiDriver>();
            for (int i = 0; i < field.Length; i++)
            {
                Pose pose = _track.SamplePose(200f * (i + 1));
                field[i].GetComponent<Rigidbody>().position = pose.position;
                field[i].transform.position = pose.position;
            }

            yield return null;
            for (int i = 0; i < field.Length; i++)
            {
                Vector2 expected = _map.PointOf(_track.SamplePose(200f * (i + 1)).position);
                Assert.That(Vector2.Distance(DotOf(field[i].name).rectTransform.anchoredPosition, expected),
                    Is.LessThan(1f), field[i].name);
            }

            var follow = (System.Action)System.Delegate.CreateDelegate(typeof(System.Action), _map, "LateUpdate");
            Assert.That(() => follow(), Allocation.AllocatingGCMemory(Is.Not));

            string gone = field[0].name;
            Object.Destroy(field[0].gameObject);
            yield return null;
            yield return null;
            Assert.That(DotOf(gone).enabled, Is.False, "A car that is gone has no dot.");
        }

        private static Color PaintOf(GameObject car) => car.GetComponentsInChildren<Renderer>()
            .SelectMany(part => part.sharedMaterials)
            .First(material => material != null && material.name.StartsWith("CarPaint"))
            .GetColor("_BaseColor").gamma;

        private static float Difference(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
    }
}
