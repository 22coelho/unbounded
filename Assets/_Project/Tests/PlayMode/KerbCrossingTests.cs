using System.Collections;
using NUnit.Framework;
using Unbounded.AI;
using Unbounded.App;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>A car that ran wide must be able to steer back over the Kerb in the real Main scene.</summary>
    public sealed class KerbCrossingTests
    {
        private sealed class BarrierTouch : MonoBehaviour
        {
            public bool Touched;

            private void OnCollisionEnter(Collision collision)
            {
                Touched |= collision.collider.name == "Barriers";
            }
        }

        private TrackRoot _track;
        private Rigidbody _body;
        private CarController _car;
        private BarrierTouch _barrier;
        private int _runs;
        private int _crossed;
        private string _stops;

        [TearDown]
        public void RestoreTime()
        {
            Time.timeScale = 1f;
        }

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _body = Object.FindAnyObjectByType<LapProgressTracker>().GetComponent<Rigidbody>();
            _car = _body.GetComponent<CarController>();
            _barrier = _body.gameObject.AddComponent<BarrierTouch>();
            _runs = 0;
            _crossed = 0;
            _stops = "";
            Object.FindAnyObjectByType<RaceController>().enabled = false;
            foreach (PlayerInputReader reader in Object.FindObjectsByType<PlayerInputReader>())
            {
                reader.enabled = false;
            }

            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                Object.Destroy(driver.gameObject);
            }

            yield return null;
            Time.timeScale = 4f;
        }

        /// <summary>
        /// Drives from one side of the Kerb to the other, ending early at a
        /// Barrier. Lateral positions count outwards from the Centreline.
        /// </summary>
        private IEnumerator Cross(float distance, float side, float from, float to, float angle, float speed,
            float throttle, float steerPerStep)
        {
            float direction = Mathf.Sign(to - from);
            Pose pose = _track.SamplePose(distance, side * from);
            _body.position = pose.position + Vector3.up * 0.022f;
            _body.rotation = pose.rotation * Quaternion.Euler(0f, side * direction * angle, 0f);
            _body.linearVelocity = _body.rotation * Vector3.forward * speed;
            _body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            _barrier.Touched = false;
            _runs++;

            float last = speed;
            for (int step = 0; step < 100; step++)
            {
                float steer = side * direction * Mathf.Min(1f, step * steerPerStep);
                _car.SetInput(new HandlingInput { Throttle = throttle, Steer = steer });
                yield return new WaitForFixedUpdate();
                if (_barrier.Touched)
                {
                    yield break;
                }

                float now = _body.linearVelocity.magnitude;
                float lateral = _track.Project(_body.position).LateralOffset * side;
                if (last - now > 3f)
                {
                    _stops += "\n" + distance + " m, side " + side + ", from " + from.ToString("0.0") + ": " +
                        last.ToString("0.0") + " -> " + now.ToString("0.0") + " m/s in one step, " +
                        lateral.ToString("0.0") + " m out";
                    yield break;
                }

                last = now;
                if ((lateral - to) * direction > 0f)
                {
                    _crossed++;
                    yield break;
                }
            }
        }

        private void AssertNothingStoppedTheCar()
        {
            Debug.Log("[kerb] " + _crossed + " crossings in " + _runs + " runs, stops:" + _stops);
            Assert.That(_stops, Is.Empty, "The Kerb stopped the car.");
            Assert.That(_crossed, Is.GreaterThan(_runs / 2), "Most runs must cross for this to prove anything.");
        }

        /// <summary>
        /// Shallow returns are the hard ones: the car leans along the Kerb's
        /// outer edge for several metres, past every join in its mesh.
        /// </summary>
        [UnityTest]
        public IEnumerator SteeringBackFromTheGrassNeverStopsTheCar()
        {
            yield return Load();
            for (float distance = 26f; distance < _track.Path.Length; distance += 151f)
            foreach (float side in new[] { -1f, 1f })
            foreach (float speed in new[] { 10f, 20f, 45f })
            {
                yield return Cross(distance, side, 9.2f, _track.Shape.HalfWidth, 3f, speed, 1f, 0.06f);
            }

            AssertNothingStoppedTheCar();
        }

        /// <summary>
        /// Square-on, the whole nose meets each edge of the Kerb at once. Where a
        /// physics step happens to end decides whether it catches, so each
        /// crossing starts from several places.
        /// </summary>
        [UnityTest]
        public IEnumerator DrivingStraightOutOverTheKerbNeverStopsTheCar()
        {
            yield return Load();
            for (float distance = 15f; distance < _track.Path.Length; distance += 242f)
            foreach (float side in new[] { -1f, 1f })
            foreach (float speed in new[] { 10f, 60f })
            for (float from = 2.5f; from < 4.4f; from += 0.31f)
            {
                yield return Cross(distance, side, from, _track.Shape.EdgeOffset, 90f, speed, 0f, 0f);
            }

            AssertNothingStoppedTheCar();
        }
    }
}
