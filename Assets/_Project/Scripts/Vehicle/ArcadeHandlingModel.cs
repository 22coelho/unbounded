using System;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// The pure handling model. It owns the engine, brake, grip, and yaw
    /// response curves; the MonoBehaviour adapter owns the Rigidbody and
    /// applies the forces this model produces on a fixed timestep.
    ///
    /// Two axles, not one: each axle turns its slip angle into lateral force,
    /// and the car's yaw is the moment of those two forces. Steering enters
    /// only the front axle's slip angle, which is why counter-steer works. Grip
    /// is one budget per axle shared by turning and braking, so a brake tap can
    /// lock the rear and a handbrake is just enough rear brake to do it on
    /// purpose. Drift is not a phase: it is the slip angle getting large while
    /// the rear loses grip, and it ends when the grip returns.
    /// </summary>
    public sealed class ArcadeHandlingModel
    {
        private const float Rad2Deg = 180f / MathF.PI;
        private const float Deg2Rad = MathF.PI / 180f;

        /// <summary>The steepest slip angle a single axle is asked about, in radians.</summary>
        private const float MaxAxleSlip = 1.4f;

        /// <summary>
        /// The least a gripping rear keeps under drive, as a multiple of the
        /// front's lateral grip. Above one, the front always lets go first.
        /// </summary>
        private const float DrivenRearGripMargin = 1.1f;

        /// <summary>
        /// Rear slip at which drive takes its full share of the rear's grip, as
        /// a multiple of the drift slip angle. The share starts at one.
        /// </summary>
        private const float FullSlideSlipRatio = 1.5f;

        /// <summary>
        /// Rear slip at which a slide is over, as a multiple of the drift slip
        /// angle. Well below one, so a slide near the angle does not flicker.
        /// </summary>
        private const float SlideEndSlipRatio = 0.5f;

        private readonly HandlingConfig _config;
        private float _steeringAngle;
        private float _nitroCharge = 1f;
        private float _nitroRechargeDelay;
        private bool _nitroLockedOut;
        private float _frontLockBlend;
        private float _rearLockBlend;
        private bool _frontLocked;
        private bool _rearLocked;
        private float _lastSpeed;

        public ArcadeHandlingModel(HandlingConfig config)
        {
            _config = config;
        }

        public HandlingConfig Config => _config;

        public float SteeringAngleDegrees => _steeringAngle;

        /// <summary>Nitro left in the tank, from 0 to 1.</summary>
        public float NitroCharge => _nitroCharge;

        /// <summary>Whether Nitro is being spent this step.</summary>
        public bool IsNitroActive { get; private set; }

        /// <summary>Whether the tank ran dry and must recharge before Nitro fires again.</summary>
        public bool IsNitroLockedOut => _nitroLockedOut;

        /// <summary>Angle between the car's heading and its travel, in degrees. Positive points right.</summary>
        public float SlipAngleDegrees { get; private set; }

        /// <summary>
        /// Whether the car is drifting: enough slip, at enough speed. This is
        /// the only definition of a drift in the model; there is no state that
        /// can disagree with it.
        /// </summary>
        public bool IsDrifting =>
            MathF.Abs(SlipAngleDegrees) >= _config.DriftSlipAngle && _lastSpeed >= _config.DriftMinSpeed;

        /// <summary>Whether the front axle is locked, so it is sliding rather than steering.</summary>
        public bool IsFrontLocked => _frontLocked;

        /// <summary>Whether the rear axle is locked, so the car is rotating rather than gripping.</summary>
        public bool IsRearLocked => _rearLocked;

        /// <summary>
        /// Whether the rear tyres are sliding over the ground, for smoke, marks,
        /// and anything else that shows it. A slide begins with a drift, a rear
        /// lock, or the rear tyre's own slip passing the drift slip angle, and
        /// lasts until that slip has halved. Slip at the body alone is not a slide:
        /// a slow full-lock turn is 14 degrees of it on gripping tyres.
        /// </summary>
        public bool IsRearSliding { get; private set; }

        /// <summary>
        /// Share of the grip budget that turning asked for in the last step, at
        /// the axle that used the most. At 1 nothing is left for braking.
        /// </summary>
        public float CorneringGripUse { get; private set; }

        /// <summary>Fills the tank and clears any lockout, for a fresh Race or a car returned to the Grid.</summary>
        public void ResetNitro()
        {
            _nitroCharge = 1f;
            _nitroRechargeDelay = 0f;
            _nitroLockedOut = false;
            IsNitroActive = false;
        }

        public HandlingForces Step(VehicleMotion motion, HandlingInput input, float deltaTime) =>
            Step(motion, input, HandlingSurface.Road, deltaTime);

        public HandlingForces Step(
            VehicleMotion motion,
            HandlingInput input,
            HandlingSurface surface,
            float deltaTime)
        {
            float dt = MathF.Max(deltaTime, 0.0001f);
            float throttle = Clamp01(input.Throttle);
            float brake = Clamp01(input.Brake);
            float steer = Clamp(input.Steer, -1f, 1f);

            UpdateSteering(steer, input.SteeringRateScale, dt);
            UpdateNitro(input.Nitro, dt);

            float forwardSpeed = motion.ForwardSpeed;
            float speed = MathF.Abs(forwardSpeed);
            _lastSpeed = MathF.Sqrt(
                forwardSpeed * forwardSpeed + motion.LateralSpeed * motion.LateralSpeed);
            float speed01 = Clamp01(speed / _config.GripFadeSpeed);
            float grip = Lerp(1f, _config.HighSpeedGrip, speed01) * surface.LateralGripMultiplier;

            // The slip angle is measured, not commanded: it is what the body is
            // actually doing, so the camera and the tests read the same number.
            float slipDegrees = _lastSpeed > _config.GripEngageSpeed
                ? MathF.Atan2(motion.LateralSpeed, speed) * Rad2Deg
                : 0f;
            SlipAngleDegrees = slipDegrees;

            // What the wheels are being asked for, split by axle. Positive is
            // drive, negative is braking or reverse. Nitro is deliberately not
            // here: it is an arcade push at the body, not a tyre force.
            float wheelForce = WheelForce(forwardSpeed, throttle, brake, surface);
            bool braking = brake > 0.001f && forwardSpeed > _config.BrakeToReverseSpeed;
            float frontDemand = braking ? wheelForce * _config.BrakeBias : 0f;
            float rearDemand = braking ? wheelForce * (1f - _config.BrakeBias) : wheelForce;

            // The handbrake is a rear brake, not a second meaning for the brake
            // input. Above walking pace it is meant to lock the rear; below it,
            // it is ignored rather than becoming a pivot.
            bool handbrake = input.Handbrake &&
                             forwardSpeed > 0f &&
                             speed >= _config.HandbrakeMinSpeed;
            float handbrakeForce = handbrake ? _config.HandbrakeForce : 0f;

            // What each axle's slip angle is asking for sideways, before any
            // budget clamps it. This is also how much turning has already spent
            // of the axle's one grip budget.
            //
            // The angle is contact speed over road speed. Near a standstill the
            // road speed is held at a floor, so the same tyres that corner the
            // car also stop it sliding sideways or spinning on the spot, and
            // fade to nothing as the car comes to rest.
            float frontSlipSpeed = SlipSpeed(
                speed, _config.FrontCorneringStiffness, _config.FrontAxleDistance, dt);
            float rearSlipSpeed = SlipSpeed(
                speed, _config.RearCorneringStiffness, _config.RearAxleDistance, dt);

            float frontSlip = Clamp(
                (motion.LateralSpeed +
                 motion.YawRate * _config.FrontAxleDistance -
                 _steeringAngle * Deg2Rad * forwardSpeed) / frontSlipSpeed,
                -MaxAxleSlip, MaxAxleSlip);
            float rearSlip = Clamp(
                (motion.LateralSpeed -
                 motion.YawRate * _config.RearAxleDistance) / rearSlipSpeed,
                -MaxAxleSlip, MaxAxleSlip);

            float frontLateralDemand = -_config.FrontCorneringStiffness * frontSlip * grip;
            float rearLateralDemand = -_config.RearCorneringStiffness * rearSlip * grip;

            CorneringGripUse = MathF.Max(
                MathF.Abs(frontLateralDemand) / MathF.Max(1f, _config.FrontLateralGrip * grip),
                MathF.Abs(rearLateralDemand) / MathF.Max(1f, _config.RearLateralGrip * grip));

            float frontLongCapacity = MathF.Max(1f, _config.FrontLongitudinalGrip * grip);
            float rearLongCapacity = MathF.Max(1f, _config.RearLongitudinalGrip * grip);
            float frontUtilisation = MathF.Abs(frontDemand) / frontLongCapacity;
            float rearUtilisation =
                (MathF.Abs(rearDemand) + handbrakeForce) / rearLongCapacity;

            // Turning and braking share one budget. A tyre already spending it
            // sideways has little left to brake with, which is what makes the
            // same tap lock mid-corner and merely slow the car in a straight
            // line. Only a brake or the handbrake can lock: drive is capped
            // below the rear budget and must never start a slide.
            float frontBrakeCapacity = BrakingCapacity(
                frontLongCapacity, frontLateralDemand, _config.FrontLateralGrip * grip);
            float rearBrakeCapacity = BrakingCapacity(
                rearLongCapacity, rearLateralDemand, _config.RearLateralGrip * grip);
            float frontBrakeDemand = frontDemand < 0f ? -frontDemand : 0f;
            float rearBrakeDemand = (rearDemand < 0f ? -rearDemand : 0f) + handbrakeForce;

            _frontLocked = frontBrakeDemand > frontBrakeCapacity;
            _rearLocked = rearBrakeDemand > rearBrakeCapacity;
            _frontLockBlend = AdvanceBlend(_frontLocked, _frontLockBlend,
                _config.LockAttackSeconds, _config.LockReleaseSeconds, dt);
            _rearLockBlend = AdvanceBlend(_rearLocked, _rearLockBlend,
                _config.LockAttackSeconds, _config.LockReleaseSeconds, dt);

            float frontCapacity = LateralCapacity(
                _config.FrontLateralGrip, grip, frontUtilisation);
            frontCapacity = Lerp(frontCapacity,
                _config.FrontLateralGrip * grip * _config.LockedFrontGrip, _frontLockBlend);

            float rearCapacity = LateralCapacity(
                _config.RearLateralGrip, grip, rearUtilisation);
            if (rearDemand > 0f && handbrakeForce <= 0f)
            {
                // Drive may hold a slide but never start one. While the rear
                // grips, the engine cannot take it below the front's grip; once
                // it is sliding or has been locked, drive spends its full share
                // of the budget, and that is what keeps a drift going.
                float gripping = MathF.Max(rearCapacity, grip * MathF.Min(
                    _config.RearLateralGrip,
                    _config.FrontLateralGrip * DrivenRearGripMargin));
                rearCapacity = Lerp(
                    gripping, rearCapacity, MathF.Max(_rearLockBlend, RearSlide(rearSlip)));
            }

            rearCapacity = Lerp(rearCapacity,
                _config.RearLateralGrip * grip * _config.LockedRearGrip, _rearLockBlend);

            // Past the slip clamp the rear grip is given back rather than cut
            // further. A car that is already sideways needs its rear tyre to
            // pull the nose back, not to let go completely.
            float overSlip = Clamp01(
                (MathF.Abs(slipDegrees) - _config.MaxSlipAngle) /
                MathF.Max(0.01f, _config.SlipClampRange));
            rearCapacity = Lerp(rearCapacity, _config.RearLateralGrip * grip, overSlip);

            float frontLateral = Clamp(
                frontLateralDemand, -frontCapacity, frontCapacity);
            float rearLateral = Clamp(
                rearLateralDemand, -rearCapacity, rearCapacity);

            float rearSlipDegrees = MathF.Abs(rearSlip) * Rad2Deg;
            float slidingFrom = _config.DriftSlipAngle * (IsRearSliding ? SlideEndSlipRatio : 1f);
            IsRearSliding = IsDrifting || rearSlipDegrees >= slidingFrom ||
                            (_rearLocked && _lastSpeed >= rearSlipSpeed);

            float tyreYawAcceleration =
                (frontLateral * _config.FrontAxleDistance -
                 rearLateral * _config.RearAxleDistance) /
                MathF.Max(1f, _config.YawInertia);

            float guardYawAcceleration = 0f;

            // The old yaw clamp survives as a guard, not as the yaw source. The
            // clamp window opens half a range before the slip limit: when the
            // body is already at that angle, the only useful thing the tyres
            // can do is rotate the nose back toward its travel. Normal cornering
            // never reaches this window, so it cannot flatten a corner.
            float guardRamp = Clamp01(
                (MathF.Abs(slipDegrees) - (_config.MaxSlipAngle - _config.SlipClampRange * 0.5f)) /
                MathF.Max(0.01f, _config.SlipClampRange));
            if (guardRamp > 0f && forwardSpeed > 0f)
            {
                // It only acts on a car moving forwards, so it fades in from
                // zero: a car sliding exactly sideways sits on that boundary.
                guardYawAcceleration =
                    MathF.Sign(slipDegrees) * _config.SlipGuardStrength * guardRamp *
                    Clamp01(forwardSpeed / _config.GripEngageSpeed);
            }

            float yawAcceleration = Clamp(
                tyreYawAcceleration + guardYawAcceleration,
                -_config.MaxYawAcceleration,
                _config.MaxYawAcceleration);

            // The clamp can bite on the total, so the guard is whatever part of
            // the clamped figure the axle moment does not already supply.
            guardYawAcceleration = yawAcceleration - tyreYawAcceleration;

            // A tyre cannot transmit more than its share of grip. Applying the
            // demand unclamped would let a locked wheel brake harder than the
            // car can ever put down, which is how a handbrake used to stop the
            // car before a drift could develop.
            float frontApplied = Clamp(frontDemand, -frontLongCapacity, frontLongCapacity);
            float rearApplied = Clamp(rearDemand, -rearLongCapacity, rearLongCapacity);
            if (handbrakeForce > 0f)
            {
                rearApplied = -MathF.Min(
                    rearLongCapacity, MathF.Abs(rearDemand) + handbrakeForce);
            }

            float driveForce = frontApplied + rearApplied;
            if (IsNitroActive && forwardSpeed > -0.5f)
            {
                driveForce += ComputeNitroForce(speed);
            }

            if (MathF.Abs(forwardSpeed) > 0.05f)
            {
                float resistance = _config.RollingResistance * surface.RollingResistanceMultiplier +
                                   _config.DragCoefficient * forwardSpeed * forwardSpeed;
                driveForce -= MathF.Sign(forwardSpeed) * resistance;
            }

            return new HandlingForces
            {
                DriveForce = driveForce,
                FrontLateralForce = frontLateral,
                RearLateralForce = rearLateral,
                YawAcceleration = yawAcceleration,
                GuardYawAcceleration = guardYawAcceleration,
                SteeringAngleDegrees = _steeringAngle
            };
        }

        /// <summary>
        /// The force the wheels are asked to make, before resistance. Positive
        /// is drive; negative is the brake, or reverse below walking pace.
        /// </summary>
        private float WheelForce(
            float forwardSpeed,
            float throttle,
            float brake,
            HandlingSurface surface)
        {
            if (brake > 0.001f)
            {
                if (forwardSpeed > _config.BrakeToReverseSpeed)
                {
                    return -_config.BrakeForce * brake;
                }

                if (forwardSpeed > -_config.MaxReverseSpeed)
                {
                    float reverseAuthority = 1f - Clamp01(-forwardSpeed / _config.MaxReverseSpeed);
                    return -_config.ReverseForce * brake * reverseAuthority;
                }

                return 0f;
            }

            if (throttle > 0.001f && forwardSpeed < _config.MaxSpeed)
            {
                float engineAuthority = 1f - Clamp01(forwardSpeed / _config.MaxSpeed);
                return _config.EngineForce * throttle * engineAuthority * surface.EngineForceMultiplier;
            }

            return 0f;
        }

        /// <summary>
        /// Longitudinal grip left for braking after the axle's lateral request,
        /// on the same ellipse as <see cref="LateralCapacity"/>. At the
        /// cornering limit no budget remains, so any brake application locks
        /// the axle; in a straight line the whole budget is available.
        /// </summary>
        private static float BrakingCapacity(
            float longitudinalCapacity,
            float lateralDemand,
            float lateralCapacity)
        {
            float lateralShare = Clamp01(
                MathF.Abs(lateralDemand) / MathF.Max(1f, lateralCapacity));
            return longitudinalCapacity * MathF.Sqrt(
                MathF.Max(0f, 1f - lateralShare * lateralShare));
        }

        /// <summary>
        /// Remaining lateral grip once the axle's share is spent on its
        /// longitudinal demand. The boundary is an ellipse rather than a circle
        /// so the rear can carry the engine without giving the car more lateral
        /// grip than the front.
        /// </summary>
        private static float LateralCapacity(
            float lateralGrip,
            float grip,
            float longitudinalUtilisation)
        {
            float factor = MathF.Sqrt(MathF.Max(0f, 1f - longitudinalUtilisation * longitudinalUtilisation));
            return lateralGrip * grip * factor;
        }

        /// <summary>
        /// The road speed an axle's slip is measured against. It never falls
        /// below the speed at which the tyre would undo its own sideways motion
        /// in one step: any lower and the force overshoots, so the car would
        /// shake from side to side instead of settling.
        /// </summary>
        private float SlipSpeed(float speed, float stiffness, float axleDistance, float dt)
        {
            float settling = stiffness * dt * axleDistance *
                             (_config.FrontAxleDistance + _config.RearAxleDistance) /
                             MathF.Max(1f, _config.YawInertia);
            return MathF.Max(speed, MathF.Max(_config.GripEngageSpeed, settling));
        }

        /// <summary>
        /// How far the rear tyre is into a slide, from 0 at the drift slip
        /// angle to 1 at <see cref="FullSlideSlipRatio"/> times it.
        /// </summary>
        private float RearSlide(float rearSlip)
        {
            float driftSlip = MathF.Max(0.01f, _config.DriftSlipAngle * Deg2Rad);
            return Clamp01(
                (MathF.Abs(rearSlip) / driftSlip - 1f) / (FullSlideSlipRatio - 1f));
        }

        /// <summary>Moves a 0..1 lock blend toward its target at the attack or release rate.</summary>
        private static float AdvanceBlend(bool locked, float current, float attack, float release, float dt)
        {
            float tau = locked ? attack : release;
            if (tau <= 0.0001f)
            {
                return locked ? 1f : 0f;
            }

            float step = dt / tau;
            return locked
                ? MathF.Min(1f, current + step)
                : MathF.Max(0f, current - step);
        }

        /// <summary>
        /// Drains the tank while Nitro is held and recharges it after a short
        /// delay once it is released. Running dry locks the Nitro out until it
        /// has built back up, so it cannot be held down forever.
        /// </summary>
        private void UpdateNitro(bool pressed, float dt)
        {
            bool canBoost = pressed && !_nitroLockedOut && _nitroCharge > 0f;

            if (canBoost)
            {
                _nitroCharge = MathF.Max(0f, _nitroCharge - dt / MathF.Max(0.01f, _config.NitroDuration));
                _nitroRechargeDelay = MathF.Max(0f, _config.NitroRechargeDelay);
                IsNitroActive = true;

                if (_nitroCharge <= 0f)
                {
                    _nitroCharge = 0f;
                    _nitroLockedOut = true;
                    IsNitroActive = false;
                }

                return;
            }

            IsNitroActive = false;

            if (_nitroRechargeDelay > 0f)
            {
                _nitroRechargeDelay = MathF.Max(0f, _nitroRechargeDelay - dt);
                return;
            }

            if (_nitroCharge < 1f)
            {
                _nitroCharge = MathF.Min(1f, _nitroCharge + dt / MathF.Max(0.01f, _config.NitroRechargeSeconds));
            }

            if (_nitroLockedOut && _nitroCharge >= _config.NitroUnlockCharge)
            {
                _nitroLockedOut = false;
            }
        }

        /// <summary>
        /// Extra push that tapers as the car nears the Nitro top speed, so the
        /// burst raises the ceiling instead of being swallowed by drag.
        /// </summary>
        private float ComputeNitroForce(float speed)
        {
            float authority = 1f - Clamp01(speed / MathF.Max(0.01f, _config.NitroTopSpeed));
            return _config.NitroForce * authority;
        }

        private void UpdateSteering(float steer, float rateScale, float dt)
        {
            float scale = rateScale > 0f
                ? Clamp(rateScale, SteeringCurve.MinSensitivity, SteeringCurve.MaxSensitivity)
                : 1f;
            float target = steer * _config.MaxSteeringAngle;
            _steeringAngle = MoveTowards(_steeringAngle, target, _config.SteeringRate * scale * dt);
        }

        private static float Clamp01(float value) => Clamp(value, 0f, 1f);

        private static float Clamp(float value, float min, float max) =>
            value < min ? min : (value > max ? max : value);

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            float delta = target - current;
            if (MathF.Abs(delta) <= maxDelta)
            {
                return target;
            }

            return current + MathF.Sign(delta) * maxDelta;
        }
    }
}
