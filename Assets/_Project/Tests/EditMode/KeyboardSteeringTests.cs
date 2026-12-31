using System;
using NUnit.Framework;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// A key is always full lock, so the steering setting reaches the keyboard
    /// as the rate the wheels turn at rather than as a curve.
    /// </summary>
    public sealed class KeyboardSteeringTests
    {
        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        [TestCase(0.5f, 0.267f)]
        [TestCase(1f, 0.133f)]
        [TestCase(2f, 0.067f)]
        public void TheScaleSetsHowFastAKeyReachesFullLock(float scale, float seconds)
        {
            // Fine steps, so the time is not rounded to a physics tick.
            const float fine = 0.001f;
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var key = new HandlingInput { Steer = 1f, SteeringRateScale = scale };

            int steps = 0;
            while (model.SteeringAngleDegrees < HandlingConfig.Default.MaxSteeringAngle && steps < 1000)
            {
                model.Step(default, key, fine);
                steps++;
            }

            Assert.That(steps * fine, Is.EqualTo(seconds).Within(0.002f));
        }

        [Test]
        public void OneTimesMatchesAnUnsetScaleStepForStep()
        {
            HandlingConfig config = HandlingConfig.Default;
            var unset = new ArcadeHandlingModel(config);
            var one = new ArcadeHandlingModel(config);
            var unsetMotion = new VehicleMotion { ForwardSpeed = 25f };
            var oneMotion = unsetMotion;
            float wheel = 0f;

            for (int i = 0; i < 500; i++)
            {
                var input = new HandlingInput
                {
                    Steer = i / 20 % 3 - 1,
                    Throttle = i % 90 < 60 ? 1f : 0f,
                    Brake = i % 90 > 75 ? 0.6f : 0f,
                    Handbrake = i % 200 > 185
                };
                HandlingForces expected = Drive(unset, ref unsetMotion, input);
                input.SteeringRateScale = 1f;
                HandlingForces actual = Drive(one, ref oneMotion, input);

                float target = input.Steer * config.MaxSteeringAngle;
                float most = config.SteeringRate * Step;
                wheel = MathF.Abs(target - wheel) <= most ? target : wheel + MathF.Sign(target - wheel) * most;

                Assert.That(actual, Is.EqualTo(expected), "step " + i);
                Assert.That(oneMotion, Is.EqualTo(unsetMotion), "step " + i);
                Assert.That(actual.SteeringAngleDegrees, Is.EqualTo(wheel).Within(0.0001f), "step " + i);
            }
        }

        [Test]
        public void TheScaleIsClampedToTheSettingsRange()
        {
            Assert.That(FirstStep(99f), Is.EqualTo(FirstStep(SteeringCurve.MaxSensitivity)));
            Assert.That(FirstStep(0.01f), Is.EqualTo(FirstStep(SteeringCurve.MinSensitivity)));
            Assert.That(FirstStep(-1f), Is.EqualTo(FirstStep(1f)));
            Assert.That(FirstStep(float.NaN), Is.EqualTo(FirstStep(1f)));
        }

        [Test]
        public void TheseKeyPatternsSlideNoSoonerWithAFasterWheel(
            [Values(0, 1, 2)] int pattern, [Values(12f, 20f, 30f, 40f, 50f)] float speed)
        {
            (float slip, bool drifted, bool locked) one = Peak(1f, pattern, speed);
            (float slip, bool drifted, bool locked) two = Peak(SteeringCurve.MaxSensitivity, pattern, speed);
            Assert.That(two.locked, Is.EqualTo(one.locked));
            Assert.That(two.drifted && !one.drifted, Is.False,
                $"Peak slip {two.slip:0.0} degrees against {one.slip:0.0} at 1x.");
        }

        /// <summary>Full throttle with a held key, a flick to the other side, or quick taps.</summary>
        private static (float slip, bool drifted, bool locked) Peak(float scale, int pattern, float speed)
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = speed };
            float slip = 0f;
            bool drifted = false;
            bool locked = false;
            for (int i = 0; i < 200; i++)
            {
                float steer = pattern == 0 ? 1f : pattern == 1 ? (i < 25 ? 1f : -1f) : (i / 6 % 2 == 0 ? 1f : 0f);
                Drive(model, ref motion, new HandlingInput
                {
                    Steer = steer, Throttle = 1f, SteeringRateScale = scale
                });
                slip = MathF.Max(slip, MathF.Abs(model.SlipAngleDegrees));
                drifted |= model.IsDrifting;
                locked |= model.IsRearLocked;
            }

            return (slip, drifted, locked);
        }

        private static float FirstStep(float scale)
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            model.Step(default, new HandlingInput { Steer = 1f, SteeringRateScale = scale }, Step);
            return model.SteeringAngleDegrees;
        }

        /// <summary>One step of the model with the body it pushes, as the Rigidbody would integrate it.</summary>
        private static HandlingForces Drive(
            ArcadeHandlingModel model, ref VehicleMotion motion, HandlingInput input)
        {
            HandlingForces forces = model.Step(motion, input, Step);
            motion.ForwardSpeed += (forces.DriveForce / Mass + motion.YawRate * motion.LateralSpeed) * Step;
            motion.LateralSpeed += ((forces.FrontLateralForce + forces.RearLateralForce) / Mass -
                                    motion.YawRate * motion.ForwardSpeed) * Step;
            motion.YawRate += forces.YawAcceleration * Step;
            return forces;
        }
    }
}
