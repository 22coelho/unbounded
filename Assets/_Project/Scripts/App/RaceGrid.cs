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

        // Each driver's usual pace: about as quick as a very good player.
        private static readonly float[] OpponentPaces = { 1.095f, 1.085f, 1.090f, 1.090f, 1.090f };

        /// <summary>The usual pace of the driver in an opponent slot, before its form.</summary>
        public static float PaceFor(int slot) =>
            slot < OpponentPaces.Length ? OpponentPaces[slot] : AiConfig.Default.Pace;

        // What each slot's car adds to its driver's pace. It holds the quickest car
        // back and pushes the slow ones, which still need longer for a Race.
        private static readonly float[] CarPaces = { 0.055f, -0.038f, 0.045f, 0.040f, 0.160f };

        // The most pace at which each slot's car still holds the Road on grip. The
        // slower the car, the more its tyres have left in a fast bend.
        private static readonly float[] GripPaces = { 1.17f, 1.10f, 1.14f, 1.10f, 1.27f };

        /// <summary>The car in an opponent slot: each its own, and none the player's first one.</summary>
        public static CarChoice CarFor(int slot) => new CarChoice(slot + 1, 0);

        /// <summary>The driver in an opponent slot, who knows what its car can do.</summary>
        public static AiConfig DriverFor(int slot)
        {
            CarStats car = CarStats.For(CarFor(slot));
            AiConfig config = AiConfig.Default;
            config.Pace = PaceFor(slot) + (slot < CarPaces.Length ? CarPaces[slot] : 0f);
            config.MostGripPace = slot < GripPaces.Length ? GripPaces[slot] : config.MostGripPace;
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

        // How many opponents start in front of each one. The quickest are at the
        // front, so the player has to catch them and no slow car holds them up.
        private static readonly int[] StartPlaces = { 2, 0, 1, 3, 4 };

        /// <summary>Distance along the Track for an opponent slot, numbered from zero.</summary>
        public static float DistanceFor(int slot) =>
            LapProgressTracker.StartDistance + ((OpponentCount - 1 - StartPlaces[slot]) / 2 + 1) * RowSpacing;

        /// <summary>Lateral offset from the Centreline for an opponent slot; the front one sits left.</summary>
        public static float LateralFor(int slot) => StartPlaces[slot] % 2 == 0 ? -ColumnOffset : ColumnOffset;
    }
}
