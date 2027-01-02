using System.Collections.Generic;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// What a car's wheels throw up while they are on the Grass: dust that hangs
    /// for a moment and torn blades that fall back. Every wheel is judged by
    /// itself, with the Track's own rule for where the Grass starts, so two
    /// wheels over the Kerb kick up dirt on that side only. The car's grip is
    /// still decided by <see cref="CarSurfaceAdapter"/> from the middle of the
    /// car, and nothing here changes it.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public sealed class GrassEffects : MonoBehaviour
    {
        /// <summary>Below this speed a wheel presses the Grass down without tearing it.</summary>
        public const float MinSpeed = 1.5f;

        /// <summary>The speed at which the wheels throw up the most.</summary>
        public const float FullSpeed = 28f;

        /// <summary>The furthest a wheel can be from the middle of the car, in metres.</summary>
        private const float WheelReach = 2.5f;

        private const float DustPerSecond = 34f;
        private const float BladesPerSecond = 60f;

        // A long frame must not become a wall of dust.
        private const int MaxPerWheelPerFrame = 3;

        [SerializeField] private Rigidbody _body;
        [SerializeField] private TrackRoot _track;
        [SerializeField] private Transform[] _wheels = new Transform[0];
        [SerializeField] private ParticleSystem _dust;
        [SerializeField] private ParticleSystem _blades;
        [SerializeField] private Color _dustLight = new Color(0.8f, 0.66f, 0.44f, 0.8f);
        [SerializeField] private Color _dustDark = new Color(0.66f, 0.55f, 0.34f, 0.65f);
        [SerializeField] private Color _bladesDark = new Color(0.16f, 0.24f, 0.05f, 1f);
        [SerializeField] private Color _bladesLight = new Color(0.42f, 0.5f, 0.14f, 1f);

        private float[] _dustOwed;
        private float[] _bladesOwed;
        private bool[] _onGrass;

        /// <summary>The share of the car's wheels on the Grass, from 0 to 1.</summary>
        public float WheelsOnGrass { get; private set; }

        /// <summary>The dust thrown up by all of the car's wheels.</summary>
        public ParticleSystem Dust => _dust;

        /// <summary>The torn blades thrown up by all of the car's wheels.</summary>
        public ParticleSystem Blades => _blades;

        /// <summary>Whether one wheel is on the Grass.</summary>
        public bool IsWheelOnGrass(int wheel) => _onGrass[wheel];

        /// <summary>How much a wheel throws up at a speed, from 0 to 1.</summary>
        public static float Strength(float speed) => Mathf.InverseLerp(MinSpeed, FullSpeed, speed);

        /// <summary>Wires the effect when the scene is built from the editor.</summary>
        public void Configure(
            Rigidbody body, TrackRoot track, Transform[] wheels, ParticleSystem dust, ParticleSystem blades)
        {
            _body = body;
            _track = track;
            _wheels = wheels;
            _dust = dust;
            _blades = blades;
        }

        /// <summary>What lies beside the Road is not grass everywhere: it may be snow or sand.</summary>
        public void ConfigureColours(Color dustLight, Color dustDark, Color bladesDark, Color bladesLight)
        {
            _dustLight = dustLight;
            _dustDark = dustDark;
            _bladesDark = bladesDark;
            _bladesLight = bladesLight;
        }

        /// <summary>Follows the wheels of another body with as many of them.</summary>
        public void SetWheels(IReadOnlyList<WheelVisuals.Wheel> wheels)
        {
            for (int i = 0; i < _wheels.Length; i++)
            {
                _wheels[i] = wheels[i].SteerPivot;
            }
        }

        private void Awake()
        {
            _dustOwed = new float[_wheels.Length];
            _bladesOwed = new float[_wheels.Length];
            _onGrass = new bool[_wheels.Length];
            ConfigureDust();
            ConfigureBlades();
        }

        private void Update()
        {
            if (_body == null || _track == null || _track.Path == null || Time.deltaTime <= 0f)
            {
                return;
            }

            FindWheelsOnGrass();
            if (WheelsOnGrass <= 0f)
            {
                return;
            }

            Vector3 velocity = _body.linearVelocity;
            float strength = Strength(velocity.magnitude);
            for (int i = 0; i < _wheels.Length; i++)
            {
                if (_onGrass[i])
                {
                    Throw(i, velocity, strength);
                }
            }
        }

        /// <summary>
        /// Places the wheels across the Track from one projection of the car.
        /// Most of the time the car is well inside the Kerbs and that is all.
        /// </summary>
        private void FindWheelsOnGrass()
        {
            TrackProjection car = _track.Project(transform.position);
            bool near = Mathf.Abs(car.LateralOffset) + WheelReach > _track.Shape.EdgeOffset;
            Vector3 across = near ? _track.SamplePose(car.Distance).rotation * Vector3.right : Vector3.zero;

            int count = 0;
            for (int i = 0; i < _wheels.Length; i++)
            {
                float lateral = car.LateralOffset + Vector3.Dot(_wheels[i].position - transform.position, across);
                _onGrass[i] = near &&
                    TrackSurfaceClassifier.Classify(lateral, _track.Shape) == TrackSurface.Grass;
                count += _onGrass[i] ? 1 : 0;
            }

            WheelsOnGrass = _wheels.Length > 0 ? (float)count / _wheels.Length : 0f;
        }

        private void Throw(int wheel, Vector3 velocity, float strength)
        {
            Vector3 contact = _wheels[wheel].position;
            contact.y = transform.position.y + 0.06f;

            for (int i = Due(ref _dustOwed[wheel], DustPerSecond * strength); i > 0; i--)
            {
                // Dust is dragged along by the car at first, so it trails the
                // wheel instead of jumping back into the lens.
                Emit(_dust, contact, velocity, velocity * Random.Range(0.25f, 0.5f) +
                    new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.4f), Random.Range(-0.8f, 0.8f)));
            }

            for (int i = Due(ref _bladesOwed[wheel], BladesPerSecond * strength); i > 0; i--)
            {
                float kick = Mathf.Lerp(1.8f, 4.6f, strength);
                Emit(_blades, contact, velocity, velocity * Random.Range(0.45f, 0.8f) +
                    new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(0.4f, 1f) * kick, Random.Range(-1.3f, 1.3f)));
            }
        }

        private static int Due(ref float owed, float perSecond)
        {
            owed = Mathf.Min(owed + perSecond * Time.deltaTime, MaxPerWheelPerFrame);
            int due = (int)owed;
            owed -= due;
            return due;
        }

        private static void Emit(ParticleSystem system, Vector3 contact, Vector3 travel, Vector3 velocity)
        {
            // Spread along the ground covered this frame, so a fast car leaves
            // a line rather than one clump per frame.
            var particle = new ParticleSystem.EmitParams
            {
                position = contact - travel * (Random.value * Time.deltaTime),
                velocity = velocity
            };
            system.Emit(particle, 1);
        }

        private void ConfigureDust()
        {
            ParticleSystem.MainModule main = Prepare(_dust, 170);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(_dustLight, _dustDark);
            main.gravityModifier = 0.02f;

            ParticleSystem.SizeOverLifetimeModule size = _dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.9f));

            ParticleSystem.LimitVelocityOverLifetimeModule drag = _dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 1000f;
            drag.dampen = 0f;
            drag.drag = 2.5f;

            FadeOut(_dust, 0.15f);
        }

        private void ConfigureBlades()
        {
            ParticleSystem.MainModule main = Prepare(_blades, 260);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
            main.startColor = new ParticleSystem.MinMaxGradient(_bladesDark, _bladesLight);
            main.gravityModifier = 1.1f;

            ParticleSystem.RotationOverLifetimeModule spin = _blades.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

            FadeOut(_blades, 0.75f);
        }

        /// <summary>The settings both systems share; particles come only from <see cref="Emit"/>.</summary>
        private static ParticleSystem.MainModule Prepare(ParticleSystem system, int maxParticles)
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = maxParticles;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            return main;
        }

        private static void FadeOut(ParticleSystem system, float from)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, from), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }
    }
}
