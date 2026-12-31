namespace Unbounded.Vehicle
{
    /// <summary>
    /// Normalised driver input. The handbrake is a rear-only brake that forces
    /// a rear lock above walking pace.
    /// </summary>
    public struct HandlingInput
    {
        /// <summary>0 to 1.</summary>
        public float Throttle;

        /// <summary>0 to 1. Held at a standstill, this becomes reverse.</summary>
        public float Brake;

        /// <summary>-1 (left) to 1 (right).</summary>
        public float Steer;

        /// <summary>
        /// How fast the wheels turn, as a multiple of the car's steering rate.
        /// Zero, the unset value, means one.
        /// </summary>
        public float SteeringRateScale;

        /// <summary>Whether Nitro is being asked for. Ignored when the tank is empty or locked out.</summary>
        public bool Nitro;

        /// <summary>Whether the handbrake is being held. Ignored below the handbrake's minimum speed.</summary>
        public bool Handbrake;
    }
}
