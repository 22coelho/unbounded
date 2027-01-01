using System;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// Drives a car to rest through its ordinary controls, for the moment a Race
    /// is over and nobody is driving. It steers at a point it is given and
    /// brakes with whatever grip budget the turning leaves over, so it neither
    /// locks an axle nor starts a slide at any speed.
    /// </summary>
    public static class ControlledStop
    {
        /// <summary>The most of the front axle's lateral grip that steering may spend.</summary>
        private const float SteeringShare = 0.85f;

        /// <summary>The share of the remaining grip budget the brake may spend.</summary>
        private const float BrakingShare = 0.94f;

        /// <summary>Speed over which the brake is eased off, so the car settles instead of jerking still.</summary>
        private const float EaseOffSpeed = 1.5f;

        /// <summary>
        /// Speeds between which the steering fades out. The car should be done
        /// turning before it crawls, or it comes to rest still swinging round.
        /// </summary>
        private const float StraightenBelow = 5f;
        private const float SteerFullyAbove = 10f;

        private const float DegreesToRadians = MathF.PI / 180f;

        /// <summary>
        /// One fixed step. <paramref name="targetForward"/> and
        /// <paramref name="targetRight"/> place the point to steer at in the
        /// car's own frame, and <paramref name="steeringAngle"/> is where the
        /// front wheels are now, in degrees.
        /// </summary>
        public static HandlingInput Step(
            VehicleMotion motion,
            float steeringAngle,
            float targetForward,
            float targetRight,
            HandlingSurface surface,
            HandlingConfig config,
            float deltaTime)
        {
            float speed = motion.ForwardSpeed;

            if (speed < -config.BrakeToReverseSpeed)
            {
                // Rolling backwards, the brake would be reverse gear: the
                // engine is what slows the car, and it cannot lock an axle.
                return new HandlingInput { Throttle = Clamp(-speed / EaseOffSpeed, 0f, 1f) };
            }

            if (speed <= config.BrakeToReverseSpeed)
            {
                // Held here the brake would become reverse; the car rolls out.
                return default;
            }

            float slip = motion.LateralSpeed / speed;
            float frontTravel = slip + motion.YawRate * config.FrontAxleDistance / speed;
            float rearTravel = slip - motion.YawRate * config.RearAxleDistance / speed;

            float reach = MathF.Max(1f, targetForward * targetForward + targetRight * targetRight);
            float wanted = MathF.Atan(2f * config.WheelBase * targetRight / reach) *
                           Clamp((speed - StraightenBelow) / (SteerFullyAbove - StraightenBelow), 0f, 1f);
            float mostSlip = SteeringShare * config.FrontLateralGrip / config.FrontCorneringStiffness;
            wanted = Clamp(wanted, frontTravel - mostSlip, frontTravel + mostSlip) / DegreesToRadians;
            wanted = Clamp(wanted, -config.MaxSteeringAngle, config.MaxSteeringAngle);

            // The wheels take time to turn, so budget for where they will be.
            float turn = config.SteeringRate * deltaTime;
            float wheels = Clamp(wanted, steeringAngle - turn, steeringAngle + turn) * DegreesToRadians;

            float frontSpent = config.FrontCorneringStiffness * (frontTravel - wheels) / config.FrontLateralGrip;
            float rearSpent = config.RearCorneringStiffness * rearTravel / config.RearLateralGrip;

            float speed01 = Clamp(speed / config.GripFadeSpeed, 0f, 1f);
            float grip = (1f + (config.HighSpeedGrip - 1f) * speed01) * surface.LateralGripMultiplier;
            float front = config.FrontLongitudinalGrip * Remaining(frontSpent) /
                          MathF.Max(1f, config.BrakeForce * config.BrakeBias);
            float rear = config.RearLongitudinalGrip * Remaining(rearSpent) /
                         MathF.Max(1f, config.BrakeForce * (1f - config.BrakeBias));

            float brake = MathF.Min(front, rear) * grip * BrakingShare;
            return new HandlingInput
            {
                Steer = wanted / config.MaxSteeringAngle,
                Brake = Clamp(MathF.Min(brake, speed / EaseOffSpeed), 0f, 1f)
            };
        }

        /// <summary>Longitudinal grip left on an axle that has spent this share of its lateral grip.</summary>
        private static float Remaining(float lateralShare) =>
            MathF.Sqrt(MathF.Max(0f, 1f - lateralShare * lateralShare));

        private static float Clamp(float value, float min, float max) =>
            value < min ? min : (value > max ? max : value);
    }
}
