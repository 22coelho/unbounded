namespace Unbounded.Vehicle
{
    /// <summary>
    /// Forces and angular acceleration produced by one fixed step of the
    /// handling model. The adapter applies the lateral forces at their own
    /// axles so their moments are real.
    /// </summary>
    public struct HandlingForces
    {
        /// <summary>Newtons along the car's forward axis.</summary>
        public float DriveForce;

        /// <summary>Newtons along the car's right axis at the front axle.</summary>
        public float FrontLateralForce;

        /// <summary>Newtons along the car's right axis at the rear axle.</summary>
        public float RearLateralForce;

        /// <summary>Front plus rear lateral force: what the whole body feels.</summary>
        public float LateralForce => FrontLateralForce + RearLateralForce;

        /// <summary>
        /// Radians per second squared around the car's up axis: the moment of
        /// the two axle forces plus <see cref="GuardYawAcceleration"/>.
        /// </summary>
        public float YawAcceleration;

        /// <summary>
        /// The part of <see cref="YawAcceleration"/> the axle forces do not
        /// make themselves: the slip guard's straightening torque, or the whole
        /// turn of a drift. The adapter
        /// applies only this as a torque, because applying the whole figure on
        /// top of the forces would count their moment twice.
        /// </summary>
        public float GuardYawAcceleration;

        /// <summary>Current steering angle in degrees, for wheel visuals.</summary>
        public float SteeringAngleDegrees;
    }
}
