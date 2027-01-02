using System;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// Tuning for the arcade handling model. Speeds are metres per second,
    /// forces are newtons, and angles are degrees unless stated otherwise.
    /// </summary>
    [Serializable]
    public struct HandlingConfig
    {
        public float MaxSpeed;
        public float MaxReverseSpeed;
        public float EngineForce;
        public float ReverseForce;
        public float BrakeForce;
        public float RollingResistance;
        public float DragCoefficient;

        public float MaxSteeringAngle;
        public float SteeringRate;
        public float WheelBase;
        public float FrontAxleDistance;
        public float RearAxleDistance;

        /// <summary>Newtons of lateral grip the front axle can spend, before surfaces and speed.</summary>
        public float FrontLateralGrip;

        /// <summary>Newtons of lateral grip the rear axle can spend, before surfaces and speed.</summary>
        public float RearLateralGrip;

        /// <summary>Newtons of longitudinal grip at the front axle, spent by braking.</summary>
        public float FrontLongitudinalGrip;

        /// <summary>Newtons of longitudinal grip at the rear axle, shared by drive and brake.</summary>
        public float RearLongitudinalGrip;

        /// <summary>Newtons per radian at the front axle. Steering enters the front slip angle.</summary>
        public float FrontCorneringStiffness;

        /// <summary>Newtons per radian at the rear axle.</summary>
        public float RearCorneringStiffness;

        /// <summary>Kilogram metres squared about the car's up axis.</summary>
        public float YawInertia;

        /// <summary>Share of brake force sent to the front axle, 0 to 1.</summary>
        public float BrakeBias;

        /// <summary>Braking force of the handbrake with the wheels straight. Turned, it asks for a drift.</summary>
        public float HandbrakeForce;

        /// <summary>Slip angle beyond which the car is straightened, in degrees. It never spins past this for long.</summary>
        public float MaxSlipAngle;

        /// <summary>Degrees of slip beyond <see cref="MaxSlipAngle"/> over which grip is fully restored.</summary>
        public float SlipClampRange;

        /// <summary>Radians per second squared the guard adds to straighten the car past the clamp.</summary>
        public float SlipGuardStrength;

        /// <summary>Kilograms. The same as the scene's Rigidbody, for the turn a drift's force makes.</summary>
        public float Mass;

        /// <summary>Slip angle from which the tyres are sliding, in degrees.</summary>
        public float DriftSlipAngle;

        /// <summary>Speed below which no drift starts.</summary>
        public float DriftMinSpeed;

        /// <summary>Speed below which a drift ends by itself.</summary>
        public float DriftEndSpeed;

        /// <summary>Angle between the nose and the travel in a drift held on full steering, in degrees.</summary>
        public float DriftAngle;

        /// <summary>The same while the steering is let go for a moment.</summary>
        public float DriftWideAngle;

        /// <summary>The same with the brake held. The most a drift ever asks for.</summary>
        public float DriftTightAngle;

        /// <summary>Newtons that turn the car's travel in a drift held on full steering.</summary>
        public float DriftTurnForce;

        /// <summary>Share of that force while the steering is let go, so the drift runs wider.</summary>
        public float DriftWideShare;

        /// <summary>Multiple of that force with the brake held, so the drift tightens.</summary>
        public float DriftTightShare;

        /// <summary>The fastest a drift turns the travel, in radians per second, so a slow one is not a pirouette.</summary>
        public float DriftMaxTurnRate;

        /// <summary>Newtons the sliding tyres take off the speed for each newton that turns the car.</summary>
        public float DriftScrub;

        /// <summary>Newtons of engine that still push the car along in a drift, at a standstill.</summary>
        public float DriftEngineForce;

        /// <summary>
        /// Air resistance in a drift. Apart from <see cref="DragCoefficient"/>, or
        /// the cars with the lowest top speeds would lose the most in every drift.
        /// </summary>
        public float DriftDragCoefficient;

        /// <summary>Extra newtons of braking with the brake held in a drift.</summary>
        public float DriftBrakeForce;

        /// <summary>Seconds the steering may be let go before the drift ends.</summary>
        public float DriftReleaseSeconds;

        /// <summary>Share of the lateral grip that remains at <see cref="GripFadeSpeed"/>.</summary>
        public float HighSpeedGrip;

        /// <summary>Speed at which grip stops falling. Apart from the top speed, so a fast car keeps its grip.</summary>
        public float GripFadeSpeed;

        public float GripEngageSpeed;
        public float MaxYawAcceleration;
        public float BrakeToReverseSpeed;

        public float NitroForce;
        public float NitroTopSpeed;
        public float NitroDuration;
        public float NitroRechargeSeconds;

        /// <summary>Seconds of drifting that fill an empty tank.</summary>
        public float NitroDriftSeconds;

        public float NitroRechargeDelay;
        public float NitroUnlockCharge;

        public static HandlingConfig Default => new HandlingConfig
        {
            MaxSpeed = 60f,
            MaxReverseSpeed = 14f,
            EngineForce = 9000f,
            ReverseForce = 5000f,
            BrakeForce = 16000f,
            RollingResistance = 180f,
            DragCoefficient = 0.38f,

            MaxSteeringAngle = 32f,
            SteeringRate = 240f,
            WheelBase = 2.8f,
            FrontAxleDistance = 1.4f,
            RearAxleDistance = 1.4f,

            FrontLateralGrip = 8500f,
            RearLateralGrip = 9500f,
            FrontLongitudinalGrip = 11000f,
            RearLongitudinalGrip = 15000f,
            FrontCorneringStiffness = 130000f,
            RearCorneringStiffness = 150000f,
            YawInertia = 2000f,
            BrakeBias = 0.40f,
            HandbrakeForce = 6000f,
            MaxSlipAngle = 20f,
            SlipClampRange = 12f,
            SlipGuardStrength = 40f,
            Mass = 1200f,
            DriftSlipAngle = 12f,
            DriftMinSpeed = 10f,
            DriftEndSpeed = 7f,
            DriftAngle = 27f,
            DriftWideAngle = 15f,
            DriftTightAngle = 34f,
            DriftTurnForce = 29000f,
            DriftWideShare = 0.3f,
            DriftTightShare = 1.25f,
            DriftMaxTurnRate = 1.35f,
            DriftScrub = 0.1f,
            DriftEngineForce = 4500f,
            DriftDragCoefficient = 0.38f,
            DriftBrakeForce = 8000f,
            DriftReleaseSeconds = 0.25f,

            HighSpeedGrip = 0.65f,
            GripFadeSpeed = 60f,
            GripEngageSpeed = 0.5f,
            MaxYawAcceleration = 30f,
            BrakeToReverseSpeed = 0.5f,

            NitroForce = 14000f,
            NitroTopSpeed = 80f,
            NitroDuration = 2.5f,
            NitroRechargeSeconds = 16f,
            NitroDriftSeconds = 3.5f,
            NitroRechargeDelay = 0.8f,
            NitroUnlockCharge = 0.25f
        };
    }
}
