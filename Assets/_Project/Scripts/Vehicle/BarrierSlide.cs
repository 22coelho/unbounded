using System;

namespace Unbounded.Vehicle
{
    /// <summary>
    /// What a Barrier leaves of a car's speed. It rubs: a hit costs speed along
    /// the wall in proportion to how hard the car ran into it, so a light scrape
    /// slides along with a small loss and a head-on hit stops the car. Pure, so
    /// it can be tested without physics.
    /// </summary>
    public static class BarrierSlide
    {
        /// <summary>Speed along the wall lost for each metre per second into it.</summary>
        public const float Friction = 0.25f;

        /// <summary>
        /// Speed along the wall the physics may take in one step before it counts
        /// as having caught on a seam, where two stretches of wall meet.
        /// </summary>
        private const float Caught = 1f;

        /// <summary>How fast the nose turns to run along the wall, per second, and the most it may.</summary>
        private const float AlignRate = 6f;
        private const float FastestAlign = 2.5f;

        /// <summary>Whether the car slides along the wall, rather than running into it.</summary>
        public static bool IsScrape(float along, float into) =>
            into >= -0.5f && Math.Abs(along) > Math.Max(0.5f, into);

        /// <summary>
        /// The speed along the wall after a step of touching it, from the speeds
        /// along and into it before the step, and the one the physics left.
        /// </summary>
        public static float SpeedAfter(float along, float into, float left)
        {
            float way = along < 0f ? -1f : 1f;
            float kept = left * way < along * way - Caught ? along * way : left * way;
            return way * Math.Max(0f, kept - Friction * Math.Max(0f, into));
        }

        /// <summary>
        /// The turn, in radians per second, for a car whose nose is off the wall's
        /// direction by some angle in radians. A nose that points at the wall is
        /// brought round to run along it; one that points away is only kept from
        /// being spun by the knock.
        /// </summary>
        public static float YawRate(float angleToWall, bool pointsAtWall, float yawRate)
        {
            float wanted = pointsAtWall ? angleToWall * AlignRate : yawRate;
            return Math.Max(-FastestAlign, Math.Min(FastestAlign, wanted));
        }
    }
}
