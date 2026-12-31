using NUnit.Framework;
using Unbounded.Race;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Unbounded.Tests.EditMode
{
    public sealed class TimeGapTests
    {
        private const float Lap = 1000f;
        private const float Step = 0.02f;

        /// <summary>A car whose speed swings between 15 and 55 m/s, as through corners.</summary>
        private static float DrivenBy(double seconds) =>
            (float)(35d * seconds + 20d * (1d - System.Math.Cos(seconds)));

        [Test]
        public void TheGapIsHowLongAgoTheCarAheadWasHere()
        {
            var ahead = new PassingTimes(Lap);
            var behind = new PassingTimes(Lap);

            for (double now = 0d; now < 60d; now += Step)
            {
                ahead.Record(DrivenBy(now), now);
                behind.Record(DrivenBy(now - 1.4d), now);
                if (now > 5d)
                {
                    Assert.That(GapReading.TryMeasure(ahead, behind, out float seconds), Is.True);
                    Assert.That(seconds, Is.EqualTo(1.4f).Within(0.02f),
                        "The same car length is more or less time as the speed changes; the gap is not.");
                }
            }

            Assert.That(GapReading.TryMeasure(behind, ahead, out _), Is.False, "The car behind is not ahead.");
        }

        [Test]
        public void OnlyDrivenGroundHasATime()
        {
            var car = new PassingTimes(Lap);
            car.Record(-10f, 1d);
            car.Record(10f, 2d);
            Assert.That(car.TryTimeAt(0f, out double line), Is.True, "Behind the line is driven ground too.");
            Assert.That(line, Is.EqualTo(1.5d).Within(0.001d));
            Assert.That(car.TryTimeAt(-30f, out _), Is.False);
            Assert.That(car.TryTimeAt(11f, out _), Is.False);

            car.Record(-4f, 3d);
            car.Record(9f, 10d);
            car.TryTimeAt(4f, out double again);
            Assert.That(again, Is.GreaterThan(3d), "A car that backed up passes the point again later.");

            car.Record(400f, 10.02d);
            Assert.That(car.TryTimeAt(5f, out _), Is.False, "It did not drive to where it is now.");
        }

        [Test]
        public void AWholeLapIsRemembered()
        {
            var car = new PassingTimes(Lap);
            for (int i = 0; i <= 3000; i++)
            {
                car.Record(i, i * 0.02d);
            }

            Assert.That(car.TryTimeAt(3000f - Lap, out double passed), Is.True);
            Assert.That(passed, Is.EqualTo((3000f - Lap) * 0.02d).Within(0.001d));
        }

        [Test]
        public void AStandingFieldHasAShortGapUntilItIsKnown()
        {
            var ahead = new PassingTimes(Lap);
            var behind = new PassingTimes(Lap);
            ahead.Record(15f, 0d);
            behind.Record(0f, 0d);

            Assert.That(GapReading.TryMeasure(ahead, behind, out float seconds), Is.True);
            Assert.That(seconds, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void TheReadingChangesAtAReadableRate()
        {
            var ahead = new PassingTimes(Lap);
            var behind = new PassingTimes(Lap);
            var reading = new GapReading();
            int changes = 0;
            int shown = -1;
            for (int i = 0; i < 500; i++)
            {
                double now = i * Step;
                ahead.Record(50f * (float)now + 50f, now);

                // Closing in by half a second over ten, with a jittery distance.
                behind.Record((50f + 2.5f) * (float)now + (i % 2) * 0.4f, now);
                reading.Follow(1, ahead, behind, Lap, Step);
                if (reading.Tenths != shown)
                {
                    shown = reading.Tenths;
                    changes += now > 1d ? 1 : 0;
                }
            }

            Assert.That(shown, Is.InRange(5, 6));
            Assert.That(changes, Is.LessThanOrEqualTo(6), "The tenths must count down, not flicker.");
        }

        [Test]
        public void ANewNeighbourShowsAtOnceAndNoneClears()
        {
            var player = new PassingTimes(Lap);
            var near = new PassingTimes(Lap);
            var far = new PassingTimes(Lap);
            var reading = new GapReading();
            player.Record(0f, 0d);
            near.Record(15f, 0d);
            far.Record(2 * Lap + 30f, 0d);

            reading.Follow(1, near, player, Lap, Step);
            Assert.That((reading.Car, reading.Tenths, reading.Laps), Is.EqualTo((1, 10, 0)));
            reading.Follow(2, far, player, Lap, Step);
            Assert.That((reading.Car, reading.Laps), Is.EqualTo((2, 2)));

            reading.Follow(GapReading.NoCar, null, player, Lap, Step);
            Assert.That(reading.Car, Is.EqualTo(GapReading.NoCar));
            reading.Follow(1, player, near, Lap, Step);
            Assert.That(reading.Car, Is.EqualTo(GapReading.NoCar), "A car that is not further on has no gap.");
        }

        [Test]
        public void FollowingTheFieldAllocatesNothing()
        {
            var field = new RacerProgress[6];
            var order = new int[6];
            var ahead = new PassingTimes(Lap);
            var behind = new PassingTimes(Lap);
            var reading = new GapReading();
            float at = 0f;
            void Frame()
            {
                at += 1f;
                for (int i = 0; i < field.Length; i++)
                {
                    field[i] = new RacerProgress(0, 0, at + i);
                }

                Standings.Order(field, order);
                ahead.Record(at + 20f, at);
                behind.Record(at, at);
                reading.Follow(1, ahead, behind, Lap, Step);
            }

            Frame();
            Frame();
            Assert.That(Frame, Is.Not.AllocatingGCMemory());
            Assert.That(order, Is.EqualTo(new[] { 5, 4, 3, 2, 1, 0 }));
        }
    }
}
