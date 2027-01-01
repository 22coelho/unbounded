using System;
using NUnit.Framework;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// When a drift starts, how the driver shapes it, and how it ends, in every
    /// car. The car moves as the scene's Rigidbody would move it.
    /// </summary>
    [TestFixtureSource(typeof(EveryCar))]
    public sealed class DriftModelTests
    {
        private readonly HandlingConfig _handling;

        public DriftModelTests(string car) => _handling = EveryCar.Handling(car);

        private const float Step = 1f / 50f;
        private const float Mass = 1200f;

        private static readonly HandlingInput Turn = new HandlingInput { Steer = 1f, Throttle = 1f };
        private static readonly HandlingInput Tap = new HandlingInput { Steer = 1f, Brake = 1f, Drift = true };
        private static readonly HandlingInput Pull = new HandlingInput { Steer = 1f, Throttle = 1f, Handbrake = true };
        private static readonly HandlingInput LetGo = new HandlingInput { Throttle = 1f };

        private sealed class Car
        {
            public readonly ArcadeHandlingModel Model;
            public VehicleMotion Motion;
            public float Travelled;
            public float PeakSlip;

            public Car(HandlingConfig handling, float speed)
            {
                Model = new ArcadeHandlingModel(handling);
                Motion = new VehicleMotion { ForwardSpeed = speed };
            }

            public float Speed => MathF.Sqrt(
                Motion.ForwardSpeed * Motion.ForwardSpeed + Motion.LateralSpeed * Motion.LateralSpeed);

            /// <summary>Drives for some seconds and returns how many degrees the travel turned.</summary>
            public float Drive(HandlingInput input, float seconds)
            {
                float before = Travelled;
                for (int i = 0; i < (int)MathF.Round(seconds / Step); i++)
                {
                    HandlingForces forces = Model.Step(Motion, input, Step);
                    float slip = MathF.Atan2(Motion.LateralSpeed, Motion.ForwardSpeed);
                    float forward = Motion.ForwardSpeed + forces.DriveForce / Mass * Step;
                    float lateral = Motion.LateralSpeed + forces.LateralForce / Mass * Step;
                    Motion.YawRate += forces.YawAcceleration * Step;

                    // The velocity stays put in the world while the nose turns under it.
                    float turned = Motion.YawRate * Step;
                    Motion.ForwardSpeed = forward * MathF.Cos(turned) + lateral * MathF.Sin(turned);
                    Motion.LateralSpeed = lateral * MathF.Cos(turned) - forward * MathF.Sin(turned);

                    float slipNow = MathF.Atan2(Motion.LateralSpeed, Motion.ForwardSpeed);
                    Travelled += (turned + slipNow - slip) * 180f / MathF.PI;
                    PeakSlip = MathF.Max(PeakSlip, MathF.Abs(Model.SlipAngleDegrees));
                }

                return Travelled - before;
            }
        }

        private Car Drifting(float speed)
        {
            var car = new Car(_handling, speed);
            car.Drive(Turn, 0.2f);
            car.Drive(Tap, 0.1f);
            car.Drive(Turn, 0.5f);
            Assert.That(car.Model.IsDrifting, Is.True, "A tap of the brake while turning must start a drift.");
            return car;
        }

        [Test]
        public void TheHandbrakeStartsADriftToo()
        {
            var car = new Car(_handling, 30f);
            car.Drive(Turn, 0.2f);
            car.Drive(Pull, 0.1f);
            car.Drive(Turn, 0.5f);

            Assert.That(car.Model.IsDrifting, Is.True);
            Assert.That(car.Model.DriftDirection, Is.EqualTo(1));
        }

        [Test]
        public void ATapJustBeforeTheSteeringCountsToo()
        {
            var car = new Car(_handling, 30f);
            car.Drive(new HandlingInput { Brake = 1f, Drift = true }, 0.06f);
            car.Drive(Turn, 0.3f);

            Assert.That(car.Model.IsDrifting, Is.True);
        }

        [Test]
        public void ADriftLastsWhileTheSteeringIsHeld()
        {
            Car car = Drifting(30f);
            car.Drive(Turn, 3f);

            Assert.That(car.Model.IsDrifting, Is.True);
            Assert.That(car.Model.SlipAngleDegrees, Is.EqualTo(-_handling.DriftAngle).Within(4f),
                "The nose must settle at the drift's angle, into the corner.");
        }

        [Test]
        public void BrakingInAStraightLineIsNotADrift()
        {
            var car = new Car(_handling, 40f);
            car.Drive(new HandlingInput { Brake = 1f, Drift = true }, 1f);

            Assert.That(car.Model.IsDrifting, Is.False);
            Assert.That(car.Speed, Is.LessThan(30f), "The car must still stop hard.");
        }

        [Test]
        public void ACorrectionUnderBrakingIsNotADrift()
        {
            var car = new Car(_handling, 40f);
            car.Drive(new HandlingInput { Brake = 1f, Drift = true }, 0.4f);
            car.Drive(new HandlingInput { Brake = 1f, Drift = true, Steer = 1f }, 0.06f);
            car.Drive(new HandlingInput { Brake = 1f, Drift = true }, 0.4f);

            Assert.That(car.PeakSlip, Is.LessThan(_handling.DriftSlipAngle));
        }

        [Test]
        public void ASlowCarDoesNotDrift()
        {
            var car = new Car(_handling, _handling.DriftMinSpeed * 0.6f);
            car.Drive(Pull, 0.4f);

            Assert.That(car.Model.IsDrifting, Is.False);
        }

        [TestCase(22f, 2f)]
        [TestCase(33f, 1.6f)]
        public void ADriftTurnsFarMoreThanGrip(float speed, float times)
        {
            var gripping = new Car(_handling, speed);
            gripping.Drive(Turn, 0.5f);

            Assert.That(Drifting(speed).Drive(Turn, 1f), Is.GreaterThan(gripping.Drive(Turn, 1f) * times));
        }

        [Test]
        public void ADriftThroughAFastCornerCostsAboutATenthOfTheSpeed()
        {
            var car = new Car(_handling, 33f);
            car.Drive(Turn, 0.2f);
            car.Drive(Tap, 0.1f);
            car.Drive(Turn, 1.7f);

            Assert.That(car.Speed / 33f, Is.InRange(0.84f, 0.97f));
        }

        [Test]
        public void AHairpinIsDriftedAtAboutEighty()
        {
            Car car = Drifting(80f / 3.6f);
            float turned = car.Drive(Turn, 1.5f);

            // The radius of the corner the car went round, at the speed it held.
            float radius = car.Speed * 1.5f / (turned * MathF.PI / 180f);
            Assert.That(car.Speed * 3.6f, Is.InRange(72f, 90f));
            Assert.That(radius, Is.LessThan(25f), "It must be nearly as tight as the Track's hairpins, with the brake left to tighten it.");
        }

        [Test]
        public void AQuickReleaseWidensTheDriftAndALongOneEndsIt()
        {
            Car held = Drifting(30f);
            Car eased = Drifting(30f);
            float tight = held.Drive(Turn, 0.2f);
            float wide = eased.Drive(LetGo, 0.2f);

            Assert.That(eased.Model.IsDrifting, Is.True, "A quick release must not end the drift.");
            Assert.That(wide, Is.LessThan(tight * 0.6f));

            eased.Drive(Turn, 0.3f);
            Assert.That(eased.Model.IsDrifting, Is.True);

            eased.Drive(LetGo, 0.9f);
            Assert.That(eased.Model.IsDrifting, Is.False);
            Assert.That(MathF.Abs(eased.Model.SlipAngleDegrees), Is.LessThan(4f), "The nose must come back quickly.");
        }

        [Test]
        public void SteeringTheOtherWayEndsTheDriftWithoutASecondSlide()
        {
            Car car = Drifting(38f);
            car.PeakSlip = 0f;
            car.Drive(new HandlingInput { Steer = -1f, Throttle = 1f }, 0.04f);
            Assert.That(car.Model.IsDrifting, Is.False);

            car.Drive(new HandlingInput { Steer = -1f, Throttle = 1f }, 0.5f);
            car.PeakSlip = 0f;
            car.Drive(LetGo, 1f);
            Assert.That(car.PeakSlip, Is.LessThan(_handling.DriftSlipAngle), "It must not snap into a slide the other way.");
        }

        [Test]
        public void HoldingTheBrakeTightensAndSlowsTheDrift()
        {
            Car free = Drifting(30f);
            Car braked = Drifting(30f);
            float turned = free.Drive(Turn, 0.8f);
            float tightened = braked.Drive(Tap, 0.8f);

            Assert.That(tightened, Is.GreaterThan(turned * 1.15f));
            Assert.That(braked.Speed, Is.LessThan(free.Speed - 3f));
        }

        [Test]
        public void NothingTheDriverDoesSpinsTheCar()
        {
            foreach (float speed in new[] { 12f, 20f, 30f, 45f })
            {
                // Repeatable, and as rough as a driver can be with the keys.
                var random = new Random(7);
                var car = new Car(_handling, speed);
                for (int i = 0; i < 300; i++)
                {
                    bool brake = random.Next(4) == 0;
                    car.Drive(new HandlingInput
                    {
                        Steer = random.Next(3) - 1,
                        Throttle = random.Next(4) == 0 ? 0f : 1f,
                        Brake = brake ? 1f : 0f,
                        Drift = brake,
                        Handbrake = random.Next(8) == 0,
                        Nitro = random.Next(3) == 0
                    }, 0.1f);
                }

                Assert.That(car.PeakSlip, Is.LessThan(38f), $"From {speed} m/s the car slid too far.");
            }
        }

        [TestCase(1f)]
        [TestCase(2f)]
        public void NoSteeringSlidesTheCarUnasked(float steeringRateScale)
        {
            HandlingConfig config = _handling;
            config.SteeringRate *= steeringRateScale;
            foreach (float speed in new[] { 8f, 13f, 19f, 30f, 45f })
            {
                foreach (float period in new[] { 0.3f, 0.5f, 0.8f, 99f })
                {
                    var car = new Car(config, speed);
                    for (float t = 0f; t < 3f; t += 0.1f)
                    {
                        bool left = (int)(t / period) % 2 == 1;
                        car.Drive(new HandlingInput { Steer = left ? -1f : 1f, Throttle = 1f }, 0.1f);
                    }

                    Assert.That(car.Model.IsDrifting, Is.False);
                    Assert.That(car.PeakSlip, Is.LessThan(_handling.DriftSlipAngle),
                        $"From {speed} m/s, turning every {period} s.");
                }
            }
        }

        [TestCase(0f, 1f)]
        [TestCase(7f, 0.15f)]
        [TestCase(8f, 0f)]
        [TestCase(30f, 1f)]
        public void AGrippedFullLockTurnDoesNotSlideTheRear(float speed, float throttle)
        {
            var car = new Car(_handling, speed);
            for (int i = 0; i < 200; i++)
            {
                car.Drive(new HandlingInput { Throttle = throttle, Steer = 1f }, Step);
                Assert.That(car.Model.IsRearSliding, Is.False,
                    $"The rear was called sliding at {car.Speed:0.0} m/s.");
            }
        }

        [Test]
        public void ReversingOnFullLockDoesNotSlideTheRear()
        {
            var car = new Car(_handling, 0f);
            for (int i = 0; i < 200; i++)
            {
                car.Drive(Tap, Step);
                Assert.That(car.Model.IsRearSliding, Is.False);
            }

            Assert.That(car.Motion.ForwardSpeed, Is.InRange(-_handling.MaxReverseSpeed - 0.01f, -1f));
        }

        [Test]
        public void ADriftIsOneSlideFromStartToEnd()
        {
            Car car = Drifting(30f);
            bool sliding = car.Model.IsRearSliding;
            Assert.That(sliding, Is.True);

            int changes = 0;
            for (int i = 0; i < 150; i++)
            {
                car.Drive(i < 50 ? Turn : LetGo, Step);
                changes += car.Model.IsRearSliding != sliding ? 1 : 0;
                sliding = car.Model.IsRearSliding;
            }

            Assert.That(changes, Is.EqualTo(1), "One slide must stop once, without flicker.");
        }
    }
}
