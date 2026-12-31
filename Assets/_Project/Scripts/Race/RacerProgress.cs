using System;

namespace Unbounded.Race
{
    /// <summary>
    /// One car's place in a Race, as the Standings see it: the Laps it has
    /// completed, the Checkpoints it has taken on the current Lap, and how far
    /// along the Track it is. Comparing two of these is how the field is
    /// ordered, so a car that cuts across the infield cannot jump a place by
    /// distance alone. A car that has covered the race distance is ranked by the
    /// moment it finished, ahead of every car still racing.
    /// </summary>
    public readonly struct RacerProgress : IComparable<RacerProgress>, IEquatable<RacerProgress>
    {
        public RacerProgress(int lapsCompleted, int checkpointsPassed, float distanceAlongTrack,
            double? finishTime = null, int lapsBehindLine = 0)
        {
            if (lapsCompleted < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lapsCompleted), lapsCompleted,
                    "A car cannot have completed a negative number of Laps.");
            }

            if (checkpointsPassed < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(checkpointsPassed), checkpointsPassed,
                    "A car cannot have passed a negative number of Checkpoints.");
            }

            if (lapsBehindLine < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lapsBehindLine), lapsBehindLine,
                    "A car cannot be a negative number of Laps behind the line.");
            }

            LapsCompleted = lapsCompleted;
            CheckpointsPassed = checkpointsPassed;
            DistanceAlongTrack = distanceAlongTrack > 0f ? distanceAlongTrack : 0f;
            FinishTime = finishTime;
            LapsBehindLine = lapsBehindLine;
        }

        /// <summary>Validated Laps taken this Race.</summary>
        public int LapsCompleted { get; }

        /// <summary>Checkpoints taken in order on the current Lap.</summary>
        public int CheckpointsPassed { get; }

        /// <summary>Metres along the current Lap from the start/finish line.</summary>
        public float DistanceAlongTrack { get; }

        /// <summary>When the car finished the Race, in seconds, or null while it still races.</summary>
        public double? FinishTime { get; }

        /// <summary>
        /// Laps to take off the completed ones because the car has backed over
        /// the start/finish line. Its Checkpoints and distance are then those of
        /// the Lap it backed into.
        /// </summary>
        public int LapsBehindLine { get; }

        /// <summary>
        /// Positive when this car is ahead of <paramref name="other"/>: an
        /// earlier finish, or any finish against a car still racing, then more
        /// Laps, then more Checkpoints, then further along the Track. Where a
        /// car drives after its finish changes nothing.
        /// </summary>
        public int CompareTo(RacerProgress other)
        {
            if (FinishTime.HasValue || other.FinishTime.HasValue)
            {
                if (FinishTime.HasValue && other.FinishTime.HasValue)
                {
                    return other.FinishTime.Value.CompareTo(FinishTime.Value);
                }

                return FinishTime.HasValue ? 1 : -1;
            }

            int laps = (LapsCompleted - LapsBehindLine).CompareTo(other.LapsCompleted - other.LapsBehindLine);
            if (laps != 0)
            {
                return laps;
            }

            int checkpoints = CheckpointsPassed.CompareTo(other.CheckpointsPassed);
            if (checkpoints != 0)
            {
                return checkpoints;
            }

            return DistanceAlongTrack.CompareTo(other.DistanceAlongTrack);
        }

        public bool Equals(RacerProgress other) =>
            LapsCompleted == other.LapsCompleted &&
            CheckpointsPassed == other.CheckpointsPassed &&
            DistanceAlongTrack.Equals(other.DistanceAlongTrack) &&
            FinishTime.Equals(other.FinishTime) &&
            LapsBehindLine == other.LapsBehindLine;

        public override bool Equals(object obj) => obj is RacerProgress other && Equals(other);

        public override int GetHashCode() =>
            ((((LapsCompleted * 397) ^ CheckpointsPassed) * 397 ^ DistanceAlongTrack.GetHashCode()) * 397 ^
             FinishTime.GetHashCode()) * 397 ^ LapsBehindLine;

        public override string ToString() =>
            LapsCompleted + " laps, " + CheckpointsPassed + " checkpoints, " +
            DistanceAlongTrack.ToString("0.0") + " m";
    }
}
