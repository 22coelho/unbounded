using NUnit.Framework;
using Unbounded.AI;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The pace proof for the drift: it has to be the quickest way round the real
    /// corners and a slower way through a gentle bend, or it is decoration. The
    /// same driver takes the same Track in the same car, once drifting and once
    /// told never to.
    /// </summary>
    [TestFixtureSource(typeof(EveryCar))]
    public sealed class DriftPaceTests
    {
        private readonly HandlingConfig _handling;

        public DriftPaceTests(string car) => _handling = EveryCar.Handling(car);

        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        // The two hairpins, from the braking for the first to the end of the second.
        private const float HairpinsStart = 820f;
        private const float HairpinsEnd = 1060f;

        private sealed class Run
        {
            public float Seconds;
            public float PeakSlip;
            public float WidestOffset;
        }

        [Test]
        public void DriftingIsQuickerThroughTheHairpins()
        {
            Run grip = DriveHairpins(drift: false);
            Run drift = DriveHairpins(drift: true);

            TestContext.WriteLine($"grip {grip.Seconds:0.00}s, drift {drift.Seconds:0.00}s, " +
                                  $"peak slip {drift.PeakSlip:0} degrees");
            Assert.That(grip.PeakSlip, Is.LessThan(_handling.DriftSlipAngle));
            Assert.That(drift.PeakSlip, Is.GreaterThan(_handling.DriftSlipAngle + 5f));
            Assert.That(drift.WidestOffset, Is.LessThan(TrackShape.Default.HalfWidth), "The drift left the Road.");
            Assert.That(drift.Seconds, Is.LessThan(grip.Seconds * 0.9f));
        }

        [Test]
        public void GrippingIsQuickerThroughAGentleBend()
        {
            const float speed = 32f;
            const float radius = 130f;
            var grip = new ArcadeHandlingModel(_handling);
            var drift = new ArcadeHandlingModel(_handling);
            var gripped = new VehicleMotion { ForwardSpeed = speed };
            var drifted = gripped;

            // Just enough steering for the bend, against a drift at its widest.
            float angle = Mathf.Rad2Deg * _handling.WheelBase / radius / _handling.MaxSteeringAngle;
            for (int i = 0; i < 100; i++)
            {
                Integrate(ref gripped, grip.Step(gripped, new HandlingInput { Steer = angle * 1.6f, Throttle = 1f }, Step));
                Integrate(ref drifted, drift.Step(drifted, new HandlingInput
                {
                    Steer = i < 15 ? 1f : 0.25f,
                    Throttle = 1f,
                    Drift = i < 10
                }, Step));
            }

            Assert.That(grip.IsRearSliding, Is.False);
            Assert.That(drift.IsDrifting, Is.True);
            Assert.That(Speed(gripped), Is.GreaterThan(Speed(drifted) + 1f));
        }

        private Run DriveHairpins(bool drift)
        {
            TrackPath path = TrackPath.FromControlPoints(TrackLayout.Default(), 32);
            RacingLine line = RacingLine.FromCentreline(path, TrackShape.Default);
            float gripShare = _handling.FrontLateralGrip / HandlingConfig.Default.FrontLateralGrip;

            AiConfig config = AiConfig.Default;
            config.LateralAccelerationBudget *= gripShare;
            config.DriftAcceleration *= gripShare;
            config.NitroMinSpeed = float.MaxValue;
            if (!drift)
            {
                config.DriftCurvature = float.MaxValue;
            }

            var driver = new RacingLineFollower(config);
            var model = new ArcadeHandlingModel(_handling);
            var run = new Run();
            Vector3 position = line.SamplePosition(HairpinsStart);
            Quaternion rotation = Quaternion.LookRotation(line.SampleDirection(HairpinsStart), Vector3.up);
            var motion = new VehicleMotion { ForwardSpeed = 30f };

            while (line.Project(position) < HairpinsEnd)
            {
                AiControls controls = driver.Step(
                    new AiSituation
                    {
                        Position = position,
                        Forward = rotation * Vector3.forward,
                        ForwardSpeed = motion.ForwardSpeed,
                        Velocity = rotation * new Vector3(motion.LateralSpeed, 0f, motion.ForwardSpeed),
                        DriftDirection = model.DriftDirection,
                        CorneringGripUse = model.CorneringGripUse
                    },
                    line,
                    Step);
                HandlingForces forces = model.Step(
                    motion,
                    new HandlingInput
                    {
                        Throttle = controls.Throttle,
                        Brake = controls.Brake,
                        Steer = controls.Steer,
                        Drift = controls.Drift
                    },
                    Step);

                Integrate(ref motion, forces);
                rotation *= Quaternion.Euler(0f, motion.YawRate * Step * Mathf.Rad2Deg, 0f);
                position += rotation * new Vector3(motion.LateralSpeed, 0f, motion.ForwardSpeed) * Step;

                run.Seconds += Step;
                run.PeakSlip = Mathf.Max(run.PeakSlip, Mathf.Abs(model.SlipAngleDegrees));
                run.WidestOffset = Mathf.Max(run.WidestOffset, Mathf.Abs(path.Project(position).LateralOffset));
                Assert.That(run.Seconds, Is.LessThan(30f), "The driver never reached the end of the hairpins.");
            }

            return run;
        }

        private static float Speed(VehicleMotion motion) =>
            Mathf.Sqrt(motion.ForwardSpeed * motion.ForwardSpeed + motion.LateralSpeed * motion.LateralSpeed);

        private static void Integrate(ref VehicleMotion motion, HandlingForces forces)
        {
            motion.ForwardSpeed += (forces.DriveForce / Mass + motion.YawRate * motion.LateralSpeed) * Step;
            motion.LateralSpeed += (forces.LateralForce / Mass - motion.YawRate * motion.ForwardSpeed) * Step;
            motion.YawRate += forces.YawAcceleration * Step;
        }
    }
}
