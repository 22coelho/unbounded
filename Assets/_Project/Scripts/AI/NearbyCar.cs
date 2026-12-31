using UnityEngine;

namespace Unbounded.AI
{
    /// <summary>
    /// Another car on the Track as an opponent sees it. The scene adapter fills
    /// a reused buffer with these, so the driver stays pure.
    /// </summary>
    public struct NearbyCar
    {
        /// <summary>World position of the car.</summary>
        public Vector3 Position;

        /// <summary>World velocity of the car, in metres per second.</summary>
        public Vector3 Velocity;
    }
}
