using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// Resetting to a Checkpoint in the real Main scene with the field on the
    /// Track, where the Checkpoint can be occupied or about to be.
    /// </summary>
    public sealed class ResetTests
    {
        private TrackRoot _track;
        private LapProgressTracker _tracker;
        private RaceController _race;
        private Rigidbody _body;
        private BoxCollider _box;
        private Rigidbody[] _rivals;
        private float _checkpoint;

        [TearDown]
        public void RestoreTime()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator ResetStaysAtRestWhileACarArrives(
            [Values(2f, 12f, 30f, 60f)] float metresBehind, [Values(-3f, 0.5f, 3f)] float lateral)
        {
            yield return LoadPastTheFirstCheckpoint();
            ParkTheField(1);
            Place(_rivals[0], _checkpoint - metresBehind, lateral, 25f);
            _rivals[0].GetComponent<AiDriver>().enabled = true;
            yield return new WaitForFixedUpdate();

            _tracker.ResetCar();
            yield return AssertUndisturbed(1.5f, true);
        }

        [UnityTest]
        public IEnumerator ResetFindsRoomAmongSeveralCars()
        {
            yield return LoadPastTheFirstCheckpoint();
            HoldTheField();
            Place(_rivals[0], _checkpoint, 0f, 0f);
            Place(_rivals[1], _checkpoint + 0.5f, 3.4f, 0f);
            Place(_rivals[2], _checkpoint - 0.5f, -3.4f, 0f);
            Place(_rivals[3], _checkpoint - 6f, 0f, 0f);
            Place(_rivals[4], _checkpoint - 7f, 4f, 0f);
            yield return new WaitForFixedUpdate();

            _tracker.ResetCar();
            yield return AssertUndisturbed(1f, true);
        }

        [UnityTest]
        public IEnumerator ResetSurvivesTheWholeFieldArrivingAbreast()
        {
            yield return LoadPastTheFirstCheckpoint();
            HoldTheField();
            float edge = _track.Shape.HalfWidth - 1.5f;
            for (int i = 0; i < _rivals.Length; i++)
            {
                float lateral = Mathf.Lerp(-edge, edge, i / (_rivals.Length - 1f));
                Place(_rivals[i], _checkpoint - 14f - i % 2 * 5f, lateral, 30f);
            }

            yield return new WaitForFixedUpdate();
            _tracker.ResetCar();

            // With every lane taken there is no gap to stand in, so cars pass
            // through; what must not happen is a knock.
            yield return AssertUndisturbed(1.5f, false);
        }

        [UnityTest]
        public IEnumerator CarsCollideAgainOnceTheResetIsClear()
        {
            yield return LoadPastTheFirstCheckpoint();
            ParkTheField(0);
            _tracker.ResetCar();
            yield return new WaitForSeconds(4f);

            Assert.That(_rivals.Any(rival => Physics.GetIgnoreCollision(_box, rival.GetComponent<Collider>())),
                Is.False, "Cars must be solid to each other again after a reset.");

            Place(_rivals[0], _tracker.TrackDistance - 8f,
                _track.Project(_body.position).LateralOffset, 15f);
            yield return new WaitForSeconds(1f);
            Assert.That(_body.linearVelocity.magnitude, Is.GreaterThan(1f),
                "A car driving into the player must push it again.");
        }

        [UnityTest]
        public IEnumerator ResetBehindTheCheckpointDoesNotCountItTwice()
        {
            yield return LoadPastTheFirstCheckpoint();
            HoldTheField();
            BlockEveryLane(_checkpoint);

            yield return new WaitForFixedUpdate();
            _tracker.ResetCar();
            yield return new WaitForFixedUpdate();
            Assert.That(_track.Project(_body.position).Distance, Is.LessThan(_checkpoint - 1f),
                "With the Checkpoint blocked the reset must fall back, never forward.");

            ParkTheField(0);
            for (float distance = _checkpoint - 10f; distance < _checkpoint + 40f; distance += 10f)
            {
                Place(_body, distance, 0f, 0f);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(_tracker.CheckpointsPassed, Is.EqualTo(1));
            Assert.That(_tracker.LapsCompleted, Is.Zero);
            Assert.That(_tracker.ResetDistance, Is.EqualTo(_checkpoint).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator ResetBehindTheLineGainsNoPlaceOrLap()
        {
            yield return LoadPastTheFirstCheckpoint();
            _race.RestartRace();
            yield return null;
            while (_race.Race.Phase != RacePhase.Racing)
            {
                yield return null;
            }

            HoldTheField();
            Place(_body, 40f, 0f, 0f);
            BlockEveryLane(0f);

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            _tracker.ResetCar();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.That(_track.Project(_body.position).Distance, Is.GreaterThan(_track.Path.Length * 0.9f),
                "With the line blocked the reset falls back behind it.");
            Assert.That(_tracker.Progress, Is.LessThan(100f), "Standing behind the line is not a Lap driven.");
            Text position = Object.FindAnyObjectByType<RaceHud>().transform.Find("Position").GetComponent<Text>();
            Assert.That(position.text,
                Is.EqualTo("POS 6/6"), "Every rival is ahead on the line.");

            for (float distance = -4f; distance <= 20f; distance += 4f)
            {
                Place(_body, distance, 0f, 0f);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(_tracker.LapsCompleted, Is.Zero, "Driving back over the line completes no Lap.");
            Assert.That(_tracker.LapsBehindLine, Is.Zero);
        }

        [UnityTest]
        public IEnumerator CatchUpSeesWhereAResetPutThePlayer()
        {
            yield return LoadPastTheFirstCheckpoint();
            for (float distance = _checkpoint + 60f; distance <= _checkpoint + 160f; distance += 15f)
            {
                Place(_body, distance, 0f, 0f);
                yield return new WaitForFixedUpdate();
            }

            // Between the Checkpoint and the farthest the player has been.
            var rival = _rivals[0].GetComponent<AiDriver>();
            Place(_rivals[0], _checkpoint + 50f, 0f, 0f);
            rival.enabled = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_tracker.Progress - rival.Progress, Is.InRange(80f, 110f), "The player leads.");

            _tracker.ResetCar();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_tracker.Progress - rival.Progress, Is.InRange(-60f, -45f),
                "After the reset the player is behind, so catch-up must not see a leader to chase.");
        }

        [UnityTest]
        public IEnumerator CameraCutsBehindTheCarOnAReset()
        {
            yield return LoadPastTheFirstCheckpoint();
            ParkTheField(0);
            yield return DisturbTheCamera();
            _tracker.ResetCar();
            yield return AssertCameraIsSettled();
        }

        [UnityTest]
        public IEnumerator CameraCutsBehindTheCarOnARestart()
        {
            yield return LoadPastTheFirstCheckpoint();
            HoldTheField();

            // A car just behind the Grid would pull the camera in if the cut
            // were taken before the field had gone back to its slots.
            Place(_rivals[0], LapProgressTracker.StartDistance - 5f, 0f, 0f);
            yield return DisturbTheCamera();
            _race.RestartRace();
            yield return AssertCameraIsSettled();
        }

        [UnityTest]
        public IEnumerator ARestartDrawsTheFieldOnTheGridAtOnce()
        {
            yield return LoadPastTheFirstCheckpoint();
            ParkTheField(0);
            yield return new WaitForSeconds(0.2f);

            _race.RestartRace();
            foreach (Rigidbody rival in _rivals)
            {
                float distance = _track.Project(rival.transform.position).Distance;
                Assert.That(distance, Is.InRange(1f, 40f),
                    $"{rival.name} is drawn {distance:0}m along the Track instead of on the Grid.");
                Assert.That(Vector3.Distance(rival.transform.position, rival.position), Is.LessThan(0.01f));
                Assert.That(Quaternion.Angle(rival.transform.rotation, rival.rotation), Is.LessThan(0.1f));
            }
        }

        /// <summary>Slides the car far down the Track with the lens leaning, wide, and shaking.</summary>
        private IEnumerator DisturbTheCamera()
        {
            var rig = Object.FindAnyObjectByType<ChaseCameraFeedbackRig>();
            Place(_body, _checkpoint + 200f, 0f, 0f);
            yield return new WaitForSeconds(1f);
            _body.linearVelocity = _body.rotation * new Vector3(14f, 0f, 30f);
            yield return new WaitForSeconds(0.25f);
            rig.AddShake(1f);
            yield return null;
            Assert.That(Mathf.Abs(rig.LeanAngle), Is.GreaterThan(1f), "The test needs a leaning camera.");
            Assert.That(rig.ShakeAmplitude, Is.GreaterThan(0.5f), "The test needs a shaking camera.");
        }

        /// <summary>
        /// Records the camera relative to the car on every frame after a warp,
        /// and compares each with where it ends up.
        /// </summary>
        private IEnumerator AssertCameraIsSettled()
        {
            var rig = Object.FindAnyObjectByType<ChaseCameraFeedbackRig>();
            Camera camera = Camera.main;
            var positions = new List<Vector3>();
            var rotations = new List<Quaternion>();
            var lenses = new List<float>();
            float lean = 0f;
            float shake = 0f;

            float end = Time.time + 2f;
            while (Time.time < end)
            {
                yield return null;
                Transform car = _body.transform;
                positions.Add(car.InverseTransformPoint(camera.transform.position));
                rotations.Add(Quaternion.Inverse(car.rotation) * camera.transform.rotation);
                lenses.Add(camera.fieldOfView);
                lean = Mathf.Max(lean, Mathf.Abs(rig.LeanAngle));
                shake = Mathf.Max(shake, rig.ShakeAmplitude);
            }

            int last = positions.Count - 1;
            string seen = "frames " + positions.Count +
                          " first " + positions[0].magnitude.ToString("0.0") +
                          " furthest " + positions.Max(p => p.magnitude).ToString("0.0") +
                          " nearest " + positions.Min(p => p.magnitude).ToString("0.0") +
                          " settled " + positions[last].magnitude.ToString("0.0") +
                          " angle " + rotations.Max(r => Quaternion.Angle(r, rotations[last])).ToString("0.0") +
                          " lens " + lenses.Max().ToString("0.0") + "/" + lenses[last].ToString("0.0") +
                          " lean " + lean.ToString("0.00") + " shake " + shake.ToString("0.00");
            Debug.Log("CAM " + seen);
            Assert.That(positions[last].magnitude, Is.InRange(4.3f, 6.8f), "The camera settles behind the car: " + seen);
            Assert.That(positions[last].z, Is.LessThan(-3.3f), "The camera settles behind the car: " + seen);
            Assert.That(positions.Max(p => Vector3.Distance(p, positions[last])), Is.LessThan(0.2f),
                "The camera must cut to its settled pose: " + seen);
            Assert.That(rotations.Max(r => Quaternion.Angle(r, rotations[last])), Is.LessThan(1f),
                "The camera must cut to its settled angle: " + seen);
            Assert.That(lenses.Max() - lenses[last], Is.LessThan(0.3f), "The lens must cut too: " + seen);
            Assert.That(lean, Is.LessThan(0.01f), "The lean must be cleared: " + seen);
            Assert.That(shake, Is.Zero, "The shake must be cleared: " + seen);
        }

        private IEnumerator LoadPastTheFirstCheckpoint()
        {
            yield return MainScene.LoadRace();

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _tracker = Object.FindAnyObjectByType<LapProgressTracker>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _body = _tracker.GetComponent<Rigidbody>();
            _box = _tracker.GetComponent<BoxCollider>();
            _rivals = Object.FindObjectsByType<AiDriver>()
                .Select(driver => driver.GetComponent<Rigidbody>()).ToArray();
            _checkpoint = _track.Checkpoints.DistanceAt(0);
            Object.FindAnyObjectByType<PlayerInputReader>().enabled = false;
            Assert.That(_rivals.Length, Is.EqualTo(RaceGrid.OpponentCount));

            float deadline = Time.realtimeSinceStartup + 8f;
            while (_race.Race.Phase == RacePhase.Countdown && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
            ParkTheField(0);
            for (float distance = 5f; distance <= _checkpoint + 60f; distance += 15f)
            {
                Place(_body, distance, 0f, 0f);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(_tracker.CheckpointsPassed, Is.EqualTo(1));
        }

        /// <summary>Stops the field driving, so a test decides where each car goes.</summary>
        private void HoldTheField()
        {
            foreach (Rigidbody rival in _rivals)
            {
                rival.GetComponent<AiDriver>().enabled = false;
                rival.GetComponent<CarController>().SetInput(default);
            }
        }

        /// <summary>Spreads the field across the Road, so no reset fits beside it.</summary>
        private void BlockEveryLane(float distance)
        {
            float edge = _track.Shape.HalfWidth - 1.1f;
            for (int i = 0; i < _rivals.Length; i++)
            {
                Place(_rivals[i], distance, Mathf.Lerp(-edge, edge, i / (_rivals.Length - 1f)), 0f);
            }
        }

        /// <summary>Parks every car from an index on far away, at rest.</summary>
        private void ParkTheField(int from)
        {
            for (int i = from; i < _rivals.Length; i++)
            {
                _rivals[i].GetComponent<AiDriver>().enabled = false;
                _rivals[i].GetComponent<CarController>().SetInput(default);
                Place(_rivals[i], _checkpoint + 450f + i * 30f, 0f, 0f);
            }
        }

        private void Place(Rigidbody body, float distance, float lateral, float speed)
        {
            Pose pose = _track.SamplePose(distance, lateral);
            body.position = pose.position + Vector3.up * 0.05f;
            body.rotation = pose.rotation;
            body.linearVelocity = pose.rotation * Vector3.forward * speed;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Watches the player after a reset: at rest, on the Road, upright,
        /// facing along the Track, no further forward than the Checkpoint, and
        /// optionally never inside another car.
        /// </summary>
        private IEnumerator AssertUndisturbed(float seconds, bool withoutOverlap)
        {
            float speed = 0f;
            float height = 0f;
            float tilt = 0f;
            float heading = 0f;
            float forward = float.MinValue;
            float lateral = 0f;
            float overlap = 0f;

            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                TrackProjection at = _track.Project(_body.position);
                speed = Mathf.Max(speed, _body.linearVelocity.magnitude);
                height = Mathf.Max(height, _body.position.y);
                tilt = Mathf.Max(tilt, Vector3.Angle(_body.rotation * Vector3.up, Vector3.up));
                heading = Mathf.Max(heading, Quaternion.Angle(
                    _body.rotation, _track.SamplePose(at.Distance).rotation));
                forward = Mathf.Max(forward, at.Distance - _checkpoint);
                lateral = Mathf.Max(lateral, Mathf.Abs(at.LateralOffset));
                foreach (Rigidbody rival in _rivals)
                {
                    if (Physics.ComputePenetration(
                            _box, _body.position, _body.rotation,
                            rival.GetComponent<Collider>(), rival.position, rival.rotation,
                            out _, out float depth))
                    {
                        overlap = Mathf.Max(overlap, depth);
                    }
                }
            }

            string seen = "speed " + speed.ToString("0.00") + " height " + height.ToString("0.00") +
                          " tilt " + tilt.ToString("0.0") + " heading " + heading.ToString("0.0") +
                          " forward " + forward.ToString("0.00") + " lateral " + lateral.ToString("0.00") +
                          " overlap " + overlap.ToString("0.00");
            Debug.Log("RESET " + seen);
            Assert.That(speed, Is.LessThan(0.7f), "A reset car is at rest: " + seen);
            Assert.That(height, Is.LessThan(0.3f), "A reset car stays on the ground: " + seen);
            Assert.That(tilt, Is.LessThan(2f), "A reset car is upright: " + seen);
            Assert.That(heading, Is.LessThan(3f), "A reset car faces along the Track: " + seen);
            Assert.That(forward, Is.LessThan(0.5f), "A reset gains no distance: " + seen);
            Assert.That(lateral, Is.LessThan(_track.Shape.HalfWidth - 0.9f), "A reset car is on the Road: " + seen);
            if (withoutOverlap)
            {
                Assert.That(overlap, Is.Zero, "A reset car overlaps no other car: " + seen);
            }
        }
    }
}
