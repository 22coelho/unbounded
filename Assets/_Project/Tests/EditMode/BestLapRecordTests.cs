using NUnit.Framework;
using Unbounded.Race;

namespace Unbounded.Tests.EditMode
{
    public sealed class BestLapRecordTests
    {
        [Test]
        public void AStoredTimeIsCarriedInAndCountsAsARecord()
        {
            var record = new BestLapRecord(75.5f);

            Assert.That(record.HasTime, Is.True);
            Assert.That(record.Time, Is.EqualTo(75.5f));
        }

        [Test]
        public void OnlyAFasterLapReplacesTheRecord()
        {
            var record = new BestLapRecord();

            Assert.That(record.TryRecord(80f), Is.True);
            Assert.That(record.TryRecord(90f), Is.False);
            Assert.That(record.TryRecord(80f), Is.False);
            Assert.That(record.TryRecord(70f), Is.True);
            Assert.That(record.Time, Is.EqualTo(70f));
        }

        [Test]
        public void InvalidLapsAreNotRecords()
        {
            var record = new BestLapRecord();

            Assert.That(record.TryRecord(0f), Is.False);
            Assert.That(record.TryRecord(-3f), Is.False);
            Assert.That(record.TryRecord(float.NaN), Is.False);
            Assert.That(record.TryRecord(float.PositiveInfinity), Is.False);
            Assert.That(record.HasTime, Is.False);
        }

        [Test]
        public void ACorruptStoredTimeIsIgnored()
        {
            Assert.That(new BestLapRecord(-1f).HasTime, Is.False);
            Assert.That(new BestLapRecord(float.NaN).HasTime, Is.False);
        }

        [Test]
        public void ClearEmptiesTheRecordOnlyOnce()
        {
            var record = new BestLapRecord(65f);

            Assert.That(record.Clear(), Is.True);
            Assert.That(record.HasTime, Is.False);
            Assert.That(record.Time, Is.EqualTo(0f));
            Assert.That(record.Clear(), Is.False);
        }

        [Test]
        public void TheCheckpointTimesFollowTheRecord()
        {
            var record = new BestLapRecord(80f, new[] { 20f, 40f, 60f });
            Assert.That(record.Splits, Is.EqualTo(new[] { 20f, 40f, 60f }));

            Assert.That(record.TryRecord(85f, new[] { 19f, 39f, 59f }), Is.False);
            Assert.That(record.Splits, Is.EqualTo(new[] { 20f, 40f, 60f }), "A slower Lap changes nothing.");

            var lap = new[] { 18f, 38f, 58f };
            Assert.That(record.TryRecord(78f, lap), Is.True);
            lap[0] = 1f;
            Assert.That(record.Splits, Is.EqualTo(new[] { 18f, 38f, 58f }), "The record keeps its own copy.");

            Assert.That(record.TryRecord(70f), Is.True);
            Assert.That(record.Splits, Is.Empty, "The old times do not belong to the new Lap.");

            record.TryRecord(69f, new[] { 17f });
            record.Clear();
            Assert.That(record.Splits, Is.Empty);
        }

        [TestCase(20f, 10f)]
        [TestCase(20f, 80f)]
        [TestCase(0f, 30f)]
        [TestCase(float.NaN, 30f)]
        public void CheckpointTimesThatCannotBelongToTheLapAreDropped(float first, float second)
        {
            var record = new BestLapRecord(80f, new[] { first, second });

            Assert.That(record.Time, Is.EqualTo(80f), "The best Lap itself must survive.");
            Assert.That(record.Splits, Is.Empty);
        }
    }
}
