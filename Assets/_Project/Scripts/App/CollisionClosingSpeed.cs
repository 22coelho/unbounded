using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// How hard a car hit something, shared by the impact sound and the camera
    /// shake so the two always agree on what counts as a hit.
    /// </summary>
    public static class CollisionClosingSpeed
    {
        /// <summary>
        /// A collider that rises less than this above the car's underside, in
        /// metres, is driven over rather than hit, unless it stops the car. It
        /// clears a Kerb's 0.11 m lip and stays well under a Barrier or another
        /// car.
        /// </summary>
        public const float DriveOverHeight = 0.25f;

        /// <summary>
        /// Speed along the ground, in metres per second, that a low collider must
        /// take off the car in one physics step to count as a hit.
        /// </summary>
        private const float SuddenStop = 3f;

        /// <summary>A contact normal pointing up at least this much is ground under the car.</summary>
        private const float GroundNormal = 0.7f;

        /// <summary>
        /// The speed at which the car and the other collider met, in metres per
        /// second, or zero when the car only touched what it drives on. For the
        /// step in which they first touch.
        /// </summary>
        /// <remarks>
        /// Unity's relative velocity is the whole velocity difference, so a car
        /// rolling over the Road reports its forward speed as a "hit". What a
        /// contact delivers is the part along its normal: large for a Barrier
        /// met head-on, small for a graze. That alone does not silence a Kerb,
        /// whose slope a fast slide climbs at several metres per second, so a low
        /// collider is judged by the speed it takes off the car. Landings are left
        /// out with the rest of the ground, because the Track is flat and a car
        /// only leaves it by bouncing off a hit that was already reported.
        /// </remarks>
        public static float Of(Collision collision, Rigidbody car)
        {
            if (IsLow(collision, car))
            {
                return SuddenStopSpeed(collision, car);
            }

            float closingSpeed = 0f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 normal = collision.GetContact(i).normal;
                if (normal.y < GroundNormal)
                {
                    closingSpeed = Mathf.Max(closingSpeed,
                        Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)));
                }
            }

            return closingSpeed;
        }

        /// <summary>
        /// The same for every later step of a contact, where only a low collider
        /// can still be a new hit: the car is already touching the ground, or the
        /// foot of the edge, when something on it stops the car.
        /// </summary>
        public static float WhileTouching(Collision collision, Rigidbody car)
        {
            return IsLow(collision, car) ? SuddenStopSpeed(collision, car) : 0f;
        }

        private static bool IsLow(Collision collision, Rigidbody car)
        {
            return collision.collider.bounds.max.y - car.transform.position.y < DriveOverHeight;
        }

        /// <summary>
        /// The impulse along the ground as a change of speed. Rolling, climbing a
        /// Kerb and landing push the car up, so they leave almost none.
        /// </summary>
        private static float SuddenStopSpeed(Collision collision, Rigidbody car)
        {
            float speed = Vector3.ProjectOnPlane(collision.impulse, Vector3.up).magnitude / car.mass;
            return speed >= SuddenStop ? speed : 0f;
        }
    }
}
