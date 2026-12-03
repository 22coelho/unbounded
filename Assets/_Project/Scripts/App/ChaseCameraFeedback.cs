using System;

namespace Unbounded.App
{
    /// <summary>
    /// The chase camera's reading of the car, isolated from Cinemachine so its
    /// feel can be tested without a scene. A drift rolls the lens into the slip
    /// angle, and speed widens the field of view; both are eased toward their
    /// target so a flickering slip sample cannot make the view jitter.
    ///
    /// The whole input is a slip angle and a speed. Normal cornering stays
    /// below <see cref="Settings.LeanStartSlipAngle"/>, so the lean is exactly
    /// zero unless the car is drifting.
    /// </summary>
    public sealed class ChaseCameraFeedback
    {
        /// <summary>The chase camera's authored lens angle, shared with the scene builder.</summary>
        public const float DefaultFieldOfView = 62f;

        /// <summary>
        /// Tuning for the camera feedback. Speeds are metres per second,
        /// angles are degrees, and times are seconds.
        /// </summary>
        [Serializable]
        public struct Settings
        {
            /// <summary>Lens angle when the car is at rest.</summary>
            public float BaseFieldOfView;

            /// <summary>Degrees the lens opens at <see cref="FieldOfViewFullSpeed"/>.</summary>
            public float SpeedFieldOfViewGain;

            /// <summary>Speed at which the lens reaches its widest.</summary>
            public float FieldOfViewFullSpeed;

            /// <summary>Time constant for the field of view to follow speed.</summary>
            public float FieldOfViewDamping;

            /// <summary>
            /// Slip angle below which the camera stays level. Defaults to the
            /// shipped drift threshold; the rig seeds it from the car's config.
            /// </summary>
            public float LeanStartSlipAngle;

            /// <summary>Slip angle at which the lean reaches <see cref="MaxLeanAngle"/>.</summary>
            public float LeanFullSlipAngle;

            /// <summary>
            /// Speed below which a slip angle never leans the camera. Defaults to
            /// the shipped drift minimum; the rig seeds it from the car's config.
            /// </summary>
            public float LeanMinSpeed;

            /// <summary>Degrees the camera rolls into a full drift.</summary>
            public float MaxLeanAngle;

            /// <summary>Time constant for the lean to follow the slip angle.</summary>
            public float LeanDamping;

            public static Settings Default => new Settings
            {
                BaseFieldOfView = DefaultFieldOfView,
                SpeedFieldOfViewGain = 14f,
                FieldOfViewFullSpeed = 60f,
                FieldOfViewDamping = 0.25f,
                LeanStartSlipAngle = 12f,
                LeanFullSlipAngle = 22f,
                LeanMinSpeed = 10f,
                MaxLeanAngle = 6f,
                LeanDamping = 0.12f
            };
        }

        private readonly Settings _settings;
        private float _leanAngle;
        private float _fieldOfView;

        public ChaseCameraFeedback(Settings settings)
        {
            _settings = settings;
            _fieldOfView = settings.BaseFieldOfView;
        }

        /// <summary>Roll of the lens into the drift, in degrees. Positive follows a positive slip.</summary>
        public float LeanAngle => _leanAngle;

        /// <summary>Current lens angle, in degrees.</summary>
        public float FieldOfView => _fieldOfView;

        /// <summary>
        /// Advances the camera feedback by one frame. <paramref name="speed"/> is
        /// the magnitude of the car's velocity, so reverse widens the lens too.
        /// </summary>
        public void Step(float slipAngleDegrees, float speed, float deltaTime)
        {
            float dt = Math.Max(0f, deltaTime);

            float speed01 = Clamp01(speed / Math.Max(0.01f, _settings.FieldOfViewFullSpeed));
            float fieldOfViewTarget =
                _settings.BaseFieldOfView + _settings.SpeedFieldOfViewGain * speed01;
            _fieldOfView = Ease(_fieldOfView, fieldOfViewTarget, _settings.FieldOfViewDamping, dt);

            float direction = slipAngleDegrees < 0f ? -1f : 1f;
            float leanTarget = direction * DriftAmount(slipAngleDegrees, speed) * _settings.MaxLeanAngle;
            _leanAngle = Ease(_leanAngle, leanTarget, _settings.LeanDamping, dt);
        }

        /// <summary>
        /// How far into the drift the camera should lean, from zero at the start
        /// angle to one at the full angle. A drift needs speed as well as slip,
        /// so the car cannot lean the camera while it is nearly stopped.
        /// </summary>
        private float DriftAmount(float slipAngleDegrees, float speed)
        {
            if (speed < _settings.LeanMinSpeed)
            {
                return 0f;
            }

            float span = Math.Max(0.01f, _settings.LeanFullSlipAngle - _settings.LeanStartSlipAngle);
            return Clamp01((Math.Abs(slipAngleDegrees) - _settings.LeanStartSlipAngle) / span);
        }

        /// <summary>Frame-rate independent ease toward a target, so damping does not change with FPS.</summary>
        private static float Ease(float current, float target, float seconds, float deltaTime)
        {
            if (seconds <= 0.0001f || deltaTime <= 0f)
            {
                return seconds <= 0.0001f ? target : current;
            }

            float blend = 1f - (float)Math.Exp(-deltaTime / seconds);
            return current + (target - current) * blend;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);
    }
}
