using NUnit.Framework;
using Unbounded.Track;

namespace Unbounded.Tests.EditMode
{
    public sealed class WrongWayDetectorTests
    {
        private const float Step = 0.1f;

        private static void StepFor(WrongWayDetector detector, float alignment, float trackSpeed, float seconds)
        {
            int steps = (int)(seconds / Step);
            for (int i = 0; i < steps; i++)
            {
                detector.Step(alignment, trackSpeed, Step);
            }
        }

        [Test]
        public void WarningAppearsAfterSustainedWrongWayTravel()
        {
            var detector = new WrongWayDetector();

            StepFor(detector, -1f, -20f, WrongWayDetector.WarningDelay * 0.5f);
            Assert.That(detector.IsWrongWay, Is.False, "A brief trip the wrong way should not flash the warning.");

            StepFor(detector, -1f, -20f, WrongWayDetector.WarningDelay);
            Assert.That(detector.IsWrongWay, Is.True);
        }

        [Test]
        public void WarningClearsOnceTheCarTravelsTheRightWay()
        {
            var detector = new WrongWayDetector();
            StepFor(detector, -1f, -20f, WrongWayDetector.WarningDelay + Step);
            Assert.That(detector.IsWrongWay, Is.True);

            StepFor(detector, 1f, 20f, WrongWayDetector.ClearingDelay * 0.5f);
            Assert.That(detector.IsWrongWay, Is.True, "The warning should not blink away the instant the car turns round.");

            StepFor(detector, 1f, 20f, WrongWayDetector.ClearingDelay + Step);
            Assert.That(detector.IsWrongWay, Is.False);
        }

        [Test]
        public void ReversingAgainstTheTrackWarnsAfterALongerWait()
        {
            var detector = new WrongWayDetector();

            StepFor(detector, 1f, -8f, WrongWayDetector.ReversingWarningDelay * 0.6f);
            Assert.That(detector.IsWrongWay, Is.False, "Backing out of a Barrier is not driving the wrong way.");

            StepFor(detector, 1f, -8f, WrongWayDetector.ReversingWarningDelay);
            Assert.That(detector.IsWrongWay, Is.True);
        }

        [Test]
        public void RollingBackwardsInTheRaceDirectionNeverWarns()
        {
            var detector = new WrongWayDetector();

            StepFor(detector, -1f, 20f, 5f);

            Assert.That(detector.IsWrongWay, Is.False);
        }

        [Test]
        public void AWarningDoesNotFlickerAroundTheWarningSpeed()
        {
            var detector = new WrongWayDetector();
            StepFor(detector, -1f, -20f, WrongWayDetector.WarningDelay + Step);

            for (int i = 0; i < 20; i++)
            {
                StepFor(detector, -1f, i % 2 == 0 ? -2f : -4f, Step);
                Assert.That(detector.IsWrongWay, Is.True);
            }
        }

        [Test]
        public void StandingStillAgainstTheTrackNeverWarns()
        {
            var detector = new WrongWayDetector();

            StepFor(detector, -1f, 0f, 2f);

            Assert.That(detector.IsWrongWay, Is.False);
        }

        [Test]
        public void RecoveredTravelRestartsTheWarningDelay()
        {
            var detector = new WrongWayDetector();

            StepFor(detector, -1f, -20f, WrongWayDetector.WarningDelay * 0.75f);
            StepFor(detector, 1f, 20f, Step);
            StepFor(detector, -1f, -20f, WrongWayDetector.WarningDelay * 0.75f);

            Assert.That(detector.IsWrongWay, Is.False,
                "Breaking off the wrong-way travel should restart the clock, not add to it.");
        }
    }
}
