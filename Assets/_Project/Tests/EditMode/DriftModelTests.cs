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
            var provoke = new HandlingInput { Throttle = 0.5f, Steer = 0.5f, Handbrake = true };
            var hold = new HandlingInput { Throttle = 1f, Steer = 0.5f };
            var release = new HandlingInput { Throttle = 0f, Steer = 0.5f };

            var start = new VehicleMotion { ForwardSpeed = 25f };
            VehicleMotion throttled = start;
            VehicleMotion coasted = start;

            for (int i = 0; i < 25; i++)
            {
                StepAndIntegrate(throttleDrift, ref throttled, provoke);
                StepAndIntegrate(coastDrift, ref coasted, provoke);
            }

            Assert.That(throttleDrift.IsDrifting, Is.True, "The handbrake must start the drift.");
            Assert.That(coastDrift.IsDrifting, Is.True);

            for (int i = 0; i < 100; i++)
            {
                StepAndIntegrate(throttleDrift, ref throttled, hold);
                StepAndIntegrate(coastDrift, ref coasted, release);
            }

            Assert.That(throttleDrift.IsDrifting, Is.True,
                "Throttle should keep the rear sliding once the handbrake is done.");
            Assert.That(coastDrift.IsDrifting, Is.False,
                "Without throttle the rear should find grip again.");
            Assert.That(MathF.Abs(throttleDrift.SlipAngleDegrees),
                Is.GreaterThan(MathF.Abs(coastDrift.SlipAngleDegrees) + 5f));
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
