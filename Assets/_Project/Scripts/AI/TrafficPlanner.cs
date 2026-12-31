using Unbounded.Core;
using UnityEngine;

namespace Unbounded.AI
{
    /// <summary>
    /// Decides how an opponent deals with the cars around it: how far beside
    /// the Racing line to drive, and how fast it may go behind a car it cannot
    /// clear yet. Going round is the first choice, and slowing is for when there
    /// is no Road left or no time to move over.
    /// </summary>
    public sealed class TrafficPlanner
    {
        /// <summary>Centre to centre distance at which two cars in line touch, in metres.</summary>
        public const float CarLength = 4.2f;

        /// <summary>Sideways distance below which two cars would touch, with a little to spare.</summary>
        public const float OverlapWidth = 2.05f;

        /// <summary>Sideways room left between car centres when the Road is too narrow for more.</summary>
        private const float TightClearance = 2.3f;

        /// <summary>
        /// Road kept between the planned path and the edge. A car runs a little
        /// wide of its path, and a wheel on the Kerb while braking locks an axle.
        /// </summary>
        private const float EdgeClearance = 2.2f;

        /// <summary>The same for squeezing past a slow or stopped car: the car's side still stays on the Road.</summary>
        private const float TightEdgeClearance = 1.5f;

        /// <summary>
        /// Cars closer than this in both directions overlap, which only happens
        /// while one that was just reset lets others pass through it.
        /// </summary>
        private const float PassThroughLength = 3f;
        private const float PassThroughWidth = 1.4f;

        private const float RoadSampleSpacing = 6f;
        private const float RoadSampleSeconds = 1f;

        /// <summary>Distance either side of a car that still counts as alongside it.</summary>
        private const float AlongsideLength = CarLength + 1f;

        /// <summary>
        /// Speed the driver judges a slow car against when it is slow itself, so
        /// a car waiting behind another still looks for a way round.
        /// </summary>
        private const float CruisingSpeed = 10f;

        private const float StoppedStandoff = 3f;
        private const float MovingStandoff = 1.8f;
        private const float MaxShiftRate = 3.5f;
        private const float MoveOverSeconds = 0.5f;
        private const int MaxCars = 8;

        /// <summary>
        /// Deceleration planned for slowing behind a car, in metres per second
        /// squared. Gentler than for a corner, so the cars behind can follow.
        /// </summary>
        private const float QueueDeceleration = 5f;

        /// <summary>Speed the driver keeps while it has a way round, to steer out from behind a stopped car.</summary>
        private const float SteerOutSpeed = 3f;

        /// <summary>Speed given up per metre of missing distance to the car ahead.</summary>
        private const float DropBackRate = 1.5f;

        private readonly AiConfig _config;
        private readonly CarOnLine[] _cars = new CarOnLine[MaxCars];
        private int _count;
        private float _offset;

        private struct CarOnLine
        {
            public float Gap;
            public float Offset;
            public float Speed;
        }

        private bool AnySlowCarAhead()
        {
            for (int i = 0; i < _count; i++)
            {
                if (_cars[i].Gap > 0f && _cars[i].Speed < CruisingSpeed)
                {
                    return true;
                }
            }

            return false;
        }

        public TrafficPlanner(AiConfig config)
        {
            _config = config;
        }

        /// <summary>Metres right of the Racing line the driver is steering for.</summary>
        public float Offset => _offset;

        /// <summary>The most speed the cars ahead allow, or infinity on a clear Road.</summary>
        public float SpeedLimit { get; private set; } = float.PositiveInfinity;

        /// <summary>Whether a car sits close behind, so reversing would hit it.</summary>
        public bool IsBlockedBehind { get; private set; }

        public void Reset()
        {
            _offset = 0f;
            SpeedLimit = float.PositiveInfinity;
            IsBlockedBehind = false;
        }

        /// <summary>Reads the cars around and updates the plan for one fixed step.</summary>
        public void Step(AiSituation situation, IRacingLine line, float distance, float speed, float deltaTime)
        {
            float ownOffset = OffsetFrom(line, distance, situation.Position);
            ReadCars(situation, line, distance, speed, ownOffset);

            bool clear = ChooseOffset(line, distance, speed, ownOffset, out float target);

            // Changing place across the Road is turning too, so a car already
            // leaning on its tyres does it slowly.
            float rate = Mathf.Min(MaxShiftRate, 0.8f + speed * 0.2f) *
                         Mathf.Clamp(1.3f - situation.CorneringGripUse, 0.25f, 1f);
            _offset = Mathf.MoveTowards(_offset, target, rate * deltaTime);

            SpeedLimit = float.PositiveInfinity;
            for (int i = 0; i < _count; i++)
            {
                LimitSpeedBehind(_cars[i], ownOffset, target, clear, speed);
            }
        }

        private void ReadCars(
            AiSituation situation, IRacingLine line, float distance, float speed, float ownOffset)
        {
            _count = 0;
            IsBlockedBehind = false;

            int nearby = situation.NearbyCars == null
                ? 0
                : Mathf.Min(situation.NearbyCarCount, situation.NearbyCars.Length);

            for (int i = 0; i < nearby && _count < MaxCars; i++)
            {
                NearbyCar other = situation.NearbyCars[i];
                float at = line.Project(other.Position);
                float half = line.Length * 0.5f;
                float gap = Mathf.Repeat(at - distance + half, line.Length) - half;

                var car = new CarOnLine
                {
                    Gap = gap,
                    Offset = OffsetFrom(line, at, other.Position),
                    Speed = Mathf.Max(0f, Vector3.Dot(other.Velocity, line.SampleDirection(at)))
                };

                if (Mathf.Abs(gap) < PassThroughLength &&
                    Mathf.Abs(car.Offset - ownOffset) < PassThroughWidth)
                {
                    // Stopping inside it would keep it from turning solid again.
                    continue;
                }

                if (gap < 0f && gap > -(CarLength + StoppedStandoff) &&
                    Mathf.Abs(car.Offset - ownOffset) < OverlapWidth)
                {
                    IsBlockedBehind = true;
                }

                float closing = Mathf.Max(speed, CruisingSpeed) - car.Speed;
                bool alongside = Mathf.Abs(gap) < AlongsideLength;
                bool approaching = gap > 0f && gap - CarLength < closing * _config.TrafficSeconds;
                if (alongside || approaching)
                {
                    _cars[_count++] = car;
                }
            }
        }

        /// <summary>
        /// Picks the nearest place across the Road that clears every car that
        /// matters, preferring the Racing line itself. False when there is none,
        /// in which case the car holds its place and waits.
        /// </summary>
        private bool ChooseOffset(
            IRacingLine line, float distance, float speed, float ownOffset, out float target)
        {
            target = 0f;
            if (_count == 0)
            {
                return true;
            }

            float min = float.NegativeInfinity;
            float max = float.PositiveInfinity;
            for (float ahead = 0f; ahead <= speed * RoadSampleSeconds; ahead += RoadSampleSpacing)
            {
                NarrowToRoad(line, distance + ahead, ref min, ref max);
            }

            for (int i = 0; i < _count; i++)
            {
                NarrowToRoad(line, distance + _cars[i].Gap, ref min, ref max);
            }

            if (TryChooseOffset(
                    _config.PassClearance, min + EdgeClearance, max - EdgeClearance, ownOffset, out target) ||
                AnySlowCarAhead() && TryChooseOffset(
                    TightClearance, min + TightEdgeClearance, max - TightEdgeClearance, ownOffset, out target))
            {
                return true;
            }

            target = Mathf.Clamp(
                ownOffset,
                Mathf.Min(min + EdgeClearance, 0f),
                Mathf.Max(max - EdgeClearance, 0f));
            return false;
        }

        private static void NarrowToRoad(IRacingLine line, float distance, ref float min, ref float max)
        {
            line.SampleRoad(distance, out float left, out float right);
            min = Mathf.Max(min, -left);
            max = Mathf.Min(max, right);
        }

        private bool TryChooseOffset(
            float clearance, float min, float max, float ownOffset, out float target)
        {
            float best = float.PositiveInfinity;
            target = 0f;
            Consider(0f, clearance, min, max, ownOffset, ref best, ref target);
            for (int i = 0; i < _count; i++)
            {
                Consider(_cars[i].Offset - clearance, clearance, min, max, ownOffset, ref best, ref target);
                Consider(_cars[i].Offset + clearance, clearance, min, max, ownOffset, ref best, ref target);
            }

            return !float.IsPositiveInfinity(best);
        }

        private void Consider(
            float candidate, float clearance, float min, float max, float ownOffset,
            ref float best, ref float target)
        {
            if (candidate < min || candidate > max)
            {
                return;
            }

            for (int i = 0; i < _count; i++)
            {
                CarOnLine car = _cars[i];
                if (Mathf.Abs(candidate - car.Offset) < clearance - 0.01f)
                {
                    return;
                }

                // A car alongside is a wall: there is no getting to its far side.
                bool alongside = Mathf.Abs(car.Gap) < AlongsideLength;
                if (alongside && (candidate - car.Offset) * (ownOffset - car.Offset) < 0f)
                {
                    return;
                }
            }

            // Staying on the current plan is worth more than the line, so the
            // car does not weave between two equal ways round.
            float cost = Mathf.Abs(candidate - _offset) + Mathf.Abs(candidate) * 0.3f;
            if (cost < best)
            {
                best = cost;
                target = candidate;
            }
        }

        private void LimitSpeedBehind(
            CarOnLine car, float ownOffset, float target, bool clear, float speed)
        {
            float apart = Mathf.Abs(car.Offset - ownOffset);
            bool sideBySide = car.Gap < PassThroughLength;
            if (sideBySide || apart >= OverlapWidth)
            {
                return;
            }

            float slowest = clear ? SteerOutSpeed : 0f;

            float standoff = Mathf.Lerp(StoppedStandoff, MovingStandoff, car.Speed / CruisingSpeed);
            float room = car.Gap - CarLength - standoff;
            if (room < 0f)
            {
                SpeedLimit = Mathf.Min(SpeedLimit, Mathf.Max(slowest, car.Speed + room * DropBackRate));
                return;
            }

            if (clear)
            {
                // There is a way round. Only slow if the car would arrive before
                // it had moved over.
                float across = Mathf.Min(OverlapWidth - apart, Mathf.Abs(target - ownOffset));
                float seconds = MoveOverSeconds + across / MaxShiftRate;
                if (room > (speed - car.Speed) * seconds)
                {
                    return;
                }
            }

            float limit = Mathf.Sqrt(car.Speed * car.Speed + 2f * QueueDeceleration * room);
            SpeedLimit = Mathf.Min(SpeedLimit, Mathf.Max(slowest, limit));
        }

        private static float OffsetFrom(IRacingLine line, float distance, Vector3 position)
        {
            Vector3 right = Vector3.Cross(Vector3.up, line.SampleDirection(distance)).normalized;
            return Vector3.Dot(position - line.SamplePosition(distance), right);
        }
    }
}
