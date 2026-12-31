using NUnit.Framework;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>Integrates the handling model as a planar body while the stop drives it.</summary>
    public sealed class ControlledStopTests
    {
        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        [Test]
        public void TheCarStopsFromAnySpeedWithoutLockingOrReversing(
            [Values(5f, 30f, 60f, 80f)] float speed,
            [Values(-4f, 0f, 4f)] float offset,
            [Values(true, false)] bool onRoad)
        {
            HandlingConfig config = HandlingConfig.Default;
            var model = new ArcadeHandlingModel(config);
            HandlingSurface surface = onRoad ? HandlingSurface.Road : HandlingSurface.Grass;
            var position = new Vector2(offset, 0f);
            float heading = 0f;
            float yawRate = 0f;
            var velocity = new Vector2(0f, speed);
            float steering = 0f;

            for (float t = 0f; t < 15f; t += Step)
            {
                var forward = new Vector2(Mathf.Sin(heading), Mathf.Cos(heading));
                var right = new Vector2(forward.y, -forward.x);
                var motion = new VehicleMotion
                {
                    ForwardSpeed = Vector2.Dot(velocity, forward),
                    LateralSpeed = Vector2.Dot(velocity, right),
                    YawRate = yawRate
                };

                // Steer back to a straight line through the origin.
                Vector2 target = new Vector2(0f, position.y + Mathf.Max(8f, motion.ForwardSpeed * 0.6f)) - position;
                HandlingInput input = ControlledStop.Step(motion, steering,
                    Vector2.Dot(target, forward), Vector2.Dot(target, right), surface, config, Step);
                HandlingForces forces = model.Step(motion, input, surface, Step);
                steering = forces.SteeringAngleDegrees;

                Assert.That(model.IsFrontLocked || model.IsRearLocked, Is.False, $"An axle locked at {t:0.00}s.");
                Assert.That(motion.ForwardSpeed, Is.GreaterThan(-0.1f), "The brake became reverse.");
                Assert.That(Mathf.Abs(model.SlipAngleDegrees), Is.LessThan(config.DriftSlipAngle));

                velocity += (forward * forces.DriveForce +
                             right * (forces.FrontLateralForce + forces.RearLateralForce)) / Mass * Step;
                yawRate += forces.YawAcceleration * Step;
                heading += yawRate * Step;
                position += velocity * Step;
            }

            Assert.That(velocity.magnitude, Is.LessThan(0.1f), "The car must come to rest.");
            Assert.That(Mathf.Abs(position.x), Is.LessThan(Mathf.Abs(offset) + 0.5f), "It must not swerve wider.");
        }

        [Test]
        public void ACarRollingBackwardsIsStoppedByTheEngine()
        {
            HandlingInput input = ControlledStop.Step(new VehicleMotion { ForwardSpeed = -10f }, 0f,
                20f, 0f, HandlingSurface.Road, HandlingConfig.Default, Step);

            Assert.That(input.Throttle, Is.EqualTo(1f));
            Assert.That(input.Brake, Is.Zero);
        }

        [Test]
        public void ACarAtRestIsLeftAlone()
        {
            HandlingInput input = ControlledStop.Step(default, 0f,
                20f, 3f, HandlingSurface.Road, HandlingConfig.Default, Step);

            Assert.That(input, Is.EqualTo(default(HandlingInput)));
        }
    }
}
