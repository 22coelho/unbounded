using System;
using NUnit.Framework;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    public sealed class DriftModelTests
    {
        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        [Test]
        public void HandbrakeLocksTheRearAndRotatesTheCar()
        {
            var motion = new VehicleMotion { ForwardSpeed = 30f, LateralSpeed = -4f, YawRate = 0.5f };
            var steer = new HandlingInput { Steer = 0.52f };
            var handbrake = new HandlingInput { Steer = 0.52f, Handbrake = true };

            var cornering = new ArcadeHandlingModel(HandlingConfig.Default);
            var drifting = new ArcadeHandlingModel(HandlingConfig.Default);

            HandlingForces gripped = StepFrozen(cornering, motion, steer, 0.3f);
            HandlingForces locked = StepFrozen(drifting, motion, handbrake, 0.3f);

            Assert.That(cornering.IsRearLocked, Is.False);
            Assert.That(drifting.IsRearLocked, Is.True);
            Assert.That(locked.YawAcceleration, Is.GreaterThan(gripped.YawAcceleration + 2f),
                "The handbrake must rotate the car further into the corner.");
            Assert.That(MathF.Abs(locked.RearLateralForce),
                Is.LessThan(MathF.Abs(gripped.RearLateralForce)));
        }

        [Test]
        public void HandbrakeBelowWalkingPaceIsIgnored()
        {
            var motion = new VehicleMotion { ForwardSpeed = 5f };
            var held = new ArcadeHandlingModel(HandlingConfig.Default);
            var free = new ArcadeHandlingModel(HandlingConfig.Default);

            HandlingForces withHandbrake = StepFrozen(held, motion, new HandlingInput { Handbrake = true }, 0.3f);
            HandlingForces without = StepFrozen(free, motion, default, 0.3f);

            Assert.That(held.IsRearLocked, Is.False);
            Assert.That(withHandbrake.DriveForce, Is.EqualTo(without.DriveForce).Within(0.001f));
            Assert.That(withHandbrake.YawAcceleration, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void ThrottleDoesNotLockTheRearInAStraightLine()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 20f, LateralSpeed = 0.5f };

            HandlingForces forces = StepFrozen(model, motion, new HandlingInput { Throttle = 1f }, 0.3f);

            Assert.That(model.IsRearLocked, Is.False, "Drive alone must never exhaust the rear grip.");
            Assert.That(MathF.Abs(forces.RearLateralForce),
                Is.GreaterThan(MathF.Abs(forces.FrontLateralForce) * 0.7f),
                "A locked rear would be far weaker than the front at the same slip.");
        }

        [Test]
        public void BrakeTapMidCornerLocksTheRearAndRotatesTheCar()
        {
            var motion = new VehicleMotion { ForwardSpeed = 30f, LateralSpeed = -4f, YawRate = 0.5f };
            var steer = new HandlingInput { Steer = 0.52f };
            var trailBrake = new HandlingInput { Steer = 0.52f, Brake = 1f };

            var coasting = new ArcadeHandlingModel(HandlingConfig.Default);
            var braking = new ArcadeHandlingModel(HandlingConfig.Default);

            HandlingForces coast = StepFrozen(coasting, motion, steer, 0.3f);
            HandlingForces braked = StepFrozen(braking, motion, trailBrake, 0.3f);

            Assert.That(braking.IsRearLocked, Is.True,
                "The rear is already spending its budget on the corner, so the tap must tip it into a lock.");
            Assert.That(braked.YawAcceleration, Is.GreaterThan(coast.YawAcceleration + 0.3f),
                "A mid-corner brake tap must rotate the car, not just slow it.");
            Assert.That(MathF.Abs(braked.RearLateralForce),
                Is.LessThan(MathF.Abs(coast.RearLateralForce)),
                "A locked rear must lose lateral grip rather than keep holding the corner.");
        }

        [Test]
        public void BrakeBiasSplitsTheBrakeForceBetweenTheAxles()
        {
            HandlingConfig frontBiased = HandlingConfig.Default;
            frontBiased.BrakeBias = 1f;
            HandlingConfig rearBiased = HandlingConfig.Default;
            rearBiased.BrakeBias = 0f;

            var motion = new VehicleMotion { ForwardSpeed = 30f };
            var brake = new HandlingInput { Brake = 1f };
            var front = new ArcadeHandlingModel(frontBiased);
            var rear = new ArcadeHandlingModel(rearBiased);

            StepFrozen(front, motion, brake, 0.2f);
            StepFrozen(rear, motion, brake, 0.2f);

            Assert.That(front.IsFrontLocked, Is.True);
            Assert.That(front.IsRearLocked, Is.False);
            Assert.That(rear.IsFrontLocked, Is.False);
            Assert.That(rear.IsRearLocked, Is.True);
        }

        [Test]
        public void ATrailBrakeTapStartsADriftAndGripRecovers()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 28f };
            var cornering = new HandlingInput { Steer = 0.55f, Throttle = 0.55f };
            var tap = new HandlingInput { Steer = 0.55f, Brake = 1f };
            var recovery = new HandlingInput { Steer = 0.55f, Throttle = 0.4f };

            for (int i = 0; i < 50; i++)
            {
                StepAndIntegrate(model, ref motion, cornering);
            }

            Assert.That(model.IsDrifting, Is.False, "The car should be gripping before the tap.");

            bool locked = false;
            for (int i = 0; i < 20; i++)
            {
                StepAndIntegrate(model, ref motion, tap);
                locked |= model.IsRearLocked;
            }

            float peakSlip = 0f;
            for (int i = 0; i < 150; i++)
            {
                StepAndIntegrate(model, ref motion, recovery);
                peakSlip = MathF.Max(peakSlip, MathF.Abs(model.SlipAngleDegrees));
            }

            Assert.That(locked, Is.True, "A tap while the rear is turning must lock it.");
            Assert.That(peakSlip, Is.GreaterThan(HandlingConfig.Default.DriftSlipAngle),
                "The tap must start a drift, not merely slow the car.");
            Assert.That(MathF.Abs(model.SlipAngleDegrees),
                Is.LessThan(HandlingConfig.Default.DriftSlipAngle),
                "Releasing the brake and easing off must let the rear grip again.");
            Assert.That(model.IsDrifting, Is.False);
        }

        [Test]
        public void BrakeToReverseKeepsItsThresholdAndCap()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 0.4f };

            for (int i = 0; i < 300; i++)
            {
                StepAndIntegrate(model, ref motion, new HandlingInput { Brake = 1f });
            }

            Assert.That(model.IsFrontLocked, Is.False);
            Assert.That(model.IsRearLocked, Is.False);
            Assert.That(motion.ForwardSpeed, Is.LessThan(-1f),
                "Holding brake below BrakeToReverseSpeed must still reverse the car.");
            Assert.That(motion.ForwardSpeed,
                Is.GreaterThanOrEqualTo(-HandlingConfig.Default.MaxReverseSpeed - 0.01f),
                "Reverse must stay capped by MaxReverseSpeed.");
        }

        [Test]
        public void HardBrakeInAStraightLineDoesNotLockTheRear()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 60f };

            HandlingForces forces = StepFrozen(model, motion, new HandlingInput { Brake = 1f }, 0.4f);

            Assert.That(model.IsRearLocked, Is.False);
            Assert.That(model.IsFrontLocked, Is.False);
            Assert.That(forces.DriveForce, Is.LessThan(-10000f), "The car must still stop hard.");
        }

        [Test]
        public void ALockedFrontUndersteersInsteadOfSpinning()
        {
            HandlingConfig config = HandlingConfig.Default;
            config.BrakeBias = 0.75f;

            var model = new ArcadeHandlingModel(config);
            var motion = new VehicleMotion { ForwardSpeed = 30f, LateralSpeed = -1f, YawRate = 0.2f };
            var steeringAndBraking = new HandlingInput { Steer = 0.52f, Brake = 1f };

            HandlingForces forces = StepFrozen(model, motion, steeringAndBraking, 0.3f);

            Assert.That(model.IsFrontLocked, Is.True,
                "A front-biased brake must exceed the front's remaining budget.");
            Assert.That(model.IsRearLocked, Is.False,
                "The rear should still grip, so the front lock is what dominates.");
            Assert.That(forces.YawAcceleration, Is.LessThan(0f),
                "A locked front must plow: steering right cannot out-rotate the rear.");
        }

        [Test]
        public void AHandbrakeDriftRecoversWhenTheHandbrakeIsReleased()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 30f };
            var drifting = new HandlingInput { Steer = 1f, Throttle = 0.6f, Handbrake = true };
            var recovering = new HandlingInput { Steer = 0.3f, Throttle = 0.3f };

            float peakSlip = 0f;
            float peakSpeed = 0f;

            for (int i = 0; i < 100; i++)
            {
                HandlingForces forces = model.Step(motion, drifting, Step);
                Integrate(ref motion, forces);
                peakSlip = MathF.Max(peakSlip, MathF.Abs(model.SlipAngleDegrees));
                peakSpeed = MathF.Max(peakSpeed, motion.ForwardSpeed);
            }

            for (int i = 0; i < 150; i++)
            {
                HandlingForces forces = model.Step(motion, recovering, Step);
                Integrate(ref motion, forces);
                peakSlip = MathF.Max(peakSlip, MathF.Abs(model.SlipAngleDegrees));
            }

            Assert.That(peakSlip, Is.LessThan(HandlingConfig.Default.MaxSlipAngle + 20f),
                "The slip clamp must keep a held handbrake from spinning the car.");
            Assert.That(peakSpeed, Is.GreaterThan(10f));
            Assert.That(MathF.Abs(model.SlipAngleDegrees), Is.LessThan(HandlingConfig.Default.DriftSlipAngle),
                "Releasing the handbrake must return the car below the drift threshold.");
            Assert.That(float.IsNaN(motion.YawRate), Is.False);
        }

        [Test]
        public void DriftingIsAnObservableNotAState()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 30f, LateralSpeed = 8f };

            model.Step(motion, default, Step);

            Assert.That(MathF.Abs(model.SlipAngleDegrees),
                Is.GreaterThan(HandlingConfig.Default.DriftSlipAngle));
            Assert.That(model.IsDrifting, Is.True);
        }

        [Test]
        public void ThrottleHoldsADriftThatTheHandbrakeStarted()
        {
            var throttleDrift = new ArcadeHandlingModel(HandlingConfig.Default);
            var coastDrift = new ArcadeHandlingModel(HandlingConfig.Default);
            var turnIn = new HandlingInput { Throttle = 0.4f, Steer = 0.4f };
            var provoke = new HandlingInput { Steer = 0.4f, Handbrake = true };

            var throttled = new VehicleMotion { ForwardSpeed = 20f };
            VehicleMotion coasted = throttled;

            for (int i = 0; i < 40; i++)
            {
                StepAndIntegrate(throttleDrift, ref throttled, turnIn);
                StepAndIntegrate(coastDrift, ref coasted, turnIn);
            }

            Assert.That(throttleDrift.IsDrifting, Is.False, "The car should be gripping before the pull.");

            // A short pull breaks the rear loose; the slide builds after it.
            for (int i = 0; i < 25; i++)
            {
                StepAndIntegrate(throttleDrift, ref throttled,
                    i < 10 ? provoke : CounterSteer(throttleDrift, throttled, 1f));
                StepAndIntegrate(coastDrift, ref coasted,
                    i < 10 ? provoke : CounterSteer(coastDrift, coasted, 0f));
            }

            Assert.That(throttleDrift.IsDrifting, Is.True, "The handbrake must start the drift.");
            Assert.That(coastDrift.IsDrifting, Is.True);

            int lapses = 0;
            for (int i = 0; i < 150; i++)
            {
                StepAndIntegrate(throttleDrift, ref throttled, CounterSteer(throttleDrift, throttled, 1f));
                StepAndIntegrate(coastDrift, ref coasted, CounterSteer(coastDrift, coasted, 0f));
                lapses += throttleDrift.IsDrifting ? 0 : 1;
            }

            // Every step counts: a drift that ended and was started again by
            // the engine would be the throttle starting one, not holding it.
            Assert.That(lapses, Is.Zero,
                "Throttle should keep the rear sliding once the handbrake is done.");
            Assert.That(coastDrift.IsDrifting, Is.False,
                "Without throttle the rear should find grip again.");
        }

        [TestCase(1f)]
        [TestCase(2f)]
        public void ThrottleNeverStartsADrift(float steeringRateScale)
        {
            HandlingConfig config = HandlingConfig.Default;
            config.SteeringRate *= steeringRateScale;
            string drifts = string.Empty;
            foreach (float speed in new[] { 0f, 3f, 6f, 8f, 11f, 13f, 16f, 19f, 22f, 30f, 45f })
            {
                foreach (float throttle in new[] { 0.5f, 0.75f, 1f })
                {
                    foreach (float steer in new[] { 0.25f, 0.5f, 1f })
                    {
                        var model = new ArcadeHandlingModel(config);
                        var motion = new VehicleMotion { ForwardSpeed = speed };
                        float peakSlip = 0f;
                        bool drifted = false;

                        for (int i = 0; i < 250; i++)
                        {
                            StepAndIntegrate(model, ref motion,
                                new HandlingInput { Throttle = throttle, Steer = steer });
                            peakSlip = MathF.Max(peakSlip, MathF.Abs(model.SlipAngleDegrees));
                            drifted |= model.IsDrifting;
                        }

                        if (drifted)
                        {
                            drifts += $"{speed} m/s, throttle {throttle}, steer {steer}: {peakSlip:0} degrees. ";
                        }
                    }
                }
            }

            Assert.That(drifts, Is.Empty, "Throttle may hold a slide but must never start one.");
        }

        [TestCase(0f, 1f)]
        [TestCase(7f, 0.15f)]
        [TestCase(8f, 0f)]
        [TestCase(30f, 1f)]
        public void AGrippedFullLockTurnDoesNotSlideTheRear(float speed, float throttle)
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = speed };

            for (int i = 0; i < 200; i++)
            {
                StepAndIntegrate(model, ref motion, new HandlingInput { Throttle = throttle, Steer = 1f });
                Assert.That(model.IsRearSliding, Is.False,
                    $"The rear was called sliding at {motion.ForwardSpeed:0.0} m/s with " +
                    $"{model.SlipAngleDegrees:0.0} degrees at the body.");
            }
        }

        [Test]
        public void ReversingOnFullLockDoesNotSlideTheRear()
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion();

            for (int i = 0; i < 200; i++)
            {
                StepAndIntegrate(model, ref motion, new HandlingInput { Brake = 1f, Steer = 1f });
                Assert.That(model.IsRearSliding, Is.False);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ASlideIsReportedOnceFromTheLockUntilTheRearGrips(bool handbrake)
        {
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = 28f };
            var provoke = new HandlingInput { Steer = 0.55f, Handbrake = handbrake, Brake = handbrake ? 0f : 1f };
            int changes = 0;
            bool sliding = false;
            bool drifted = false;

            for (int i = 0; i < 250; i++)
            {
                HandlingInput input = i < 50 ? new HandlingInput { Steer = 0.55f, Throttle = 0.55f }
                    : i < 70 ? provoke
                    : new HandlingInput { Steer = 0.3f, Throttle = 0.3f };
                StepAndIntegrate(model, ref motion, input);

                drifted |= model.IsDrifting;
                if (model.IsDrifting || model.IsRearLocked)
                {
                    Assert.That(model.IsRearSliding, Is.True, "A drift or a locked rear is always a slide.");
                }

                changes += model.IsRearSliding != sliding ? 1 : 0;
                sliding = model.IsRearSliding;
            }

            Assert.That(drifted, Is.True);
            Assert.That(changes, Is.EqualTo(2), "One slide must start once and stop once, without flicker.");
        }

        /// <summary>
        /// A driver holding a right-hand drift at about 20 degrees: steer into
        /// the slide as the angle grows, and against the rotation.
        /// </summary>
        private static HandlingInput CounterSteer(
            ArcadeHandlingModel model,
            VehicleMotion motion,
            float throttle)
        {
            float steer = (20f + model.SlipAngleDegrees) / 15f - (motion.YawRate - 0.6f) * 0.5f;
            return new HandlingInput
            {
                Throttle = throttle,
                Steer = MathF.Max(-1f, MathF.Min(1f, steer))
            };
        }

        private static HandlingForces StepFrozen(
            ArcadeHandlingModel model,
            VehicleMotion motion,
            HandlingInput input,
            float seconds)
        {
            int steps = (int)MathF.Round(seconds / Step);
            HandlingForces forces = default;
            for (int i = 0; i < steps; i++)
            {
                forces = model.Step(motion, input, Step);
            }

            return forces;
        }

        private static void Integrate(ref VehicleMotion motion, HandlingForces forces)
        {
            motion.ForwardSpeed += (forces.DriveForce / Mass + motion.YawRate * motion.LateralSpeed) * Step;
            motion.LateralSpeed += (forces.LateralForce / Mass - motion.YawRate * motion.ForwardSpeed) * Step;
            motion.YawRate += forces.YawAcceleration * Step;
        }

        private static void StepAndIntegrate(
            ArcadeHandlingModel model,
            ref VehicleMotion motion,
            HandlingInput input)
        {
            HandlingForces forces = model.Step(motion, input, Step);
            Integrate(ref motion, forces);
        }
    }
}
