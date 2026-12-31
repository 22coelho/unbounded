using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>What the cars do once the Race is over, in the real Main scene.</summary>
    public sealed class FinishStopTests
    {
        private TrackRoot _track;
        private RaceController _race;
        private CarController _car;
        private Rigidbody _body;
        private AiDriver[] _field;

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        private IEnumerator StartRace(bool keepOpponents, int laps = 3)
        {
            Time.timeScale = 4f;
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _body = Object.FindAnyObjectByType<LapProgressTracker>().GetComponent<Rigidbody>();
            _car = _body.GetComponent<CarController>();
            _field = Object.FindObjectsByType<AiDriver>().OrderBy(driver => driver.name).ToArray();
            if (laps != 3)
            {
                _race.Configure(_body.GetComponent<LapProgressTracker>(), _body.GetComponent<PlayerInputReader>(),
                    Object.FindAnyObjectByType<RaceHud>(), laps, _field);
            }

            if (!keepOpponents)
            {
                foreach (AiDriver driver in _field)
                {
                    Object.Destroy(driver.gameObject);
                }
            }

            float deadline = Time.unscaledTime + 10f;
            while (_race.Race.Phase == RacePhase.Countdown && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
        }

        private void Launch(float distance, float lateral, float speed, float yaw)
        {
            Pose pose = _track.SamplePose(distance, lateral);
            _body.position = pose.position + Vector3.up * 0.05f;
            _body.rotation = pose.rotation * Quaternion.Euler(0f, yaw, 0f);
            _body.linearVelocity = _body.rotation * Vector3.forward * speed;
            _body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private void FinishTheRace()
        {
            while (_race.Race.Phase == RacePhase.Racing)
            {
                _race.Race.CompleteLap();
            }
        }

        [UnityTest]
        public IEnumerator ThePlayerStopsOnTheRoadAfterTheFinish(
            [Values(15f, 35f, 55f, 75f)] float speed, [Values(-5f, 0f, 5f)] float lateral)
        {
            yield return StartRace(false);

            // Pointing slightly at the nearer edge, as a car running wide would.
            Launch(2f, lateral, speed, System.Math.Sign(lateral) * 2f);
            FinishTheRace();
            yield return null;

            int locked = 0;
            float widest = 0f;
            float slip = 0f;
            float slowest = 0f;
            float seconds = 0f;
            while (seconds < 12f && (seconds < 1f || _body.linearVelocity.magnitude > 0.05f))
            {
                yield return new WaitForFixedUpdate();
                seconds += Time.fixedDeltaTime;
                locked += _car.IsFrontLocked || _car.IsRearLocked ? 1 : 0;
                widest = Mathf.Max(widest, Mathf.Abs(_track.Project(_body.position).LateralOffset));
                slip = Mathf.Max(slip, Mathf.Abs(_car.SlipAngleDegrees));
                slowest = Mathf.Min(slowest, Vector3.Dot(_body.linearVelocity, _body.transform.forward));
            }

            float distance = _track.Project(_body.position).Distance;
            string seen = $"stopped after {seconds:0.0}s at {distance:0}m, widest {widest:0.0}m, " +
                          $"slip {slip:0.0}, locked steps {locked}, slowest {slowest:0.00}, " +
                          $"heading {Vector3.Dot(_body.transform.forward, _track.SamplePose(distance).rotation * Vector3.forward):0.00}";
            Debug.Log($"FINISH {speed} m/s from {lateral}: {seen}");

            Assert.That(_body.linearVelocity.magnitude, Is.LessThan(0.2f), "The car must come to rest: " + seen);
            Assert.That(widest, Is.LessThan(_track.Shape.HalfWidth), "The car must stay on the Road: " + seen);
            Assert.That(locked, Is.Zero, "No axle may lock: " + seen);
            Assert.That(slip, Is.LessThan(_car.Config.DriftSlipAngle), "The car must not slide: " + seen);
            Assert.That(slowest, Is.GreaterThan(-0.2f), "Braking must not turn into reverse: " + seen);
        }

        /// <summary>
        /// The player's Race ends while the field is on its only Lap. Every
        /// opponent finishes that Lap, passes the cars that have stopped, and
        /// stops too.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator TheWholeFieldStopsWithoutCrashingAndRestartsCleanly(
            [Values(6f, 14f, 22f)] float raceSeconds)
        {
            yield return StartRace(true, 1);
            Launch(_field.Min(opponent => opponent.TrackDistance) + 4f, 0f, 20f, 0f);

            // The player leads into the finish, so the field comes up behind it.
            for (float t = 0f; t < raceSeconds; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
            }

            AiDriver leader = _field.OrderByDescending(opponent => opponent.Progress).First();
            Launch(leader.TrackDistance + 25f, 2.5f, leader.Car.SpeedMetresPerSecond, 0f);
            FinishTheRace();
            yield return null;
            yield return null;

            Text position = Object.FindAnyObjectByType<RaceHud>().transform.Find("Position").GetComponent<Text>();
            string place = position.text;
            var stoppedHits = new System.Collections.Generic.Dictionary<CarController, float>();
            int hits = 0;
            CarController[] cars = _field.Select(opponent => opponent.Car).Append(_car).ToArray();
            float widest = 0f;
            int locked = 0;
            bool stopped = false;
            float seconds = 0f;
            while (!stopped && seconds < 100f)
            {
                yield return new WaitForFixedUpdate();
                seconds += Time.fixedDeltaTime;
                stopped = seconds > 12f && cars.All(car => car.SpeedMetresPerSecond < 0.1f) &&
                          _field.All(opponent => opponent.Stopping);
                CarController[] stopping = _field.Where(opponent => opponent.Stopping)
                    .Select(opponent => opponent.Car).Append(_car).ToArray();
                foreach (CarController car in stopping)
                {
                    // Two cars that still race may touch; one that has finished is left alone.
                    float hit = car.GetComponent<CarAudio>().LastImpactSpeed;
                    hits += stoppedHits.TryGetValue(car, out float before) && hit != before ? 1 : 0;
                    stoppedHits[car] = hit;
                }

                locked += stopping.Count(car => car.IsFrontLocked || car.IsRearLocked);
                widest = Mathf.Max(widest,
                    stopping.Max(car => Mathf.Abs(_track.Project(car.transform.position).LateralOffset)));
            }

            float closest = float.MaxValue;
            for (int a = 0; a < cars.Length; a++)
            {
                for (int b = a + 1; b < cars.Length; b++)
                {
                    closest = Mathf.Min(closest,
                        Vector3.Distance(cars[a].transform.position, cars[b].transform.position));
                }
            }

            string seen = $"after {seconds:0}s, widest {widest:0.0}m, locked steps {locked}, closest {closest:0.0}m, " +
                          "speeds " + string.Join(" ", cars.Select(car => car.SpeedMetresPerSecond.ToString("0.00")));
            Debug.Log($"FINISH field after {raceSeconds}s: {seen}");
            Assert.That(cars.Max(car => car.SpeedMetresPerSecond), Is.LessThan(0.2f), "Every car must stop: " + seen);
            Assert.That(widest, Is.LessThan(_track.Shape.HalfWidth), "Every car must stay on the Road: " + seen);
            Assert.That(locked, Is.Zero, "No axle may lock: " + seen);
            Assert.That(hits, Is.Zero, "Nobody may run into a car that has finished: " + seen);
            Assert.That(closest, Is.GreaterThan(1.9f), "The stopped cars must not stand in each other: " + seen);
            Assert.That(position.text, Is.EqualTo(place), "Stopping must not change the place.");

            _race.RestartRace();
            Vector3[] grid = cars.Select(car => car.GetComponent<Rigidbody>().position).ToArray();
            for (int step = 0; step < 60; step++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
            for (int i = 0; i < cars.Length; i++)
            {
                Assert.That(cars.Any(other => other != cars[i] && Physics.GetIgnoreCollision(
                    cars[i].GetComponent<Collider>(), other.GetComponent<Collider>())), Is.False,
                    "Every car must be solid again for the next Race.");
                Assert.That(Vector3.Distance(cars[i].transform.position, grid[i]), Is.LessThan(0.2f),
                    "A restarted car must wait on its Grid slot.");
            }
        }
    }
}
