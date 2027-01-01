using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Brings one car to rest on the Road after the finish. It keeps to the side
    /// of the Road the car finished on, so a field that finishes together does
    /// not converge on one line, and leaves the driving itself to the pure
    /// <see cref="ControlledStop"/>.
    /// </summary>
    public sealed class FinishStop
    {
        /// <summary>How close to the edge of the Road the car may settle, in metres.</summary>
        private const float EdgeMargin = 2.2f;

        private const float MinLookahead = 8f;
        private const float LookaheadSeconds = 0.45f;

        private float? _lateral;

        /// <summary>Forgets the side of the Road, ready for the next finish.</summary>
        public void Reset()
        {
            _lateral = null;
        }

        /// <summary>The input for this fixed step.</summary>
        public HandlingInput Step(TrackRoot track, CarController car, Rigidbody body, float deltaTime)
        {
            if (track == null || track.Path == null || car == null || body == null)
            {
                return default;
            }

            TrackProjection at = track.Project(body.position);
            float widest = Mathf.Max(0f, track.Shape.HalfWidth - EdgeMargin);
            _lateral ??= Mathf.Clamp(at.LateralOffset, -widest, widest);

            Quaternion toCar = Quaternion.Inverse(body.rotation);
            Vector3 velocity = toCar * body.linearVelocity;
            float lookahead = Mathf.Max(MinLookahead, Mathf.Abs(velocity.z) * LookaheadSeconds);
            Vector3 target = toCar *
                (track.SamplePose(at.Distance + lookahead, _lateral.Value).position - body.position);

            return ControlledStop.Step(
                new VehicleMotion
                {
                    ForwardSpeed = velocity.z,
                    LateralSpeed = velocity.x,
                    YawRate = body.angularVelocity.y
                },
                car.LastForces.SteeringAngleDegrees,
                target.z,
                target.x,
                car.Surface,
                car.Config,
                deltaTime);
        }
    }
}
