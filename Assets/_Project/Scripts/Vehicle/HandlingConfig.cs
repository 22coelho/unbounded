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

        /// <summary>Rear-only braking force. Above <see cref="HandbrakeMinSpeed"/> it is enough to lock the rear.</summary>
        public float HandbrakeForce;

        /// <summary>Below this speed the handbrake is ignored, so a slow corner is not a spin.</summary>
        public float HandbrakeMinSpeed;

        /// <summary>Share of the front lateral grip that remains when the front locks.</summary>
        public float LockedFrontGrip;

        /// <summary>Share of the rear lateral grip that remains when the rear locks.</summary>
        public float LockedRearGrip;

        /// <summary>Seconds for a lock to take hold.</summary>
        public float LockAttackSeconds;

        /// <summary>Seconds for grip to return once the lock clears.</summary>
        public float LockReleaseSeconds;

        /// <summary>Slip angle the car is held at, in degrees.</summary>
        public float MaxSlipAngle;

        /// <summary>Degrees of slip beyond <see cref="MaxSlipAngle"/> over which grip is fully restored.</summary>
        public float SlipClampRange;

        /// <summary>Radians per second squared the guard adds to straighten the car past the clamp.</summary>
        public float SlipGuardStrength;

        /// <summary>Slip angle that counts as a drift, in degrees.</summary>
        public float DriftSlipAngle;

        /// <summary>Speed below which slip is not called a drift.</summary>
        public float DriftMinSpeed;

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
            HandbrakeForce = 15000f,
            HandbrakeMinSpeed = 10f,
            LockedFrontGrip = 0.35f,
            LockedRearGrip = 0.15f,
            LockAttackSeconds = 0.08f,
            LockReleaseSeconds = 0.18f,
            MaxSlipAngle = 55f,
            SlipClampRange = 20f,
            SlipGuardStrength = 40f,
            DriftSlipAngle = 12f,
            DriftMinSpeed = 10f,

            HighSpeedGrip = 0.65f,
            GripFadeSpeed = 60f,
            GripEngageSpeed = 0.5f,
            MaxYawAcceleration = 30f,
            BrakeToReverseSpeed = 0.5f,

            NitroForce = 14000f,
            NitroTopSpeed = 80f,
            NitroDuration = 2.5f,
            NitroRechargeSeconds = 8f,
            NitroRechargeDelay = 0.8f,
            NitroUnlockCharge = 0.25f
        };
    }
}
