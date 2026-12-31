using System;

namespace Unbounded.Race
{
    /// <summary>
    /// When one car passed each point of the Track, for a little more than the
    /// last Lap. It is what a time gap is measured from: the gap to the car ahead
    /// is how long ago that car was where this one is now. Distances run on from
    /// Lap to Lap and may be negative behind the line on the Grid.
    /// </summary>
    public sealed class PassingTimes
    {
        /// <summary>Metres between two kept times; the ones between are interpolated.</summary>
        private const float Spacing = 4f;

        /// <summary>
        /// The most ground a car can cover between two samples and still have
        /// driven it: a floor, and a speed above any car's for a slow frame.
        /// </summary>
        private const float LongestStride = 25f;
        private const float LongestStrideSpeed = 120f;

        private readonly double[] _times;
        private int _first;
        private int _last = -1;
        private bool _hasSample;

        public PassingTimes(float lapLength)
        {
            if (!(lapLength > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(lapLength), lapLength, "A Lap needs a length.");
            }

            _times = new double[(int)Math.Ceiling(lapLength / Spacing) + 8];
        }

        /// <summary>Metres from the start of the Race to the car.</summary>
        public float Distance { get; private set; }

        /// <summary>When the car was last seen, in seconds.</summary>
        public double Time { get; private set; }

        /// <summary>Metres per second along the Track between the last two samples.</summary>
        public float Speed { get; private set; }

        /// <summary>Forgets everything, for a car that was put somewhere else.</summary>
        public void Clear()
        {
            _hasSample = false;
            _first = 0;
            _last = -1;
            Speed = 0f;
        }

        /// <summary>
        /// Notes where the car is now. A car that backs up has not passed the
        /// points ahead of it any more; one that jumped starts afresh.
        /// </summary>
        public void Record(float distance, double time)
        {
            if (_hasSample && time <= Time && distance == Distance)
            {
                return;
            }

            double seconds = time - Time;
            float moved = distance - Distance;
            if (_hasSample && (seconds <= 0d ||
                               Math.Abs(moved) > Math.Max(LongestStride, LongestStrideSpeed * seconds)))
            {
                Clear();
            }

            int marker = Marker(distance);
            if (!_hasSample)
            {
                _hasSample = true;
                _first = marker + 1;
                _last = marker;
            }
            else
            {
                Speed = (float)(moved / seconds);
                if (marker < _last)
                {
                    _last = marker;
                    _first = Math.Min(_first, marker + 1);
                }

                while (_last < marker)
                {
                    _last++;
                    _times[Slot(_last)] = Time + seconds * ((_last * Spacing - Distance) / moved);
                }

                _first = Math.Max(_first, _last - _times.Length + 1);
            }

            Distance = distance;
            Time = time;
        }

        /// <summary>
        /// When the car last passed a point. False when it has not been there, or
        /// so long ago that it is no longer known.
        /// </summary>
        public bool TryTimeAt(float distance, out double time)
        {
            time = 0d;
            int marker = Marker(distance);
            if (!_hasSample || distance > Distance || marker < _first || marker > _last)
            {
                return false;
            }

            double from = _times[Slot(marker)];
            float start = marker * Spacing;
            bool newest = marker == _last;
            float end = newest ? Distance : start + Spacing;
            double to = newest ? Time : _times[Slot(marker + 1)];
            time = end > start ? from + (to - from) * ((distance - start) / (end - start)) : to;
            return true;
        }

        private static int Marker(float distance) => (int)Math.Floor(distance / Spacing);

        private int Slot(int marker) => ((marker % _times.Length) + _times.Length) % _times.Length;
    }
}
