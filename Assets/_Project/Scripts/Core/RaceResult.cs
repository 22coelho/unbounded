using System;

namespace Unbounded.Core
{
    /// <summary>One row of the finish screen: a driver and what they have done so far.</summary>
    public readonly struct RaceResult : IEquatable<RaceResult>
    {
        /// <param name="driver">The name to show.</param>
        /// <param name="isPlayer">Whether this is the player's own row.</param>
        /// <param name="totalTime">Seconds from the start to the finish, or zero while still racing.</param>
        /// <param name="bestLap">Seconds for the fastest Lap, or zero before the first one.</param>
        public RaceResult(string driver, bool isPlayer, float totalTime, float bestLap)
        {
            Driver = driver;
            IsPlayer = isPlayer;
            TotalTime = totalTime;
            BestLap = bestLap;
        }

        public string Driver { get; }

        public bool IsPlayer { get; }

        public float TotalTime { get; }

        public float BestLap { get; }

        /// <summary>Whether the driver has covered the Race; a driver that has not is still racing.</summary>
        public bool HasFinished => TotalTime > 0f;

        public bool Equals(RaceResult other) =>
            Driver == other.Driver && IsPlayer == other.IsPlayer &&
            TotalTime.Equals(other.TotalTime) && BestLap.Equals(other.BestLap);

        public override bool Equals(object obj) => obj is RaceResult other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Driver, IsPlayer, TotalTime, BestLap);
    }
}
