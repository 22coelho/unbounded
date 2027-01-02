using System;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// The pure handling model. It owns the engine, brake, grip, and yaw
    /// response curves; the MonoBehaviour adapter owns the Rigidbody and
    /// applies the forces this model produces on a fixed timestep.
    ///
    /// The car is in one of two states. Gripping, it has two axles: each turns its
    /// slip angle into lateral force, the car's yaw is the moment of those two
    /// forces, and turning and braking share one grip budget per axle. The brakes
    /// only ever use what turning leaves over, so no wheel locks and the car
    /// cannot be spun by its pedals.
    ///
    /// Drifting, the tyres are out of it: <see cref="DriftControl"/> steers the
    /// direction of travel and holds the nose at an angle to it. A drift is asked
    /// for, never stumbled into, and it is the quick way round a real corner.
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
        /// Rear slip at which a slide is over, as a multiple of the drift slip
        /// angle. Well below one, so a slide near the angle does not flicker.
        /// </summary>
        private const float SlideEndSlipRatio = 0.5f;

        /// <summary>How much faster than the travel the nose may turn, as a multiple.</summary>
        private const float YawMargin = 1.1f;

        /// <summary>How quickly a faster turn than that is damped away, per second.</summary>
        private const float StabilityRate = 20f;

        /// <summary>Speed below which the car may pivot as it likes.</summary>
        private const float StabilityMinSpeed = 6f;

        /// <summary>Share of an axle's braking grip that is there even at the cornering limit.</summary>
        private const float LeastBrakingShare = 0.25f;

        private readonly HandlingConfig _config;
        private float _steeringAngle;
        private float _nitroCharge = 1f;
        private float _nitroRechargeDelay;
        private bool _nitroLockedOut;
        private readonly DriftControl _drift;

        public ArcadeHandlingModel(HandlingConfig config)
        {
            _config = config;
            _drift = new DriftControl(config);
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

        /// <summary>Whether the car is in a drift the driver asked for and still holds.</summary>
        public bool IsDrifting => _drift.IsHeld;

        /// <summary>The way the drift turns: 1 is right, -1 is left, and 0 is no drift.</summary>
        public int DriftDirection => _drift.IsHeld ? _drift.Direction : 0;

        /// <summary>
        /// Whether the rear tyres are sliding over the ground, for smoke, marks,
        /// and anything else that shows it. A slide begins with a drift, or with the
        /// rear tyre's own slip passing the drift slip angle, and lasts until that
        /// slip has halved. Slip at the body alone is not a slide: a slow full-lock
        /// turn is 14 degrees of it on gripping tyres.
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

            float forwardSpeed = motion.ForwardSpeed;
            float speed = MathF.Abs(forwardSpeed);
            float groundSpeed = MathF.Sqrt(
                forwardSpeed * forwardSpeed + motion.LateralSpeed * motion.LateralSpeed);
            float speed01 = Clamp01(speed / _config.GripFadeSpeed);
            float grip = Lerp(1f, _config.HighSpeedGrip, speed01) * surface.LateralGripMultiplier;

            // The slip angle is measured, not commanded: it is what the body is
            // actually doing, so the camera and the tests read the same number.
            float slipDegrees = groundSpeed > _config.GripEngageSpeed
                ? MathF.Atan2(motion.LateralSpeed, speed) * Rad2Deg
                : 0f;
            SlipAngleDegrees = slipDegrees;

            _drift.Update(motion, input, slipDegrees, dt);
            UpdateNitro(input.Nitro, dt);
            if (_drift.IsActive)
            {
                return Drift(motion, throttle, brake, input, surface, dt);
            }

            UpdateSteering(steer * _config.MaxSteeringAngle, input.SteeringRateScale, dt);

            // What the wheels are being asked for, split by axle. Positive is
            // drive, negative is braking or reverse. Nitro is deliberately not
            // here: it is an arcade push at the body, not a tyre force.
            float wheelForce = WheelForce(forwardSpeed, throttle, brake, surface);
            bool braking = brake > 0.001f && forwardSpeed > _config.BrakeToReverseSpeed;
            float frontDemand = braking ? wheelForce * _config.BrakeBias : 0f;
            float rearDemand = braking ? wheelForce * (1f - _config.BrakeBias) : wheelForce;

            // With the wheels straight the handbrake is only a weak brake. Turned,
            // it asks for a drift, which has already been dealt with.
            if (input.Handbrake && forwardSpeed > _config.BrakeToReverseSpeed)
            {
                rearDemand = MathF.Min(rearDemand, 0f) - _config.HandbrakeForce;
            }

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

            // Turning and braking share one budget, and the brakes get what turning
            // leaves, but never less than a floor: the pedal always does something.
            frontDemand = MathF.Max(frontDemand, -BrakingCapacity(
                frontLongCapacity, frontLateralDemand, _config.FrontLateralGrip * grip));
            rearDemand = MathF.Max(rearDemand, -BrakingCapacity(
                rearLongCapacity, rearLateralDemand, _config.RearLateralGrip * grip));

            float frontCapacity = LateralCapacity(
                _config.FrontLateralGrip, grip, MathF.Abs(frontDemand) / frontLongCapacity);

            // Neither the engine nor the brakes can take the rear below the front's
            // grip, so the front always lets go first and the car stays pointed.
            float rearCapacity = MathF.Max(
                LateralCapacity(_config.RearLateralGrip, grip, MathF.Abs(rearDemand) / rearLongCapacity),
                grip * MathF.Min(_config.RearLateralGrip, _config.FrontLateralGrip * DrivenRearGripMargin));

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
            IsRearSliding = rearSlipDegrees >= slidingFrom;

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

            // A flick of the wheel can turn the nose faster than the tyres can turn
            // the travel, which is how a slide would start unasked. What is over
            // that rate is damped away, so only an asked-for drift slides the car.
            float fastestTurn = YawMargin * grip *
                                (_config.FrontLateralGrip + _config.RearLateralGrip) /
                                (_config.Mass * MathF.Max(StabilityMinSpeed, speed));
            float excess = MathF.Abs(motion.YawRate) - fastestTurn;
            if (excess > 0f && forwardSpeed > 0f)
            {
                guardYawAcceleration -= MathF.Sign(motion.YawRate) * excess * StabilityRate *
                                        Clamp01(forwardSpeed / _config.GripEngageSpeed);
            }

            float yawAcceleration = Clamp(
                tyreYawAcceleration + guardYawAcceleration,
                -_config.MaxYawAcceleration,
                _config.MaxYawAcceleration);

            // The clamp can bite on the total, so the guard is whatever part of
            // the clamped figure the axle moment does not already supply.
            guardYawAcceleration = yawAcceleration - tyreYawAcceleration;

            float driveForce = frontDemand + Clamp(rearDemand, -rearLongCapacity, rearLongCapacity);
            if (IsNitroActive && forwardSpeed > -0.5f)
            {
                driveForce += ComputeNitroForce(speed);
            }

            if (MathF.Abs(forwardSpeed) > 0.05f)
            {
                driveForce -= MathF.Sign(forwardSpeed) * Resistance(forwardSpeed, _config.DragCoefficient, surface);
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
        /// One step of a drift. The forces act along and across the direction of
        /// travel, because that is what the driver steers; they are turned into
        /// the car's own axes only at the end.
        /// </summary>
        private HandlingForces Drift(
            VehicleMotion motion,
            float throttle,
            float brake,
            HandlingInput input,
            HandlingSurface surface,
            float dt)
        {
            float speed = MathF.Sqrt(
                motion.ForwardSpeed * motion.ForwardSpeed + motion.LateralSpeed * motion.LateralSpeed);
            bool slowing = brake > 0.001f || input.Handbrake;

            float along = slowing
                ? 0f
                : WheelForce(speed, throttle, 0f, surface) * _config.DriftEngineForce / _config.EngineForce;
            along -= _drift.Drag(speed, brake, input.Handbrake) +
                     Resistance(speed, _config.DriftDragCoefficient, surface);
            if (IsNitroActive)
            {
                along += ComputeNitroForce(speed);
            }

            float across = _drift.TurnForce(speed) * surface.LateralGripMultiplier;
            float yawAcceleration = _drift.YawAcceleration(motion, across / _config.Mass / MathF.Max(1f, speed));

            // The front wheels point where the car is going, as a driver's would.
            UpdateSteering(
                Clamp(SlipAngleDegrees, -_config.MaxSteeringAngle, _config.MaxSteeringAngle),
                1f, dt);
            CorneringGripUse = 1f;
            IsRearSliding = _drift.IsHeld ||
                            MathF.Abs(SlipAngleDegrees) >= _config.DriftSlipAngle * SlideEndSlipRatio;

            // Travel in the car's axes, and its right-hand side.
            float travelForward = motion.ForwardSpeed / MathF.Max(0.01f, speed);
            float travelRight = motion.LateralSpeed / MathF.Max(0.01f, speed);
            float lateral = along * travelRight + across * travelForward;
            float wheelBase = _config.FrontAxleDistance + _config.RearAxleDistance;
            return new HandlingForces
            {
                DriveForce = along * travelForward - across * travelRight,

                // Split so the two axles make no moment: the yaw is all asked for.
                FrontLateralForce = lateral * _config.RearAxleDistance / wheelBase,
                RearLateralForce = lateral * _config.FrontAxleDistance / wheelBase,
                YawAcceleration = yawAcceleration,
                GuardYawAcceleration = yawAcceleration,
                SteeringAngleDegrees = _steeringAngle
            };
        }

        /// <summary>Rolling resistance and the air, in newtons against the motion.</summary>
        private float Resistance(float speed, float drag, HandlingSurface surface) =>
            _config.RollingResistance * surface.RollingResistanceMultiplier +
            drag * speed * speed;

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
        /// on the same ellipse as <see cref="LateralCapacity"/>. In a straight
        /// line the whole budget is available; at the cornering limit only
        /// <see cref="LeastBrakingShare"/> of it is.
        /// </summary>
        private static float BrakingCapacity(
            float longitudinalCapacity,
            float lateralDemand,
            float lateralCapacity)
        {
            float lateralShare = Clamp01(
                MathF.Abs(lateralDemand) / MathF.Max(1f, lateralCapacity));
            return longitudinalCapacity * MathF.Max(LeastBrakingShare,
                MathF.Sqrt(MathF.Max(0f, 1f - lateralShare * lateralShare)));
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
        /// Drains the tank while Nitro is held and recharges it after a short
        /// delay once it is released. Running dry locks the Nitro out until it
        /// has built back up, so it cannot be held down forever. A drift refills it
        /// several times faster, and without the delay.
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

            if (_drift.IsHeld)
            {
                _nitroRechargeDelay = 0f;
            }

            if (_nitroRechargeDelay > 0f)
            {
                _nitroRechargeDelay = MathF.Max(0f, _nitroRechargeDelay - dt);
                return;
            }

            if (_nitroCharge < 1f)
            {
                _nitroCharge = MathF.Min(1f, _nitroCharge + dt / MathF.Max(0.01f,
                    _drift.IsHeld ? _config.NitroDriftSeconds : _config.NitroRechargeSeconds));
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

        private void UpdateSteering(float target, float rateScale, float dt)
        {
            float scale = rateScale > 0f
                ? Clamp(rateScale, SteeringCurve.MinSensitivity, SteeringCurve.MaxSensitivity)
                : 1f;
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
