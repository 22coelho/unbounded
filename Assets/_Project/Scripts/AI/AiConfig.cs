using System;

namespace Unbounded.AI
{
    /// <summary>
    /// Tuning for one opponent. Speeds are metres per second and angles are
    /// degrees. <see cref="Pace"/> is the only value the field varies, with the
    /// driver's <see cref="DriverForm"/> on top, so the opponents drive the same
    /// line with small differences in commitment.
    /// </summary>
    [Serializable]
    public struct AiConfig
    {
        /// <summary>The car's own top speed, so the AI never asks for more than it has.</summary>
        public float TopSpeed;

        /// <summary>Fraction of <see cref="TopSpeed"/> the driver commits to; also scales cornering.</summary>
        public float Pace;

        /// <summary>Metres of line sampled ahead at a standstill.</summary>
        public float LookaheadBase;

        /// <summary>Extra metres of lookahead per metre per second of speed.</summary>
        public float LookaheadPerSpeed;

        /// <summary>The heading error that counts as full lock.</summary>
        public float FullLockAngle;

        /// <summary>Cornering acceleration the driver budgets for, below what the car can hold.</summary>
        public float LateralAccelerationBudget;

        /// <summary>
        /// The most pace that still raises the speed of a corner taken on grip. The
        /// tyres hold no more than this asks, so beyond it the car would only run wide.
        /// </summary>
        public float MostGripPace;

        /// <summary>Sideways acceleration the car makes in a drift held on full steering.</summary>
        public float DriftAcceleration;

        /// <summary>Share of that turn left while the steering is let go.</summary>
        public float DriftWideShare;

        /// <summary>Share of the drift's turn that the driver plans its corners with.</summary>
        public float DriftBudgetShare;

        /// <summary>Bend, in radians per metre, from which the driver drifts through a corner.</summary>
        public float DriftCurvature;

        /// <summary>
        /// Deceleration the driver plans its braking points with, in metres per
        /// second squared. Kept below what the brakes can do in a straight line,
        /// because the driver lifts off as soon as the car steers or slips.
        /// </summary>
        public float BrakingDeceleration;

        /// <summary>Metres before a corner by which the car should already be at its speed.</summary>
        public float BrakingMargin;

        /// <summary>
        /// Share of the grip left over from turning that the driver will spend
        /// on the brakes. The rest is its margin against a lockup.
        /// </summary>
        public float BrakeGripShare;

        /// <summary>
        /// Brake demand below which the driver releases the pedal entirely. A
        /// light brake on an axle already at its grip limit still locks it.
        /// </summary>
        public float BrakeMinimum;

        /// <summary>Spacing of the curvature probes, in metres.</summary>
        public float CurvatureProbe;

        /// <summary>The slowest a corner is ever taken, so a tight hairpin is not a stop.</summary>
        public float MinCornerSpeed;

        /// <summary>
        /// Seconds before reaching a slower car at which the driver starts to
        /// move over. Zero leaves it reacting only to cars alongside.
        /// </summary>
        public float TrafficSeconds;

        /// <summary>Metres between car centres the driver leaves when it goes round another car.</summary>
        public float PassClearance;

        /// <summary>How far ahead the player has to be before catch-up applies, in metres.</summary>
        public float CatchUpGap;

        /// <summary>Metres over which catch-up ramps from nothing to its full boost.</summary>
        public float CatchUpRange;

        /// <summary>The most catch-up adds to <see cref="Pace"/>.</summary>
        public float CatchUpBoost;

        /// <summary>Curvature below which the line ahead counts as a straight, in radians per metre.</summary>
        public float NitroStraightCurvature;

        /// <summary>Metres of line checked when deciding whether the car is on a straight.</summary>
        public float NitroStraightLookahead;

        /// <summary>Speed below which the driver saves Nitro rather than waste it off the line.</summary>
        public float NitroMinSpeed;

        /// <summary>Charge the tank must hold before the driver will spend it.</summary>
        public float NitroMinCharge;

        /// <summary>Speed the driver treats as the car's ceiling while boosting.</summary>
        public float NitroTopSpeed;

        /// <summary>Speed below which the car counts as stuck, in metres per second.</summary>
        public float StuckSpeed;

        /// <summary>Seconds crawling before the driver reverses out.</summary>
        public float StuckSeconds;

        /// <summary>Seconds of reverse before trying forwards again.</summary>
        public float ReverseSeconds;

        public static AiConfig Default => new AiConfig
        {
            TopSpeed = 60f,
            Pace = 0.97f,
            LookaheadBase = 5f,
            LookaheadPerSpeed = 0.25f,
            FullLockAngle = 28f,
            LateralAccelerationBudget = 10.5f,
            MostGripPace = 1.1f,
            DriftAcceleration = 24f,
            DriftWideShare = 0.3f,
            DriftBudgetShare = 0.95f,
            DriftCurvature = 0.0155f,
            BrakingDeceleration = 8f,
            BrakingMargin = 2f,
            BrakeGripShare = 0.7f,
            BrakeMinimum = 0.08f,
            CurvatureProbe = 8f,
            MinCornerSpeed = 8f,
            TrafficSeconds = 2.5f,
            PassClearance = 3.4f,
            CatchUpGap = 10f,
            CatchUpRange = 75f,
            CatchUpBoost = 0.03f,
            NitroStraightCurvature = 0.008f,
            NitroStraightLookahead = 15f,
            NitroMinSpeed = 25f,
            NitroMinCharge = 0.1f,
            NitroTopSpeed = 74f,
            StuckSpeed = 1.5f,
            StuckSeconds = 1.5f,
            ReverseSeconds = 1.2f
        };
    }
}
