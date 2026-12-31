using Unbounded.AI;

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
