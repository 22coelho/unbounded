using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Capture-only. The autopilot drives the racing line and, by design, never
    /// pulls the handbrake, so a verification clip of it would never show the
    /// handling model's headline behaviour. This takes the player's car over
    /// for the hairpin approach, pulls the handbrake at the entry, lets the
    /// autopilot counter-steer out of the slide, then hands the car back. The
    /// clip therefore shows the car rotating and the chase camera leaning into
    /// the slide. A normal player never has this component: it is added by
    /// <see cref="AutomationMode"/> only for <c>-captureClip</c>.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class CaptureDriftDirector : MonoBehaviour
    {
        /// <summary>Metres along the Track where the takeover begins.</summary>
        private const float TakeoverDistance = 950f;

        /// <summary>Metres along the Track where the handbrake is pulled.</summary>
        private const float PullDistance = 998f;

        /// <summary>Metres along the Track where the hairpin ends and the car is handed back.</summary>
        private const float ReleaseDistance = 1080f;

        /// <summary>Long enough to break the rear loose, short enough to catch.</summary>
        private const float PullSeconds = 0.32f;

        private const float PullSteer = 1f;
        private const float ApproachSpeed = 17f;
        private const float EntryInset = 4.4f;
        private const float RecoverSeconds = 1.6f;

        private enum Phase
        {
            Waiting,
            Approach,
            Pull,
            Recover,
            Done
        }

        private TrackRoot _track;
        private CarController _car;
        private Rigidbody _body;
        private Phase _phase;
        private float _pull;
        private float _turnSign = 1f;
        private float _holdSpeed;
        private float _recover;
        private float _logTimer;

        public void Configure(TrackRoot track, CarController car)
        {
            _track = track;
            _car = car;
            _body = car != null ? car.GetComponent<Rigidbody>() : null;
        }

        private void FixedUpdate()
        {
            if (_phase == Phase.Done || _track == null || _track.Path == null ||
                _car == null || _body == null)
            {
                return;
            }

            TrackPath path = _track.Path;
            TrackProjection projection = _track.Project(_body.position);
            float distance = projection.Distance;
            float speed = _body.linearVelocity.magnitude;

            if (_phase == Phase.Waiting)
            {
                if (distance < TakeoverDistance || speed < 8f)
                {
                    return;
                }

                _phase = Phase.Approach;
                Debug.Log("[capture] Taking the car over at " + distance.ToString("0") +
                          "m, " + speed.ToString("0.0") + " m/s.");
            }

            if (_phase == Phase.Approach)
            {
                if (distance >= PullDistance)
                {
                    _phase = Phase.Pull;
                    _pull = 0f;
                    _turnSign = SignedCurvature(path, distance + 8f) >= 0f ? 1f : -1f;
                    Debug.Log("[capture] Handbrake pull at " + distance.ToString("0") +
                              "m, " + speed.ToString("0.0") + " m/s, lateral " +
                              projection.LateralOffset.ToString("0.0") + " m.");
                }
                else
                {
                    DriveApproach(path, projection, speed);
                    return;
                }
            }

            if (_phase == Phase.Pull)
            {
                _pull += Time.fixedDeltaTime;
                _car.SetInput(new HandlingInput
                {
                    Steer = _turnSign * PullSteer,
                    Throttle = 0.3f,
                    Handbrake = true
                });

                if (_pull >= PullSeconds)
                {
                    _phase = Phase.Recover;
                    _recover = 0f;
                    _holdSpeed = Mathf.Clamp(speed + 2f, 13f, 17f);
                    _logTimer = 0f;
                    Debug.Log("[capture] Slide at " + speed.ToString("0.0") +
                              " m/s, slip " + _car.SlipAngleDegrees.ToString("0") +
                              " degrees; catching it through the hairpin.");
                }

                return;
            }

            if (_phase == Phase.Recover)
            {
                _recover += Time.fixedDeltaTime;
                if (distance >= ReleaseDistance || _recover >= RecoverSeconds)
                {
                    _phase = Phase.Done;
                    Debug.Log("[capture] Handing the car back at " + distance.ToString("0") +
                              "m, " + speed.ToString("0.0") + " m/s, slip " +
                              _car.SlipAngleDegrees.ToString("0") + " degrees, lateral " +
                              projection.LateralOffset.ToString("0.0") + " m.");
                    return;
                }

                // Let the autopilot do what a driver does after the pull:
                // counter-steer toward the line. Keep the throttle in so the
                // slide does not become a spin, and log the slip so the clip
                // can be checked against the model.
                HandlingInput input = _car.CurrentInput;
                input.Throttle = Mathf.Clamp((_holdSpeed - speed) / 3f, 0.2f, 1f);
                input.Brake = Mathf.Clamp01((speed - _holdSpeed) / 5f);
                input.Handbrake = false;
                _car.SetInput(input);

                _logTimer += Time.fixedDeltaTime;
                if (_logTimer >= 0.15f)
                {
                    _logTimer = 0f;
                    Debug.Log("[capture] drift: " + speed.ToString("0.0") + " m/s, slip " +
                              _car.SlipAngleDegrees.ToString("0") + ", steer " +
                              input.Steer.ToString("0.00") + ", locked " +
                              (_car.IsRearLocked ? "rear" : "no"));
                }
            }
        }

        /// <summary>
        /// Builds the entry speed the drift needs. The autopilot brakes for the
        /// hairpin far earlier than a drifting car has to, so the director
        /// follows the Track itself and asks for <see cref="ApproachSpeed"/>.
        /// It also edges onto the inside of the corner, because a handbrake
        /// pull from the Centreline slides the car out onto the Grass.
        /// </summary>
        private void DriveApproach(TrackPath path, TrackProjection projection, float speed)
        {
            float distance = projection.Distance;
            float lookahead = Mathf.Clamp(speed * 0.55f, 8f, 24f);
            float turnSign = SignedCurvature(path, distance + 16f) >= 0f ? 1f : -1f;
            _turnSign = turnSign;

            float inset = Mathf.Min(EntryInset, _track.Shape.HalfWidth - 1.6f);
            Vector3 target = path.SamplePosition(distance + lookahead) +
                             path.SampleRight(distance + lookahead) * turnSign * inset;
            Vector3 toTarget = target - _body.position;
            toTarget.y = 0f;
            float desired = Heading(toTarget);
            float heading = Heading(_body.rotation * Vector3.forward);

            _car.SetInput(new HandlingInput
            {
                Steer = Mathf.Clamp(Wrap(desired - heading) / 0.35f, -1f, 1f),
                Throttle = Mathf.Clamp01((ApproachSpeed - speed) / 4f),
                Brake = Mathf.Clamp01((speed - ApproachSpeed) / 6f)
            });
        }

        private static float Heading(Vector3 direction)
        {
            return Mathf.Atan2(direction.x, direction.z);
        }

        /// <summary>Signed curvature over a 12-metre window; positive turns right.</summary>
        private static float SignedCurvature(TrackPath path, float distance)
        {
            Vector3 before = path.SampleDirection(distance - 6f);
            Vector3 after = path.SampleDirection(distance + 6f);
            return Mathf.Atan2(Vector3.Dot(Vector3.Cross(before, after), Vector3.up),
                Vector3.Dot(before, after)) / 12f;
        }

        private static float Wrap(float angle)
        {
            while (angle > Mathf.PI)
            {
                angle -= Mathf.PI * 2f;
            }

            while (angle < -Mathf.PI)
            {
                angle += Mathf.PI * 2f;
            }

            return angle;
        }
    }
}
