using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// Decides when a car is travelling against the Track direction. What counts
    /// is where the car is going, not where it points: reversing around the
    /// Track warns, while a spun car still rolling the right way does not, and
    /// neither does a car that is all but standing still. The warning waits for
    /// sustained wrong-way travel, and longer for a car in reverse, which is
    /// usually just backing away from a Barrier.
    /// </summary>
    public sealed class WrongWayDetector
    {
        /// <summary>Metres per second against the Track at which travel counts as wrong-way.</summary>
        public const float WrongSpeed = 3f;

        /// <summary>
        /// Metres per second against the Track below which the warning clears.
        /// Between the two speeds nothing changes, so it cannot flicker.
        /// </summary>
        public const float ClearingSpeed = 1f;

        public const float WarningDelay = 0.4f;
        public const float ReversingWarningDelay = 2f;
        public const float ClearingDelay = 0.2f;

        private float _wrongFor;
        private float _rightFor;

        public bool IsWrongWay { get; private set; }

        /// <summary>
        /// <paramref name="alignment"/> is the dot product of the car's forward
        /// and the Track direction at its position. <paramref name="trackSpeed"/>
        /// is the car's speed along that direction, negative against it.
        /// </summary>
        public void Step(float alignment, float trackSpeed, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (trackSpeed <= -WrongSpeed)
            {
                _rightFor = 0f;
                _wrongFor += deltaTime;
                if (_wrongFor >= (alignment > 0f ? ReversingWarningDelay : WarningDelay))
                {
                    IsWrongWay = true;
                }

                return;
            }

            if (trackSpeed >= -ClearingSpeed)
            {
                _wrongFor = 0f;
                _rightFor += deltaTime;
                if (_rightFor >= ClearingDelay)
                {
                    IsWrongWay = false;
                }
            }
        }

        public void Reset()
        {
            _wrongFor = 0f;
            _rightFor = 0f;
            IsWrongWay = false;
        }
    }
}
