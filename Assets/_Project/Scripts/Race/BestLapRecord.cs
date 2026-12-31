using System;
using System.Collections.Generic;

namespace Unbounded.Race
{
    /// <summary>
    /// The fastest Lap the player has driven, carried across sessions, with the
    /// time it reached each Checkpoint. It only ever moves down, and only an
    /// explicit Clear empties it, so restarting a Race leaves the player's
    /// target intact.
    /// </summary>
    public sealed class BestLapRecord
    {
        /// <summary>
        /// Carries in a stored record. Checkpoint times that cannot belong to the
        /// Lap are dropped; the Lap itself is kept.
        /// </summary>
        public BestLapRecord(float storedTime = 0f, IReadOnlyList<float> storedSplits = null)
        {
            Time = IsValid(storedTime) ? storedTime : 0f;
            Splits = SplitsOf(Time, storedSplits);
        }

        /// <summary>Seconds for the best Lap, or zero when none has been driven.</summary>
        public float Time { get; private set; }

        /// <summary>
        /// Seconds from the start of the best Lap to each Checkpoint. Empty when
        /// they are not known, as for a Lap saved before they were kept.
        /// </summary>
        public IReadOnlyList<float> Splits { get; private set; }

        /// <summary>Whether a best Lap has been recorded.</summary>
        public bool HasTime => Time > 0f;

        /// <summary>
        /// Offers a completed Lap and its Checkpoint times. Returns true when it
        /// beats the record and was stored, so the caller knows to persist it.
        /// The Checkpoint times are replaced together with the Lap.
        /// </summary>
        public bool TryRecord(float lapTime, IReadOnlyList<float> splits = null)
        {
            if (!IsValid(lapTime))
            {
                return false;
            }

            if (HasTime && lapTime >= Time)
            {
                return false;
            }

            Time = lapTime;
            Splits = SplitsOf(lapTime, splits);
            return true;
        }

        /// <summary>Forgets the record, for a deliberate reset. Returns true if there was one.</summary>
        public bool Clear()
        {
            if (!HasTime)
            {
                return false;
            }

            Time = 0f;
            Splits = Array.Empty<float>();
            return true;
        }

        private static bool IsValid(float lapTime) =>
            lapTime > 0f && !float.IsNaN(lapTime) && !float.IsInfinity(lapTime);

        /// <summary>A copy of the times when they rise through the Lap, or none.</summary>
        private static IReadOnlyList<float> SplitsOf(float lapTime, IReadOnlyList<float> splits)
        {
            if (splits == null || splits.Count == 0)
            {
                return Array.Empty<float>();
            }

            var copy = new float[splits.Count];
            float previous = 0f;
            for (int i = 0; i < copy.Length; i++)
            {
                if (!(splits[i] > previous && splits[i] < lapTime))
                {
                    return Array.Empty<float>();
                }

                previous = copy[i] = splits[i];
            }

            return copy;
        }
    }
}
