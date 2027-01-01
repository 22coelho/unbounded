using Unbounded.UI;
using Unbounded.Vehicle;
using Unity.Cinemachine;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Feeds the car's slip angle and speed into <see cref="ChaseCameraFeedback"/>
    /// and applies the result at the end of the Cinemachine pipeline: a roll
    /// into a drift, a wider lens with speed, and the rush of Nitro: a wider
    /// lens still, a faint tremor, and streaks and a blur at the screen's edges. It
    /// also turns the point the camera follows towards the car's travel. The camera
    /// reads the car directly, so no handling detail has to leave the Vehicle assembly.
    ///
    /// This is a Cinemachine extension rather than a late transform tweak: the
    /// roll is part of the final camera state, so the brain and any blend see
    /// it and nothing fights over the camera's rotation after the update.
    /// </summary>
    [AddComponentMenu("Unbounded/Chase Camera Feedback")]
    public sealed class ChaseCameraFeedbackRig : CinemachineExtension
    {
        [SerializeField] private ChaseCameraFeedback.Settings _settings = ChaseCameraFeedback.Settings.Default;
        [SerializeField] private CameraShake.Settings _shakeSettings = CameraShake.Settings.Default;
        [SerializeField] private CarController _car;
        [SerializeField] private SpeedStreaks _streaks;
        [SerializeField] private Transform _view;

        private ChaseCameraFeedback _feedback;
        private CameraShake _shake;
        private Rigidbody _body;
        private LapProgressTracker _placement;
        private CinemachineRotationComposer _aim;
        private float? _nose;

        /// <summary>The roll currently applied to the lens, for tests and tuning.</summary>
        public float LeanAngle => _feedback?.LeanAngle ?? 0f;

        /// <summary>How fast the picture feels, from zero to one, for tests and tuning.</summary>
        public float Rush => _feedback?.Rush ?? 0f;

        /// <summary>The impact shake's current amplitude, for tests and tuning.</summary>
        public float ShakeAmplitude => _shake?.Amplitude ?? 0f;

        /// <summary>Adds an impact shake, where one is a full-strength hit.</summary>
        public void AddShake(float strength)
        {
            EnsureShake();
            _shake.Impulse(strength);
        }

        /// <summary>Maps a collision's closing speed onto an impact shake.</summary>
        public float ShakeForClosingSpeed(float metresPerSecond)
        {
            EnsureShake();
            return _shake.StrengthForClosingSpeed(metresPerSecond);
        }

        private void EnsureShake()
        {
            if (_shake == null)
            {
                _shake = new CameraShake(_shakeSettings);
            }
        }

        /// <summary>Wires the streaks that show the rush.</summary>
        public void ConfigureStreaks(SpeedStreaks streaks)
        {
            _streaks = streaks;
        }

        /// <summary>
        /// Wires the point on the car that the camera follows. The rig turns it, so
        /// the camera keeps its distance and its way round obstacles as it swings.
        /// </summary>
        public void ConfigureView(Transform view)
        {
            _view = view;
        }

        /// <summary>Wires the player car whose slip and speed the camera reads.</summary>
        public void Configure(CarController car)
        {
            _car = car;
            _body = car != null ? car.GetComponent<Rigidbody>() : null;

            // The camera counts a drift exactly when the car does. Seeding the
            // thresholds from the car's own config stops the two definitions
            // drifting apart if the handling is retuned.
            if (car != null)
            {
                _settings.LeanStartSlipAngle = car.Config.DriftSlipAngle;
                _settings.LeanMinSpeed = car.Config.DriftMinSpeed;
            }

            _feedback = new ChaseCameraFeedback(_settings);
            _shake = new CameraShake(_shakeSettings);
        }

        protected override void Awake()
        {
            base.Awake();
            TryGetComponent(out _aim);
            Configure(_car);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (_car != null && _car.TryGetComponent(out _placement))
            {
                _placement.CarPlaced += Cut;
            }
        }

        private void OnDisable()
        {
            if (_placement != null)
            {
                _placement.CarPlaced -= Cut;
                _placement = null;
            }

            EdgeBlurFeature.Intensity = 0f;
        }

        private void Update()
        {
            if (_car == null || _body == null || _feedback == null)
            {
                return;
            }

            float nose = _car.transform.eulerAngles.y;
            float turned = Mathf.DeltaAngle(_nose ?? nose, nose);
            _nose = nose;

            _feedback.StepView(
                _car.SlipAngleDegrees,
                Vector3.Dot(_body.linearVelocity, _car.transform.forward),
                turned,
                Time.deltaTime);
            ApplyView();
        }

        private void ApplyView()
        {
            if (_view != null)
            {
                _view.localRotation = Quaternion.Euler(0f, _feedback.ViewAngle, 0f);
            }

            if (_aim != null)
            {
                _aim.TargetOffset.x = _feedback.InsideAim;
            }
        }

        /// <summary>
        /// Drops everything the camera carries from earlier frames: the damped
        /// follow and aim, the lean, the wide lens, the rush, and the shake. The next
        /// frame shows the settled view of a car that was moved, not driven.
        /// </summary>
        public void Cut()
        {
            _feedback = new ChaseCameraFeedback(_settings);
            _shake = new CameraShake(_shakeSettings);
            _nose = null;
            ApplyView();
            ComponentOwner.PreviousStateIsValid = false;
        }

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage,
            ref CameraState state,
            float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize)
            {
                return;
            }

            if (_body == null && _car != null)
            {
                _body = _car.GetComponent<Rigidbody>();
            }

            if (_feedback == null)
            {
                _feedback = new ChaseCameraFeedback(_settings);
            }

            EnsureShake();

            float speed = _body != null ? _body.linearVelocity.magnitude : 0f;
            _feedback.Step(_car != null ? _car.SlipAngleDegrees : 0f, speed, deltaTime,
                _car != null && _car.IsBoosting);

            state.Lens.Dutch = _feedback.LeanAngle;
            state.Lens.FieldOfView = _feedback.FieldOfView;

            if (_streaks != null)
            {
                _streaks.Intensity = _feedback.Rush;
            }

            EdgeBlurFeature.Intensity = _feedback.NitroRush;
            _shake.Tremor = _feedback.Rush;
            _shake.Step(deltaTime);
            state.PositionCorrection += _shake.PositionOffset;
            state.OrientationCorrection = Quaternion.Euler(_shake.AngleOffset) * state.OrientationCorrection;
        }
    }
}
