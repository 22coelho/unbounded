using System;
using NUnit.Framework;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    /// <summary>What a Barrier leaves of a car's speed, from a light scrape to a head-on hit.</summary>
    public sealed class BarrierSlideTests
    {
        private static float Kept(float degrees, float speed = 40f)
        {
            float along = speed * MathF.Cos(degrees * MathF.PI / 180f);
            float into = speed * MathF.Sin(degrees * MathF.PI / 180f);
            return BarrierSlide.SpeedAfter(along, into, along) / speed;
        }

        [Test]
        public void ALightScrapeKeepsNearlyAllTheSpeedAndASteeperOneLess()
        {
            Assert.That(Kept(5f), Is.GreaterThan(0.96f));
            Assert.That(Kept(15f), Is.InRange(0.85f, 0.95f));
            Assert.That(Kept(40f), Is.LessThan(0.7f));
            Assert.That(Kept(80f), Is.Zero);
        }

        [Test]
        public void ASeamInTheWallDoesNotStopTheCar()
        {
            Assert.That(BarrierSlide.SpeedAfter(40f, 1f, 0f), Is.EqualTo(39.75f).Within(0.01f));
            Assert.That(BarrierSlide.SpeedAfter(-40f, 1f, 0f), Is.EqualTo(-39.75f).Within(0.01f), "Nor backwards.");
        }

        [Test]
        public void OnlyASlidingCarIsHelped()
        {
            Assert.That(BarrierSlide.IsScrape(30f, 5f), Is.True);
            Assert.That(BarrierSlide.IsScrape(10f, 30f), Is.False, "A head-on hit is a crash.");
            Assert.That(BarrierSlide.IsScrape(10f, -3f), Is.False, "It is already leaving the wall.");
            Assert.That(BarrierSlide.IsScrape(0f, 0f), Is.False);
        }

        [Test]
        public void TheNoseIsBroughtAlongTheWallButNeverSpun()
        {
            Assert.That(BarrierSlide.YawRate(-0.1f, true, 9f), Is.EqualTo(-0.6f).Within(0.001f));
            Assert.That(BarrierSlide.YawRate(-1f, true, 0f), Is.EqualTo(-2.5f));
            Assert.That(BarrierSlide.YawRate(0.2f, false, 9f), Is.EqualTo(2.5f));
            Assert.That(BarrierSlide.YawRate(0.2f, false, -1f), Is.EqualTo(-1f));
        }
    }
}
