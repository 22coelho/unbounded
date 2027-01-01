using Unbounded.AI;
using Unbounded.Core;
using Unbounded.Vehicle;

namespace Unbounded.App
{
    /// <summary>
    /// The starting Grid. The player takes the back of the Grid and the
    /// opponents line up two abreast ahead, so the Race opens with the whole
    /// field in view and a chase rather than a clear road.
    /// </summary>
    public static class RaceGrid
    {
        /// <summary>How many AI opponents make a full field.</summary>
        public const int OpponentCount = 5;

        // Invented, one for each Grid slot and so for each livery.
        private static readonly string[] OpponentNames = { "Rook", "Juno", "Sable", "Orin", "Vesper" };

        /// <summary>The driver in an opponent slot, numbered from zero.</summary>
        public static string NameFor(int slot) =>
            slot < OpponentNames.Length ? OpponentNames[slot] : "Driver " + (slot + 1);

        // Each driver's usual pace. The quicker ones start further back, so the
        // field has reason to pass and the front row does not simply drive away.
        private static readonly float[] OpponentPaces = { 0.990f, 0.990f, 0.975f, 0.977f, 0.957f };

        /// <summary>The usual pace of the driver in an opponent slot, before its form.</summary>
        public static float PaceFor(int slot) =>
            slot < OpponentPaces.Length ? OpponentPaces[slot] : AiConfig.Default.Pace;

        // What each slot's car needs on top of its driver's pace to take as long
        // over a Race as equal cars would, so no car wins or loses for its driver.
        private static readonly float[] CarPaces = { 0.037f, -0.013f, -0.011f, -0.016f, -0.006f };

        /// <summary>The car in an opponent slot: each its own, and none the player's first one.</summary>
        public static CarChoice CarFor(int slot) => new CarChoice(slot + 1, 0);

        /// <summary>The driver in an opponent slot, who knows what its car can do.</summary>
        public static AiConfig DriverFor(int slot)
        {
            CarStats car = CarStats.For(CarFor(slot));
            AiConfig config = AiConfig.Default;
            config.Pace = PaceFor(slot) + (slot < CarPaces.Length ? CarPaces[slot] : 0f);
            config.TopSpeed *= car.TopSpeed;
            config.NitroTopSpeed *= car.TopSpeed * car.TopSpeed;
            config.LateralAccelerationBudget *= car.Handling;
            config.DriftAcceleration *= car.Handling;
            return config;
        }

        /// <summary>Distance between Grid rows, in metres.</summary>
        public const float RowSpacing = 6f;

        /// <summary>How far either side of the Centreline a Grid column sits.</summary>
        public const float ColumnOffset = 2.6f;

        /// <summary>Distance along the Track for an opponent slot, numbered from zero.</summary>
        public static float DistanceFor(int slot) =>
            LapProgressTracker.StartDistance + (slot / 2 + 1) * RowSpacing;

        /// <summary>Lateral offset from the Centreline for an opponent slot; even slots sit left.</summary>
        public static float LateralFor(int slot) => slot % 2 == 0 ? -ColumnOffset : ColumnOffset;
    }
}
