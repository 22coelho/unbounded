using Unbounded.Core;
using UnityEngine;

namespace Unbounded.AI
{
    /// <summary>
    /// A racing-line follower. It projects itself onto the line, aims at a
    /// lookahead point that grows with speed, and picks the fastest speed from
    /// which it can still brake for every corner ahead. It produces the same normalised input a human
    /// does, so an opponent is driven by the shared handling model rather than
    /// a second physics path.
    ///
    /// It grips through the gentle bends and drifts through the real corners, as
    /// the player does, because there a drift carries far more speed. It plans the
    /// speed of each corner for the way it will take it.
    /// </summary>
    public sealed class RacingLineFollower
    {
        /// <summary>
        /// The most pace catch-up can bring any opponent to. It sits above the
        /// fastest car's own pace, so every opponent gains from it.
        /// </summary>
        public const float CatchUpCeiling = 1.18f;

        private const float ThrottleDeadband = 0.4f;

        /// <summary>Speed below which the driver waits with the pedals up instead of braking.</summary>
        private const float CreepSpeed = 1f;

        /// <summary>Brake demand per metre per second over the target speed.</summary>
        private const float BrakeGain = 0.35f;

        /// <summary>Metres per second over the target at which the driver gives up some turning to brake.</summary>
        private const float StraightenError = 2f;

        /// <summary>Grip use the driver eases the steering back to when it has to slow.</summary>
        private const float StraightenGripUse = 0.8f;

        /// <summary>The most steering added in one step while the driver is slowing hard.</summary>
        private const float SlowingSteerStep = 0.01f;

        /// <summary>Share of the budget the driver treats as always spent, for bumps and other cars.</summary>
        private const float GripReserve = 0.1f;

        /// <summary>Grip a full turn of the wheel would ask for, as a multiple of the budget.</summary>
        private const float GripPerSteer = 8f;

        /// <summary>
        /// Share of the cornering budget used near a slow car. At the full budget
        /// a car can run a metre wide of its path, which is the room it leaves.
        /// </summary>
        private const float SlowCarGripShare = 0.7f;

        /// <summary>Metres off the Racing line from which the driver takes corners more slowly.</summary>
        private const float FarOffLine = 3f;

        /// <summary>Share of the cornering budget used at twice that distance.</summary>
        private const float FarOffLineGripShare = 0.8f;

        /// <summary>
        /// Share of the free grip spent on the brakes when a car in front is much
        /// slower: the driver brakes harder for a car than it plans to for a corner.
        /// </summary>
        private const float BehindCarGripShare = 0.9f;

        /// <summary>
        /// Nitro charge a chasing driver saves up before it tries to pass with it:
        /// a little over what one good drift earns.
        /// </summary>
        private const float PassCharge = 0.25f;

        /// <summary>Metres of straight it waits for to do so.</summary>
        private const float PassStraight = 60f;

        /// <summary>Seconds ahead at which the driver looks for the corner to drift into.</summary>
        private const float DriftEntrySeconds = 0.15f;

        /// <summary>Share of the grip budget a corner must ask for before a drift is worth its drag.</summary>
        private const float DriftWorthShare = 0.9f;

        /// <summary>Share of a drift's turn below which the driver straightens up out of it.</summary>
        private const float DriftExitShare = 0.18f;

        /// <summary>Share of a drift's turn above which the driver tightens it with the brake.</summary>
        private const float DriftTightenShare = 1.08f;

        /// <summary>Steering the other way that ends a drift at once.</summary>
        private const float DriftEndSteer = 0.25f;

        /// <summary>The least steering that still holds a drift.</summary>
        private const float DriftHoldSteer = 0.22f;

        /// <summary>Steering, share of the grip, and speed beyond which the car is running wide.</summary>
        private const float WideSteer = 0.6f;
        private const float WideGripUse = 0.95f;
        private const float WideSpeed = 22f;

        private readonly AiConfig _config;
        private readonly TrafficPlanner _traffic;

        private bool _boostingPast;
        private float _lastSteer;
        private float _stuckSeconds;
        private float _reverseRemaining;

        public RacingLineFollower(AiConfig config)
        {
            _config = config;
            _traffic = new TrafficPlanner(config);
        }

        /// <summary>
        /// Added to <see cref="AiConfig.Pace"/>: the driver's <see cref="DriverForm"/>
        /// on this Lap. Zero drives at the tuned pace.
        /// </summary>
        public float Form { get; set; }

        /// <summary>Forgets any stall, for a restart or a car placed back on the Grid.</summary>
        public void Reset()
        {
            _lastSteer = 0f;
            _stuckSeconds = 0f;
            _reverseRemaining = 0f;
            _boostingPast = false;
            _traffic.Reset();
        }

        /// <summary>
        /// One fixed step of driving. Returns neutral input if there is no line,
        /// so a half-built scene cannot drive a car off the Track.
        /// </summary>
        public AiControls Step(AiSituation situation, IRacingLine line, float deltaTime)
        {
            if (line == null)
            {
                return AiControls.Neutral;
            }

            float dt = Mathf.Max(0f, deltaTime);
            float speed = Mathf.Max(0f, situation.ForwardSpeed);
            float pace = EffectivePace(situation.PlayerProgressAhead);

            UpdateStall(situation.ForwardSpeed, dt);

            float distance = line.Project(situation.Position);
            float lookahead = Mathf.Max(2f, _config.LookaheadBase + speed * _config.LookaheadPerSpeed);
            _traffic.Step(situation, line, distance, speed, dt);
            float steer = SteerToward(AimPoint(line, distance + lookahead, _traffic.AimOffset), situation);

            float lastSteer = _lastSteer;
            _lastSteer = steer;

            if (_reverseRemaining > 0f && _traffic.IsBlockedBehind)
            {
                // Backing into the car behind would only pass the jam along.
                _reverseRemaining = 0f;
            }

            if (_reverseRemaining > 0f)
            {
                _reverseRemaining = Mathf.Max(0f, _reverseRemaining - dt);
                // Reversing swings the nose the other way, so turn the wheel
                // away from the line the forwards driver would aim at.
                return new AiControls { Brake = 1f, Steer = -steer };
            }

            bool useNitro = WantsNitro(situation, line, distance);
            float target = TargetSpeed(pace, CornerLimitedSpeed(line, distance, speed, pace), useNitro);
            if (_traffic.SpeedLimit < target)
            {
                target = _traffic.SpeedLimit;
                useNitro = false;
            }

            if (situation.DriftDirection != 0)
            {
                return HoldDrift(situation, AimPoint(line, distance + lookahead, _traffic.AimOffset), target);
            }

            int corner = CornerToDrift(line, distance, speed, pace);
            if (corner == 0 && target > speed - StraightenError &&
                IsRunningWide(steer, speed, situation.CorneringGripUse))
            {
                corner = (int)Mathf.Sign(steer);
            }

            if (corner != 0)
            {
                return new AiControls { Steer = corner, Throttle = 1f, Drift = true };
            }

            float error = target - speed;

            if (error > ThrottleDeadband)
            {
                return new AiControls
                {
                    Steer = steer,
                    Throttle = Mathf.Clamp01(0.5f + error * 0.25f),
                    Nitro = useNitro
                };
            }

            if (target < ThrottleDeadband && speed < CreepSpeed)
            {
                // Held up by a stopped car. The brake would turn into reverse.
                return new AiControls { Steer = steer };
            }

            if (error < -ThrottleDeadband)
            {
                if (error < -StraightenError)
                {
                    steer = SteerWhileSlowing(steer, lastSteer, situation.CorneringGripUse);
                    _lastSteer = steer;
                }

                // Turning and braking share one grip budget, so the driver brakes
                // with what turning leaves on the same ellipse the tyres use.
                // Winding on more lock is about to spend grip the car has not
                // reported yet, so it counts too.
                float addedLock = Mathf.Max(0f, Mathf.Abs(steer) - Mathf.Abs(lastSteer));
                float gripUse = Mathf.Clamp01(
                    GripReserve + situation.CorneringGripUse + addedLock * GripPerSteer);
                float share = _traffic.SpeedLimit < speed - StraightenError
                    ? BehindCarGripShare
                    : _config.BrakeGripShare;
                float available = share * Mathf.Sqrt(1f - gripUse * gripUse);
                float brake = Mathf.Min(Mathf.Clamp01(-error * BrakeGain), available);
                if (brake < _config.BrakeMinimum)
                {
                    return new AiControls { Steer = steer };
                }

                return new AiControls { Steer = steer, Brake = brake };
            }

            return new AiControls { Steer = steer, Throttle = 0.25f, Nitro = useNitro };
        }

        /// <summary>
        /// The way to drift now: 1 for right, -1 for left, or 0 to keep gripping.
        /// Worth it only where the corner is tight enough and the car too fast to
        /// grip through it, and never while squeezing past a slow car.
        /// </summary>
        private int CornerToDrift(IRacingLine line, float distance, float speed, float pace)
        {
            if (_traffic.IsPassingSlowCar)
            {
                return 0;
            }

            float probe = Mathf.Max(1f, _config.CurvatureProbe);
            float entry = distance + speed * DriftEntrySeconds;
            float curvature = SignedCurvature(
                line.SampleDirection(entry - probe * 0.5f), line.SampleDirection(entry + probe * 0.5f), probe);
            bool worthIt = Mathf.Abs(curvature) >= _config.DriftCurvature &&
                           speed * speed * Mathf.Abs(curvature) >=
                           _config.LateralAccelerationBudget * pace * pace * DriftWorthShare;
            return worthIt ? (int)Mathf.Sign(curvature) : 0;
        }

        /// <summary>
        /// Whether the tyres hold no more and the line still falls away to the inside.
        /// Only a drift turns tighter then, and keeping on would end on the Grass.
        /// </summary>
        private bool IsRunningWide(float steer, float speed, float gripUse) =>
            Mathf.Abs(steer) > WideSteer && gripUse >= WideGripUse && speed > WideSpeed &&
            !_traffic.IsPassingSlowCar;

        /// <summary>
        /// Driving while the car drifts. The steering then sets how hard the travel
        /// turns, not where the nose points, so the driver aims its travel at the
        /// line, tightens with the brake, and steers the other way to come out.
        /// </summary>
        private AiControls HoldDrift(AiSituation situation, Vector3 target, float targetSpeed)
        {
            Vector3 travel = situation.Velocity;
            travel.y = 0f;
            Vector3 toTarget = target - situation.Position;
            toTarget.y = 0f;
            float speed = Mathf.Max(1f, travel.magnitude);
            float reach = Mathf.Max(1f, toTarget.magnitude);

            // The circle through the car and the point, starting along the travel.
            float sine = Vector3.Dot(Vector3.Cross(travel / speed, toTarget / reach), Vector3.up);
            float wanted = 2f * sine / reach * speed * speed * situation.DriftDirection /
                           Mathf.Max(1f, _config.DriftAcceleration);
            if (wanted < DriftExitShare)
            {
                return new AiControls { Steer = -DriftEndSteer * situation.DriftDirection, Throttle = 1f };
            }

            float held = Mathf.InverseLerp(_config.DriftWideShare, 1f, wanted);
            float error = targetSpeed - speed;
            return new AiControls
            {
                Steer = Mathf.Max(DriftHoldSteer, held) * situation.DriftDirection,
                Throttle = Mathf.Clamp01(0.5f + error * 0.25f),
                Brake = wanted > DriftTightenShare ? 1f : Mathf.Clamp(-error * 0.1f, 0f, 0.5f)
            };
        }

        /// <summary>
        /// Steering for a car that is well over its target speed. With the tyres
        /// full of turning no brake would hold, so the driver eases the lock to
        /// where some grip is free, as a driver straightens to slow down, and
        /// then adds it back only as fast as the brakes can give it up.
        /// </summary>
        private static float SteerWhileSlowing(float wanted, float last, float gripUse)
        {
            if (gripUse <= StraightenGripUse)
            {
                return Mathf.MoveTowards(last, wanted, SlowingSteerStep);
            }

            float limit = Mathf.Abs(last) * StraightenGripUse / gripUse;
            return Mathf.Clamp(wanted, -limit, limit);
        }

        /// <summary>
        /// Nitro is spent only when it will pay for itself: a straight ahead,
        /// enough speed to make the push worthwhile, and charge still in the
        /// tank. The shared handling model owns the drain and the lockout, so
        /// the opponent plays by the same rules as the player. Close behind
        /// another car, whoever drives it, the charge is kept for passing it.
        /// </summary>
        private bool WantsNitro(AiSituation situation, IRacingLine line, float distance)
        {
            if (situation.NitroCharge < _config.NitroMinCharge ||
                situation.NitroLockedOut ||
                situation.ForwardSpeed < _config.NitroMinSpeed)
            {
                return false;
            }

            if (_traffic.IsChasing)
            {
                // Spent a little at a time it would only bring the car up behind
                // the one in front, so it is saved for one push that gets past.
                _boostingPast = _traffic.IsClearToPass &&
                                (_boostingPast ||
                                 situation.NitroCharge >= PassCharge &&
                                 MaxCurvatureAhead(line, distance, PassStraight) <= _config.NitroStraightCurvature);
                if (!_boostingPast)
                {
                    return false;
                }
            }
            else
            {
                _boostingPast = false;
            }

            // Only the immediate road matters here. The braking scan is longer
            // and looks into the next corner, which would ban Nitro down a
            // straight that happens to end in one.
            float curvature = MaxCurvatureAhead(line, distance, _config.NitroStraightLookahead);
            return curvature <= _config.NitroStraightCurvature;
        }

        /// <summary>
        /// The fraction of top speed to drive at. Catch-up only ever raises the
        /// pace, and only while the player is well ahead: an opponent that
        /// leads is never slowed to keep the Race artificially close.
        /// </summary>
        public float EffectivePace(float playerProgressAhead)
        {
            float own = _config.Pace + Form;
            float boost = 0f;
            if (_config.CatchUpRange > 0f && playerProgressAhead > _config.CatchUpGap)
            {
                float ramp = (playerProgressAhead - _config.CatchUpGap) / _config.CatchUpRange;
                boost = _config.CatchUpBoost * Mathf.Clamp01(ramp);
            }

            return Mathf.Max(own, Mathf.Min(own + boost, CatchUpCeiling));
        }

        private float TargetSpeed(float pace, float cornerSpeed, bool useNitro)
        {
            float ceiling = useNitro ? _config.NitroTopSpeed : _config.TopSpeed;
            float topSpeed = Mathf.Max(_config.MinCornerSpeed, ceiling * pace);
            return Mathf.Clamp(Mathf.Min(topSpeed, cornerSpeed), _config.MinCornerSpeed, topSpeed);
        }

        /// <summary>
        /// The fastest the car may go now and still reach every corner in range
        /// at that corner's own speed. Each probe ahead allows its corner speed
        /// plus whatever the brakes can shed over the distance to it, so a tight
        /// corner far away does not slow the car until it has to.
        /// </summary>
        private float CornerLimitedSpeed(IRacingLine line, float distance, float speed, float pace)
        {
            float probe = Mathf.Max(1f, _config.CurvatureProbe);
            float deceleration = Mathf.Max(1f, _config.BrakingDeceleration);
            float gripPace = Mathf.Min(pace, _config.MostGripPace);
            float budget = _config.LateralAccelerationBudget * gripPace * gripPace;
            if (_traffic.IsPassingSlowCar)
            {
                budget *= SlowCarGripShare;
            }

            // Getting that far off the line and back is a bend of its own.
            float offLine = Mathf.Lerp(1f, FarOffLineGripShare, Mathf.InverseLerp(
                FarOffLine, 2f * FarOffLine, Mathf.Abs(_traffic.Offset)));
            budget *= offLine;
            float driftBudget = _config.DriftAcceleration * _config.DriftBudgetShare * pace * pace * offLine;

            float scan = _config.BrakingMargin + probe + speed * speed / (2f * deceleration);
            float allowedSquared = float.MaxValue;

            // Probes overlap by half, so a short corner cannot fall between two.
            float halfProbe = probe * 0.5f;
            Vector3 before = line.SampleDirection(distance);
            Vector3 middle = line.SampleDirection(distance + halfProbe);
            for (float ahead = 0f; ahead <= scan; ahead += halfProbe)
            {
                Vector3 after = line.SampleDirection(distance + ahead + probe);
                float curvature = SignedCurvature(before, after, probe);
                // Off the line towards the inside of a corner the turn is tighter.
                curvature = Mathf.Abs(curvature) /
                            Mathf.Clamp(1f - curvature * _traffic.Offset, 0.5f, 1f);
                before = middle;
                middle = after;

                if (curvature <= 0.0001f)
                {
                    continue;
                }

                float brakingRoom = Mathf.Max(0f, ahead - _config.BrakingMargin);
                float turn = curvature >= _config.DriftCurvature && !_traffic.IsPassingSlowCar
                    ? driftBudget
                    : budget;
                allowedSquared = Mathf.Min(
                    allowedSquared,
                    turn / curvature + 2f * deceleration * brakingRoom);
            }

            return Mathf.Sqrt(allowedSquared);
        }

        private float MaxCurvatureAhead(IRacingLine line, float distance, float scanDistance)
        {
            float probe = Mathf.Max(1f, _config.CurvatureProbe);
            float scan = Mathf.Clamp(scanDistance, probe, probe * 16f);
            float worst = 0f;

            for (float ahead = 0f; ahead <= scan; ahead += probe)
            {
                worst = Mathf.Max(worst, Mathf.Abs(SignedCurvature(
                    line.SampleDirection(distance + ahead),
                    line.SampleDirection(distance + ahead + probe),
                    probe)));
            }

            return worst;
        }

        private static Vector3 AimPoint(IRacingLine line, float distance, float offset)
        {
            Vector3 point = line.SamplePosition(distance);
            return offset == 0f
                ? point
                : point + Vector3.Cross(Vector3.up, line.SampleDirection(distance)).normalized * offset;
        }

        /// <summary>Radians per metre over one probe; positive bends right.</summary>
        private static float SignedCurvature(Vector3 before, Vector3 after, float probe)
        {
            float angle = Mathf.Atan2(
                Vector3.Dot(Vector3.Cross(before, after), Vector3.up),
                Vector3.Dot(before, after));
            return angle / probe;
        }

        private float SteerToward(Vector3 target, AiSituation situation)
        {
            Vector3 forward = situation.Forward;
            forward.y = 0f;

            Vector3 toTarget = target - situation.Position;
            toTarget.y = 0f;

            if (forward.sqrMagnitude < 0.0001f || toTarget.sqrMagnitude < 0.0001f)
            {
                return 0f;
            }

            forward.Normalize();
            toTarget.Normalize();

            float angle = Mathf.Atan2(
                Vector3.Dot(Vector3.Cross(forward, toTarget), Vector3.up),
                Vector3.Dot(forward, toTarget)) * Mathf.Rad2Deg;

            return Mathf.Clamp(angle / Mathf.Max(1f, _config.FullLockAngle), -1f, 1f);
        }

        private void UpdateStall(float forwardSpeed, float deltaTime)
        {
            if (_reverseRemaining > 0f)
            {
                _stuckSeconds = 0f;
                return;
            }

            if (deltaTime <= 0f || Mathf.Abs(forwardSpeed) > _config.StuckSpeed)
            {
                _stuckSeconds = 0f;
                return;
            }

            _stuckSeconds += deltaTime;
            if (_stuckSeconds >= _config.StuckSeconds)
            {
                _stuckSeconds = 0f;
                _reverseRemaining = _config.ReverseSeconds;
            }
        }
    }
}
