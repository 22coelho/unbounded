using NUnit.Framework;
using Unbounded.AI;
using Unbounded.Core;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// Two opponents of nearly the same pace on the real Track, driven by the
    /// real follower and handling model without the physics scene.
    /// </summary>
    public sealed class OpponentPassingTests
    {
        private const float Mass = 1200f;

        /// <summary>About as long as three Laps take.</summary>
        private const float RaceSeconds = 320f;

        private const float Step = 1f / 50f;
        private const float HalfCarWidth = 0.9f;

        private sealed class Racer
        {
            public readonly RacingLineFollower Driver;
            public readonly ArcadeHandlingModel Model = new ArcadeHandlingModel(HandlingConfig.Default);
            public readonly NearbyCar[] Others = new NearbyCar[1];
            public Vector3 Position;
            public Quaternion Rotation;
            public VehicleMotion Motion;
            public float Progress;
            public float LastDistance;

            public Racer(IRacingLine line, float distance, float speed, float form)
            {
                Driver = new RacingLineFollower(AiConfig.Default) { Form = form };
                Position = line.SamplePosition(distance);
                Rotation = Quaternion.LookRotation(line.SampleDirection(distance), Vector3.up);
                Motion = new VehicleMotion { ForwardSpeed = speed };
                Progress = distance;
                LastDistance = distance;
            }

            public Vector3 Velocity => Rotation * new Vector3(Motion.LateralSpeed, 0f, Motion.ForwardSpeed);

            public HandlingInput Drive(IRacingLine line, Racer other)
            {
                Others[0] = new NearbyCar { Position = other.Position, Velocity = other.Velocity };
                AiControls controls = Driver.Step(
                    new AiSituation
                    {
                        Position = Position,
                        Forward = Rotation * Vector3.forward,
                        ForwardSpeed = Motion.ForwardSpeed,
                        Velocity = Velocity,
                        DriftDirection = Model.DriftDirection,
                        CorneringGripUse = Model.CorneringGripUse,
                        NitroCharge = Model.NitroCharge,
                        NitroLockedOut = Model.IsNitroLockedOut,
                        NearbyCars = Others,
                        NearbyCarCount = 1
                    },
                    line,
                    Step);
                return new HandlingInput
                {
                    Throttle = controls.Throttle,
                    Brake = controls.Brake,
                    Steer = controls.Steer,
                    Nitro = controls.Nitro,
                    Drift = controls.Drift
                };
            }

            public void Move(IRacingLine line, HandlingInput input)
            {
                HandlingForces forces = Model.Step(Motion, input, Step);
                Motion.ForwardSpeed += (forces.DriveForce / Mass + Motion.YawRate * Motion.LateralSpeed) * Step;
                Motion.LateralSpeed += (forces.LateralForce / Mass - Motion.YawRate * Motion.ForwardSpeed) * Step;
                Motion.YawRate += forces.YawAcceleration * Step;
                Rotation *= Quaternion.Euler(0f, Motion.YawRate * Step * Mathf.Rad2Deg, 0f);
                Position += Velocity * Step;

                float distance = line.Project(Position);
                float half = line.Length * 0.5f;
                Progress += Mathf.Repeat(distance - LastDistance + half, line.Length) - half;
                LastDistance = distance;
            }
        }

        [Test]
        public void ADriverInBetterFormPassesTheOneJustAheadWithoutAHit()
        {
            RacingLine line = RacingLine.FromCentreline(
                TrackPath.FromControlPoints(TrackLayout.Default(), 32), TrackShape.Default);
            const float speed = 20f;

            // From all round the Track, as each place asks for a different pass. How
            // long one pass takes turns on the smallest change, so no single start
            // is held to the time: most of them are.
            int starts = 0;
            int passed = 0;
            for (float start = 100f; start <= 3500f; start += 170f)
            {
                var slower = new Racer(line, start + 9f, speed, -DriverForm.RaceRange);
                var quicker = new Racer(line, start, speed, DriverForm.RaceRange);

                float seconds = 0f;
                int touching = 0;
                while (quicker.Progress - slower.Progress < 2f * TrafficPlanner.CarLength && seconds < RaceSeconds)
                {
                    HandlingInput first = slower.Drive(line, quicker);
                    HandlingInput second = quicker.Drive(line, slower);
                    slower.Move(line, first);
                    quicker.Move(line, second);
                    seconds += Step;
                    touching += Overlap(slower, quicker) ? 1 : 0;
                }

                starts++;
                passed += quicker.Progress > slower.Progress + TrafficPlanner.CarLength ? 1 : 0;
                Assert.That(touching, Is.Zero, $"From {start:0}m the cars touched on the way past.");
            }

            Assert.That(passed, Is.GreaterThanOrEqualTo(starts * 2 / 3),
                $"The quicker driver got past within a Race from only {passed} of {starts} places.");
        }

        /// <summary>Whether two car bodies overlap, tested along the axes of both.</summary>
        private static bool Overlap(Racer a, Racer b)
        {
            Vector3 between = b.Position - a.Position;
            between.y = 0f;
            return OverlapAlong(a.Rotation * Vector3.forward, between, a, b) &&
                   OverlapAlong(a.Rotation * Vector3.right, between, a, b) &&
                   OverlapAlong(b.Rotation * Vector3.forward, between, a, b) &&
                   OverlapAlong(b.Rotation * Vector3.right, between, a, b);
        }

        private static bool OverlapAlong(Vector3 axis, Vector3 between, Racer a, Racer b) =>
            Mathf.Abs(Vector3.Dot(axis, between)) <= Extent(axis, a) + Extent(axis, b);

        private static float Extent(Vector3 axis, Racer car) =>
            TrafficPlanner.CarLength * 0.5f * Mathf.Abs(Vector3.Dot(axis, car.Rotation * Vector3.forward)) +
            HalfCarWidth * Mathf.Abs(Vector3.Dot(axis, car.Rotation * Vector3.right));
    }
}
