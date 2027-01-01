using System;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// The drift itself: when it starts and ends, how hard it turns the car's
    /// travel, and the angle it holds the nose at. It is an assisted slide. The
    /// angle is steered towards a target and never runs away, so a mistake costs
    /// speed or a wide exit, not a spin.
    ///
    /// A drift starts when the driver asks for one while turning. It lasts while
    /// the steering is held that way, runs wide while it is let go for a moment,
    /// and ends when it stays let go or is turned the other way. Ending takes a
    /// few tenths of a second more, in which the nose swings back to the travel
    /// and the tyres take over again.
    /// </summary>
    internal sealed class DriftControl
    {
        private const float DegreesToRadians = MathF.PI / 180f;

        /// <summary>Steering that counts as turning, as a share of full lock.</summary>
        private const float StartSteer = 0.5f;

        /// <summary>Steering below which the driver has let go.</summary>
        private const float HoldSteer = 0.2f;

        /// <summary>Seconds of turning before a drift may start, so a correction under braking is not one.</summary>
        private const float TurnSeconds = 0.1f;

        /// <summary>Seconds an ask is remembered, so the tap may come just before the steering.</summary>
        private const float AskSeconds = 0.2f;

        /// <summary>How fast the angle closes on its target, per second: into a drift, and out of it.</summary>
        private const float SwingRate = 4.5f;
        private const float StraightenRate = 9f;

        /// <summary>How fast the yaw rate closes on what the angle needs, per second.</summary>
        private const float YawResponse = 14f;

        /// <summary>Angle at which the tyres take over again, in degrees.</summary>
        private const float HandOverAngle = 4f;

        /// <summary>How fast the nose may still be swinging then, in radians per second.</summary>
        private const float HandOverSwing = 0.35f;

        /// <summary>The longest the nose may take to come back.</summary>
        private const float LongestEnding = 0.8f;

        private readonly HandlingConfig _config;
        private float _turning;
        private int _turningWay;
        private float _ask;
        private float _released;
        private float _ending;
        private float _steer;
        private bool _tight;
        private float _swing;

        public DriftControl(HandlingConfig config)
        {
            _config = config;
        }

        /// <summary>The way the drift turns: 1 is right, -1 is left.</summary>
        public int Direction { get; private set; }

        /// <summary>Whether the driver holds the drift.</summary>
        public bool IsHeld { get; private set; }

        /// <summary>Whether the drift moves the car: while it is held, and while it ends.</summary>
        public bool IsActive => IsHeld || _ending > 0f;

        /// <summary>Starts, holds or ends the drift for one fixed step.</summary>
        public void Update(VehicleMotion motion, HandlingInput input, float slipDegrees, float dt)
        {
            _steer = MathF.Max(-1f, MathF.Min(1f, input.Steer));
            _tight = input.Brake > StartSteer || input.Handbrake;
            _ask = input.Drift || input.Handbrake ? AskSeconds : MathF.Max(0f, _ask - dt);

            int way = MathF.Abs(_steer) >= StartSteer ? MathF.Sign(_steer) : 0;
            _turning = way != 0 && way == _turningWay ? _turning + dt : 0f;
            _turningWay = way;

            float speed = motion.ForwardSpeed;
            if (IsHeld)
            {
                float along = _steer * Direction;
                _released = along < HoldSteer ? _released + dt : 0f;
                if (_released >= _config.DriftReleaseSeconds || along <= -HoldSteer || speed < _config.DriftEndSpeed)
                {
                    IsHeld = false;
                    _ending = LongestEnding;
                }
            }
            else if (_ending > 0f)
            {
                _ending = (MathF.Abs(slipDegrees) <= HandOverAngle && MathF.Abs(_swing) <= HandOverSwing) ||
                          speed < _config.DriftEndSpeed
                    ? 0f
                    : MathF.Max(0f, _ending - dt);
            }

            if (!IsHeld && way != 0 && _ask > 0f && _turning >= TurnSeconds && speed >= _config.DriftMinSpeed)
            {
                IsHeld = true;
                Direction = way;
                _released = 0f;
                _ending = 0f;
                _ask = 0f;
            }
        }

        /// <summary>Newtons across the travel, positive to the right.</summary>
        public float TurnForce(float speed)
        {
            float force = _config.DriftTurnForce;
            float most = _config.DriftMaxTurnRate * speed * _config.Mass;
            if (!IsHeld)
            {
                // Ending, the car already turns as gripping tyres would.
                float grip = _config.FrontLateralGrip + _config.RearLateralGrip;
                return _steer * MathF.Min(grip * _config.HighSpeedGrip, most);
            }

            float share = _config.DriftWideShare + (1f - _config.DriftWideShare) * Held;
            if (_tight)
            {
                share *= _config.DriftTightShare;
            }

            return Direction * MathF.Min(force * share, most);
        }

        /// <summary>Newtons the drift itself takes off the speed.</summary>
        public float Drag(float speed, float brake, bool handbrake)
        {
            float braking = MathF.Max(brake, handbrake ? 1f : 0f) * _config.DriftBrakeForce;
            return MathF.Abs(TurnForce(speed)) * _config.DriftScrub + braking;
        }

        /// <summary>The turn that brings the nose to its angle while the travel turns at a given rate.</summary>
        public float YawAcceleration(VehicleMotion motion, float travelTurnRate)
        {
            _swing = motion.YawRate - travelTurnRate;
            float slip = MathF.Atan2(motion.LateralSpeed, MathF.Max(0.1f, motion.ForwardSpeed));
            float nose = -slip;
            float wanted = IsHeld ? Direction * Angle * DegreesToRadians : 0f;
            float rate = travelTurnRate + (wanted - nose) * (IsHeld ? SwingRate : StraightenRate);
            float acceleration = (rate - motion.YawRate) * YawResponse;
            return MathF.Max(-_config.MaxYawAcceleration, MathF.Min(_config.MaxYawAcceleration, acceleration));
        }

        private float Angle => _tight
            ? _config.DriftTightAngle
            : _config.DriftWideAngle + (_config.DriftAngle - _config.DriftWideAngle) * Held;

        /// <summary>How firmly the steering holds the drift, from 0 to 1.</summary>
        private float Held => MathF.Max(0f, MathF.Min(1f, _steer * Direction));
    }
}
