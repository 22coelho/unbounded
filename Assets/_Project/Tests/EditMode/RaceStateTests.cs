using NUnit.Framework;
using Unbounded.Race;

namespace Unbounded.Tests.EditMode
{
    public sealed class RaceStateTests
    {
        private const int Laps = 3;
        private const float Countdown = 3f;

        private static RaceState Create() => new RaceState(Laps, Countdown);

        /// <summary>Runs the Countdown out to its end with a single step.</summary>
        private static RaceState CreateRacing()
        {
            RaceState race = Create();
            race.Step(Countdown);
            return race;
        }

        [Test]
        public void TheCountdownHoldsTheFieldBeforeTheStart()
        {
            RaceState race = Create();

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Countdown));
            Assert.That(race.CountdownRemaining, Is.EqualTo(Countdown).Within(0.0001f));
            Assert.That(race.RaceTime, Is.Zero);
            Assert.That(race.LapsCompleted, Is.Zero);

            race.Step(1.5f);

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Countdown),
                "The Race must not start before the Countdown ends.");
            Assert.That(race.CountdownRemaining, Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(race.RaceTime, Is.Zero, "The Race timer must not run during the Countdown.");
        }

        [Test]
        public void TheCountdownEndsAndStartsTheRaceTimer()
        {
            RaceState race = Create();

            race.Step(Countdown);

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Racing));
            Assert.That(race.CountdownRemaining, Is.Zero);
            Assert.That(race.RaceTime, Is.Zero, "The clock starts at zero when the Countdown ends.");

            race.Step(2.5f);

            Assert.That(race.RaceTime, Is.EqualTo(2.5f).Within(0.0001f));
        }

        [Test]
        public void TimeLeftOverFromTheFinalCountdownStepCountsTowardsTheRace()
        {
            RaceState race = Create();

            race.Step(Countdown + 0.5f);

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Racing));
            Assert.That(race.RaceTime, Is.EqualTo(0.5f).Within(0.0001f),
                "The part of the step after the Countdown is racing time.");
        }

        [Test]
        public void AZeroCountdownStartsTheRaceAtOnce()
        {
            var race = new RaceState(Laps, 0f);

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Racing));
            Assert.That(race.CountdownRemaining, Is.Zero);
        }

        [Test]
        public void ALapCompletedDuringTheCountdownIsIgnored()
        {
            RaceState race = Create();

            race.CompleteLap();

            Assert.That(race.LapsCompleted, Is.Zero);
            Assert.That(race.LapTimes, Is.Empty);
            Assert.That(race.Phase, Is.EqualTo(RacePhase.Countdown));
        }

        [Test]
        public void ACompletedLapIsRecordedWithItsTime()
        {
            RaceState race = CreateRacing();

            race.Step(30f);
            race.CompleteLap();

            Assert.That(race.LapsCompleted, Is.EqualTo(1));
            Assert.That(race.LapTimes.Count, Is.EqualTo(1));
            Assert.That(race.LapTimes[0], Is.EqualTo(30f).Within(0.0001f));
            Assert.That(race.LastLapTime, Is.EqualTo(30f).Within(0.0001f));
            Assert.That(race.BestLapTime, Is.EqualTo(30f).Within(0.0001f));
            Assert.That(race.HasLapTimes, Is.True);
            Assert.That(race.Phase, Is.EqualTo(RacePhase.Racing));
        }

        [Test]
        public void EachLapIsTimedFromThePreviousLineCrossing()
        {
            RaceState race = CreateRacing();

            race.Step(30f);
            race.CompleteLap();
            race.Step(5f);
            race.CompleteLap();

            Assert.That(race.LapTimes.Count, Is.EqualTo(2));
            Assert.That(race.LapTimes[1], Is.EqualTo(5f).Within(0.0001f),
                "A Lap is timed from the previous crossing, not from the start of the Race.");
            Assert.That(race.LastLapTime, Is.EqualTo(5f).Within(0.0001f));
            Assert.That(race.BestLapTime, Is.EqualTo(5f).Within(0.0001f));
        }

        [Test]
        public void ALapEndsWhenTheLineWasCrossedNotAtTheLastStep()
        {
            RaceState race = CreateRacing();

            race.Step(30f);
            race.CompleteLap(0.02);
            race.Step(30f);
            race.CompleteLap(-0.01);
            race.Step(30f);
            race.CompleteLap(0.015);

            Assert.That(race.LapTimes[0], Is.EqualTo(30.02f).Within(0.0001f));
            Assert.That(race.LapTimes[1], Is.EqualTo(29.97f).Within(0.0001f));
            Assert.That(race.LapTimes[2], Is.EqualTo(30.025f).Within(0.0001f));
            Assert.That(race.BestLapTime, Is.EqualTo(race.LapTimes[1]));
            Assert.That(race.RaceTime, Is.EqualTo(90.015f).Within(0.0001f),
                "The Race ends at the last crossing, so the Laps add up to it.");
        }

        [Test]
        public void ManyShortStepsDoNotDrift()
        {
            RaceState race = CreateRacing();

            for (int frame = 0; frame < 130 * 60; frame++)
            {
                race.Step(1f / 60f);
            }

            Assert.That(race.RaceTime, Is.EqualTo(130f).Within(0.0005f));
        }

        [Test]
        public void TheBestLapIsTheFastestOne()
        {
            RaceState race = CreateRacing();

            race.Step(30f);
            race.CompleteLap();
            race.Step(25f);
            race.CompleteLap();
            race.Step(27f);
            race.CompleteLap();

            Assert.That(race.BestLapTime, Is.EqualTo(25f).Within(0.0001f));
            Assert.That(race.LastLapTime, Is.EqualTo(27f).Within(0.0001f));
        }

        [Test]
        public void ThreeLapsFinishTheRaceAndStopTheClock()
        {
            RaceState race = CreateRacing();

            for (int lap = 0; lap < Laps; lap++)
            {
                race.Step(30f);
                race.CompleteLap();
            }

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Finished));
            Assert.That(race.LapsCompleted, Is.EqualTo(Laps));
            Assert.That(race.LapTimes.Count, Is.EqualTo(Laps));

            float finishedAt = race.RaceTime;
            race.Step(10f);

            Assert.That(race.RaceTime, Is.EqualTo(finishedAt).Within(0.0001f),
                "The Race timer must stop when the Race finishes.");
        }

        [Test]
        public void LapsAfterTheFinishAreIgnored()
        {
            RaceState race = CreateRacing();

            for (int lap = 0; lap < Laps; lap++)
            {
                race.Step(30f);
                race.CompleteLap();
            }

            race.CompleteLap();

            Assert.That(race.LapsCompleted, Is.EqualTo(Laps));
            Assert.That(race.LapTimes.Count, Is.EqualTo(Laps));
            Assert.That(race.Phase, Is.EqualTo(RacePhase.Finished));
        }

        [Test]
        public void RestartLeavesNoLapsOrTimesBehind()
        {
            RaceState race = CreateRacing();

            race.Step(20f);
            race.CompleteLap();
            race.Step(11f);
            race.CompleteLap();

            race.Restart();

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Countdown), "Restart must return to the Countdown.");
            Assert.That(race.CountdownRemaining, Is.EqualTo(Countdown).Within(0.0001f));
            Assert.That(race.RaceTime, Is.Zero);
            Assert.That(race.LapsCompleted, Is.Zero);
            Assert.That(race.LapTimes, Is.Empty);
            Assert.That(race.LastLapTime, Is.Zero);
            Assert.That(race.BestLapTime, Is.Zero);
            Assert.That(race.HasLapTimes, Is.False);
        }

        [Test]
        public void RestartFromTheFinishScreenStartsAFreshRace()
        {
            RaceState race = CreateRacing();

            for (int lap = 0; lap < Laps; lap++)
            {
                race.Step(30f);
                race.CompleteLap();
            }

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Finished));

            race.Restart();
            race.Step(Countdown);
            race.Step(15f);
            race.CompleteLap();

            Assert.That(race.Phase, Is.EqualTo(RacePhase.Racing));
            Assert.That(race.LapsCompleted, Is.EqualTo(1));
            Assert.That(race.LapTimes.Count, Is.EqualTo(1));
            Assert.That(race.LapTimes[0], Is.EqualTo(15f).Within(0.0001f));
        }

        [Test]
        public void CheckpointsAreTimedFromTheStartOfTheirLap()
        {
            RaceState race = CreateRacing();
            race.Step(10f);
            Assert.That(race.PassCheckpoint(0, -0.25), Is.True);
            race.Step(10f);
            Assert.That(race.PassCheckpoint(1), Is.True);
            Assert.That(race.Splits, Is.EqualTo(new[] { 9.75f, 20f }).Within(0.0001f));

            race.Step(5f);
            race.CompleteLap(-0.5);
            Assert.That(race.LastLapSplits, Is.EqualTo(new[] { 9.75f, 20f }).Within(0.0001f));
            Assert.That(race.Splits, Is.Empty);
            Assert.That(race.CurrentLapTime, Is.EqualTo(0.5f).Within(0.0001f));

            race.Step(7f);
            race.PassCheckpoint(0);
            Assert.That(race.Splits[0], Is.EqualTo(7.5f).Within(0.0001f));
            Assert.That(race.LastLapSplits.Count, Is.EqualTo(2), "The finished Lap keeps its times.");

            race.Restart();
            Assert.That(race.Splits, Is.Empty);
            Assert.That(race.LastLapSplits, Is.Empty);
        }

        [Test]
        public void ALapThatMissedACheckpointIsNotTimedUntilItStartsAfresh()
        {
            RaceState race = CreateRacing();
            race.Step(10f);
            race.PassCheckpoint(0);
            race.Step(10f);

            Assert.That(race.PassCheckpoint(2), Is.False, "Checkpoint 1 was missed.");
            Assert.That(race.Splits.Count, Is.EqualTo(1));

            race.Step(20f);
            Assert.That(race.PassCheckpoint(0), Is.True, "The Lap started again at the line.");
            Assert.That(race.Splits, Is.EqualTo(new[] { 40f }).Within(0.0001f), "The Lap clock never stopped.");
        }

        [Test]
        public void TheLapTimeStaysAtTheLastLapAfterTheFinish()
        {
            RaceState race = CreateRacing();
            for (int lap = 0; lap < Laps; lap++)
            {
                race.Step(30f + lap);
                race.CompleteLap();
            }

            race.Step(5f);
            Assert.That(race.CurrentLapTime, Is.EqualTo(race.LastLapTime));
            Assert.That(race.PassCheckpoint(0), Is.False);
        }

        [Test]
        public void ARaceNeedsALapAndANonNegativeCountdown()
        {
            Assert.That(() => new RaceState(0, Countdown),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
            Assert.That(() => new RaceState(Laps, -0.5f),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
        }
    }
}
