using System;
using NUnit.Framework;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The pace proof for the drift. A drift is not just a way to make the car
    /// rotate: it has to be the quickest way through the hairpin and a slower
    /// way through the fast sweepers, or it is decoration. Both runs use the
    /// same pure model, the same Track, and the same driver; the only difference
    /// is the handbrake pull and the slide the driver holds afterwards.
    ///
    /// The car is integrated as a planar rigid body in world space rather than
    /// with the small-angle shortcut the other handling tests use. That keeps
    /// the work the lateral forces do against the car's sideways velocity, so a
    /// drift pays the speed it should pay in a fast corner.
    /// </summary>
    [TestFixtureSource(typeof(EveryCar))]
    public sealed class DriftPaceTests
    {
        private readonly HandlingConfig _handling;

        public DriftPaceTests(string car) => _handling = EveryCar.Handling(car);

        /// <summary>This car's lateral grip against the reference car's.</summary>
        private float GripShare => _handling.FrontLateralGrip / HandlingConfig.Default.FrontLateralGrip;

        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        // One drift technique, used at both corners: a quarter-second pull at
        // the entry, then throttle and counter-steer to hold the slide.
        private const float PulseSeconds = 0.25f;
        private const float PulseSteer = 0.4f;
        private const float DriftSlipAngle = 20f;

        // The grip driver commits to the car's whole lateral envelope. The
        // AI's 8 m/s² is deliberately conservative; this is the "grip it" run.
        private const float TargetLateralAcceleration = 14f;

        private sealed class Run
        {
            public bool Completed;
            public float SectionTime;
            public float PeakSlip;
            public float MaxLateralOffset;
            public float ExitSpeed;
        }

        [Test]
        public void HandbrakeDriftIsQuickerThroughTheHairpin()
        {
            TrackPath path = TrackPath.FromControlPoints(TrackLayout.Default());
            Run grip = Drive(path, 950f, 1000f, 1055f, 18f, drift: false);
            Run drift = Drive(path, 950f, 1000f, 1055f, 18f, drift: true);

            Assert.That(grip.Completed, Is.True, "The gripping run never reached the hairpin exit.");
            Assert.That(drift.Completed, Is.True, "The drifting run never reached the hairpin exit.");
            Assert.That(grip.PeakSlip, Is.LessThan(_handling.DriftSlipAngle),
                "The gripping run should not be a drift.");
            Assert.That(drift.PeakSlip, Is.GreaterThan(_handling.DriftSlipAngle),
                "The handbrake run must actually drift.");
            Assert.That(drift.MaxLateralOffset, Is.LessThan(TrackShape.Default.HalfWidth),
                "The drifting run left the Road.");
            TestContext.WriteLine(
                "Hairpin: grip " + grip.SectionTime.ToString("0.00") + "s, drift " +
                drift.SectionTime.ToString("0.00") + "s, peak slip " +
                drift.PeakSlip.ToString("0") + " degrees.");
            Assert.That(drift.SectionTime, Is.LessThan(grip.SectionTime * 0.97f),
                "The drift took " + drift.SectionTime.ToString("0.00") +
                "s through the hairpin, the grip took " + grip.SectionTime.ToString("0.00") + "s.");
        }

        [Test]
        public void DriftingTheSweeperIsSlower()
        {
            AssertSweeperIsSlower(500f, 540f, 575f, 34f, DriftSlipAngle, "Sweeper");
        }

        [Test]
        public void DriftingTheOtherSweeperIsSlower()
        {
            // A longer, faster sweeper is taken with less angle than the
            // hairpin; the same pull at 20 degrees runs wide.
            AssertSweeperIsSlower(430f, 470f, 545f, 32f, 10f, "Other sweeper");
        }

        private void AssertSweeperIsSlower(
            float start,
            float entry,
            float exit,
            float entrySpeed,
            float slipAngle,
            string name)
        {
            TrackPath path = TrackPath.FromControlPoints(TrackLayout.Default());
            Run grip = Drive(path, start, entry, exit, entrySpeed, drift: false);
            Run drift = Drive(path, start, entry, exit, entrySpeed, drift: true, slipAngle);

            Assert.That(grip.Completed, Is.True, "The gripping run never reached the " + name + " exit.");
            Assert.That(drift.Completed, Is.True, "The drifting run never reached the " + name + " exit.");
            Assert.That(grip.PeakSlip, Is.LessThan(_handling.DriftSlipAngle),
                "The gripping run should not be a drift.");
            Assert.That(drift.PeakSlip, Is.GreaterThan(_handling.DriftSlipAngle),
                "The handbrake run must actually drift.");
            Assert.That(drift.MaxLateralOffset, Is.LessThan(TrackShape.Default.HalfWidth),
                "The drifting run left the Road.");
            TestContext.WriteLine(
                name + ": grip " + grip.SectionTime.ToString("0.00") + "s, drift " +
                drift.SectionTime.ToString("0.00") + "s, peak slip " +
                drift.PeakSlip.ToString("0") + " degrees.");
            Assert.That(drift.SectionTime, Is.GreaterThan(grip.SectionTime * 1.05f),
                "The drift took " + drift.SectionTime.ToString("0.00") +
                "s through the " + name + ", the grip took " +
                grip.SectionTime.ToString("0.00") + "s; a drift must cost time there.");
        }

        /// <summary>
        /// Drives the section from <paramref name="start"/> to
        /// <paramref name="exit"/>, timing only the part between the entry and
        /// the exit. The drift run pulls the handbrake once at the entry and
        /// then holds a slide; the grip run uses the same steering and speed
        /// controller with no handbrake at all.
        /// </summary>
        private Run Drive(
            TrackPath path,
            float start,
            float entry,
            float exit,
            float entrySpeed,
            bool drift,
            float slipAngle = DriftSlipAngle)
        {
            Vector3 position = path.SamplePosition(start);
            Vector3 direction = path.SampleDirection(start);
            float heading = Mathf.Atan2(direction.x, direction.z);
            float forwardSpeed = entrySpeed;
            float lateralSpeed = 0f;
            float yawRate = 0f;

            var model = new ArcadeHandlingModel(_handling);
            var run = new Run();
            float time = 0f;
            float timeIn = -1f;
            float timeOut = -1f;

            bool engaged = false;
            float pulse = 0f;
            float turnSign = 1f;

            for (int step = 0; step < 50 * 60; step++)
            {
                TrackProjection projection = path.Project(position);
                float distance = projection.Distance;
                run.MaxLateralOffset = Mathf.Max(run.MaxLateralOffset, Mathf.Abs(projection.LateralOffset));

                float speed = Mathf.Sqrt(forwardSpeed * forwardSpeed + lateralSpeed * lateralSpeed);
                float lookahead = Mathf.Clamp(speed * 0.55f, 8f, 24f);
                Vector3 target = path.SamplePosition(distance + lookahead);
                Vector3 toTarget = target - position;
                toTarget.y = 0f;
                float pathSteer = Mathf.Clamp(
                    Wrap(Mathf.Atan2(toTarget.x, toTarget.z) - heading) / 0.35f, -1f, 1f);

                float curvature = MaxCurvatureAhead(path, distance);
                float targetSpeed = Mathf.Min(
                    48f, Mathf.Sqrt(TargetLateralAcceleration * GripShare / Mathf.Max(curvature, 0.0001f)));
                var input = new HandlingInput
                {
                    Steer = pathSteer,
                    Throttle = Mathf.Clamp01((targetSpeed - speed) / 4f),
                    Brake = Mathf.Clamp01((speed - targetSpeed) / 6f)
                };

                float toEntry = entry - distance;
                bool inSection = distance >= entry && distance <= exit;

                if (drift)
                {
                    if (!engaged && toEntry > 0f && toEntry < 8f && speed > 12f)
                    {
                        engaged = true;
                        pulse = 0f;
                        turnSign = SignedCurvature(path, distance + 8f) >= 0f ? 1f : -1f;
                    }

                    if (engaged && pulse < PulseSeconds)
                    {
                        pulse += Step;
                        input = new HandlingInput
                        {
                            Steer = turnSign * PulseSteer,
                            Handbrake = true
                        };
                    }
                    else if (engaged && inSection)
                    {
                        float travel = Mathf.Atan2(
                            path.SampleDirection(distance).x, path.SampleDirection(distance).z);
                        float targetHeading = travel + turnSign * slipAngle * Mathf.Deg2Rad;
                        input = new HandlingInput
                        {
                            Steer = Mathf.Clamp(Wrap(targetHeading - heading) / 0.25f, -1f, 1f),
                            Throttle = Mathf.Clamp((entrySpeed - speed) / 3f, 0.35f, 1f),
                            Brake = Mathf.Clamp01((speed - entrySpeed) / 5f)
                        };
                    }
                    else if (engaged)
                    {
                        input = new HandlingInput { Steer = pathSteer, Throttle = 0.4f };
                    }
                }

                time += Step;
                Integrate(
                    model, ref position, ref heading, ref forwardSpeed, ref lateralSpeed, ref yawRate,
                    input);
                run.PeakSlip = Mathf.Max(run.PeakSlip, Mathf.Abs(model.SlipAngleDegrees));

                if (timeIn < 0f && distance >= entry)
                {
                    timeIn = time;
                }

                if (timeIn >= 0f && distance >= exit)
                {
                    timeOut = time;
                    break;
                }
            }

            run.Completed = timeOut >= 0f;
            run.SectionTime = run.Completed ? timeOut - timeIn : 0f;
            run.ExitSpeed = Mathf.Sqrt(forwardSpeed * forwardSpeed + lateralSpeed * lateralSpeed);
            return run;
        }

        /// <summary>
        /// One fixed step of a planar car: the model's forces act in the body
        /// frame, the body's velocity is in world space, and the yaw moment
        /// turns the heading. The lateral force therefore does work against the
        /// sideways velocity, which is what makes a slide scrub speed.
        /// </summary>
        private static void Integrate(
            ArcadeHandlingModel model,
            ref Vector3 position,
            ref float heading,
            ref float forwardSpeed,
            ref float lateralSpeed,
            ref float yawRate,
            HandlingInput input)
        {
            HandlingForces forces = model.Step(
                new VehicleMotion
                {
                    ForwardSpeed = forwardSpeed,
                    LateralSpeed = lateralSpeed,
                    YawRate = yawRate
                },
                input,
                Step);

            Vector3 forward = new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading));
            Vector3 right = new Vector3(Mathf.Cos(heading), 0f, -Mathf.Sin(heading));
            Vector3 velocity = forward * forwardSpeed + right * lateralSpeed;
            velocity += (forward * forces.DriveForce + right * forces.LateralForce) * (Step / Mass);

            yawRate += forces.YawAcceleration * Step;
            heading += yawRate * Step;

            forward = new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading));
            right = new Vector3(Mathf.Cos(heading), 0f, -Mathf.Sin(heading));
            forwardSpeed = Vector3.Dot(velocity, forward);
            lateralSpeed = Vector3.Dot(velocity, right);
            position += velocity * Step;
        }

        private static float MaxCurvatureAhead(TrackPath path, float distance)
        {
            float worst = 0f;
            for (float ahead = 0f; ahead <= 30f; ahead += 4f)
            {
                worst = Mathf.Max(worst, Mathf.Abs(SignedCurvature(path, distance + ahead)));
            }

            return worst;
        }

        /// <summary>Signed curvature over a 12-metre window; positive turns right.</summary>
        private static float SignedCurvature(TrackPath path, float distance)
        {
            Vector3 before = path.SampleDirection(distance - 6f);
            Vector3 after = path.SampleDirection(distance + 6f);
            return Mathf.Atan2(Vector3.Dot(Vector3.Cross(before, after), Vector3.up),
                Vector3.Dot(before, after)) / 12f;
        }

        private static float Wrap(float angle)
        {
            while (angle > Mathf.PI)
            {
                angle -= Mathf.PI * 2f;
            }

            while (angle < -Mathf.PI)
            {
                angle += Mathf.PI * 2f;
            }

            return angle;
        }
    }
}
