using System.Linq;
using NUnit.Framework;
using Unbounded.Core;

namespace Unbounded.Tests.EditMode
{
    public sealed class TrackChoiceTests
    {
        [Test]
        public void StepsRoundBothEndsOfTheList()
        {
            int count = TrackChoice.All.Count();
            var first = new TrackChoice(0);
            var last = new TrackChoice(count - 1);

            Assert.That(count, Is.EqualTo(5));
            Assert.That(last.Step(1), Is.EqualTo(first));
            Assert.That(first.Step(-1), Is.EqualTo(last));
            Assert.That(first.Step(1).Index, Is.EqualTo(1));
        }

        [Test]
        public void ANumberThatDoesNotExistIsTheFirstTrack([Values(-1, 5, 99)] int saved)
        {
            Assert.That(new TrackChoice(saved), Is.EqualTo(default(TrackChoice)));
        }

        [Test]
        public void EachHasItsOwnNameAndScene()
        {
            Assert.That(TrackChoice.All.Select(track => track.Name), Is.Unique);
            Assert.That(TrackChoice.All.Select(track => track.Scene), Is.Unique);
            Assert.That(default(TrackChoice).Scene, Is.EqualTo("Main"));
        }
    }
}
