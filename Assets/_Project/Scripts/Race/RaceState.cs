using System;
using System.Collections.Generic;

namespace Unbounded.Race
{
    /// <summary>Where a Race is in its life: held on the Grid, driving, or over.</summary>
    public enum RacePhase
    {
        /// <summary>The Countdown is running and the cars cannot move.</summary>
        Countdown,

        /// <summary>The cars are racing and the clock is running.</summary>
        Racing,

        /// <summary>The Race is over; the clock has stopped.</summary>
        Finished
    }

    /// <summary>
    /// The state of one Race: the Countdown before the start, the clock, the
    /// Laps completed, and the finish. It owns no scene objects, so it can be
    /// driven to the end in a test with explicit time steps.
    /// </summary>
    public sealed class RaceState
    {
        public const int DefaultLaps = 3;
        public const float DefaultCountdown = 3f;

        private readonly float _countdownSeconds;
        private readonly List<float> _lapTimes = new List<float>();
        private readonly List<float> _splits = new List<float>();

        // Doubles, because thousands of small float steps drift by milliseconds.
        private double _clock;
        private double _lapStartTime;

        public RaceState(int totalLaps = DefaultLaps, float countdownSeconds = DefaultCountdown)
        {
            if (totalLaps < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(totalLaps), totalLaps,
                    "A Race needs at least one Lap.");
            }

            if (countdownSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(countdownSeconds), countdownSeconds,
                    "A Countdown cannot run backwards.");
            }

            TotalLaps = totalLaps;
            _countdownSeconds = countdownSeconds;
            Restart();
        }

        /// <summary>How many Laps make this Race.</summary>
        public int TotalLaps { get; }

        /// <summary>Whether the Race is counting down, running, or over.</summary>
        public RacePhase Phase { get; private set; }

        /// <summary>Seconds left on the Countdown; zero once the Race is running.</summary>
        public float CountdownRemaining { get; private set; }

        /// <summary>Seconds since the Countdown ended. Stops when the Race finishes.</summary>
        public float RaceTime => (float)_clock;

        /// <summary>Validated Laps taken since the Race started.</summary>
        public int LapsCompleted { get; private set; }

        /// <summary>The time each validated Lap took, in the order they were driven.</summary>
        public IReadOnlyList<float> LapTimes => _lapTimes;

        /// <summary>
        /// Seconds since the current Lap began. Once the Race is over it stays at
        /// the last Lap.
        /// </summary>
        public float CurrentLapTime => Phase == RacePhase.Finished
            ? LastLapTime
            : (float)Math.Max(0d, _clock - _lapStartTime);

        /// <summary>
        /// Seconds from the start of the current Lap to each Checkpoint it has
        /// passed, in order.
        /// </summary>
        public IReadOnlyList<float> Splits => _splits;

        /// <summary>The Checkpoint times of the Lap just completed.</summary>
        public IReadOnlyList<float> LastLapSplits { get; private set; } = Array.Empty<float>();

        /// <summary>The Lap just completed, or zero before the first one.</summary>
        public float LastLapTime { get; private set; }

        /// <summary>The fastest Lap of the Race, or zero before the first one.</summary>
        public float BestLapTime { get; private set; }

        /// <summary>Whether any Lap has been completed, so a zero time is not mistaken for one.</summary>
        public bool HasLapTimes => _lapTimes.Count > 0;

        /// <summary>
        /// Advances the Countdown or the clock. After the Countdown ends the
        /// leftover of the step is credited to the Race, so the clock starts
        /// exactly where the Countdown stopped. A finished Race ignores time.
        /// </summary>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (Phase == RacePhase.Countdown)
            {
                float remaining = CountdownRemaining - deltaTime;
                if (remaining > 0f)
                {
                    CountdownRemaining = remaining;
                    return;
                }

                Phase = RacePhase.Racing;
                CountdownRemaining = 0f;
                _clock = -remaining;
                _lapStartTime = 0d;
                return;
            }

            if (Phase == RacePhase.Racing)
            {
                _clock += deltaTime;
            }
        }

        /// <summary>
        /// Times a Checkpoint of the current Lap, counting from zero. Returns
        /// false, and times nothing, when an earlier Checkpoint of the Lap was
        /// missed. Passing the first one again, after the Lap was started afresh
        /// at the line, times the Lap's Checkpoints from there.
        /// </summary>
        /// <param name="checkpoint">Which Checkpoint was passed.</param>
        /// <param name="sinceStep">As in <see cref="CompleteLap"/>.</param>
        public bool PassCheckpoint(int checkpoint, double sinceStep = 0d)
        {
            if (Phase != RacePhase.Racing || checkpoint < 0 || checkpoint > _splits.Count)
            {
                return false;
            }

            _splits.RemoveRange(checkpoint, _splits.Count - checkpoint);
            _splits.Add((float)(Math.Max(_lapStartTime, _clock + sinceStep) - _lapStartTime));
            return true;
        }

        /// <summary>
        /// Records a validated Lap. Passing the last Lap of the Race finishes
        /// it and stops the clock. Laps crossed outside the racing phase, such
        /// as while the Countdown is still running, are ignored.
        /// </summary>
        /// <param name="sinceStep">
        /// Seconds from the last <see cref="Step"/> to the moment the line was
        /// crossed; negative when it was crossed before that step.
        /// </param>
        public void CompleteLap(double sinceStep = 0d)
        {
            if (Phase != RacePhase.Racing)
            {
                return;
            }

            double crossedAt = Math.Max(_lapStartTime, _clock + sinceStep);
            float lapTime = (float)(crossedAt - _lapStartTime);
            _lapStartTime = crossedAt;

            LastLapTime = lapTime;
            LastLapSplits = _splits.ToArray();
            _splits.Clear();
            _lapTimes.Add(lapTime);
            if (_lapTimes.Count == 1 || lapTime < BestLapTime)
            {
                BestLapTime = lapTime;
            }

            LapsCompleted++;
            if (LapsCompleted >= TotalLaps)
            {
                Phase = RacePhase.Finished;
                _clock = crossedAt;
            }
        }

        /// <summary>
        /// Puts the Race back on the Grid: a fresh Countdown, a zeroed clock,
        /// and no Laps or times left from the previous Race.
        /// </summary>
        public void Restart()
        {
            Phase = _countdownSeconds > 0f ? RacePhase.Countdown : RacePhase.Racing;
            CountdownRemaining = _countdownSeconds;
            _clock = 0d;
            LapsCompleted = 0;
            LastLapTime = 0f;
            BestLapTime = 0f;
            _lapStartTime = 0d;
            _lapTimes.Clear();
            _splits.Clear();
            LastLapSplits = Array.Empty<float>();
        }
    }
}
