using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// What one distance sample did to the Lap state. A single sample normally
    /// does nothing; it only reports when a Checkpoint or the line was crossed.
    /// </summary>
    public readonly struct LapUpdate
    {
        public LapUpdate(bool checkpointPassed, int checkpointIndex, bool lapCompleted, bool lapRejected,
            float lineFraction = 0f, float checkpointFraction = 0f)
        {
            CheckpointPassed = checkpointPassed;
            CheckpointIndex = checkpointIndex;
            LapCompleted = lapCompleted;
            LapRejected = lapRejected;
            LineFraction = lineFraction;
            CheckpointFraction = checkpointFraction;
        }

        /// <summary>A Checkpoint was passed in order.</summary>
        public readonly bool CheckpointPassed;

        /// <summary>Which Checkpoint was passed, or -1 when none was.</summary>
        public readonly int CheckpointIndex;

        /// <summary>The Lap counted and the next Lap began.</summary>
        public readonly bool LapCompleted;

        /// <summary>The line was crossed without a full Checkpoint set.</summary>
        public readonly bool LapRejected;

        /// <summary>
        /// How far through the sample's movement the line was crossed, from 0 to
        /// 1, so two cars that cross within one physics step can be told apart.
        /// Zero when the line was not crossed.
        /// </summary>
        public readonly float LineFraction;

        /// <summary>
        /// How far through the sample's movement the Checkpoint was passed, from
        /// 0 to 1. Zero when none was.
        /// </summary>
        public readonly float CheckpointFraction;

        public static LapUpdate None => new LapUpdate(false, -1, false, false);

        internal LapUpdate Merge(LapUpdate other) => new LapUpdate(
            CheckpointPassed || other.CheckpointPassed,
            other.CheckpointPassed ? other.CheckpointIndex : CheckpointIndex,
            LapCompleted || other.LapCompleted,
            LapRejected || other.LapRejected,
            Mathf.Max(LineFraction, other.LineFraction),
            other.CheckpointPassed ? other.CheckpointFraction : CheckpointFraction);
    }

    /// <summary>
    /// Validates a Lap from successive distances along the Track. A Lap counts
    /// only when every Checkpoint was crossed in order and the car then crosses
    /// the start/finish line moving forwards. Cutting a Checkpoint, reversing
    /// over the line, or jumping across the infield cannot count a Lap. A car
    /// that has backed over the line keeps its Laps but is counted as behind it,
    /// and starts the Lap afresh when it crosses forwards again.
    /// </summary>
    public sealed class LapCounter
    {
        /// <summary>No Checkpoint has been passed, so reset returns to the line.</summary>
        public const int NoCheckpoint = -1;

        /// <summary>
        /// The most ground one sample can cover and still be driving. Faster
        /// than a car at any speed, slow enough to reject a cut across the
        /// infield, where the projection jumps many metres at once.
        /// </summary>
        public const float DefaultMaxAdvance = 25f;

        private readonly struct Crossing
        {
            public Crossing(float delta, int gate)
            {
                Delta = delta;
                Gate = gate;
            }

            public readonly float Delta;
            public readonly int Gate;
        }

        private readonly CheckpointRoute _route;
        private readonly float _maxAdvance;
        private readonly List<Crossing> _crossings = new List<Crossing>();

        private bool _hasSample;
        private float _previous;
        private int _nextCheckpoint;
        private bool _attemptValid = true;
        private int _lastCheckpoint = NoCheckpoint;

        // LapsBehindLine as it is at the reset point.
        private int _resetLapsBehind;

        public LapCounter(CheckpointRoute route, float maxAdvance = DefaultMaxAdvance)
        {
            _route = route ?? throw new ArgumentNullException(nameof(route));
            _maxAdvance = Mathf.Max(0.001f, maxAdvance);
        }

        /// <summary>Laps completed since the counter was created.</summary>
        public int Lap { get; private set; }

        /// <summary>
        /// How many times the car has backed over the line without crossing it
        /// forwards again. Zero for a car on the Lap it is credited with.
        /// </summary>
        public int LapsBehindLine { get; private set; }

        /// <summary>
        /// The Checkpoints that count towards a car's place. While it is behind
        /// the line these are the ones it would have to back over again, rather
        /// than the ones taken on the Lap it has not started.
        /// </summary>
        public int StandingCheckpoints
        {
            get
            {
                if (LapsBehindLine == 0)
                {
                    return _nextCheckpoint;
                }

                int passed = 0;
                while (passed < _route.Count && _route.DistanceAt(passed) <= _previous)
                {
                    passed++;
                }

                return passed;
            }
        }

        public CheckpointRoute Route => _route;

        /// <summary>How many Checkpoints the current Lap has taken in order.</summary>
        public int CheckpointsPassed => _nextCheckpoint;

        /// <summary>False once the current Lap has missed a Checkpoint.</summary>
        public bool LapAttemptValid => _attemptValid;

        /// <summary>The last Checkpoint passed, or <see cref="NoCheckpoint"/> on the line.</summary>
        public int LastCheckpoint => _lastCheckpoint;

        /// <summary>Where a reset should return the car.</summary>
        public float ResetDistance => _lastCheckpoint == NoCheckpoint ? 0f : _route.DistanceAt(_lastCheckpoint);

        /// <summary>
        /// Feeds the car's distance along the Track. Moving backwards, standing
        /// still, and jumps larger than <c>maxAdvance</c> pass no gates.
        /// </summary>
        public LapUpdate Advance(float distance)
        {
            float wrapped = _route.Wrap(distance);
            if (!_hasSample)
            {
                _hasSample = true;
                _previous = wrapped;
                return LapUpdate.None;
            }

            float forward = _route.Wrap(wrapped - _previous);
            float backward = _route.Wrap(_previous - wrapped);
            float start = _previous;
            _previous = wrapped;

            if (backward < forward)
            {
                // Distances only grow while backing up if the seam was crossed.
                if (wrapped > start)
                {
                    BackOverLine(backward <= _maxAdvance);
                }

                return LapUpdate.None;
            }

            // Equal forward and backward means half a Lap apart: ambiguous, so
            // it is not driving. Too large a jump is a cut, not a crossing.
            if (forward <= 0f || forward > _maxAdvance || forward >= backward)
            {
                // A cut back to the front of the line leaves the car no longer
                // behind it, but that takes no gate.
                if (forward < backward && wrapped < start && LapsBehindLine > 0)
                {
                    LapsBehindLine--;
                }

                return LapUpdate.None;
            }

            return CrossForward(start, forward);
        }

        /// <summary>
        /// Notes that a reset has put the car at a distance along the Track: at
        /// <see cref="ResetDistance"/>, or a little behind it. The car did not
        /// drive there, so it passes no gate, and it is on the Lap that its
        /// reset point belongs to, however far away it was.
        /// </summary>
        public void ResetTo(float distance)
        {
            float wrapped = _route.Wrap(distance);
            _hasSample = true;
            _previous = wrapped;

            // A spot behind the reset point has a larger distance only when the
            // line lies between the two.
            LapsBehindLine = _resetLapsBehind + (wrapped > ResetDistance + _route.LapLength * 0.5f ? 1 : 0);
        }

        private LapUpdate CrossForward(float start, float forward)
        {
            _crossings.Clear();

            for (int i = 0; i < _route.Count; i++)
            {
                float delta = _route.Wrap(_route.DistanceAt(i) - start);
                if (delta > 0f && delta <= forward)
                {
                    _crossings.Add(new Crossing(delta, i));
                }
            }

            float lineDelta = _route.Wrap(-start);
            if (lineDelta > 0f && lineDelta <= forward)
            {
                _crossings.Add(new Crossing(lineDelta, _route.Count));
            }

            _crossings.Sort((left, right) => left.Delta.CompareTo(right.Delta));

            LapUpdate update = LapUpdate.None;
            foreach (Crossing crossing in _crossings)
            {
                update = update.Merge(crossing.Gate == _route.Count
                    ? CrossLine(crossing.Delta / forward)
                    : PassCheckpoint(crossing.Gate, crossing.Delta / forward));
            }

            return update;
        }

        /// <summary>
        /// Notes that the car has left the Lap it was on backwards. Checkpoints
        /// taken on that Lap no longer count, or crossing the line again could
        /// complete it.
        /// </summary>
        private void BackOverLine(bool driven)
        {
            LapsBehindLine++;
            if (!driven)
            {
                return;
            }

            _nextCheckpoint = 0;
            _attemptValid = true;
            _lastCheckpoint = NoCheckpoint;
            _resetLapsBehind = LapsBehindLine - 1;
        }

        private LapUpdate PassCheckpoint(int index, float fraction)
        {
            if (index < _nextCheckpoint)
            {
                // Already taken this Lap; passing it again changes nothing.
                return LapUpdate.None;
            }

            if (index == _nextCheckpoint)
            {
                _nextCheckpoint++;
            }
            else
            {
                // A later gate was reached first, so an earlier Checkpoint was
                // cut and this Lap can no longer count.
                _attemptValid = false;
                _nextCheckpoint = index + 1;
            }

            _lastCheckpoint = index;
            _resetLapsBehind = LapsBehindLine;
            return new LapUpdate(true, index, false, false, checkpointFraction: fraction);
        }

        private LapUpdate CrossLine(float fraction)
        {
            bool completed = _attemptValid && _nextCheckpoint == _route.Count;

            _nextCheckpoint = 0;
            _attemptValid = true;
            _lastCheckpoint = NoCheckpoint;

            if (completed)
            {
                Lap++;
                LapsBehindLine = 0;
                _resetLapsBehind = 0;
                return new LapUpdate(false, -1, true, false, fraction);
            }

            LapsBehindLine = Mathf.Max(0, LapsBehindLine - 1);
            _resetLapsBehind = LapsBehindLine;
            return new LapUpdate(false, -1, false, true, fraction);
        }
    }
}
