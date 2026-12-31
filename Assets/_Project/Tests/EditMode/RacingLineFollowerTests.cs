using NUnit.Framework;
using Unbounded.AI;
using Unbounded.Core;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    public sealed class RacingLineFollowerTests
    {
        private const float Mass = 1200f;
        private const float Step = 1f / 50f;

        private static TrackPath CreateCentreline() => TrackPath.FromControlPoints(TrackLayout.Default(), 32);

        private static RacingLine CreateLine() => RacingLine.FromCentreline(CreateCentreline(), TrackShape.Default);

        /// <summary>A car sitting at a distance along the line, optionally displaced sideways.</summary>
        private static AiSituation At(
            IRacingLine line,
            float distance,
            float speed,
            float lateral = 0f,
            float playerAhead = 0f)
        {
            Vector3 forward = line.SampleDirection(distance);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            return new AiSituation
            {
                Position = line.SamplePosition(distance) + right * lateral,
                Forward = forward,
                ForwardSpeed = speed,
                PlayerProgressAhead = playerAhead
            };
        }

        /// <summary>
        /// A dead-straight line, so a decision about pace or a straight does
        /// not depend on where the circuit happens to put a corner.
        /// </summary>
        private sealed class StraightLine : IRacingLine
        {
            public float Length => 1000f;

            public Vector3 SamplePosition(float distance) => new Vector3(0f, 0f, distance);

            public Vector3 SampleDirection(float distance) => Vector3.forward;

            public void SampleRoad(float distance, out float left, out float right)
            {
                left = 6.5f;
                right = 6.5f;
            }

            public float Project(Vector3 position) => position.z;
        }

        /// <summary>
        /// A straight with one kink ahead, so braking for curvature is tested
        /// without depending on where the circuit puts its corners.
        /// </summary>
        private sealed class KinkedLine : IRacingLine
        {
            private const float BendAt = 100f;
            private static readonly Vector3 AfterBend =
                Quaternion.Euler(0f, 15f, 0f) * Vector3.forward;

            public float Length => 1000f;

            public Vector3 SamplePosition(float distance) => distance <= BendAt
                ? new Vector3(0f, 0f, distance)
                : new Vector3(0f, 0f, BendAt) + AfterBend * (distance - BendAt);

            public Vector3 SampleDirection(float distance) =>
                distance <= BendAt ? Vector3.forward : AfterBend;

            public void SampleRoad(float distance, out float left, out float right)
            {
                left = 6.5f;
                right = 6.5f;
            }

            public float Project(Vector3 position)
            {
                float after = Vector3.Dot(position - new Vector3(0f, 0f, BendAt), AfterBend);
                return after <= 0f ? position.z : BendAt + after;
            }
        }

        private static float DistanceFromLine(RacingLine line, Vector3 position)
        {
            Vector3 nearest = line.SamplePosition(line.Project(position));
            position.y = 0f;
            nearest.y = 0f;
            return Vector3.Distance(position, nearest);
        }

        private static void Drive(
            RacingLineFollower follower,
            ArcadeHandlingModel model,
            IRacingLine line,
            ref Vector3 position,
            ref Quaternion rotation,
            ref VehicleMotion motion)
        {
            AiControls controls = follower.Step(
                new AiSituation
                {
                    Position = position,
                    Forward = rotation * Vector3.forward,
                    ForwardSpeed = motion.ForwardSpeed,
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
                    Steer = controls.Steer
                },
                Step);

            motion.ForwardSpeed += (forces.DriveForce / Mass + motion.YawRate * motion.LateralSpeed) * Step;
            motion.LateralSpeed += (forces.LateralForce / Mass - motion.YawRate * motion.ForwardSpeed) * Step;
            motion.YawRate += forces.YawAcceleration * Step;

            rotation *= Quaternion.Euler(0f, motion.YawRate * Step * Mathf.Rad2Deg, 0f);
            position += rotation * new Vector3(motion.LateralSpeed, 0f, motion.ForwardSpeed) * Step;
        }

        [Test]
        public void TheOpponentSteersBackTowardsTheLineWhenDisplaced()
        {
            RacingLine line = CreateLine();
            var follower = new RacingLineFollower(AiConfig.Default);

            AiControls pushedRight = follower.Step(At(line, 40f, 20f, lateral: 6f), line, Step);
            AiControls pushedLeft = follower.Step(At(line, 40f, 20f, lateral: -6f), line, Step);

            Assert.That(pushedRight.Steer, Is.LessThan(-0.05f),
                "A car to the right of the line should steer left, back towards it.");
            Assert.That(pushedLeft.Steer, Is.GreaterThan(0.05f),
                "A car to the left of the line should steer right, back towards it.");
        }

        [Test]
        public void TheOpponentFindsTheLineAgainAfterBeingDisplaced()
        {
            RacingLine line = CreateLine();
            var follower = new RacingLineFollower(AiConfig.Default);
            var model = new ArcadeHandlingModel(HandlingConfig.Default);

            const float start = 40f;
            Vector3 forward = line.SampleDirection(start);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 position = line.SamplePosition(start) + right * 6f;
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            var motion = new VehicleMotion { ForwardSpeed = 18f };

            float first = DistanceFromLine(line, position);
            float last = first;

            for (int step = 0; step < 250; step++)
            {
                Drive(follower, model, line, ref position, ref rotation, ref motion);
                last = DistanceFromLine(line, position);
            }

            Assert.That(first, Is.EqualTo(6f).Within(0.2f));
            Assert.That(last, Is.LessThan(1f),
                $"The car was still {last:0.0}m off the line after five seconds.");
            Assert.That(last, Is.LessThan(first * 0.25f));
            Assert.That(motion.ForwardSpeed, Is.GreaterThan(5f),
                "Recovering should not mean stopping.");
        }

        [Test]
        public void TheOpponentBrakesBeforeATightCornerAndThrottlesOnAStraight()
        {
            var line = new KinkedLine();
            var follower = new RacingLineFollower(AiConfig.Default);

            // The kink is 40 metres ahead, still on the straight approach.
            AiControls approaching = follower.Step(At(line, 60f, 45f), line, Step);
            Assert.That(approaching.Brake, Is.GreaterThan(0.2f),
                "The car should already be on the brakes for the corner ahead.");
            Assert.That(approaching.Throttle, Is.Zero);

            var straightLine = new StraightLine();
            AiControls straight = follower.Step(At(straightLine, 40f, 20f), straightLine, Step);
            Assert.That(straight.Throttle, Is.GreaterThan(0.3f),
                "The car should be on the throttle down a straight.");
            Assert.That(straight.Brake, Is.Zero);
        }

        [Test]
        public void TheOpponentBrakesByTheDistanceToTheCornerAndNotOnSight()
        {
            var line = new KinkedLine();

            // The kink is at 100 metres. At 35 m/s the brakes need about half of
            // the road left here, so slowing already would only waste time.
            AiControls early = new RacingLineFollower(AiConfig.Default)
                .Step(At(line, 10f, 35f), line, Step);
            Assert.That(early.Brake, Is.Zero, "The corner is still too far away to brake for.");
            Assert.That(early.Throttle, Is.GreaterThan(0.3f),
                "The car should keep accelerating until its braking point.");

            AiControls late = new RacingLineFollower(AiConfig.Default)
                .Step(At(line, 60f, 35f), line, Step);
            Assert.That(late.Brake, Is.GreaterThan(0.2f),
                "Past its braking point the car should be on the brakes.");
        }

        [Test]
        public void TheOpponentBrakesOnlyWithTheGripTurningLeaves()
        {
            var line = new KinkedLine();
            AiSituation situation = At(line, 60f, 45f);

            situation.CorneringGripUse = 0.6f;
            AiControls leaning = new RacingLineFollower(AiConfig.Default).Step(situation, line, Step);
            Assert.That(leaning.Brake, Is.InRange(0.2f, 0.6f),
                "Tyres that are partly turning can still brake, but not with everything.");

            situation.CorneringGripUse = 1f;
            AiControls full = new RacingLineFollower(AiConfig.Default).Step(situation, line, Step);
            Assert.That(full.Brake, Is.Zero, "With the whole budget spent on turning, any brake would lock.");
        }

        [Test]
        public void TheOpponentStraightensToBrakeWhenItArrivesTooFast()
        {
            var line = new KinkedLine();
            var follower = new RacingLineFollower(AiConfig.Default);
            AiSituation situation = At(line, 60f, 45f, lateral: 6f);

            // On its line and off the brakes, the car winds on lock first.
            AiSituation slow = situation;
            slow.ForwardSpeed = 10f;
            float before = Mathf.Abs(follower.Step(slow, line, Step).Steer);

            situation.CorneringGripUse = 2f;
            float after = Mathf.Abs(follower.Step(situation, line, Step).Steer);
            Assert.That(before, Is.GreaterThan(0.1f));
            Assert.That(after, Is.LessThan(before * 0.5f),
                "Holding full lock on saturated tyres leaves nothing to brake with.");
        }

        [Test]
        public void CatchUpHelpsEveryOpponentInTheFieldAndStaysBounded()
        {
            // The five paces MainSceneBuilder gives the field.
            for (int slot = 0; slot < 5; slot++)
            {
                AiConfig config = AiConfig.Default;
                config.Pace = 0.93f + slot * 0.015f;
                var follower = new RacingLineFollower(config);

                Assert.That(follower.EffectivePace(400f), Is.GreaterThan(config.Pace + 0.02f),
                    $"Catch-up gave the {config.Pace:0.000} opponent almost nothing.");
                Assert.That(follower.EffectivePace(100000f),
                    Is.LessThanOrEqualTo(RacingLineFollower.CatchUpCeiling),
                    "Catch-up must stay bounded however far ahead the player is.");
                Assert.That(follower.EffectivePace(config.CatchUpGap), Is.EqualTo(config.Pace),
                    "Catch-up must wait until the player is far ahead.");
                Assert.That(follower.EffectivePace(-400f), Is.EqualTo(config.Pace),
                    "An opponent that leads must never be slowed.");
            }
        }

        [Test]
        public void TheOpponentBrakesWithoutPullingTheHandbrake()
        {
            var line = new KinkedLine();
            var follower = new RacingLineFollower(AiConfig.Default);

            AiControls braking = follower.Step(At(line, 60f, 45f), line, Step);
            Assert.That(braking.Brake, Is.GreaterThan(0.2f),
                "The opponent should be braking for the corner ahead.");
            Assert.That(braking.Handbrake, Is.False,
                "Opponents never pull the handbrake, even while braking hard.");

            // No point on the line and no speed may ask for it, so an opponent
            // cannot start a drift of its own.
            var scout = new RacingLineFollower(AiConfig.Default);
            foreach (float speed in new[] { 10f, 30f, 50f })
            {
                for (float distance = 0f; distance < line.Length; distance += 10f)
                {
                    AiControls controls = scout.Step(At(line, distance, speed), line, Step);
                    Assert.That(controls.Handbrake, Is.False,
                        $"The opponent pulled the handbrake at {distance:0}m and {speed:0} m/s.");
                }
            }
        }

        [Test]
        public void PaceOffsetsGiveTheFieldDifferentSpeeds()
        {
            // A straight, so the pace offset is not confused with a corner that
            // happens to be within the braking scan.
            var line = new StraightLine();
            AiConfig slowConfig = AiConfig.Default;
            slowConfig.Pace = 0.92f;
            AiConfig fastConfig = AiConfig.Default;
            fastConfig.Pace = 1f;

            var slow = new RacingLineFollower(slowConfig);
            var fast = new RacingLineFollower(fastConfig);

            // Between the two targets: the slow car is already over its pace,
            // the fast one still has room to run.
            const float speed = 57f;
            AiControls slowControls = slow.Step(At(line, 40f, speed), line, Step);
            AiControls fastControls = fast.Step(At(line, 40f, speed), line, Step);

            Assert.That(slowControls.Brake, Is.GreaterThan(0f),
                "The slowest opponent should hold its lower top speed.");
            Assert.That(fastControls.Throttle, Is.GreaterThan(0f),
                "The fastest opponent should still be accelerating.");
            Assert.That(fast.EffectivePace(0f), Is.GreaterThan(slow.EffectivePace(0f)));
        }

        [Test]
        public void CatchUpOnlyAppliesWhenThePlayerIsFarAheadAndNeverPastTheCar()
        {
            var line = new StraightLine();
            var follower = new RacingLineFollower(AiConfig.Default);

            Assert.That(follower.EffectivePace(0f), Is.EqualTo(AiConfig.Default.Pace).Within(0.0001f),
                "Catch-up must not fire while the player is alongside.");
            Assert.That(follower.EffectivePace(-400f), Is.EqualTo(AiConfig.Default.Pace).Within(0.0001f),
                "An opponent that leads must never be slowed to keep the Race close.");
            Assert.That(follower.EffectivePace(1000f), Is.LessThanOrEqualTo(RacingLineFollower.CatchUpCeiling),
                "Catch-up must not turn an opponent into a faster car than the player's.");

            // Just over its own pace: brakes normally, but throttles when the
            // player is a long way up the road.
            const float speed = 59f;
            AiControls alongside = follower.Step(At(line, 40f, speed), line, Step);
            AiControls chasing = follower.Step(At(line, 40f, speed, playerAhead: 400f), line, Step);

            Assert.That(alongside.Brake, Is.GreaterThan(0f));
            Assert.That(chasing.Throttle, Is.GreaterThan(0f),
                "Catch-up should let an opponent running behind the player push on.");
        }

        [Test]
        public void TheOpponentRunsThreeLapsWithoutStallingOrLeavingTheRoad()
        {
            RacingLine line = CreateLine();
            TrackPath centre = CreateCentreline();
            var follower = new RacingLineFollower(AiConfig.Default);
            var model = new ArcadeHandlingModel(HandlingConfig.Default);

            Vector3 position = line.SamplePosition(0f);
            Quaternion rotation = Quaternion.LookRotation(line.SampleDirection(0f), Vector3.up);
            var motion = new VehicleMotion();

            float previous = line.Project(position);
            float progress = 0f;
            float furthestFromCentre = 0f;
            float furthestFromLine = 0f;
            int stalledSteps = 0;
            float longestStall = 0f;
            int lockedSteps = 0;
            int lockRun = 0;
            int longestLock = 0;
            float lockedAt = 0f;
            int steps = 0;

            const int maxSteps = 50 * 240;
            for (; steps < maxSteps && progress < line.Length * 3f; steps++)
            {
                Drive(follower, model, line, ref position, ref rotation, ref motion);

                bool locked = model.IsFrontLocked || model.IsRearLocked;
                lockedSteps = locked ? lockedSteps + 1 : lockedSteps;
                if (locked)
                {
                    lockedAt = lockedSteps == 1 ? line.Project(position) : lockedAt;
                }
                lockRun = locked ? lockRun + 1 : 0;
                longestLock = Mathf.Max(longestLock, lockRun);

                float distance = line.Project(position);
                float advance = distance - previous;
                if (advance > line.Length * 0.5f)
                {
                    advance -= line.Length;
                }
                else if (advance < -line.Length * 0.5f)
                {
                    advance += line.Length;
                }

                progress += advance;
                previous = distance;

                furthestFromCentre = Mathf.Max(
                    furthestFromCentre,
                    Mathf.Abs(centre.Project(position).LateralOffset));

                furthestFromLine = Mathf.Max(furthestFromLine, DistanceFromLine(line, position));

                bool stalled = steps > 100 && Mathf.Abs(motion.ForwardSpeed) < 1f;
                stalledSteps = stalled ? stalledSteps + 1 : 0;
                longestStall = Mathf.Max(longestStall, stalledSteps * Step);
            }

            float seconds = steps * Step;

            Assert.That(progress, Is.GreaterThanOrEqualTo(line.Length * 3f),
                $"The opponent only covered {progress:0} of {line.Length * 3f:0} metres in {seconds:0} seconds.");
            Assert.That(furthestFromCentre, Is.LessThan(TrackShape.Default.HalfWidth),
                $"The opponent reached {furthestFromCentre:0.0}m from the Centreline, past the Road.");
            Assert.That(furthestFromLine, Is.LessThan(2f),
                $"The opponent wandered {furthestFromLine:0.0}m off the Racing line instead of following it.");
            Assert.That(longestStall, Is.LessThan(2f),
                $"The opponent sat still for {longestStall:0.0} seconds.");
            Assert.That(lockedSteps, Is.Zero,
                $"The opponent locked an axle for {lockedSteps} steps in {longestLock} consecutive " +
                $"steps, first at {lockedAt:0}m along the line.");
            Assert.That(seconds, Is.LessThan(180f),
                $"Three laps took {seconds:0} seconds, which is too slow for a Race.");
        }
    }
}
