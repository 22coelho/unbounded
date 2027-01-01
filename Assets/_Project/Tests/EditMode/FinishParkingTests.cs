using NUnit.Framework;
using Unbounded.App;

namespace Unbounded.Tests.EditMode
{
    public sealed class FinishParkingTests
    {
        private const float Lap = 1000f;

        /// <summary>Steps a field of the player and two opponents once, and says who has been told to stop.</summary>
        private static bool[] Step(FinishParking parking, float[] distances, float[] speeds, params bool[] finished)
        {
            parking.Step(distances, new[] { 0f, -4f, 4f }, speeds, finished, Lap);
            return new[] { parking.IsParked(0), parking.IsParked(1), parking.IsParked(2) };
        }

        [Test]
        public void ACarStopsOnlyAfterItsOwnFinish()
        {
            var parking = new FinishParking(3);
            float[] at = { 50f, 700f, 300f };
            float[] speeds = { 0f, 40f, 40f };

            Assert.That(Step(parking, at, speeds, true, false, false), Is.EqualTo(new[] { true, false, false }));
            at[1] = 200f;
            Assert.That(Step(parking, at, speeds, true, true, false), Is.EqualTo(new[] { true, true, false }));
            Assert.That(Step(parking, at, speeds, true, false, false)[1], Is.True, "Once stopping, it stops.");

            parking.Reset();
            Assert.That(parking.IsParked(0), Is.False);
        }

        [Test]
        public void ACarDrivesRoundTheStoppedOnesFirst()
        {
            var parking = new FinishParking(3);
            float[] at = { 80f, 2f, float.NaN };
            float[] speeds = { 0f, 50f, 0f };
            Assert.That(Step(parking, at, speeds, true, true, false)[1], Is.False, "It would hit the player.");

            at[1] = 79f;
            Assert.That(Step(parking, at, speeds, true, true, false)[1], Is.False);
            at[1] = 84f;
            Assert.That(Step(parking, at, speeds, true, true, false)[1], Is.True, "The Road ahead is clear.");
        }

        [Test]
        public void ACarDoesNotBrakeInFrontOfOneThatIsRacing()
        {
            var parking = new FinishParking(3);
            float[] at = { 400f, 10f, 990f };
            float[] speeds = { 0f, 50f, 50f };
            Assert.That(Step(parking, at, speeds, true, true, false)[1], Is.False);
            Assert.That(parking.IsParked(0), Is.True, "Nobody drives the player's car, so it stops anyway.");

            // Both have finished, so they stop together.
            at[1] = 30f;
            at[2] = 10f;
            Assert.That(Step(parking, at, speeds, true, true, true), Is.EqualTo(new[] { true, true, true }));
        }

        [Test]
        public void ACarRightBehindAnotherInItsLaneDoesNotStopWithIt()
        {
            var parking = new FinishParking(3);
            float[] at = { 400f, 30f, 24f };
            float[] sides = { 0f, 3f, 4f };
            float[] speeds = { 0f, 40f, 42f };
            bool[] finished = { true, true, true };

            parking.Step(at, sides, speeds, finished, Lap);
            Assert.That(parking.IsParked(1), Is.True);
            Assert.That(parking.IsParked(2), Is.False, "It would come to rest inside the one in front.");

            at[2] = 36f;
            parking.Step(at, sides, speeds, finished, Lap);
            Assert.That(parking.IsParked(2), Is.True, "Once past, the Road ahead is clear.");
        }
    }
}
