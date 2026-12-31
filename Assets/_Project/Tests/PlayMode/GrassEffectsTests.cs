using System.Collections;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// A car on the Grass throws up dust and torn blades from the wheels that
    /// are on it, and rumbles. On the Road it does neither.
    /// </summary>
    public sealed class GrassEffectsTests
    {
        private TrackRoot _track;
        private CarController _car;
        private Rigidbody _body;
        private GrassEffects _grass;
        private CarAudio _audio;

        private IEnumerator Load(bool opponent = false)
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            _track = Object.FindAnyObjectByType<TrackRoot>();
            LapProgressTracker player = Object.FindAnyObjectByType<LapProgressTracker>();
            foreach (PlayerInputReader reader in Object.FindObjectsByType<PlayerInputReader>())
            {
                reader.enabled = false;
            }

            GameObject car = player.gameObject;
            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                if (opponent && car == player.gameObject)
                {
                    car = driver.gameObject;
                    driver.enabled = false;
                }
                else
                {
                    Object.Destroy(driver.gameObject);
                }
            }

            _car = car.GetComponent<CarController>();
            _body = car.GetComponent<Rigidbody>();
            _grass = car.GetComponent<GrassEffects>();
            _audio = car.GetComponent<CarAudio>();
            Assert.That(_grass, Is.Not.Null, car.name + " has no Grass effects.");
            yield return null;
        }

        /// <summary>Holds the car on a straight at one speed and one distance from the Centreline.</summary>
        private IEnumerator Drive(float lateral, float speed, float seconds)
        {
            float distance = 60f;
            for (float time = 0f; time < seconds; time += Time.fixedDeltaTime)
            {
                Pose pose = _track.SamplePose(distance + speed * time, lateral);
                _body.position = pose.position + Vector3.up * 0.05f;
                _body.rotation = pose.rotation;
                _body.linearVelocity = pose.rotation * Vector3.forward * speed;
                _body.angularVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
            }

            yield return null;
        }

        private int Thrown => _grass.Dust.particleCount + _grass.Blades.particleCount;

        [UnityTest]
        public IEnumerator OnlyTheWheelsOnTheGrassThrowItUp()
        {
            yield return Load();

            // The middle of the car is still over the Kerb here, so its grip is
            // the Road's, but the outer wheels are already on the Grass.
            float edge = _track.Shape.EdgeOffset;
            yield return Drive(edge - 0.2f, 20f, 0.5f);

            Assert.That(_track.SurfaceAt(_car.transform.position), Is.EqualTo(TrackSurface.Kerb));
            Assert.That(_grass.WheelsOnGrass, Is.EqualTo(0.5f), "Two of the four wheels are on the Grass.");
            Assert.That(_grass.Dust.particleCount, Is.GreaterThan(3));
            Assert.That(_grass.Blades.particleCount, Is.GreaterThan(3));

            // Fresh particles sit where they were thrown up: at the outer side.
            var particles = new ParticleSystem.Particle[_grass.Blades.main.maxParticles];
            int count = _grass.Blades.GetParticles(particles);
            for (int i = 0; i < count; i++)
            {
                if (particles[i].startLifetime - particles[i].remainingLifetime < 0.05f)
                {
                    float lateral = _track.Project(particles[i].position).LateralOffset;
                    Assert.That(lateral, Is.GreaterThan(edge - 0.1f), "A blade came from a wheel on the Kerb.");
                }
            }
        }

        [UnityTest]
        public IEnumerator TheGrassFliesMoreWithSpeedAndNotAtAllOnTheRoad()
        {
            yield return Load();
            float verge = _track.Shape.EdgeOffset + 1.5f;

            yield return Drive(0f, 30f, 0.5f);
            Assert.That(_grass.WheelsOnGrass, Is.Zero);
            Assert.That(Thrown, Is.Zero, "The Road must stay clean.");

            yield return Drive(verge, 0f, 0.5f);
            Assert.That(_grass.WheelsOnGrass, Is.EqualTo(1f));
            Assert.That(Thrown, Is.Zero, "A car standing on the Grass throws nothing up.");

            yield return Drive(verge, 8f, 0.6f);
            int slow = Thrown;
            Assert.That(slow, Is.GreaterThan(0));

            yield return Drive(verge, 28f, 0.6f);
            Assert.That(Thrown, Is.GreaterThan(slow * 2), "Speed must throw up more.");

            yield return Drive(0f, 30f, 1.2f);
            Assert.That(Thrown, Is.Zero, "The dust must settle once the car is back on the Road.");
        }

        [UnityTest]
        public IEnumerator TheRumblePlaysOnlyOnTheGrassAndFollowsTheMasterVolume(
            [Values(false, true)] bool opponent)
        {
            yield return Load(opponent);
            float verge = _track.Shape.EdgeOffset + 1.5f;
            AudioSource rumble = _audio.GrassSource;

            yield return Drive(0f, 25f, 0.4f);
            Assert.That(rumble.isPlaying, Is.False, "The Road must not rumble.");

            yield return Drive(verge, 25f, 0.6f);
            Assert.That(Thrown, Is.GreaterThan(0));
            Assert.That(rumble.isPlaying, Is.True);
            Assert.That(rumble.volume, Is.GreaterThan(0.15f));
            Assert.That(rumble.volume, Is.LessThan(0.5f), "The rumble must leave room for the engine.");
            Assert.That(rumble.ignoreListenerVolume, Is.False, "The master volume must turn it down.");
            Assert.That(rumble.ignoreListenerPause, Is.False, "Pausing must silence it.");
            Assert.That(rumble.spatialBlend, Is.EqualTo(opponent ? 1f : 0f));

            yield return Drive(0f, 25f, 1.5f);
            Assert.That(rumble.isPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator TheRumbleClipLoopsWithoutAClickOrClipping()
        {
            yield return Load();
            AudioClip clip = _audio.GrassSource.clip;
            var samples = new float[clip.samples];
            Assert.That(clip.GetData(samples, 0), Is.True);

            float peak = 0f;
            float sum = 0f;
            float power = 0f;
            float widestStep = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
                sum += samples[i];
                power += samples[i] * samples[i];
                widestStep = i > 0 ? Mathf.Max(widestStep, Mathf.Abs(samples[i] - samples[i - 1])) : 0f;
            }

            Assert.That(peak, Is.InRange(0.5f, 0.8f), "Loud enough to hear, with room before clipping.");
            Assert.That(Mathf.Sqrt(power / samples.Length), Is.InRange(0.08f, 0.4f));
            Assert.That(Mathf.Abs(sum / samples.Length), Is.LessThan(0.01f), "An offset clicks at every start and stop.");
            Assert.That(Mathf.Abs(samples[0] - samples[samples.Length - 1]), Is.LessThanOrEqualTo(widestStep),
                "The loop's seam must be no rougher than the rumble itself.");
            Assert.That(widestStep, Is.LessThan(0.1f), "A single jump in the clip is a click.");
        }
    }
}
