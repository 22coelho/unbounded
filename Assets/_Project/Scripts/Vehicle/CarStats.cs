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

        // In the order of CarChoice.Bodies. The engine and drag follow from the
        // first two stats: change those, and CarStatsTests says what is off.
        private static readonly CarStats[] Cars =
        {
            new CarStats(0.95f, 1.25f, 1.02f, 0.80f, 0.60f, 1.10f, engine: 7811f, drag: 0.076f), // VELARCA
            new CarStats(0.88f, 0.84f, 0.95f, 1.75f, 1.80f, 1.25f, engine: 8970f, drag: 0.652f), // KAMURO
            new CarStats(0.91f, 1.12f, 1.00f, 0.80f, 0.80f, 2.00f, engine: 7822f, drag: 0.150f), // KRONWALD
            new CarStats(1.15f, 0.92f, 1.10f, 0.50f, 0.70f, 0.60f, engine: 10782f, drag: 0.729f), // NEUNER
            new CarStats(1.20f, 1.02f, 0.98f, 1.25f, 0.60f, 0.60f, engine: 10568f, drag: 0.520f), // STALLARD
            new CarStats(1.04f, 0.77f, 1.14f, 0.95f, 1.50f, 1.00f, engine: 11451f, drag: 1.296f) // PICCO
        };

        /// <summary>What the stats are called, in the order <see cref="Get"/> numbers them.</summary>
        public static IReadOnlyList<string> Names => StatNames;

        private readonly float _engineForce;
        private readonly float _dragCoefficient;

        private CarStats(float acceleration, float topSpeed, float handling, float nitroPower,
            float nitroRefill, float nitroTank, float engine, float drag)
        {
            Acceleration = acceleration;
            TopSpeed = topSpeed;
            Handling = handling;
            NitroPower = nitroPower;
            NitroRefill = nitroRefill;
            NitroTank = nitroTank;
            _engineForce = engine;
            _dragCoefficient = drag;
        }

        /// <summary>How quickly the car reaches 100 km/h.</summary>
        public float Acceleration { get; }

        /// <summary>The speed the car levels out at without Nitro.</summary>
        public float TopSpeed { get; }

        /// <summary>The tyres' sideways grip, and so the speed through a corner.</summary>
        public float Handling { get; }

        /// <summary>The push of the Nitro.</summary>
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
        /// How full to draw a stat's bar, from 0 to 1. The best of the six cars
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

            // A stronger engine needs rear tyres that can hold it, or the
            // throttle alone starts a slide, and a handbrake that still locks them.
            float drive = MathF.Max(1f, _engineForce / config.EngineForce);
            config.RearLongitudinalGrip *= drive;
            config.HandbrakeForce *= drive;
            config.EngineForce = _engineForce;
            config.DragCoefficient = _dragCoefficient;
            config.MaxSpeed *= TopSpeed;

            config.FrontLateralGrip *= Handling;
            config.RearLateralGrip *= Handling;

            // Less grip with the same steering would slide the rear on full
            // lock, so the wheels turn a little less, in the same time.
            float steering = 1f - 2f * MathF.Max(0f, 1f - Handling);
            config.MaxSteeringAngle *= steering;
            config.SteeringRate *= steering;

            config.NitroForce *= NitroPower;
            config.NitroRechargeSeconds /= NitroRefill;
            config.NitroDuration *= NitroTank;
            return config;
        }
    }
}
