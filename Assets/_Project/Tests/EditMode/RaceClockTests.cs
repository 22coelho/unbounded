using NUnit.Framework;
using Unbounded.Core;

namespace Unbounded.Tests.EditMode
{
    public sealed class RaceClockTests
    {
        [TestCase(0f, "0:00.00")]
        [TestCase(-1f, "0:00.00")]
        [TestCase(9.5f, "0:09.50")]
        [TestCase(59.996f, "0:59.99")]
        [TestCase(60f, "1:00.00")]
        [TestCase(119.998f, "1:59.99")]
        [TestCase(754.25f, "12:34.25")]
        public void TimesRoundDownToTheHundredth(float seconds, string shown)
        {
            Assert.That(RaceClock.Format(seconds), Is.EqualTo(shown));
        }

        [TestCase(0f, "0:00.0")]
        [TestCase(12.399f, "0:12.3")]
        [TestCase(59.996f, "0:59.9")]
        [TestCase(62.35f, "1:02.3")]
        public void RunningTimesRoundDownToTheTenth(float seconds, string shown)
        {
            Assert.That(RaceClock.FormatTenths(seconds), Is.EqualTo(shown));
        }

        [TestCase(12.1f, 12.521f, "-0.42")]
        [TestCase(62.35f, 62.041f, "+0.31")]
        [TestCase(43.519f, 43.511f, "+0.00")]
        [TestCase(43.501f, 43.499f, "+0.01")]
        [TestCase(100f, 37.66f, "+1:02.34")]
        public void ADifferenceIsTheOneBetweenTheShownTimes(float seconds, float reference, string shown)
        {
            Assert.That(RaceClock.FormatDifference(RaceClock.HundredthsBetween(seconds, reference)),
                Is.EqualTo(shown));
        }

        [Test]
        public void TheSecondsNeverReachSixty()
        {
            for (int i = 0; i <= 300000; i++)
            {
                string shown = RaceClock.Format(i * 0.001f);
                if (shown.Contains(":60"))
                {
                    Assert.Fail(i + " ms shows as " + shown);
                }
            }
        }
    }
}
