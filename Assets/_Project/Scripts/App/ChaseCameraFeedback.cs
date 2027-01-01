using System;

namespace Unbounded.App
{
    /// <summary>
    /// The chase camera's reading of the car, isolated from Cinemachine so its
    /// feel can be tested without a scene. A drift rolls the lens into the slip
    /// angle, and speed widens the field of view; both are eased toward their
    /// target so a flickering slip sample cannot make the view jitter. Nitro
    /// opens the lens a little further and adds a rush that the rig turns into
    /// a faint tremor, and streaks and a blur at the screen's edges.
    ///
    /// The camera looks along the way the car travels, not the way its nose
    /// points, so a drift shows the car's side and swings it to the outside of the corner.
    ///
    /// The whole input is a slip angle, a speed, and whether Nitro is burning. Normal cornering stays
    /// below <see cref="Settings.LeanStartSlipAngle"/>, so the lean is exactly
    /// zero unless the car is drifting.
    /// </summary>
    public sealed class ChaseCameraFeedback
    {
        /// <summary>The chase camera's authored lens angle, shared with the scene builder.</summary>
        public const float DefaultFieldOfView = 54f;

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

            /// <summary>Degrees Nitro opens the lens on top of the speed's share.</summary>
            public float NitroFieldOfViewGain;

            /// <summary>Time constant for the Nitro rush to build.</summary>
            public float NitroAttack;

            /// <summary>Time constant for the Nitro rush to fade once the burst ends.</summary>
            public float NitroRelease;

            /// <summary>Speed above which the car's own speed starts to rush, without Nitro.</summary>
            public float RushStartSpeed;

            /// <summary>Speed at which the car's own speed rushes the most.</summary>
            public float RushFullSpeed;

            /// <summary>The most rush speed alone gives, where Nitro gives one.</summary>
            public float SpeedRush;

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

            /// <summary>The most the view turns away from the nose, towards the travel.</summary>
            public float MaxViewAngle;

            /// <summary>Forward speeds between which the view goes over from the nose to the travel.</summary>
            public float ViewStartSpeed;
            public float ViewFullSpeed;

            /// <summary>Time constant for the view to follow the travel.</summary>
            public float ViewDamping;

            /// <summary>Metres towards the inside of the corner the lens aims for each degree of slip.</summary>
            public float InsideAimPerDegree;

            /// <summary>Time constant for that aim, slower than the view so the car is seen to swing out.</summary>
            public float InsideAimDamping;

            public static Settings Default => new Settings
            {
                BaseFieldOfView = DefaultFieldOfView,
                SpeedFieldOfViewGain = 9f,
                FieldOfViewFullSpeed = 60f,
                FieldOfViewDamping = 0.25f,
                NitroFieldOfViewGain = 5f,
                NitroAttack = 0.22f,
                NitroRelease = 0.45f,
                RushStartSpeed = 38f,
                RushFullSpeed = 60f,
                SpeedRush = 0.3f,
                LeanStartSlipAngle = 12f,
                LeanFullSlipAngle = 22f,
                LeanMinSpeed = 10f,
                MaxLeanAngle = 5f,
                LeanDamping = 0.12f,
                MaxViewAngle = 38f,
                ViewStartSpeed = 3f,
                ViewFullSpeed = 8f,
                ViewDamping = 0.06f,
                InsideAimPerDegree = 0.035f,
                InsideAimDamping = 0.2f
            };
        }

        private readonly Settings _settings;
        private float _leanAngle;
        private float _speedFieldOfView;
        private float _nitro;
        private float _speedRush;
        private float _viewAngle;
        private float _insideAim;

        public ChaseCameraFeedback(Settings settings)
        {
            _settings = settings;
            _speedFieldOfView = settings.BaseFieldOfView;
        }

        /// <summary>Roll of the lens into the drift, in degrees. Positive follows a positive slip.</summary>
        public float LeanAngle => _leanAngle;

        /// <summary>Degrees the view is turned from the nose towards the travel. Positive is to the right.</summary>
        public float ViewAngle => _viewAngle;

        /// <summary>Metres to the right of the car the lens aims at, which puts the car to the left.</summary>
        public float InsideAim => _insideAim;

        /// <summary>Current lens angle, in degrees.</summary>
        public float FieldOfView => _speedFieldOfView + _settings.NitroFieldOfViewGain * _nitro;

        /// <summary>How far the Nitro rush has built, from zero to one.</summary>
        public float NitroRush => _nitro;

        /// <summary>
        /// How fast the picture should feel, from zero to one. Full speed alone
        /// gives a little of it, and Nitro gives all of it.
        /// </summary>
        public float Rush => Math.Max(_nitro, _speedRush);

        /// <summary>
        /// Advances the camera feedback by one frame. <paramref name="speed"/> is
        /// the magnitude of the car's velocity, so reverse widens the lens too.
        /// </summary>
        public void Step(float slipAngleDegrees, float speed, float deltaTime, bool boosting = false)
        {
            float dt = Math.Max(0f, deltaTime);

            float speed01 = Clamp01(speed / Math.Max(0.01f, _settings.FieldOfViewFullSpeed));
            float fieldOfViewTarget =
                _settings.BaseFieldOfView + _settings.SpeedFieldOfViewGain * speed01;
            _speedFieldOfView = Ease(_speedFieldOfView, fieldOfViewTarget, _settings.FieldOfViewDamping, dt);

            _nitro = Ease(_nitro, boosting ? 1f : 0f, boosting ? _settings.NitroAttack : _settings.NitroRelease, dt);
            float rushSpan = Math.Max(0.01f, _settings.RushFullSpeed - _settings.RushStartSpeed);
            _speedRush = Ease(_speedRush, _settings.SpeedRush * Clamp01((speed - _settings.RushStartSpeed) / rushSpan),
                _settings.FieldOfViewDamping, dt);

            float direction = slipAngleDegrees < 0f ? -1f : 1f;
            float leanTarget = direction * DriftAmount(slipAngleDegrees, speed) * _settings.MaxLeanAngle;
            _leanAngle = Ease(_leanAngle, leanTarget, _settings.LeanDamping, dt);
        }

        /// <summary>
        /// Advances where the camera looks by one frame. <paramref name="forwardSpeed"/>
        /// is along the nose, so a car that reverses or has been stopped is seen from behind.
        /// <paramref name="noseTurnDegrees"/> is how far the nose has turned since the
        /// last frame. The view does not turn with it, so a nose that swings in or out
        /// of a drift swings in front of a steady camera.
        /// </summary>
        public void StepView(float slipAngleDegrees, float forwardSpeed, float noseTurnDegrees, float deltaTime)
        {
            float dt = Math.Max(0f, deltaTime);
            float span = Math.Max(0.01f, _settings.ViewFullSpeed - _settings.ViewStartSpeed);
            float target = Clamp01((forwardSpeed - _settings.ViewStartSpeed) / span) *
                           Math.Max(-_settings.MaxViewAngle, Math.Min(_settings.MaxViewAngle, slipAngleDegrees));

            float held = Math.Max(-_settings.MaxViewAngle,
                Math.Min(_settings.MaxViewAngle, _viewAngle - noseTurnDegrees));

            _viewAngle = Ease(held, target, _settings.ViewDamping, dt);
            _insideAim = Ease(_insideAim, -target * _settings.InsideAimPerDegree, _settings.InsideAimDamping, dt);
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
