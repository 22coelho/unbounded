using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Turns a car collision into a chase-camera impact. It maps the closing
    /// speed of the hit through the camera's own shake curve, so a kerb tap is
    /// invisible and a barrier hit is not.
    /// </summary>
    public sealed class CarImpactFeedback : MonoBehaviour
    {
        [SerializeField] private ChaseCameraFeedbackRig _rig;

        private Rigidbody _body;

        /// <summary>The closing speed of the most recent collision, in metres per second.</summary>
        public float LastClosingSpeed { get; private set; }

        /// <summary>The shake strength the most recent collision asked for.</summary>
        public float LastShake { get; private set; }

        /// <summary>Wires the rig that receives the shake when the scene is built.</summary>
        public void Configure(ChaseCameraFeedbackRig rig)
        {
            _rig = rig;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            LastClosingSpeed = CollisionClosingSpeed.Of(collision, _body);
            Shake(LastClosingSpeed);
        }

        private void OnCollisionStay(Collision collision)
        {
            float closingSpeed = CollisionClosingSpeed.WhileTouching(collision, _body);
            if (closingSpeed > 0f)
            {
                LastClosingSpeed = closingSpeed;
                Shake(closingSpeed);
            }
        }

        private void Shake(float closingSpeed)
        {
            if (_rig == null)
            {
                return;
            }

            float strength = _rig.ShakeForClosingSpeed(closingSpeed);
            if (strength <= 0f)
            {
                return;
            }

            LastShake = strength;
            _rig.AddShake(strength);
        }
    }
}
