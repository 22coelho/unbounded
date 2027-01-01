using System;
using NUnit.Framework;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The tyres near a standstill. A slip angle has no meaning without forward
    /// speed, but a tyre still resists being dragged sideways, so a spin or a
    /// sideways slide has to end, and it has to end without shaking the car.
    /// </summary>
    [TestFixtureSource(typeof(EveryCar))]
    public sealed class LowSpeedGripTests
    {
        private readonly HandlingConfig _handling;

        public LowSpeedGripTests(string car) => _handling = EveryCar.Handling(car);

        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        [Test]
        public void AStationaryCarGivenASpinStopsSpinning()
        {
            var model = new ArcadeHandlingModel(_handling);
            var motion = new VehicleMotion { YawRate = 5f };

            Run(model, ref motion, default, 0.1f);
            Assert.That(motion.YawRate, Is.GreaterThan(2f), "The spin should scrub off, not vanish.");

            Run(model, ref motion, default, 0.9f);
            Assert.That(MathF.Abs(motion.YawRate), Is.LessThan(0.01f), "The car kept spinning on the spot.");
            Assert.That(PlanarSpeed(motion), Is.LessThan(0.2f), "Stopping the spin must not launch the car.");
        }

        [Test]
        public void ACarSlidingSidewaysSlowsAtTheGripLimit()
        {
            var model = new ArcadeHandlingModel(_handling);
            var motion = new VehicleMotion { LateralSpeed = 10f };

            float grip = _handling.FrontLateralGrip / HandlingConfig.Default.FrontLateralGrip;
            Run(model, ref motion, default, 0.2f);
            float deceleration = (10f - PlanarSpeed(motion)) / 0.2f;
            Assert.That(deceleration, Is.InRange(8f * grip, 16f * grip),
                "A full sideways slide should scrub speed at about the car's own grip, 15 m/s² in the reference car.");

            Run(model, ref motion, default, 1.8f);
            Assert.That(MathF.Abs(motion.LateralSpeed), Is.LessThan(0.05f), "The car kept sliding sideways.");
            Assert.That(MathF.Abs(motion.YawRate), Is.LessThan(0.05f));
        }

        [TestCase(0f)]
        [TestCase(1f)]
        [TestCase(-1f)]
        public void ACarAtRestStaysStill(float steer)
        {
            var model = new ArcadeHandlingModel(_handling);
            var motion = new VehicleMotion();

            Run(model, ref motion, new HandlingInput { Steer = steer }, 2f);

            Assert.That(PlanarSpeed(motion), Is.Zero);
            Assert.That(motion.YawRate, Is.Zero);
        }

        [Test]
        public void ANudgedCarSettlesWithoutShaking()
        {
            foreach (float steer in new[] { 0f, 1f })
            {
                var model = new ArcadeHandlingModel(_handling);
                var motion = new VehicleMotion { ForwardSpeed = 0.02f, LateralSpeed = 0.3f, YawRate = 0.2f };
                int reversals = CountYawReversals(model, ref motion, new HandlingInput { Steer = steer }, 2f);

                Assert.That(reversals, Is.LessThanOrEqualTo(1), $"The car shook with steering at {steer}.");
                Assert.That(MathF.Abs(motion.LateralSpeed), Is.LessThan(0.01f));
                Assert.That(MathF.Abs(motion.YawRate), Is.LessThan(0.01f));
            }
        }

        [TestCase(0.1f, 0f)]
        [TestCase(0.3f, 0f)]
        [TestCase(1f, 0f)]
        [TestCase(0f, 0.3f)]
        [TestCase(0f, 1f)]
        public void PullingAwayAndReversingOnFullLockDoNotShake(float throttle, float brake)
        {
            var model = new ArcadeHandlingModel(_handling);
            var motion = new VehicleMotion();
            int reversals = CountYawReversals(
                model, ref motion, new HandlingInput { Throttle = throttle, Brake = brake, Steer = 1f }, 2f);

            Assert.That(reversals, Is.LessThanOrEqualTo(1), "The yaw rate must build smoothly from rest.");
            Assert.That(motion.YawRate * motion.ForwardSpeed, Is.GreaterThan(0f),
                "Right lock must turn the car right going forwards and swing it left in reverse.");
        }

        [Test]
        public void ForcesAreContinuousThroughTheEngageSpeedAndThroughZero()
        {
            float engage = _handling.GripEngageSpeed;
            foreach (float speed in new[] { engage, -engage, 0f })
            {
                foreach (float lateral in new[] { 0f, 0.3f, 1f, 8f })
                {
                    foreach (float yawRate in new[] { 0f, 0.5f, 3f })
                    {
                        foreach (float steer in new[] { 0f, 1f })
                        {
                            HandlingForces below = ForcesAt(speed - 0.0005f, lateral, yawRate, steer);
                            HandlingForces above = ForcesAt(speed + 0.0005f, lateral, yawRate, steer);
                            string where = $"at {speed} m/s, lateral {lateral}, yaw {yawRate}, steer {steer}";

                            Assert.That(above.FrontLateralForce,
                                Is.EqualTo(below.FrontLateralForce).Within(100f), "Front " + where);
                            Assert.That(above.RearLateralForce,
                                Is.EqualTo(below.RearLateralForce).Within(100f), "Rear " + where);
                            Assert.That(above.YawAcceleration,
                                Is.EqualTo(below.YawAcceleration).Within(0.2f), "Yaw " + where);
                        }
                    }
                }
            }
        }

        private HandlingForces ForcesAt(float forward, float lateral, float yawRate, float steer)
        {
            var model = new ArcadeHandlingModel(_handling);
            var input = new HandlingInput { Steer = steer };
            for (int i = 0; i < 10; i++)
            {
                model.Step(default, input, Step);
            }

            return model.Step(
                new VehicleMotion { ForwardSpeed = forward, LateralSpeed = lateral, YawRate = yawRate },
                input,
                Step);
        }

        private static float PlanarSpeed(VehicleMotion motion) => MathF.Sqrt(
            motion.ForwardSpeed * motion.ForwardSpeed + motion.LateralSpeed * motion.LateralSpeed);

        private static void Run(
            ArcadeHandlingModel model,
            ref VehicleMotion motion,
            HandlingInput input,
            float seconds)
        {
            CountYawReversals(model, ref motion, input, seconds);
        }

        /// <summary>
        /// Integrates a planar rigid body, counting how often the yaw rate
        /// changes direction by more than a passenger could feel.
        /// </summary>
        private static int CountYawReversals(
            ArcadeHandlingModel model,
            ref VehicleMotion motion,
            HandlingInput input,
            float seconds)
        {
            int reversals = 0;
            float previousChange = 0f;
            int steps = (int)MathF.Round(seconds / Step);
            for (int i = 0; i < steps; i++)
            {
                HandlingForces forces = model.Step(motion, input, Step);
                float change = forces.YawAcceleration * Step;
                motion.YawRate += change;

                // The body turns under a velocity that is fixed in the world.
                float forward = motion.ForwardSpeed + forces.DriveForce / Mass * Step;
                float lateral = motion.LateralSpeed + forces.LateralForce / Mass * Step;
                float sin = MathF.Sin(motion.YawRate * Step);
                float cos = MathF.Cos(motion.YawRate * Step);
                motion.ForwardSpeed = forward * cos + lateral * sin;
                motion.LateralSpeed = lateral * cos - forward * sin;

                if (MathF.Abs(change) > 0.005f)
                {
                    reversals += change * previousChange < 0f ? 1 : 0;
                    previousChange = change;
                }
            }

            return reversals;
        }
    }
}
