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
        /// metres, is driven over rather than hit. It clears a Kerb's 0.11 m lip
        /// and stays well under a Barrier or another car.
        /// </summary>
        public const float DriveOverHeight = 0.25f;

        /// <summary>A contact normal pointing up at least this much is ground under the car.</summary>
        private const float GroundNormal = 0.7f;

        /// <summary>
        /// The speed at which the car and the other collider met, in metres per
        /// second, or zero when the car only touched what it drives on.
        /// </summary>
        /// <remarks>
        /// Unity's relative velocity is the whole velocity difference, so a car
        /// rolling over the Road reports its forward speed as a "hit". What a
        /// contact delivers is the part along its normal: large for a Barrier
        /// met head-on, small for a graze. That alone does not silence a Kerb: a
        /// fast slide climbs its slope at several metres per second, and its lip
        /// can catch the car side-on. Landings are left out with the rest of the
        /// ground, because the Track is flat and a car only leaves it by
        /// bouncing off a hit that was already reported.
        /// </remarks>
        public static float Of(Collision collision, Transform car)
        {
            if (collision.collider.bounds.max.y - car.position.y < DriveOverHeight)
            {
                return 0f;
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
    }
}
