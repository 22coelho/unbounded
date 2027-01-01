using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// Thin adapter between the pure handling model and a Rigidbody. It reads
    /// the car's motion, steps the model on the fixed clock, and applies the
    /// resulting forces and yaw acceleration at the axles.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarController : MonoBehaviour, INitroReadout, ISpeedReadout
    {
        [SerializeField] private HandlingConfig _config = HandlingConfig.Default;
        [SerializeField] private float _frontAxleOffset = 1.4f;
        [SerializeField] private float _rearAxleOffset = 1.4f;
        [SerializeField] private float _contactHeight = 0f;

        private Rigidbody _body;
        private ArcadeHandlingModel _model;
        private HandlingInput _input;

        public HandlingConfig Config
        {
            get => _config;
            set
            {
                _config = value;
                _model = new ArcadeHandlingModel(_config);
            }
        }

        /// <summary>Set by a track-aware adapter; defaults to asphalt.</summary>
        public HandlingSurface Surface { get; set; } = HandlingSurface.Road;

        public HandlingInput CurrentInput => _input;

        /// <summary>Whether the driver is holding the brake or the handbrake, at any speed.</summary>
        public bool IsBraking => _input.Brake > 0.001f || _input.Handbrake;

        public HandlingForces LastForces { get; private set; }

        public float NitroCharge => _model?.NitroCharge ?? 0f;

        public bool IsBoosting => _model != null && _model.IsNitroActive;

        public bool IsNitroLockedOut => _model != null && _model.IsNitroLockedOut;

        /// <summary>The Rigidbody's speed, in metres per second.</summary>
        public float SpeedMetresPerSecond =>
            _body != null ? _body.linearVelocity.magnitude : 0f;

        /// <summary>Angle between the car's heading and its travel, in degrees. Positive points right.</summary>
        public float SlipAngleDegrees => _model?.SlipAngleDegrees ?? 0f;

        /// <summary>Share of the grip budget turning is using at the busiest axle; at 1 none is left for braking.</summary>
        public float CorneringGripUse => _model?.CorneringGripUse ?? 0f;

        /// <summary>Whether the model reports a drift: enough slip at enough speed.</summary>
        public bool IsDrifting => _model != null && _model.IsDrifting;

        /// <summary>Whether the front axle is locked, so it is sliding rather than steering.</summary>
        public bool IsFrontLocked => _model != null && _model.IsFrontLocked;

        /// <summary>Whether the rear axle is locked, so the car is rotating rather than gripping.</summary>
        public bool IsRearLocked => _model != null && _model.IsRearLocked;

        /// <summary>Whether the rear tyres are sliding, from the start of a slide until they grip again.</summary>
        public bool IsRearSliding => _model != null && _model.IsRearSliding;

        /// <summary>Fills the Nitro tank, for a restarted Race or a car put back on its Grid slot.</summary>
        public void ResetNitro()
        {
            _model?.ResetNitro();
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _model = new ArcadeHandlingModel(_config);
        }

        public void SetInput(HandlingInput input)
        {
            _input = input;
        }

        private void FixedUpdate()
        {
            if (_body == null || _model == null)
            {
                return;
            }

            Vector3 localVelocity = transform.InverseTransformDirection(_body.linearVelocity);
            var motion = new VehicleMotion
            {
                ForwardSpeed = localVelocity.z,
                LateralSpeed = localVelocity.x,
                YawRate = _body.angularVelocity.y
            };

            HandlingForces forces = _model.Step(motion, _input, Surface, Time.fixedDeltaTime);
            LastForces = forces;

            Vector3 frontContact = transform.TransformPoint(new Vector3(0f, _contactHeight, _frontAxleOffset));
            Vector3 rearContact = transform.TransformPoint(new Vector3(0f, _contactHeight, -_rearAxleOffset));

            // The engine is at the rear, so its force enters the rear axle's
            // grip budget and is applied there. The front's brake share rides
            // in the same total; on this centreline it adds no yaw moment, and
            // pitch is frozen.
            _body.AddForceAtPosition(
                transform.forward * forces.DriveForce, rearContact, ForceMode.Force);

            _body.AddForceAtPosition(
                transform.right * forces.FrontLateralForce, frontContact, ForceMode.Force);
            _body.AddForceAtPosition(
                transform.right * forces.RearLateralForce, rearContact, ForceMode.Force);

            // The axle forces are applied where they act, so the Rigidbody makes
            // their yaw moment itself. Only the guard is added as a torque: the
            // model's YawAcceleration already includes the axle moment, so
            // applying all of it here would count that moment twice.
            _body.AddTorque(
                Vector3.up * forces.GuardYawAcceleration, ForceMode.Acceleration);
        }
    }
}
