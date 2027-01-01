using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Lets a car slide along a Barrier it touches, by <see cref="BarrierSlide"/>.
    /// The wall's direction comes from the Track, not from the contact: the wall
    /// is many short stretches, and a car that touched the seam between two of
    /// them would stop dead. A hit on another car is left to the physics.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BarrierScrape : MonoBehaviour
    {
        /// <summary>How far inside the Barrier's face a contact may be and still be one with it.</summary>
        private const float FaceTolerance = 0.3f;

        [SerializeField] private TrackRoot _track;

        private Rigidbody _body;
        private Vector3 _before;
        private bool _hasBefore;
        private bool _touchesBarrier;
        private bool _touchesCar;

        public void Configure(TrackRoot track)
        {
            _track = track;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
        }

        private void OnDisable()
        {
            _hasBefore = false;
        }

        private void FixedUpdate()
        {
            // The last physics step has run, so this is where its contacts are known.
            if (_hasBefore && _touchesBarrier && !_touchesCar && !_body.isKinematic)
            {
                Slide();
            }

            _touchesBarrier = false;
            _touchesCar = false;
            _before = _body.linearVelocity;
            _hasBefore = true;
        }

        private void OnCollisionEnter(Collision collision) => Note(collision);

        private void OnCollisionStay(Collision collision) => Note(collision);

        private void Note(Collision collision)
        {
            if (collision.rigidbody != null)
            {
                _touchesCar = true;
                return;
            }

            if (_track == null || _track.Path == null)
            {
                return;
            }

            float face = _track.Shape.BarrierOffset - FaceTolerance;
            for (int i = 0; i < collision.contactCount && !_touchesBarrier; i++)
            {
                ContactPoint contact = collision.GetContact(i);

                // The ground beside the wall is as far out as its face, and is not the wall.
                _touchesBarrier = contact.normal.y < 0.5f &&
                    Mathf.Abs(_track.Project(contact.point).LateralOffset) > face;
            }
        }

        private void Slide()
        {
            TrackProjection at = _track.Project(_body.position);
            Quaternion direction = _track.SamplePose(at.Distance).rotation;
            Vector3 wall = direction * Vector3.forward;
            Vector3 outward = direction * Vector3.right * Mathf.Sign(at.LateralOffset);

            float along = Vector3.Dot(_before, wall);
            float into = Vector3.Dot(_before, outward);
            if (!BarrierSlide.IsScrape(along, into))
            {
                return;
            }

            Vector3 left = _body.linearVelocity;
            _body.linearVelocity =
                wall * BarrierSlide.SpeedAfter(along, into, Vector3.Dot(left, wall)) +
                outward * Mathf.Min(0f, Vector3.Dot(left, outward)) +
                Vector3.up * left.y;

            Vector3 nose = _body.rotation * Vector3.forward;
            Vector3 travel = along < 0f ? -wall : wall;
            if (Vector3.Dot(nose, travel) <= 0f)
            {
                return;
            }

            Vector3 spin = _body.angularVelocity;
            spin.y = BarrierSlide.YawRate(
                Vector3.SignedAngle(nose, travel, Vector3.up) * Mathf.Deg2Rad,
                Vector3.Dot(nose, outward) > 0f,
                spin.y);
            _body.angularVelocity = spin;
        }
    }
}
