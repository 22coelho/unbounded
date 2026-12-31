using System;

namespace Unbounded.Race
{
    /// <summary>
    /// The time gap between the player and one neighbour, steadied for reading.
    /// The number is averaged over about half a second and changes at most four
    /// times a second, but a new neighbour or a real jump shows at once.
    /// </summary>
    public sealed class GapReading
    {
        /// <summary>No car to show.</summary>
        public const int NoCar = -1;

        private const float AverageSeconds = 0.5f;
        private const float ChangeSeconds = 0.25f;
        private const float JumpSeconds = 1.5f;

        /// <summary>
        /// How far the average leaves the shown tenth before it changes. More
        /// than half, so a steady gap does not flicker between two tenths.
        /// </summary>
        private const float ChangeTenths = 0.65f;

        /// <summary>
        /// Slowest speed a gap is judged by when the car behind has not yet
        /// reached a point the car ahead was seen at, so a standing car does not
        /// make it endless.
        /// </summary>
        private const float SlowestSpeed = 15f;

        private float _average;
        private float _sinceChange;

        /// <summary>Which car the gap is to, or <see cref="NoCar"/>.</summary>
        public int Car { get; private set; } = NoCar;

        /// <summary>Whole Laps between the cars; the tenths mean nothing when there are any.</summary>
        public int Laps { get; private set; }

        /// <summary>Tenths of a second between the cars, as shown.</summary>
        public int Tenths { get; private set; }

        /// <summary>
        /// Measures the gap between two cars on the Track, in seconds. False when
        /// the one that should be ahead is not further on, as when a car that cut
        /// the Track has not been given the place.
        /// </summary>
        public static bool TryMeasure(PassingTimes ahead, PassingTimes behind, out float seconds)
        {
            float metres = ahead.Distance - behind.Distance;
            seconds = 0f;
            if (metres < 0f)
            {
                return false;
            }

            seconds = ahead.TryTimeAt(behind.Distance, out double passed)
                ? (float)Math.Max(0d, behind.Time - passed)
                : metres / Math.Max(SlowestSpeed, behind.Speed);
            return true;
        }

        /// <summary>Follows the gap to a car, or to none, over one frame.</summary>
        public void Follow(int car, PassingTimes ahead, PassingTimes behind, float lapLength, float deltaTime)
        {
            if (car == NoCar || !TryMeasure(ahead, behind, out float seconds))
            {
                Clear();
                return;
            }

            Laps = (int)((ahead.Distance - behind.Distance) / lapLength);
            if (car != Car || Math.Abs(seconds - _average) > JumpSeconds)
            {
                Car = car;
                _average = seconds;
                _sinceChange = 0f;
                Tenths = (int)Math.Round(seconds * 10f);
            }
            else
            {
                _average += (seconds - _average) * (1f - (float)Math.Exp(-deltaTime / AverageSeconds));
                _sinceChange += deltaTime;
            }

            if (_sinceChange >= ChangeSeconds && Math.Abs(_average * 10f - Tenths) > ChangeTenths)
            {
                _sinceChange = 0f;
                Tenths = (int)Math.Round(_average * 10f);
            }
        }

        /// <summary>Shows no car.</summary>
        public void Clear()
        {
            Car = NoCar;
            Laps = 0;
            Tenths = 0;
        }
    }
}
