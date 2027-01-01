using NUnit.Framework;
using Unbounded.AI;
using Unbounded.Core;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Unbounded.Tests.EditMode
{
    public sealed class TrafficPlannerTests
    {
        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        /// <summary>A straight Road of a chosen width, so only traffic decides what the driver does.</summary>
        private sealed class StraightRoad : IRacingLine
        {
            private readonly float _halfWidth;

            public StraightRoad(float halfWidth = 6.5f)
            {
                _halfWidth = halfWidth;
            }

            public float Length => 2000f;

            public Vector3 SamplePosition(float distance) => new Vector3(0f, 0f, distance);

            public Vector3 SampleDirection(float distance) => Vector3.forward;

            public float Project(Vector3 position) => position.z;

            public void SampleRoad(float distance, out float left, out float right)
            {
                left = _halfWidth;
                right = _halfWidth;
            }
        }

        private static NearbyCar Car(float distance, float lateral = 0f, float speed = 0f) => new NearbyCar
        {
            Position = new Vector3(lateral, 0f, distance),
            Velocity = Vector3.forward * speed
        };

        private static AiSituation Among(float distance, float speed, params NearbyCar[] cars) => new AiSituation
        {
            Position = new Vector3(0f, 0f, distance),
            Forward = Vector3.forward,
            ForwardSpeed = speed,
            NearbyCars = cars,
            NearbyCarCount = cars.Length
        };

        private struct Run
        {
            public float Distance;
            public float Speed;
            public float ClosestBeside;
            public float SlowestBefore;
            public float WidestOffset;
            public int LockedSteps;
        }

        /// <summary>Drives the real follower and handling model at a fixed set of stopped cars.</summary>
        private static Run Drive(IRacingLine road, float seconds, float speed, params NearbyCar[] cars)
        {
            var follower = new RacingLineFollower(AiConfig.Default);
            var model = new ArcadeHandlingModel(HandlingConfig.Default);
            var motion = new VehicleMotion { ForwardSpeed = speed };
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            var run = new Run { ClosestBeside = float.MaxValue, SlowestBefore = speed };

            for (int i = 0; i < Mathf.RoundToInt(seconds / Step); i++)
            {
                AiControls controls = follower.Step(
                    new AiSituation
                    {
                        Position = position,
                        Forward = rotation * Vector3.forward,
                        ForwardSpeed = motion.ForwardSpeed,
                        CorneringGripUse = model.CorneringGripUse,
                        NearbyCars = cars,
                        NearbyCarCount = cars.Length
                    },
                    road,
                    Step);

                HandlingForces forces = model.Step(
                    motion,
                    new HandlingInput
                    {
                        Throttle = controls.Throttle,
                        Brake = controls.Brake,
                        Steer = controls.Steer
                    },
                    Step);

                motion.ForwardSpeed += (forces.DriveForce / Mass + motion.YawRate * motion.LateralSpeed) * Step;
                motion.LateralSpeed += (forces.LateralForce / Mass - motion.YawRate * motion.ForwardSpeed) * Step;
                motion.YawRate += forces.YawAcceleration * Step;
                rotation *= Quaternion.Euler(0f, motion.YawRate * Step * Mathf.Rad2Deg, 0f);
                position += rotation * new Vector3(motion.LateralSpeed, 0f, motion.ForwardSpeed) * Step;

                run.WidestOffset = Mathf.Max(run.WidestOffset, Mathf.Abs(position.x));
                run.LockedSteps += model.IsFrontLocked || model.IsRearLocked ? 1 : 0;
                foreach (NearbyCar car in cars)
                {
                    if (Mathf.Abs(car.Position.z - position.z) < TrafficPlanner.CarLength)
                    {
                        run.ClosestBeside = Mathf.Min(run.ClosestBeside, Mathf.Abs(car.Position.x - position.x));
                    }

                    if (position.z < car.Position.z)
                    {
                        run.SlowestBefore = Mathf.Min(run.SlowestBefore, motion.ForwardSpeed);
                    }
                }
            }

            run.Distance = position.z;
            run.Speed = motion.ForwardSpeed;
            return run;
        }

        [Test]
        public void TheOpponentGoesRoundAStoppedCarWithoutSlowing()
        {
            Run run = Drive(new StraightRoad(), 8f, 30f, Car(120f));

            Assert.That(run.Distance, Is.GreaterThan(200f), "The opponent never got past the stopped car.");
            Assert.That(run.ClosestBeside, Is.GreaterThan(TrafficPlanner.OverlapWidth),
                $"The opponent passed {run.ClosestBeside:0.0}m from the stopped car's centre and hit it.");
            Assert.That(run.SlowestBefore, Is.GreaterThan(27f),
                "With an open Road there is no reason to lose speed.");
            Assert.That(run.WidestOffset, Is.LessThan(5.5f), "The opponent left the Road to pass.");
            Assert.That(run.LockedSteps, Is.Zero);
        }

        [Test]
        public void TheOpponentStopsBehindACarItCannotPass()
        {
            Run run = Drive(new StraightRoad(halfWidth: 3f), 12f, 30f, Car(150f));

            Assert.That(run.Distance, Is.LessThan(150f - TrafficPlanner.CarLength),
                "The opponent drove into a car that blocks the Road.");
            Assert.That(run.LockedSteps, Is.Zero, "It must slow in time without locking an axle.");
        }

        [Test]
        public void TheOpponentThreadsBetweenCarsOnlyWhereItFits()
        {
            Run run = Drive(new StraightRoad(), 8f, 30f, Car(120f, -3.2f), Car(120f, 0.4f));

            Assert.That(run.Distance, Is.GreaterThan(200f));
            Assert.That(run.ClosestBeside, Is.GreaterThan(TrafficPlanner.OverlapWidth),
                "The free side was the right one.");
        }

        [Test]
        public void TheOpponentSlowsWhenItHasToCrossTheWholeWidthOfAStoppedCar()
        {
            Run run = Drive(new StraightRoad(), 8f, 30f, Car(45f, 1.5f), Car(45f, -1.5f));

            Assert.That(run.ClosestBeside, Is.GreaterThan(TrafficPlanner.OverlapWidth),
                $"The opponent passed {run.ClosestBeside:0.0}m from a stopped car's centre and hit it.");
            Assert.That(run.Distance, Is.GreaterThan(100f), "The opponent never got past the stopped cars.");
        }

        [Test]
        public void ACarComingAlongsideDoesNotPushTheOpponentInFrontOfAStoppedOne()
        {
            var planner = new TrafficPlanner(AiConfig.Default);
            var road = new StraightRoad(halfWidth: 9f);

            for (int i = 0; i < 50; i++)
            {
                planner.Step(
                    Among(100f, 25f, Car(130f, 3.4f), Car(97f, -0.9f, 27f)), road, 100f, 25f, Step);
            }

            Assert.That(planner.Offset, Is.LessThan(3.4f - TrafficPlanner.OverlapWidth),
                "The way past the stopped car was clear until the opponent moved over.");
        }

        [Test]
        public void CarsThatDoNotMatterLeaveTheOpponentOnItsLine()
        {
            var planner = new TrafficPlanner(AiConfig.Default);
            var road = new StraightRoad();

            for (int i = 0; i < 100; i++)
            {
                planner.Step(
                    Among(100f, 30f, Car(140f, 0f, 45f), Car(70f, 0f, 20f), Car(900f)), road, 100f, 30f, Step);
            }

            Assert.That(planner.Offset, Is.Zero, "A faster car ahead and cars behind are not in the way.");
            Assert.That(float.IsPositiveInfinity(planner.SpeedLimit), Is.True);
        }

        [Test]
        public void ACarBesideTheOpponentDoesNotMakeItStop()
        {
            var planner = new TrafficPlanner(AiConfig.Default);
            planner.Step(Among(100f, 5f, Car(100.5f, 1.9f)), new StraightRoad(), 100f, 5f, Step);

            Assert.That(planner.SpeedLimit, Is.GreaterThan(5f),
                "Stopping side by side with a stopped car would leave both there for good.");
        }

        /// <summary>
        /// At the same distance the faster driver needs more room to slow. Without
        /// it, a car that corners well runs into the back of one that brakes early.
        /// </summary>
        [Test]
        public void AFasterOpponentLeavesRoomToSlowBehindACar()
        {
            Assert.That(LimitBehind(27f), Is.LessThan(LimitBehind(23f) - 0.3f));

            float LimitBehind(float speed)
            {
                var planner = new TrafficPlanner(AiConfig.Default);
                planner.Step(Among(100f, speed, Car(110f, 0f, 22f)), new StraightRoad(2f), 100f, speed, Step);
                return planner.SpeedLimit;
            }
        }

        [Test]
        public void ACarThatWasJustResetIsDrivenThroughNotWaitedFor()
        {
            var planner = new TrafficPlanner(AiConfig.Default);
            planner.Step(Among(100f, 20f, Car(101f, 0.3f)), new StraightRoad(), 100f, 20f, Step);

            Assert.That(float.IsPositiveInfinity(planner.SpeedLimit), Is.True,
                "Cars only overlap while a reset one is passed through; stopping inside it keeps it that way.");
        }

        [Test]
        public void PlanningAroundTrafficAllocatesNothing()
        {
            var follower = new RacingLineFollower(AiConfig.Default);
            var road = new StraightRoad();
            AiSituation situation = Among(100f, 30f, Car(140f), Car(150f, 3f), Car(98f, 2.5f, 30f));
            follower.Step(situation, road, Step);

            Assert.That(() => { follower.Step(situation, road, Step); }, Is.Not.AllocatingGCMemory());
        }
    }
}
