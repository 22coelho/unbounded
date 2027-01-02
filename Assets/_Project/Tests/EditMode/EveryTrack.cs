using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.Core;

namespace Unbounded.Tests.EditMode
{
    /// <summary>The Tracks, each as a named test case.</summary>
    internal static class EveryTrack
    {
        public static IEnumerable<TestCaseData> Choices => TrackChoice.All.Select(Case);

        /// <summary>Those whose scenery is generated when their scene opens.</summary>
        public static IEnumerable<TestCaseData> WithScenery => TrackChoice.All.Skip(1).Select(Case);

        private static TestCaseData Case(TrackChoice track) =>
            new TestCaseData(track.Index).SetName("{m}(" + track.Scene + ")");
    }
}
