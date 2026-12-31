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
