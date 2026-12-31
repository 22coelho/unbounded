namespace Unbounded.AI
{
    /// <summary>
    /// How well an opponent drives today: a small offset to its
    /// <see cref="AiConfig.Pace"/>, drawn anew for each Race, with a smaller part
    /// that changes every Lap. It depends only on the seed, the driver and the
    /// Lap, never on anyone's place, so a seed always gives the same Race.
    /// </summary>
    public static class DriverForm
    {
        /// <summary>The most the Race's draw adds to or takes from a driver's pace.</summary>
        public const float RaceRange = 0.014f;

        /// <summary>The most one Lap differs from the driver's form that Race.</summary>
        public const float LapRange = 0.003f;

        /// <summary>The most form can move a driver's pace either way.</summary>
        public const float Range = RaceRange + LapRange;

        /// <summary>The offset to a driver's pace on a Lap, numbered from zero.</summary>
        public static float For(int seed, int driver, int lap) =>
            RaceRange * Draw(seed, driver, 0) + LapRange * Draw(seed, driver, lap + 1);

        /// <summary>A repeatable draw from -1 to 1 that differs for every set of inputs.</summary>
        private static float Draw(int seed, int driver, int part)
        {
            unchecked
            {
                uint mixed = Mix((uint)seed + 0x9E3779B9u);
                mixed = Mix(mixed ^ ((uint)driver * 0x85EBCA6Bu + 1u));
                mixed = Mix(mixed ^ ((uint)part * 0xC2B2AE35u + 1u));
                return mixed / (float)uint.MaxValue * 2f - 1f;
            }
        }

        private static uint Mix(uint value)
        {
            unchecked
            {
                value = (value ^ (value >> 16)) * 0x85EBCA6Bu;
                value = (value ^ (value >> 13)) * 0xC2B2AE35u;
                return value ^ (value >> 16);
            }
        }
    }
}
