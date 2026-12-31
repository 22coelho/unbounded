using NUnit.Framework;
using Unbounded.Track;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    public sealed class LapCounterTests
    {
        private const float LapLength = 1000f;
        private const int CheckpointCount = 4;

        private static CheckpointRoute CreateRoute() => new CheckpointRoute(LapLength, CheckpointCount);

        private static LapCounter CreateCounter(out CheckpointRoute route)
        {
            route = CreateRoute();
            return new LapCounter(route);
        }

        private static LapUpdate DriveForward(LapCounter counter, float from, float to, float step = 1f)
        {
            LapUpdate update = LapUpdate.None;
            for (float distance = from + step; distance <= to + 0.001f; distance += step)
            {
                update = counter.Advance(distance);
            }

            return update;
        }

        [Test]
        public void CheckpointsAreOrderedGatesAtFixedFractionsOfTheLap()
        {
            CheckpointRoute route = CreateRoute();

            Assert.That(route.Count, Is.EqualTo(CheckpointCount));
            Assert.That(route.LapLength, Is.EqualTo(LapLength));

            float previous = -1f;
            for (int i = 0; i < route.Count; i++)
            {
                Assert.That(route.FractionAt(i), Is.EqualTo((i + 1f) / (CheckpointCount + 1f)).Within(0.0001f),
                    $"Checkpoint {i} is not at its fixed fraction of the Lap.");
                Assert.That(route.DistanceAt(i), Is.GreaterThan(previous),
                    "Checkpoints must be ordered along the Track.");
                previous = route.DistanceAt(i);
            }
        }

        private static void DriveBackward(LapCounter counter, float from, float to)
        {
            for (float distance = from - 1f; distance >= to - 0.001f; distance -= 1f)
            {
                counter.Advance(distance);
            }
        }

        [Test]
        public void ReversingOverTheLinePutsTheCarBehindItUntilItReturns()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(5f);

            for (int i = 0; i < 4; i++)
            {
                DriveBackward(counter, 5f, -10f);
                Assert.That(counter.LapsBehindLine, Is.EqualTo(1));
                Assert.That(counter.StandingCheckpoints, Is.EqualTo(CheckpointCount));

                DriveForward(counter, -10f, 5f);
                Assert.That(counter.LapsBehindLine, Is.Zero);
                Assert.That(counter.StandingCheckpoints, Is.Zero);
            }

            Assert.That(counter.Lap, Is.Zero);
            Assert.That(DriveForward(counter, 5f, LapLength).LapCompleted, Is.True,
                "A Lap driven properly after the detour must still count.");
        }

        [Test]
        public void CheckpointsDoNotSurviveReversingOverTheLine()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(1f);
            DriveForward(counter, 1f, route.DistanceAt(CheckpointCount - 1) + 5f);

            DriveBackward(counter, route.DistanceAt(CheckpointCount - 1) + 5f, -10f);
            DriveForward(counter, -10f, 10f);

            Assert.That(counter.Lap, Is.Zero,
                "Backing up to the line with every Checkpoint taken must not complete a Lap.");
            Assert.That(counter.CheckpointsPassed, Is.Zero);
        }

        [Test]
        public void EveryLapBackedOverHasToBeReturned()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(5f);

            DriveBackward(counter, 5f, -LapLength - 5f);

            Assert.That(counter.LapsBehindLine, Is.EqualTo(2));
            DriveForward(counter, -LapLength - 5f, -LapLength + 5f);
            Assert.That(counter.LapsBehindLine, Is.EqualTo(1));
            Assert.That(counter.Lap, Is.Zero);
        }

        [Test]
        public void AResetToTheLineIsNoLongerBehindIt()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(5f);
            DriveBackward(counter, 5f, -100f);

            counter.ResetTo(counter.ResetDistance);

            Assert.That(counter.LapsBehindLine, Is.Zero);
            Assert.That(counter.Lap, Is.Zero);
        }

        [Test]
        public void AResetNeitherGivesNorTakesALapHoweverFarTheCarReversed()
        {
            for (float reversed = 5f; reversed < 2.5f * LapLength; reversed += 95f)
            {
                LapCounter counter = CreateCounter(out _);
                counter.Advance(0f);
                DriveForward(counter, 0f, LapLength + 5f);
                DriveBackward(counter, 5f, 5f - reversed);

                // The line the car last backed over is the one it returns to.
                int linesBackedOver = Mathf.FloorToInt((reversed - 5f) / LapLength) + (reversed > 5f ? 1 : 0);
                Assert.That(counter.LapsBehindLine, Is.EqualTo(linesBackedOver), $"{reversed} m back");
                counter.ResetTo(counter.ResetDistance);

                Assert.That(counter.LapsBehindLine, Is.EqualTo(Mathf.Max(0, linesBackedOver - 1)), $"{reversed} m back");
                Assert.That(counter.Lap, Is.EqualTo(1), $"{reversed} m back");
                Assert.That(counter.CheckpointsPassed, Is.Zero, "A reset must not take a Checkpoint.");

                DriveForward(counter, 0f, LapLength + 5f);
                Assert.That(counter.Lap, Is.EqualTo(2), "One Lap driven after the reset counts once.");
            }
        }

        [Test]
        public void AResetToACheckpointTakenBehindTheLineStaysBehindIt()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(5f);
            DriveBackward(counter, 5f, -900f);
            DriveForward(counter, -900f, -550f);
            DriveBackward(counter, -550f, -750f);
            Assert.That(counter.ResetDistance, Is.EqualTo(route.DistanceAt(1)).Within(0.001f));

            counter.ResetTo(counter.ResetDistance);

            Assert.That(counter.LapsBehindLine, Is.EqualTo(1));
            Assert.That(counter.StandingCheckpoints, Is.EqualTo(2));
            DriveForward(counter, route.DistanceAt(1), LapLength + 5f);
            Assert.That(counter.LapsBehindLine, Is.Zero);
        }

        [Test]
        public void AResetToASpotJustBehindTheLineIsBehindItUntilTheCarDrivesOver()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(5f);
            DriveBackward(counter, 5f, -600f);

            counter.ResetTo(-6f);

            Assert.That(counter.LapsBehindLine, Is.EqualTo(1));
            Assert.That(counter.StandingCheckpoints, Is.EqualTo(CheckpointCount));
            DriveForward(counter, -6f, 5f);
            Assert.That(counter.LapsBehindLine, Is.Zero);
            Assert.That(counter.Lap, Is.Zero);
        }

        [Test]
        public void AResetAfterCuttingBackAcrossTheLineReturnsToTheSameLap()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);
            DriveForward(counter, 0f, 250f);
            counter.Advance(900f);

            counter.ResetTo(counter.ResetDistance);

            Assert.That(counter.LapsBehindLine, Is.Zero);
            Assert.That(counter.CheckpointsPassed, Is.EqualTo(1));
            DriveForward(counter, route.DistanceAt(0), LapLength);
            Assert.That(counter.Lap, Is.EqualTo(1));
        }

        [Test]
        public void TheUpdateTellsHowFarThroughTheStepTheLineWasCrossed()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(1f);
            DriveForward(counter, 1f, 996f);

            LapUpdate update = counter.Advance(12f);

            Assert.That(update.LapCompleted, Is.True);
            Assert.That(update.LineFraction, Is.EqualTo(0.25f).Within(0.001f),
                "The line was four metres into a sixteen metre step.");
        }

        [Test]
        public void EveryCheckpointInOrderMakesTheLineCountOneLap()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            LapUpdate update = DriveForward(counter, 0f, LapLength);

            Assert.That(counter.CheckpointsPassed, Is.EqualTo(0), "The next Lap must start with no Checkpoints.");
            Assert.That(counter.Lap, Is.EqualTo(1));
            Assert.That(update.LapCompleted, Is.True, "Crossing the line with the full set must complete a Lap.");
            Assert.That(update.LapRejected, Is.False);
            Assert.That(counter.LastCheckpoint, Is.EqualTo(LapCounter.NoCheckpoint));
            Assert.That(counter.ResetDistance, Is.EqualTo(0f).Within(0.001f));
            Assert.That(route.Count, Is.EqualTo(CheckpointCount), "The route must still carry every Checkpoint.");
        }

        [Test]
        public void CrossingTheLineWithoutEveryCheckpointDoesNotCount()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            // Take the first two gates, cut across the infield past the last
            // two, and rejoin the Track before the line.
            DriveForward(counter, 0f, 500f);
            counter.Advance(route.DistanceAt(3) + 50f);
            LapUpdate update = DriveForward(counter, route.DistanceAt(3) + 50f, LapLength);

            Assert.That(counter.Lap, Is.Zero);
            Assert.That(update.LapRejected, Is.True);
            Assert.That(update.LapCompleted, Is.False);
            Assert.That(counter.CheckpointsPassed, Is.Zero, "The rejected crossing must begin a fresh Lap attempt.");
            Assert.That(counter.LapAttemptValid, Is.True);
        }

        [Test]
        public void ARejectedCrossingStartsAFreshAttemptThatCanCount()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            DriveForward(counter, 0f, 300f);
            counter.Advance(route.DistanceAt(3) + 50f);
            DriveForward(counter, route.DistanceAt(3) + 50f, LapLength);
            Assert.That(counter.Lap, Is.Zero);

            DriveForward(counter, 0f, LapLength);

            Assert.That(counter.Lap, Is.EqualTo(1), "A clean Lap after a rejected one must count.");
        }

        [Test]
        public void CuttingACheckpointStopsThatLapCounting()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            // Leave the Track before the first Checkpoint and rejoin past it.
            // The projection jumps further than any car could drive, so the
            // gate is never taken.
            counter.Advance(route.DistanceAt(0) + 50f);
            Assert.That(counter.CheckpointsPassed, Is.Zero,
                "A cut across the infield must not pass the Checkpoint it skipped.");

            LapUpdate update = DriveForward(counter, route.DistanceAt(0) + 50f, LapLength);

            Assert.That(update.LapRejected, Is.True);
            Assert.That(counter.Lap, Is.Zero, "A Lap that cut a Checkpoint cannot count.");
        }

        [Test]
        public void ReversingOverTheLineDoesNotCountALap()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(0f);

            // Take every Checkpoint, then drive back across the line.
            DriveForward(counter, 0f, 850f);
            Assert.That(counter.CheckpointsPassed, Is.EqualTo(CheckpointCount));

            for (float distance = 849f; distance >= 0f; distance -= 1f)
            {
                counter.Advance(distance);
            }

            for (float distance = LapLength; distance > 990f; distance -= 1f)
            {
                counter.Advance(distance);
            }

            Assert.That(counter.Lap, Is.Zero, "A backwards crossing must never count a Lap.");
        }

        [Test]
        public void ReverseTravelCannotPassCheckpoints()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            DriveForward(counter, 0f, 300f);
            Assert.That(counter.CheckpointsPassed, Is.EqualTo(1));

            for (float distance = 299f; distance >= 100f; distance -= 1f)
            {
                counter.Advance(distance);
            }

            Assert.That(counter.CheckpointsPassed, Is.EqualTo(1),
                "Driving backwards over a Checkpoint must not take it.");

            DriveForward(counter, 100f, 500f);
            Assert.That(counter.CheckpointsPassed, Is.EqualTo(2));
            Assert.That(counter.LastCheckpoint, Is.EqualTo(1));
            Assert.That(counter.ResetDistance, Is.EqualTo(route.DistanceAt(1)).Within(0.001f));
        }

        [Test]
        public void ResetReturnsToTheLastCheckpointThatWasPassed()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            Assert.That(counter.LastCheckpoint, Is.EqualTo(LapCounter.NoCheckpoint));
            Assert.That(counter.ResetDistance, Is.EqualTo(0f).Within(0.001f),
                "With no Checkpoint passed, reset returns to the start/finish line.");

            DriveForward(counter, 0f, route.DistanceAt(0) + 5f);
            Assert.That(counter.LastCheckpoint, Is.Zero);
            Assert.That(counter.ResetDistance, Is.EqualTo(route.DistanceAt(0)).Within(0.001f));

            DriveForward(counter, route.DistanceAt(0) + 5f, route.DistanceAt(1) + 5f);
            Assert.That(counter.LastCheckpoint, Is.EqualTo(1));
            Assert.That(counter.ResetDistance, Is.EqualTo(route.DistanceAt(1)).Within(0.001f));
        }

        [Test]
        public void JumpingAcrossTheTrackPassesNoGates()
        {
            LapCounter counter = CreateCounter(out CheckpointRoute route);
            counter.Advance(0f);

            LapUpdate update = counter.Advance(route.DistanceAt(2));

            Assert.That(update.CheckpointPassed, Is.False);
            Assert.That(update.LapCompleted, Is.False);
            Assert.That(counter.CheckpointsPassed, Is.Zero);
            Assert.That(counter.LastCheckpoint, Is.EqualTo(LapCounter.NoCheckpoint));
        }

        [Test]
        public void MovingForwardsOverTheSeamCountsTheLineOnce()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(LapLength - 10f);
            counter.Advance(LapLength - 5f);

            Assert.That(counter.Lap, Is.Zero);

            LapUpdate update = counter.Advance(5f);

            Assert.That(update.LapRejected, Is.True, "Crossing the line without Checkpoints must be rejected.");
            Assert.That(counter.Lap, Is.Zero);

            counter.Advance(6f);
            Assert.That(counter.Lap, Is.Zero, "The line must be counted only once.");
        }

        [Test]
        public void ACheckpointMustHaveAPositiveCountAndLapLength()
        {
            Assert.That(() => new CheckpointRoute(0f, 4), Throws.TypeOf<System.ArgumentOutOfRangeException>());
            Assert.That(() => new CheckpointRoute(LapLength, 0), Throws.TypeOf<System.ArgumentOutOfRangeException>());
        }

        [Test]
        public void ACheckpointReportsWhereInTheStepItWasPassed()
        {
            LapCounter counter = CreateCounter(out _);
            counter.Advance(195f);

            LapUpdate update = counter.Advance(215f);

            Assert.That(update.CheckpointPassed, Is.True);
            Assert.That(update.CheckpointFraction, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(counter.Advance(220f).CheckpointFraction, Is.Zero);
        }
    }
}
