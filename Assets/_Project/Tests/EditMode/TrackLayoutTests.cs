using NUnit.Framework;
using Unbounded.Core;
using Unbounded.Track;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    public sealed class TrackLayoutTests
    {
        private static TrackPath PathOf(int track) =>
            TrackPath.FromControlPoints(TrackLayout.For(new TrackChoice(track)), 32);

        [TestCase(1, 5225f)]
        [TestCase(2, 6025f)]
        [TestCase(3, 6374f)]
        [TestCase(4, 5518f)]
        public void TheNewTracksAreAsLongAsTheyWereDrawn(int track, float length)
        {
            Assert.That(PathOf(track).Length, Is.EqualTo(length).Within(10f));
        }

        [TestCaseSource(typeof(EveryTrack), nameof(EveryTrack.Choices))]
        public void TheGridStandsOnAStraight(int track)
        {
            TrackPath path = PathOf(track);
            Vector3 start = path.SampleDirection(0f);
            for (float distance = -10f; distance <= 100f; distance += 5f)
            {
                Assert.That(Vector3.Angle(path.SampleDirection(distance), start), Is.LessThan(3f),
                    "The Road turns " + distance.ToString("0") + " m from the line.");
            }
        }

        [TestCaseSource(typeof(EveryTrack), nameof(EveryTrack.Choices))]
        public void NoCornerIsTighterThanTheRoadAllows(int track)
        {
            // The inner Barrier still needs room to go round.
            const float tightest = 25f;
            const float reach = 4f;
            TrackPath path = PathOf(track);
            for (float distance = 0f; distance < path.Length; distance += 2f)
            {
                float turn = Vector3.Angle(
                    path.SampleDirection(distance - reach), path.SampleDirection(distance + reach)) * Mathf.Deg2Rad;
                Assert.That(2f * reach / Mathf.Max(turn, 1e-4f), Is.GreaterThan(tightest),
                    "The corner at " + distance.ToString("0") + " m is too tight.");
            }
        }

        [TestCaseSource(typeof(EveryTrack), nameof(EveryTrack.Choices))]
        public void NoTwoPartsOfTheRoadRunIntoEachOther(int track)
        {
            TrackPath path = PathOf(track);
            TrackShape shape = TrackShape.Default;
            float apart = 2f * (shape.BarrierOffset + shape.BarrierThickness);
            const float step = 10f;
            int count = Mathf.FloorToInt(path.Length / step);

            for (int i = 0; i < count; i++)
            {
                Vector3 here = path.SamplePosition(i * step);
                for (int j = i + 1; j < count; j++)
                {
                    float along = Mathf.Min((j - i) * step, path.Length - (j - i) * step);
                    if (along > 130f)
                    {
                        Assert.That(Vector3.Distance(here, path.SamplePosition(j * step)), Is.GreaterThan(apart),
                            "The Road meets itself at " + i * step + " m and " + j * step + " m.");
                    }
                }
            }
        }
    }
}
