using System;
using System.Collections.Generic;
using System.Linq;

namespace Unbounded.Core
{
    /// <summary>
    /// The Track a Race is run on. Each has a scene of its own, so its scenery,
    /// light, and sky come and go with it. A value that does not exist falls back
    /// to the first one, so a corrupt save still opens the game.
    /// </summary>
    public readonly struct TrackChoice : IEquatable<TrackChoice>
    {
        private static readonly (string Name, string Scene)[] Tracks =
        {
            ("GREEN VALLEY", "Main"),
            ("NEON HARBOUR", "NeonHarbour"),
            ("RED CANYON", "RedCanyon"),
            ("FROST PASS", "FrostPass"),
            ("PALM COAST", "PalmCoast")
        };

        public TrackChoice(int index)
        {
            Index = index >= 0 && index < Tracks.Length ? index : 0;
        }

        public static TrackChoice GreenValley => new TrackChoice(0);

        public static TrackChoice NeonHarbour => new TrackChoice(1);

        public static TrackChoice RedCanyon => new TrackChoice(2);

        public static TrackChoice FrostPass => new TrackChoice(3);

        public static TrackChoice PalmCoast => new TrackChoice(4);

        /// <summary>Every Track, in the order the menu shows them.</summary>
        public static IEnumerable<TrackChoice> All => Enumerable.Range(0, Tracks.Length).Select(i => new TrackChoice(i));

        /// <summary>The Track's number, as it is saved.</summary>
        public int Index { get; }

        public string Name => Tracks[Index].Name;

        /// <summary>The name of the Track's scene.</summary>
        public string Scene => Tracks[Index].Scene;

        /// <summary>The next Track in a direction, round the end of the list.</summary>
        public TrackChoice Step(int step) =>
            new TrackChoice(((Index + step) % Tracks.Length + Tracks.Length) % Tracks.Length);

        public bool Equals(TrackChoice other) => Index == other.Index;

        public override bool Equals(object obj) => obj is TrackChoice other && Equals(other);

        public override int GetHashCode() => Index;

        public override string ToString() => Name;
    }
}
