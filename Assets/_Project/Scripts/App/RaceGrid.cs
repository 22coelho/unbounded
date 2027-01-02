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
        // back, so that the field stays close and no car always ends last.
        private static readonly float[] CarPaces = { 0.005f, -0.025f, 0.030f, 0.030f, 0.000f };

        // The most pace at which each slot's car still holds the Road on grip. The
        // slower the car, the more its tyres have left in a fast bend.
        private static readonly float[] GripPaces = { 1.10f, 1.08f, 1.10f, 1.07f, 1.20f };

        /// <summary>The car in an opponent slot: each its own, and none the player's first one.</summary>
        public static CarChoice CarFor(int slot) => new CarChoice(slot + 1, 0);

        // What every driver adds on each Track, in all and in fast bends. The paces above are set on the first one.
        private static readonly float[] TrackPaces = { 0f, 0.04f, 0f, 0.02f, 0.04f };
        private static readonly float[] TrackGripPaces = { 0f, 0.1f, 0.08f, 0.06f, 0f };

        /// <summary>The driver in an opponent slot, who knows what its car can do.</summary>
        public static AiConfig DriverFor(int slot, TrackChoice track = default)
        {
            CarStats car = CarStats.For(CarFor(slot));
            AiConfig config = AiConfig.Default;
            config.Pace = PaceFor(slot) + (slot < CarPaces.Length ? CarPaces[slot] : 0f) +
                          TrackPaces[track.Index];
            config.MostGripPace = slot < GripPaces.Length ? GripPaces[slot] : config.MostGripPace;
            config.MostGripPace += TrackGripPaces[track.Index];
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

        // How many opponents start in front of each one. The Picco leads: the best
        // through the corners but the slowest on a straight, it could not pass from
        // the back. The quickest car is next to it, and the Kamuro starts last.
        private static readonly int[] StartPlaces = { 4, 1, 2, 3, 0 };

        /// <summary>Distance along the Track for an opponent slot, numbered from zero.</summary>
        public static float DistanceFor(int slot) =>
            LapProgressTracker.StartDistance + ((OpponentCount - 1 - StartPlaces[slot]) / 2 + 1) * RowSpacing;

        /// <summary>Lateral offset from the Centreline for an opponent slot; the front one sits left.</summary>
        public static float LateralFor(int slot) => StartPlaces[slot] % 2 == 0 ? -ColumnOffset : ColumnOffset;
    }
}
