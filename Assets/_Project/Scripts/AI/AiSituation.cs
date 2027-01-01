using UnityEngine;

namespace Unbounded.AI
{
    /// <summary>
    /// What one opponent can see of itself and the player at a fixed step. The
    /// scene adapter fills this from the Rigidbody and the Race, so the driver
    /// itself stays pure and testable without a scene.
    /// </summary>
    public struct AiSituation
    {
        /// <summary>World position of the car.</summary>
        public Vector3 Position;

        /// <summary>World direction the car is pointing.</summary>
        public Vector3 Forward;

        /// <summary>Metres per second along the car's forward axis.</summary>
        public float ForwardSpeed;

        /// <summary>World velocity of the car. In a drift it points away from <see cref="Forward"/>.</summary>
        public Vector3 Velocity;

        /// <summary>The way the car is drifting: 1 is right, -1 is left, and 0 is not at all.</summary>
        public int DriftDirection;

        /// <summary>How far the player is ahead of this car along the Track; negative when behind.</summary>
        public float PlayerProgressAhead;

        /// <summary>
        /// Share of the grip budget turning is using at the car's busiest axle.
        /// The follower brakes with what is left; at 1 it does not brake.
        /// </summary>
        public float CorneringGripUse;

        /// <summary>Nitro left in the car's tank, from 0 to 1.</summary>
        public float NitroCharge;

        /// <summary>Whether the car's Nitro is locked out after running dry.</summary>
        public bool NitroLockedOut;

        /// <summary>
        /// Other cars close enough to matter. The adapter owns and reuses the
        /// buffer; only the first <see cref="NearbyCarCount"/> entries are valid.
        /// </summary>
        public NearbyCar[] NearbyCars;

        /// <summary>How many entries of <see cref="NearbyCars"/> are filled.</summary>
        public int NearbyCarCount;
    }
}
