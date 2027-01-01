using Unbounded.Core;
using UnityEngine;

namespace Unbounded.AI
{
    /// <summary>
    /// Decides how an opponent deals with the cars around it: how far beside
    /// the Racing line to drive, and how fast it may go behind a car it cannot
    /// clear yet. Going round is the first choice, and slowing is for when there
    /// is no Road left or no time to move over. A slow or stopped car matters
    /// more than the rest of the field: nothing is worth driving into it, not
    /// even keeping the usual distance to a car alongside. Among cars of much the
    /// same speed it races: it pulls out to pass, leaves room for a car beside it,
    /// and falls into line for a tight corner, where the car in front goes first.
    /// </summary>
    public sealed class TrafficPlanner
    {
        /// <summary>Centre to centre distance at which two cars in line touch, in metres.</summary>
        public const float CarLength = 4.2f;

        /// <summary>Sideways distance below which two cars would touch, with a little to spare.</summary>
        public const float OverlapWidth = 2.05f;

        /// <summary>
        /// Sideways room planned beside a slow car. A car at an angle in a corner
        /// is wider than its body, and there is no second chance at this speed.
        /// </summary>
        private const float SlowCarClearance = 2.6f;

        /// <summary>Sideways distance at which a slow car counts as cleared.</summary>
        private const float SlowCarWidth = 2.2f;

        /// <summary>Share of the driver's own speed below which another car is a slow one.</summary>
        private const float SlowCarShare = 0.65f;

        /// <summary>
        /// Road kept between the planned path and the edge. A car runs a little
        /// wide of its path, and a wheel on the Kerb while braking locks an axle.
        /// </summary>
        private const float EdgeClearance = 3.2f;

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

        /// <summary>Finer spacing for a slow car, where a missed narrow place ends in a crash.</summary>
        private const float SlowCarSampleSpacing = 2f;

        /// <summary>The furthest the Road is checked for passing a car that is itself moving.</summary>
        private const float LongestPass = 140f;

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

        /// <summary>
        /// The same behind a slow car, where the driver is often still turning to
        /// get round it and has less grip left for the brakes.
        /// </summary>
        private const float SlowCarDeceleration = 4f;

        /// <summary>
        /// Sideways speed a driver counts on when it judges whether it can move
        /// over in time. Its tyres lean as it does, so this is well below the most.
        /// </summary>
        private const float MaxPlannedShiftRate = 2.1f;

        /// <summary>
        /// Seconds of closing in allowed for before the brakes bite. The cars corner
        /// at different speeds, so the one in front may brake where the driver would
        /// not, while its own tyres still turn and have little grip left to slow with.
        /// </summary>
        private const float ClosingSeconds = 0.4f;

        /// <summary>Metres of detour worth taking for each metre of braking distance the driver is short of.</summary>
        private const float LateCost = 0.5f;

        /// <summary>Speed the driver keeps while it has a way round, to steer out from behind a stopped car.</summary>
        private const float SteerOutSpeed = 3f;

        /// <summary>The same once the cars could touch: slow enough for that not to be a crash.</summary>
        private const float CreepOutSpeed = 1.2f;

        /// <summary>Centre to centre distance at which two cars at an angle can touch.</summary>
        private const float CornerToCorner = 5f;

        private const float MaxAimLead = 1f;
        private const float AimLeadRate = 4f;

        /// <summary>Speed above which the aim no longer leads: at speed that makes the car weave.</summary>
        private const float AimLeadTopSpeed = 30f;
        private const float AimLeadFullSpeed = 20f;

        /// <summary>
        /// Distance behind a car of much the same speed at which the driver pulls
        /// out to pass. Waiting for a big speed difference would leave it tucked
        /// in behind for the whole Race.
        /// </summary>
        private const float PullOutLength = 11f;

        /// <summary>How much faster the car in front may be for the driver to stay out beside it.</summary>
        private const float PullOutMargin = 2.5f;

        /// <summary>Seconds to a slow car within which the driver no longer drifts.</summary>
        private const float DriftClearSeconds = 1.5f;

        /// <summary>Extra closing speed allowed for while moving over, as the car in front may slow.</summary>
        private const float PassSpare = 1f;

        /// <summary>
        /// Seconds behind a car within which the driver is chasing it. Cars that
        /// leave a corner nose to tail are this far apart at speed.
        /// </summary>
        private const float ChaseSeconds = 0.5f;

        /// <summary>Distance past a car at which the driver is no longer chasing it.</summary>
        private const float PassedLength = 2f;

        /// <summary>Sideways room left for a car alongside.</summary>
        private const float LaneClearance = 3.2f;

        /// <summary>Metres beyond a car's length at which one in front, or one behind, counts as alongside.</summary>
        private const float BesideAhead = 2f;
        private const float BesideBehind = 0.5f;

        /// <summary>Seconds of Road that limit how far a car alongside may push the driver over.</summary>
        private const float LaneSeconds = 0.3f;

        /// <summary>Sideways distance below which the car behind backs out, and how much slower it then goes.</summary>
        private const float YieldWidth = 2.2f;
        private const float YieldSpeed = 2f;

        /// <summary>Bend, in radians per metre, too tight to take side by side: about where cars drift.</summary>
        private const float TightCurvature = 0.015f;

        /// <summary>How long before such a corner the cars fall into line.</summary>
        private const float SingleFileSeconds = 3f;

        /// <summary>How far ahead the driver sees the Road beside the Racing line run out, and the room it needs there.</summary>
        private const float SqueezeSeconds = 1.5f;
        private const float SqueezeWidth = 2.6f;
        private const float SqueezeRoom = 0.5f;

        /// <summary>Seconds kept to the car in front in line, on top of the usual distance.</summary>
        private const float SingleFileHeadway = 0.1f;

        /// <summary>Sideways distance beyond which a car in front is not in the same line.</summary>
        private const float SingleFileWidth = 4.5f;

        /// <summary>The most speed given up to fall in behind a car.</summary>
        private const float FallInSpeed = 5f;

        private const float TightCornerProbe = 8f;

        /// <summary>Speed given up per metre of missing distance to the car ahead.</summary>
        private const float DropBackRate = 1.5f;

        private readonly AiConfig _config;
        private readonly CarOnLine[] _cars = new CarOnLine[MaxCars];
        private int _count;
        private float _offset;
        private float _aimLead;

        private struct CarOnLine
        {
            public float Gap;
            public float Offset;
            public float Speed;

            /// <summary>Whether it is so much slower that running into it would be a crash.</summary>
            public bool IsSlow;
        }

        /// <summary>What a place across the Road has to satisfy.</summary>
        private struct Search
        {
            public float OwnOffset;
            public float Speed;
            public float ShiftRate;
            public float Clearance;
            public float Min;
            public float Max;

            /// <summary>Only places reached before arriving at a slow car in between.</summary>
            public bool InTime;

            /// <summary>The rest of the field may stay as close as it is.</summary>
            public bool KeepBeside;
        }

        public TrafficPlanner(AiConfig config)
        {
            _config = config;
        }

        /// <summary>Metres right of the Racing line the driver is steering for.</summary>
        public float Offset => _offset;

        /// <summary>
        /// Metres right of the Racing line to aim at. A car cuts inside its path
        /// in a corner, which beside a slow car takes back the room it needs, so
        /// there the aim leads the plan by what the car is short of it.
        /// </summary>
        public float AimOffset => _offset + _aimLead;

        /// <summary>
        /// Whether a slow car is ahead or alongside, so the driver should keep
        /// some grip in hand to hold its path.
        /// </summary>
        public bool IsPassingSlowCar => AnySlowCar(-AlongsideLength);

        /// <summary>
        /// Whether that slow car is so close that a drift would end beside it. One
        /// further on leaves time to drift through the corner before it first.
        /// </summary>
        public bool IsCloseToSlowCar { get; private set; }

        /// <summary>The most speed the cars ahead allow, or infinity on a clear Road.</summary>
        public float SpeedLimit { get; private set; } = float.PositiveInfinity;

        /// <summary>
        /// Whether a car of much the same speed is just ahead or alongside, so
        /// the driver should plan its Nitro for getting past.
        /// </summary>
        public bool IsChasing { get; private set; }

        /// <summary>Whether nothing close ahead is in front of the car itself.</summary>
        public bool IsClearToPass { get; private set; } = true;

        /// <summary>Whether a car sits close behind, so reversing would hit it.</summary>
        public bool IsBlockedBehind { get; private set; }

        public void Reset()
        {
            _offset = 0f;
            _aimLead = 0f;
            _count = 0;
            SpeedLimit = float.PositiveInfinity;
            IsBlockedBehind = false;
            IsCloseToSlowCar = false;
            IsChasing = false;
            IsClearToPass = true;
        }

        /// <summary>Reads the cars around and updates the plan for one fixed step.</summary>
        public void Step(AiSituation situation, IRacingLine line, float distance, float speed, float deltaTime)
        {
            float ownOffset = OffsetFrom(line, distance, situation.Position);
            ReadCars(situation, line, distance, speed, ownOffset);

            IsCloseToSlowCar = AnySlowCar(-AlongsideLength, AlongsideLength + speed * DriftClearSeconds);

            // Changing place across the Road is turning too, so a car already
            // leaning on its tyres does it slowly.
            float rate = Mathf.Min(MaxShiftRate, 0.8f + speed * 0.2f) *
                         Mathf.Clamp(1.3f - situation.CorneringGripUse, 0.25f, 1f);

            // The tyres lean once the car moves over, so plan with less than the most.
            float plannedRate = Mathf.Min(rate, MaxPlannedShiftRate);
            bool clear = ChooseOffset(
                line, distance, speed, ownOffset, plannedRate,
                out float target, out float left, out float right);
            float raceLimit = _count > 0 && !IsPassingSlowCar
                ? RaceTheField(line, distance, speed, ownOffset, ref target, out left, out right)
                : float.PositiveInfinity;

            // The place may be meant for further on, so until the Road there is
            // reached the plan stays on the Road that is here.
            _offset = Mathf.MoveTowards(_offset, Mathf.Clamp(target, left, right), rate * deltaTime);

            float lead = IsPassingSlowCar
                ? Mathf.Clamp(_offset - ownOffset, -MaxAimLead, MaxAimLead) *
                  Mathf.InverseLerp(AimLeadTopSpeed, AimLeadFullSpeed, speed)
                : 0f;
            _aimLead = Mathf.Lerp(_aimLead, lead, AimLeadRate * deltaTime);

            SpeedLimit = raceLimit;
            for (int i = 0; i < _count; i++)
            {
                LimitSpeedBehind(_cars[i], ownOffset, target, clear, speed, plannedRate);
            }
        }

        private void ReadCars(
            AiSituation situation, IRacingLine line, float distance, float speed, float ownOffset)
        {
            _count = 0;
            IsBlockedBehind = false;
            IsChasing = false;
            IsClearToPass = true;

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
                car.IsSlow = car.Speed < Mathf.Max(CruisingSpeed, speed * SlowCarShare);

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

                if (!car.IsSlow && gap > -PassedLength &&
                    gap < PullOutLength + ChaseSeconds * speed)
                {
                    IsChasing = true;
                    IsClearToPass &= gap < 0f || gap > PullOutLength ||
                                     Mathf.Abs(car.Offset - ownOffset) > OverlapWidth;
                }

                float closing = Mathf.Max(speed, CruisingSpeed) - car.Speed;
                bool alongside = Mathf.Abs(gap) < AlongsideLength;
                float reach = closing * _config.TrafficSeconds;
                if (car.IsSlow)
                {
                    // Far enough to stop, in case there turns out to be no way round.
                    reach = Mathf.Max(reach, closing * closing / (2f * SlowCarDeceleration) + StoppedStandoff);
                }
                else if (closing > -PullOutMargin)
                {
                    reach = Mathf.Max(reach, PullOutLength - CarLength);
                }

                bool approaching = gap > 0f && gap - CarLength < reach;
                if (alongside || approaching)
                {
                    _cars[_count++] = car;
                }
            }
        }

        private bool AnySlowCar(float beyond, float within = float.PositiveInfinity)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_cars[i].Gap > beyond && _cars[i].Gap < within && _cars[i].IsSlow)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Picks the nearest place across the Road that clears every car that
        /// matters, preferring the Racing line itself. False when there is none,
        /// in which case the car holds its place and waits. Left and right are
        /// how far the plan may go on the Road just ahead.
        /// </summary>
        private bool ChooseOffset(
            IRacingLine line, float distance, float speed, float ownOffset, float shiftRate,
            out float target, out float left, out float right)
        {
            target = 0f;
            left = float.NegativeInfinity;
            right = float.PositiveInfinity;
            if (_count == 0)
            {
                return true;
            }

            bool slowCarAhead = AnySlowCar(0f);
            float spacing = slowCarAhead ? SlowCarSampleSpacing : RoadSampleSpacing;
            float min = float.NegativeInfinity;
            float max = float.PositiveInfinity;
            for (float ahead = 0f; ahead <= speed * RoadSampleSeconds; ahead += spacing)
            {
                NarrowToRoad(line, distance + ahead, ref min, ref max);
            }

            for (int i = 0; i < _count; i++)
            {
                NarrowToRoad(line, distance + _cars[i].Gap, ref min, ref max);
            }

            var search = new Search { OwnOffset = ownOffset, Speed = speed, ShiftRate = shiftRate };
            if (slowCarAhead)
            {
                left = Mathf.Min(min + TightEdgeClearance, 0f);
                right = Mathf.Max(max - TightEdgeClearance, 0f);
                if (TryPassSlowCar(line, distance, search, out target))
                {
                    return true;
                }
            }
            else
            {
                search.Clearance = _config.PassClearance;
                search.Min = min + EdgeClearance;
                search.Max = max - EdgeClearance;
                if (TryChooseOffset(search, out target))
                {
                    return true;
                }
            }

            target = Mathf.Clamp(
                ownOffset,
                Mathf.Min(min + EdgeClearance, 0f),
                Mathf.Max(max - EdgeClearance, 0f));
            return false;
        }

        /// <summary>
        /// Looks for a way round a slow car, on the Road where the pass will
        /// happen. A place the driver reaches in time comes first, if need be
        /// closer to the car alongside than usual: moving away from that one could
        /// mean moving in front of the slow one. A place it has to brake for comes last.
        /// </summary>
        private bool TryPassSlowCar(IRacingLine line, float distance, Search search, out float target)
        {
            float min = float.NegativeInfinity;
            float max = float.PositiveInfinity;
            for (int i = 0; i < _count; i++)
            {
                CarOnLine car = _cars[i];
                if (!car.IsSlow || car.Gap < 0f)
                {
                    continue;
                }

                // A moving car is passed further on than it is now.
                float closing = Mathf.Max(SteerOutSpeed, search.Speed - car.Speed);
                float clearOf = car.Gap + AlongsideLength;
                float end = Mathf.Max(clearOf, Mathf.Min(LongestPass, search.Speed * clearOf / closing));
                for (float ahead = car.Gap - AlongsideLength; ahead <= end; ahead += SlowCarSampleSpacing)
                {
                    NarrowToRoad(line, distance + ahead, ref min, ref max);
                }
            }

            search.InTime = true;
            Search tight = search;
            search.Clearance = _config.PassClearance;
            search.Min = min + EdgeClearance;
            search.Max = max - EdgeClearance;
            tight.Clearance = SlowCarClearance;
            tight.Min = min + TightEdgeClearance;
            tight.Max = max - TightEdgeClearance;
            if (TryChooseOffset(search, out target) || TryChooseOffset(tight, out target))
            {
                return true;
            }

            search.KeepBeside = true;
            tight.KeepBeside = true;
            if (TryChooseOffset(search, out target) || TryChooseOffset(tight, out target))
            {
                return true;
            }

            tight.InTime = false;
            return TryChooseOffset(tight, out target);
        }

        private static void NarrowToRoad(IRacingLine line, float distance, ref float min, ref float max)
        {
            line.SampleRoad(distance, out float left, out float right);
            min = Mathf.Max(min, -left);
            max = Mathf.Min(max, right);
        }

        private bool TryChooseOffset(Search search, out float target)
        {
            float best = float.PositiveInfinity;
            target = 0f;
            Consider(0f, search, ref best, ref target);
            for (int i = 0; i < _count; i++)
            {
                float clearance = ClearanceTo(_cars[i], search);
                Consider(_cars[i].Offset - clearance, search, ref best, ref target);
                Consider(_cars[i].Offset + clearance, search, ref best, ref target);
                if (clearance < _config.PassClearance)
                {
                    // Where there is Road for it, the usual distance is better.
                    Consider(_cars[i].Offset - _config.PassClearance, search, ref best, ref target);
                    Consider(_cars[i].Offset + _config.PassClearance, search, ref best, ref target);
                }
            }

            return !float.IsPositiveInfinity(best);
        }

        /// <summary>
        /// Room to leave beside a car. With the field kept beside, a car alongside
        /// may stay as close as it is, and one in front is only followed.
        /// </summary>
        private static float ClearanceTo(CarOnLine car, Search search)
        {
            if (!search.KeepBeside)
            {
                return search.Clearance;
            }

            float apart = Mathf.Abs(car.Offset - search.OwnOffset);
            if (car.IsSlow)
            {
                return car.Gap < PassThroughLength ? Mathf.Min(search.Clearance, apart) : search.Clearance;
            }

            return Mathf.Abs(car.Gap) < AlongsideLength ? Mathf.Min(OverlapWidth, apart) : 0f;
        }

        private void Consider(float candidate, Search search, ref float best, ref float target)
        {
            if (candidate < search.Min || candidate > search.Max)
            {
                return;
            }

            float late = 0f;
            for (int i = 0; i < _count; i++)
            {
                CarOnLine car = _cars[i];
                if (search.KeepBeside && car.Gap < 0f &&
                    Mathf.Abs(car.Offset - search.OwnOffset) < OverlapWidth)
                {
                    // It is behind, not beside, so keeping clear is up to its driver.
                    continue;
                }

                if (Mathf.Abs(candidate - car.Offset) < ClearanceTo(car, search) - 0.01f)
                {
                    return;
                }

                // A car alongside is a wall: there is no getting to its far side.
                bool alongside = Mathf.Abs(car.Gap) < AlongsideLength;
                if (alongside && (candidate - car.Offset) * (search.OwnOffset - car.Offset) < 0f)
                {
                    return;
                }

                if (car.IsSlow && car.Gap >= PassThroughLength)
                {
                    float seconds = SecondsToClear(car, search.OwnOffset, candidate, search.ShiftRate);
                    float missing = (search.Speed - car.Speed) * seconds - RoomBehind(car);
                    if (seconds > 0f && missing > 0f)
                    {
                        if (search.InTime)
                        {
                            return;
                        }

                        late = Mathf.Max(late, missing);
                    }
                }
            }

            // Staying on the current plan is worth more than the line, so the
            // car does not weave between two equal ways round.
            float cost = Mathf.Abs(candidate - _offset) + Mathf.Abs(candidate) * 0.3f + late * LateCost;
            if (cost < best)
            {
                best = cost;
                target = candidate;
            }
        }

        /// <summary>
        /// Seconds until the driver no longer overlaps another car on its way to
        /// a target place, or zero if it does not overlap now. The far side of a
        /// slow car is a whole car's width further than the near side.
        /// </summary>
        private static float SecondsToClear(
            CarOnLine car, float ownOffset, float target, float shiftRate)
        {
            float apart = Mathf.Abs(ownOffset - car.Offset);
            float across = OverlapWidth - apart;
            if (car.IsSlow)
            {
                bool nearSide = (target - car.Offset) * (ownOffset - car.Offset) >= 0f;
                across = SlowCarWidth - (nearSide ? apart : -apart);
            }

            return across <= 0f ? 0f : MoveOverSeconds + across / shiftRate;
        }

        private static float RoomBehind(CarOnLine car) =>
            car.Gap - CarLength - Mathf.Lerp(StoppedStandoff, MovingStandoff, car.Speed / CruisingSpeed);

        private static float ClosingRoom(CarOnLine car, float speed) =>
            ClosingSeconds * Mathf.Max(0f, speed - car.Speed);

        private void LimitSpeedBehind(
            CarOnLine car, float ownOffset, float target, bool clear, float speed, float shiftRate)
        {
            if (car.Gap < PassThroughLength)
            {
                return;
            }

            float seconds = SecondsToClear(car, ownOffset, target, shiftRate);
            float apart = Mathf.Abs(car.Offset - ownOffset);

            // With no way round planned a car drifts from its place, so a slow car
            // it only just clears counts too.
            bool inTheWay = clear
                ? seconds > 0f
                : apart < (car.IsSlow ? SlowCarClearance : OverlapWidth);
            if (!inTheWay)
            {
                return;
            }

            float slowest = clear
                ? Mathf.Lerp(CreepOutSpeed, SteerOutSpeed, (car.Gap - CornerToCorner) / StoppedStandoff)
                : apart < OverlapWidth ? 0f : SteerOutSpeed;

            float room = RoomBehind(car) - (car.IsSlow ? 0f : ClosingRoom(car, speed));
            if (room < 0f)
            {
                SpeedLimit = Mathf.Min(SpeedLimit, Mathf.Max(slowest, car.Speed + room * DropBackRate));
                return;
            }

            // With a way round, only slow if the car would arrive before it had
            // moved over.
            float spare = car.IsSlow ? 0f : PassSpare;
            if (clear && room > (speed - car.Speed + spare) * seconds)
            {
                return;
            }

            float deceleration = car.IsSlow ? SlowCarDeceleration : QueueDeceleration;
            float limit = Mathf.Sqrt(car.Speed * car.Speed + 2f * deceleration * room);
            SpeedLimit = Mathf.Min(SpeedLimit, Mathf.Max(slowest, limit));
        }

        /// <summary>
        /// Adjusts the plan for cars of much the same speed, and returns the speed
        /// they allow. Two cars fit side by side on most of the Track, but not into
        /// a tight corner, and a car moving over has less grip left to brake with.
        /// </summary>
        private float RaceTheField(
            IRacingLine line, float distance, float speed, float ownOffset,
            ref float target, out float left, out float right)
        {
            RoadAhead(line, distance, speed * RoadSampleSeconds, out float min, out float max);
            left = Mathf.Min(min + EdgeClearance, 0f);
            right = Mathf.Max(max - EdgeClearance, 0f);

            float limit = float.PositiveInfinity;
            if (AnyCarAhead())
            {
                bool singleFile = IsTightCornerAhead(line, distance, speed * SingleFileSeconds);

                // The limit is still the one from the last step here.
                if (singleFile || SpeedLimit < speed)
                {
                    target = ownOffset;
                }

                limit = singleFile
                    ? SingleFileLimit(speed, ownOffset)
                    : SqueezeLimit(line, distance, speed, ownOffset);
            }

            return Mathf.Min(limit, KeepRoomBeside(
                line, distance, speed, ownOffset, min, max, ref target, ref left, ref right));
        }

        /// <summary>
        /// The speed that keeps the driver behind a car it will have to come back in
        /// behind. Where the Racing line swings to the edge the Road beside it runs
        /// out, on a wide Road in gentle corners too, and by then the tyres have no
        /// grip left to slow with.
        /// </summary>
        private float SqueezeLimit(IRacingLine line, float distance, float speed, float ownOffset)
        {
            RoadAhead(line, distance, speed * SqueezeSeconds, out float min, out float max);
            float there = Mathf.Clamp(ownOffset,
                Mathf.Min(min + EdgeClearance, 0f), Mathf.Max(max - EdgeClearance, 0f));
            float limit = float.PositiveInfinity;
            for (int i = 0; i < _count; i++)
            {
                CarOnLine car = _cars[i];
                if (car.Gap <= CarLength || Mathf.Abs(there - car.Offset) >= SqueezeWidth)
                {
                    continue;
                }

                float room = car.Gap - CarLength - SqueezeRoom - ClosingRoom(car, speed);
                limit = Mathf.Min(limit, room < 0f
                    ? car.Speed + Mathf.Max(-FallInSpeed, room * DropBackRate)
                    : Mathf.Sqrt(car.Speed * car.Speed + 2f * SlowCarDeceleration * room));
            }

            return limit;
        }

        /// <summary>The speed that keeps the driver behind, or drops it behind, every car in front.</summary>
        private float SingleFileLimit(float speed, float ownOffset)
        {
            float limit = float.PositiveInfinity;
            for (int i = 0; i < _count; i++)
            {
                CarOnLine car = _cars[i];
                if (car.Gap <= 0f || Mathf.Abs(car.Offset - ownOffset) > SingleFileWidth)
                {
                    continue;
                }

                float room = RoomBehind(car) - SingleFileHeadway * car.Speed - ClosingRoom(car, speed);
                limit = Mathf.Min(limit, room < 0f
                    ? car.Speed + Mathf.Max(-FallInSpeed, room * DropBackRate)
                    : Mathf.Sqrt(car.Speed * car.Speed + 2f * SlowCarDeceleration * room));
            }

            return limit;
        }

        /// <summary>
        /// Moves the plan over for the cars alongside, before the Racing line
        /// takes either car to the edge, and returns the speed they allow. The one
        /// behind backs out if they come too close.
        /// </summary>
        private float KeepRoomBeside(
            IRacingLine line, float distance, float speed, float ownOffset, float min, float max,
            ref float target, ref float left, ref float right)
        {
            float low = float.NegativeInfinity;
            float high = float.PositiveInfinity;
            float limit = float.PositiveInfinity;
            bool beside = false;
            for (int i = 0; i < _count; i++)
            {
                CarOnLine car = _cars[i];
                if (car.Gap >= CarLength + BesideAhead || car.Gap <= -(CarLength + BesideBehind))
                {
                    continue;
                }

                beside = true;
                if (car.Offset > ownOffset)
                {
                    high = Mathf.Min(high, Mathf.Min(car.Offset, max - TightEdgeClearance) - LaneClearance);
                }
                else
                {
                    low = Mathf.Max(low, Mathf.Max(car.Offset, min + TightEdgeClearance) + LaneClearance);
                }

                if (car.Gap > 0f && Mathf.Abs(car.Offset - ownOffset) < YieldWidth)
                {
                    limit = Mathf.Min(limit, car.Speed - YieldSpeed);
                }
            }

            if (!beside)
            {
                return limit;
            }

            if (low > high)
            {
                low = high = (low + high) * 0.5f;
            }

            RoadAhead(line, distance, speed * LaneSeconds, out float nearMin, out float nearMax);
            left = Mathf.Min(nearMin + EdgeClearance, 0f);
            right = Mathf.Max(nearMax - EdgeClearance, 0f);
            target = Mathf.Clamp(Mathf.Clamp(target, low, high), left, right);
            return limit;
        }

        private bool AnyCarAhead()
        {
            for (int i = 0; i < _count; i++)
            {
                if (_cars[i].Gap > 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTightCornerAhead(IRacingLine line, float distance, float scan)
        {
            Vector3 before = line.SampleDirection(distance);
            for (float ahead = TightCornerProbe; ahead <= TightCornerProbe + scan; ahead += TightCornerProbe)
            {
                Vector3 after = line.SampleDirection(distance + ahead);
                if (Vector3.Cross(before, after).magnitude > TightCornerProbe * TightCurvature)
                {
                    return true;
                }

                before = after;
            }

            return false;
        }

        /// <summary>The Road either side of the Racing line that is there all the way ahead.</summary>
        private static void RoadAhead(
            IRacingLine line, float distance, float length, out float min, out float max)
        {
            min = float.NegativeInfinity;
            max = float.PositiveInfinity;
            for (float ahead = 0f; ahead <= length; ahead += RoadSampleSpacing)
            {
                NarrowToRoad(line, distance + ahead, ref min, ref max);
            }
        }

        private static float OffsetFrom(IRacingLine line, float distance, Vector3 position)
        {
            Vector3 right = Vector3.Cross(Vector3.up, line.SampleDirection(distance)).normalized;
            return Vector3.Dot(position - line.SamplePosition(distance), right);
        }
    }
}
