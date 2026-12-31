using System.Collections;
using System.Linq;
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
    /// <summary>
    /// Which contacts in the real Main scene play an impact one-shot. The car
    /// touches the Road, Kerbs, and Grass constantly, so only hits against a
    /// Barrier or another car may be heard.
    /// </summary>
    public sealed class CarImpactTests
    {
        private const string BestLapKey = "race.bestLapTime";

        private TrackRoot _track;
        private RaceController _race;
        private CarController _car;
        private Rigidbody _body;
        private CarAudio _audio;
        private AiDriver[] _field;
        private bool _hadBestLap;
        private float _bestLap;

        [SetUp]
        public void RememberTheBestLap()
        {
            _hadBestLap = PlayerPrefs.HasKey(BestLapKey);
            _bestLap = PlayerPrefs.GetFloat(BestLapKey);
        }

        [TearDown]
        public void RestoreTheBestLap()
        {
            Time.timeScale = 1f;
            if (_hadBestLap)
            {
                PlayerPrefs.SetFloat(BestLapKey, _bestLap);
            }
            else
            {
                PlayerPrefs.DeleteKey(BestLapKey);
            }
        }

        private IEnumerator Load(int opponents)
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            LapProgressTracker player = Object.FindAnyObjectByType<LapProgressTracker>();
            _track = Object.FindAnyObjectByType<TrackRoot>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _car = player.GetComponent<CarController>();
            _body = player.GetComponent<Rigidbody>();
            _audio = player.GetComponent<CarAudio>();

            foreach (PlayerInputReader reader in Object.FindObjectsByType<PlayerInputReader>())
            {
                reader.enabled = false;
            }

            AiDriver[] all = Object.FindObjectsByType<AiDriver>().OrderBy(driver => driver.name).ToArray();
            foreach (AiDriver driver in all.Skip(opponents))
            {
                Object.Destroy(driver.gameObject);
            }

            _field = all.Take(opponents).ToArray();
            yield return null;
        }

        /// <summary>Puts a car on the Track, turned from the Track's direction, at a given velocity.</summary>
        private void Place(Rigidbody body, float distance, float lateral, float yaw, Vector3 localVelocity)
        {
            Pose pose = _track.SamplePose(distance, lateral);
            body.position = pose.position + Vector3.up * 0.02f;
            body.rotation = pose.rotation * Quaternion.Euler(0f, yaw, 0f);
            body.linearVelocity = body.rotation * localVelocity;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        /// <summary>
        /// Every car drives a whole Lap. The cars pass through each other, so
        /// the only things left to touch are the surfaces under them.
        /// </summary>
        [UnityTest]
        public IEnumerator ACleanLapPlaysNoImpactsForAnyCar()
        {
            yield return Load(opponents: RaceGrid.OpponentCount);

            var autopilot = _car.gameObject.AddComponent<AiDriver>();
            autopilot.Configure(_track, _car, _body, _car.GetComponent<LapProgressTracker>(),
                AiConfig.Default, LapProgressTracker.StartDistance, 0f);

            CarAudio[] cars = Object.FindObjectsByType<CarAudio>();
            Assert.That(cars.Length, Is.EqualTo(RaceGrid.OpponentCount + 1));
            Collider[] bodies = cars.Select(car => car.GetComponent<Collider>()).ToArray();
            for (int i = 0; i < bodies.Length; i++)
            {
                for (int j = i + 1; j < bodies.Length; j++)
                {
                    Physics.IgnoreCollision(bodies[i], bodies[j]);
                }
            }

            AiDriver[] drivers = _field.Append(autopilot).ToArray();
            Time.timeScale = 3f;
            while (drivers.Min(driver => driver.Progress) < _track.Path.Length && _race.Race.RaceTime < 90f)
            {
                autopilot.ControlsEnabled = _race.Race.Phase == RacePhase.Racing;
                yield return new WaitForFixedUpdate();
            }

            string played = string.Join(", ", cars.Select(car => car.name + " " + car.ImpactsPlayed));
            Debug.Log("[impacts] clean lap of " + _race.Race.RaceTime.ToString("0.0") + " s: " + played);
            Assert.That(drivers.Min(driver => driver.Progress), Is.GreaterThanOrEqualTo(_track.Path.Length),
                "Every car must finish the Lap for this to be a fair test.");
            Assert.That(cars.Sum(car => car.ImpactsPlayed), Is.Zero,
                "Rolling over the Road is not an impact: " + played);
        }

        /// <summary>
        /// Crosses the Kerb from the Road and back from the Grass at speeds and
        /// angles up to a sideways slide.
        /// </summary>
        [UnityTest]
        public IEnumerator RidingKerbsAndChangingSurfacePlaysNoImpacts()
        {
            yield return Load(opponents: 0);

            // Without the Barrier, anything heard can only come from the ground.
            Physics.IgnoreCollision(_body.GetComponent<Collider>(),
                _track.transform.Find("Generated/Barriers").GetComponent<Collider>());

            Time.timeScale = 3f;
            int rides = 0;
            foreach (float distance in new[] { 30f, 250f, 500f })
            foreach (float side in new[] { 1f, -1f })
            foreach (float speed in new[] { 10f, 30f, 60f })
            foreach (float yaw in new[] { 0f, 15f, 40f })
            foreach (bool returning in new[] { false, true })
            {
                float lateral = (returning ? 9.2f : yaw > 0f ? 5f : 6.8f) * side;
                Place(_body, distance, lateral, (returning ? -yaw : yaw) * side, Vector3.zero);
                yield return Steps(12);
                int before = _audio.ImpactsPlayed;
                _body.linearVelocity = _body.rotation * Vector3.forward * speed;
                yield return Steps(40);

                rides++;
                Assert.That(_audio.ImpactsPlayed - before, Is.Zero,
                    "A Kerb played an impact at " + _audio.LastImpactSpeed.ToString("0.0") + " m/s: " +
                    distance + " m, side " + side + ", " + speed + " m/s, " + yaw + " degrees, returning " + returning);
            }

            Debug.Log("[impacts] " + rides + " kerb rides, " + _audio.ImpactsPlayed + " impacts");
        }

        /// <summary>
        /// An edge low enough to drive over can still catch the car. What it does
        /// to the car's speed decides, not its height.
        /// </summary>
        [UnityTest]
        public IEnumerator ALowEdgeThatStopsTheCarIsHeardAndFelt()
        {
            yield return Load(opponents: 0);

            CarImpactFeedback feedback = _car.GetComponent<CarImpactFeedback>();
            Pose pose = _track.SamplePose(72f, 0f);
            GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edge.transform.SetPositionAndRotation(pose.position + Vector3.up * 0.1f, pose.rotation);
            edge.transform.localScale = new Vector3(6f, 0.2f, 1f);
            Physics.SyncTransforms();
            Assert.That(edge.GetComponent<Collider>().bounds.max.y,
                Is.LessThan(_body.position.y + CollisionClosingSpeed.DriveOverHeight));

            Place(_body, 60f, 0f, 0f, Vector3.forward * 30f);
            float last = 30f, biggestLoss = 0f;
            for (int step = 0; step < 25; step++)
            {
                yield return new WaitForFixedUpdate();
                float speed = _body.linearVelocity.magnitude;
                biggestLoss = Mathf.Max(biggestLoss, last - speed);
                last = speed;
            }

            Debug.Log("[impacts] low edge took " + biggestLoss.ToString("0.0") + " m/s in one step: " +
                _audio.ImpactsPlayed + " played at " + _audio.LastImpactSpeed.ToString("0.0") + " m/s, shake " +
                feedback.LastShake.ToString("0.00"));
            Assert.That(biggestLoss, Is.GreaterThan(20f), "The edge must stop the car for this to prove anything.");
            Assert.That(_audio.ImpactsPlayed, Is.EqualTo(1), "The stop must be heard once.");
            Assert.That(_audio.LastImpactSpeed, Is.EqualTo(biggestLoss).Within(3f));
            Assert.That(feedback.LastShake, Is.GreaterThan(0f), "The camera must shake with the sound.");
        }

        [UnityTest]
        public IEnumerator ABarrierGrazeIsQuieterThanAHeadOnHit()
        {
            yield return Load(opponents: 0);

            // Both hits arrive at 30 m/s; only the angle differs.
            float touching = _track.Shape.BarrierOffset - 1.1f;
            Place(_body, 60f, touching - 0.3f, 5f, Vector3.forward * 30f);
            yield return Steps(20);
            int grazes = _audio.ImpactsPlayed;
            float graze = _audio.LastImpactVolume;
            float grazeSpeed = _audio.LastImpactSpeed;

            Place(_body, 60f, 5f, 90f, Vector3.forward * 30f);
            yield return Steps(12);
            float headOn = _audio.LastImpactVolume;

            Debug.Log("[impacts] graze " + grazes + " played, " + grazeSpeed.ToString("0.0") + " m/s, volume " +
                graze.ToString("0.00") + "; head-on " + _audio.LastImpactSpeed.ToString("0.0") + " m/s, volume " +
                headOn.ToString("0.00"));
            Assert.That(grazes, Is.EqualTo(1), "A graze must be heard once.");
            Assert.That(grazeSpeed, Is.LessThan(5f), "A graze closes far slower than the car travels.");
            Assert.That(graze, Is.InRange(0.02f, 0.35f), "A shallow graze must be quiet.");
            Assert.That(_audio.LastImpactSpeed, Is.GreaterThan(25f), "A head-on hit closes at the car's speed.");
            Assert.That(headOn, Is.GreaterThan(0.8f), "A head-on hit must be loud.");
        }

        [UnityTest]
        public IEnumerator ACarToCarHitIsHeardFromBothCarsAtTheirClosingSpeed()
        {
            yield return Load(opponents: 1);

            Rigidbody rival = _field[0].GetComponent<Rigidbody>();
            CarAudio rivalAudio = _field[0].GetComponent<CarAudio>();
            _field[0].enabled = false;

            // Nose to tail: 30 m/s into 20 m/s is a 10 m/s hit.
            Place(rival, 66f, 0f, 0f, Vector3.forward * 20f);
            Place(_body, 60f, 0f, 0f, Vector3.forward * 30f);
            yield return Steps(25);

            Debug.Log("[impacts] rear-end: player " + _audio.ImpactsPlayed + " at " +
                _audio.LastImpactSpeed.ToString("0.0") + " m/s, volume " + _audio.LastImpactVolume.ToString("0.00") +
                "; rival " + rivalAudio.ImpactsPlayed + " at " + rivalAudio.LastImpactSpeed.ToString("0.0") +
                " m/s, volume " + rivalAudio.LastImpactVolume.ToString("0.00"));
            Assert.That(_audio.ImpactsPlayed, Is.EqualTo(1), "The player must hear the hit once.");
            Assert.That(rivalAudio.ImpactsPlayed, Is.EqualTo(1), "The rival must sound the hit once.");
            Assert.That(_audio.LastImpactSpeed, Is.InRange(7f, 11f));
            Assert.That(rivalAudio.LastImpactSpeed, Is.InRange(7f, 11f));
        }

        [UnityTest]
        public IEnumerator AHeavyHitIsHeardStraightAfterALightOne()
        {
            yield return Load(opponents: 1);

            Rigidbody rival = _field[0].GetComponent<Rigidbody>();
            _field[0].enabled = false;

            // The player leans on the Barrier at 4 m/s; a rival then slams it
            // sideways while the light touch is still in its cooldown.
            float against = _track.Shape.BarrierOffset - 0.9f;
            Place(_body, 60f, against - 0.2f, 0f, Vector3.right * 4f);
            Place(rival, 60f, against - 1.8f - 2.4f, 0f, Vector3.right * 22f);

            int light = 0, heavy = 0;
            float lightVolume = 0f;
            for (int step = 1; step <= 20; step++)
            {
                yield return new WaitForFixedUpdate();
                if (light == 0 && _audio.ImpactsPlayed == 1)
                {
                    light = step;
                    lightVolume = _audio.LastImpactVolume;
                }

                if (heavy == 0 && _audio.LastImpactSpeed > 15f)
                {
                    heavy = step;
                }
            }

            Debug.Log("[impacts] light hit at step " + light + ", volume " + lightVolume.ToString("0.00") +
                "; heavy hit at step " + heavy + ", volume " + _audio.LastImpactVolume.ToString("0.00"));
            Assert.That(light, Is.GreaterThan(0), "The light touch must be heard first.");
            Assert.That(heavy, Is.GreaterThan(light), "The light touch must not mask the heavy hit.");
            Assert.That((heavy - light) * Time.fixedDeltaTime, Is.LessThan(0.08f),
                "The heavy hit must land inside the light one's cooldown for this to prove anything.");
        }
    }
}
