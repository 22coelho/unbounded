using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Turns a car collision into a chase-camera impact. It reads the closing
    /// speed Unity reports for the contact and maps it through the camera's own
    /// shake curve, so a kerb tap is invisible and a barrier hit is not.
    /// </summary>
    public sealed class CarImpactFeedback : MonoBehaviour
    {
        [SerializeField] private ChaseCameraFeedbackRig _rig;

        /// <summary>The closing speed of the most recent collision, in metres per second.</summary>
        public float LastClosingSpeed { get; private set; }

        /// <summary>The shake strength the most recent collision asked for.</summary>
        public float LastShake { get; private set; }

        /// <summary>Wires the rig that receives the shake when the scene is built.</summary>
        public void Configure(ChaseCameraFeedbackRig rig)
        {
            _rig = rig;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_rig == null)
            {
                return;
            }

            // Unity's relative velocity is the whole velocity difference, so a
            // car merely rolling over the Road reports its forward speed as a
            // "hit". What a contact actually delivers is the closing speed
            // along the contact normal: near zero for a floor under the wheels,
            // large for a Barrier met head-on.
            float closingSpeed = 0f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                float into = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
                if (into > closingSpeed)
                {
                    closingSpeed = into;
                }
            }

            LastClosingSpeed = closingSpeed;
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
