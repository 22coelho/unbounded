using System;
using System.Collections.Generic;
using Unbounded.Core;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// What makes each car its own: six stats, each a multiple of the car that
    /// <see cref="HandlingConfig.Default"/> describes. Every stat is a quantity
    /// the car really has on the Road, such as the time to 100 km/h, so a longer
    /// bar on the car screen is always a better car at that one thing.
    /// </summary>
    public readonly struct CarStats
    {
        public const int Count = 6;

        private static readonly string[] StatNames =
        {
            "ACCELERATION", "TOP SPEED", "HANDLING", "NITRO POWER", "NITRO REFILL", "NITRO TANK"
        };

        // Nitro is compared at this speed, where its push still counts in every car.
        private const float NitroSpeed = 30f;

        // The speed at which a drift's push is made the same in every car.
        private const float DriftSpeed = 30f;

        // How steeply a drift's loss of speed falls with Handling. A few per cent of
        // grip cannot be felt at the wheel, but what a drift costs can be read off the HUD.
        private const float DriftScrubPower = 5f;

        // In the order of CarChoice.Bodies. The engine and drag follow from the
        // first two stats: change those, and CarStatsTests says what is off. The
        // strongest and the fastest cars also need their own balance, or the
        // throttle alone slides them: see the drift tests, which drive them all.
        private static readonly CarStats[] Cars =
        {
            // VELARCA
            new CarStats(0.95f, 1.28f, 0.96f, 1.20f, 0.70f, 0.95f, engine: 7750f, drag: 0.0572f,
                steering: 0.97f, yawInertia: 0.97f, rearTyre: 1.03f),
            // KAMURO
            new CarStats(0.92f, 0.88f, 0.99f, 1.45f, 1.70f, 1.10f, engine: 8721f, drag: 1.015f),
            // KRONWALD
            new CarStats(0.90f, 1.00f, 1.03f, 0.95f, 0.95f, 1.75f, engine: 8157f, drag: 0.284f),
            // NEUNER
            new CarStats(1.15f, 0.95f, 1.10f, 0.70f, 0.85f, 0.90f, engine: 10430f, drag: 0.827f),
            // STALLARD
            new CarStats(1.35f, 1.12f, 0.92f, 1.20f, 0.75f, 0.70f, engine: 11328f, drag: 0.452f,
                steering: 0.92f, yawInertia: 0.78f, rearTyre: 1.14f),
            // PICCO
            new CarStats(1.18f, 0.82f, 1.16f, 1.30f, 1.35f, 1.10f, engine: 11464f, drag: 2.207f,
                steering: 0.94f, yawInertia: 1.02f, rearTyre: 1.15f),
            // GRINDLE
            new CarStats(1.28f, 0.94f, 0.94f, 1.40f, 0.80f, 1.60f, engine: 11587f, drag: 1.064f),
            // ORVANNE
            new CarStats(0.85f, 1.20f, 1.08f, 0.80f, 0.90f, 0.80f, engine: 7147f, drag: 0.048f),
            // ASHCOMBE
            new CarStats(1.02f, 1.14f, 0.97f, 0.85f, 1.15f, 1.50f, engine: 8635f, drag: 0.202f),
            // ISVIND
            new CarStats(1.45f, 0.98f, 1.07f, 0.65f, 1.75f, 0.75f, engine: 12868f, drag: 0.938f)
        };

        /// <summary>What the stats are called, in the order <see cref="Get"/> numbers them.</summary>
        public static IReadOnlyList<string> Names => StatNames;

        private readonly float _engineForce;
        private readonly float _dragCoefficient;
        private readonly float _steering;
        private readonly float _yawInertia;
        private readonly float _rearTyre;

        private CarStats(float acceleration, float topSpeed, float handling, float nitroPower,
            float nitroRefill, float nitroTank, float engine, float drag,
            float steering = 1f, float yawInertia = 1f, float rearTyre = 1f)
        {
            Acceleration = acceleration;
            TopSpeed = topSpeed;
            Handling = handling;
            NitroPower = nitroPower;
            NitroRefill = nitroRefill;
            NitroTank = nitroTank;
            _engineForce = engine;
            _dragCoefficient = drag;
            _steering = steering;
            _yawInertia = yawInertia;
            _rearTyre = rearTyre;
        }

        /// <summary>How quickly the car reaches 100 km/h.</summary>
        public float Acceleration { get; }

        /// <summary>The speed the car levels out at without Nitro.</summary>
        public float TopSpeed { get; }

        /// <summary>The tyres' sideways grip and how tightly a drift turns, and so the speed through a corner.</summary>
        public float Handling { get; }

        /// <summary>The push of the Nitro at 108 km/h.</summary>
        public float NitroPower { get; }

        /// <summary>How quickly an empty tank is full again.</summary>
        public float NitroRefill { get; }

        /// <summary>How long a full tank lasts.</summary>
        public float NitroTank { get; }

        public static CarStats For(CarChoice choice) => Cars[choice.Body];

        public float Get(int stat)
        {
            switch (stat)
            {
                case 0: return Acceleration;
                case 1: return TopSpeed;
                case 2: return Handling;
                case 3: return NitroPower;
                case 4: return NitroRefill;
                case 5: return NitroTank;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        /// <summary>
        /// How full to draw a stat's bar, from 0 to 1. The best of all the cars
        /// fills it and the worst still shows some, because a few per cent of
        /// grip or speed decides a Race but would not be seen on a bar from zero.
        /// </summary>
        public float Bar(int stat)
        {
            const float shortest = 0.15f;
            float worst = float.MaxValue;
            float best = float.MinValue;
            foreach (CarStats car in Cars)
            {
                worst = MathF.Min(worst, car.Get(stat));
                best = MathF.Max(best, car.Get(stat));
            }

            return shortest + (1f - shortest) * (Get(stat) - worst) / (best - worst);
        }

        /// <summary>The tuning that gives the car these stats.</summary>
        public HandlingConfig ToHandling()
        {
            HandlingConfig config = HandlingConfig.Default;
            config.EngineForce = _engineForce;
            config.DragCoefficient = _dragCoefficient;

            // The engine of a fast car has to reach past its top speed. A slow
            // car keeps the usual engine, and more drag holds it back.
            config.MaxSpeed *= MathF.Max(1f, TopSpeed);

            config.FrontLateralGrip *= Handling;
            config.RearLateralGrip *= Handling;
            config.DriftTurnForce *= Handling;

            // In a drift Handling alone decides how much speed is lost, or a strong
            // engine would hide it. The same push and air for every car, then, and
            // tyres that scrub off far more the worse the car handles.
            config.DriftEngineForce *= Authority(HandlingConfig.Default) / Authority(config);
            config.DriftScrub *= MathF.Pow(Handling, -DriftScrubPower);
            config.MaxSteeringAngle *= _steering;
            config.SteeringRate *= _steering;
            config.YawInertia *= _yawInertia;

            config.RearLongitudinalGrip *= _rearTyre;

            // Nitro fades towards a speed of its own. That rises and falls with
            // the top speed, or the boost would hide which car is the fastest.
            float usualPush = config.NitroForce * (1f - NitroSpeed / config.NitroTopSpeed);
            config.NitroTopSpeed *= TopSpeed * TopSpeed;
            config.NitroForce = NitroPower * usualPush / (1f - NitroSpeed / config.NitroTopSpeed);
            config.NitroRechargeSeconds /= NitroRefill;
            config.NitroDriftSeconds /= NitroRefill;
            config.NitroDuration *= NitroTank;
            return config;
        }

        /// <summary>The share of its engine a car still has at a usual drifting speed.</summary>
        private static float Authority(HandlingConfig config) => 1f - DriftSpeed / config.MaxSpeed;
    }
}
