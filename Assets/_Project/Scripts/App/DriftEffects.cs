using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// The visual side of a slide: tyre smoke from the rear axle and two dark
    /// marks under the rear wheels. It reads the same <see cref="CarController"/>
    /// state the handling model already exposes, so it cannot disagree with the
    /// physics about whether the car is drifting. Only the player's car carries
    /// it; opponents do not deliberately slide.
    ///
    /// A reset or restart teleports the car, which would otherwise draw a mark
    /// across the map from the old position. A large single-frame jump clears
    /// the marks instead.
    /// </summary>
    public sealed class DriftEffects : MonoBehaviour
    {
        [SerializeField] private CarController _car;
        [SerializeField] private ParticleSystem _smoke;
        [SerializeField] private TrailRenderer _leftMark;
        [SerializeField] private TrailRenderer _rightMark;
        [SerializeField] private float _minimumSpeed = 6f;
        [SerializeField] private float _minimumSlipAngle = 10f;

        private const float TeleportDistance = 10f;

        private bool _sliding;
        private Vector3 _lastPosition;

        /// <summary>Whether the rear tyres are currently smoking and marking.</summary>
        public bool IsSliding => _sliding;

        /// <summary>Live smoke particles, for tests.</summary>
        public int SmokeParticles => _smoke != null ? _smoke.particleCount : 0;

        /// <summary>Whether either skid mark is emitting, for tests.</summary>
        public bool MarksEmitting =>
            (_leftMark != null && _leftMark.emitting) ||
            (_rightMark != null && _rightMark.emitting);

        /// <summary>Wires the effect when the scene is built from the editor.</summary>
        public void Configure(
            CarController car,
            ParticleSystem smoke,
            TrailRenderer leftMark,
            TrailRenderer rightMark)
        {
            _car = car;
            _smoke = smoke;
            _leftMark = leftMark;
            _rightMark = rightMark;
        }

        private void Awake()
        {
            if (_car == null)
            {
                _car = GetComponent<CarController>();
            }

            if (_smoke == null)
            {
                _smoke = GetComponentInChildren<ParticleSystem>();
            }

            ConfigureSmoke();
            ConfigureMark(_leftMark);
            ConfigureMark(_rightMark);
            _lastPosition = transform.position;
            SetSliding(false);
        }

        private void Update()
        {
            Vector3 position = transform.position;
            if ((position - _lastPosition).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                ClearMarks();
            }

            _lastPosition = position;

            if (_car == null)
            {
                return;
            }

            float speed = _car.SpeedMetresPerSecond;
            bool sliding = speed >= _minimumSpeed &&
                           (_car.IsDrifting ||
                            _car.IsRearLocked ||
                            Mathf.Abs(_car.SlipAngleDegrees) >= _minimumSlipAngle);
            SetSliding(sliding);
        }

        /// <summary>Clears both marks, for a restart or a reset to the track.</summary>
        public void ClearMarks()
        {
            _leftMark?.Clear();
            _rightMark?.Clear();
        }

        private void SetSliding(bool sliding)
        {
            if (sliding == _sliding)
            {
                return;
            }

            _sliding = sliding;

            if (_smoke != null)
            {
                if (sliding)
                {
                    _smoke.Play();
                }
                else
                {
                    _smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (_leftMark != null)
            {
                _leftMark.emitting = sliding;
            }

            if (_rightMark != null)
            {
                _rightMark.emitting = sliding;
            }
        }

        private void ConfigureSmoke()
        {
            if (_smoke == null)
            {
                return;
            }

            ParticleSystem.MainModule main = _smoke.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.35f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.9f, 0.9f, 0.87f, 0.46f);
            main.gravityModifier = -0.08f;
            main.maxParticles = 420;

            ParticleSystem.EmissionModule emission = _smoke.emission;
            emission.rateOverTime = 62f;

            ParticleSystem.ShapeModule shape = _smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.22f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.SizeOverLifetimeModule size = _smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.1f));

            ParticleSystem.ColorOverLifetimeModule color = _smoke.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.35f, 0.55f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.VelocityOverLifetimeModule velocity = _smoke.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        private static void ConfigureMark(TrailRenderer mark)
        {
            if (mark == null)
            {
                return;
            }

            mark.time = 3.5f;
            mark.minVertexDistance = 0.12f;
            mark.widthMultiplier = 0.26f;
            mark.autodestruct = false;
            mark.emitting = false;
            mark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mark.receiveShadows = false;
            mark.startColor = new Color(0.04f, 0.04f, 0.05f, 0.55f);
            mark.endColor = new Color(0.04f, 0.04f, 0.05f, 0f);
        }
    }
}
