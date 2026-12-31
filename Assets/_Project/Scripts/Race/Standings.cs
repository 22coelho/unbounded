using System;
using System.Collections.Generic;

namespace Unbounded.Race
{
    /// <summary>
    /// Orders a Race field. Cars that have finished come first, in the order they
    /// finished. The rest are ranked by Laps completed, then Checkpoints passed
    /// on the current Lap, then distance along the Track. Cars with identical
    /// progress keep their field order, so the result is stable from
    /// frame to frame instead of flickering between tied cars.
    /// </summary>
    public static class Standings
    {
        /// <summary>
        /// The field indices in race order: the first entry is the leader. The
        /// order is recomputed from live distance, so places change as cars pass
        /// each other on the Track rather than only at Checkpoints.
        /// </summary>
        public static int[] Order(IReadOnlyList<RacerProgress> field)
        {
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            var order = new int[field.Count];
            Order(field, order);
            return order;
        }

        /// <summary>
        /// The same order written into an array that is used again every frame.
        /// The field is small and rarely changes order, so it is sorted by
        /// insertion.
        /// </summary>
        public static void Order(IReadOnlyList<RacerProgress> field, int[] order)
        {
            for (int i = 0; i < order.Length; i++)
            {
                int place = i;
                while (place > 0 && field[order[place - 1]].CompareTo(field[i]) < 0)
                {
                    order[place] = order[place - 1];
                    place--;
                }

                order[place] = i;
            }
        }

        /// <summary>
        /// The one-based position of the car at <paramref name="index"/>, or
        /// zero when that index is not in the field. Exact ties are broken by
        /// field order, matching <see cref="Order"/>.
        /// </summary>
        public static int PositionOf(IReadOnlyList<RacerProgress> field, int index)
        {
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            if (index < 0 || index >= field.Count)
            {
                return 0;
            }

            int position = 1;
            for (int i = 0; i < field.Count; i++)
            {
                if (i == index)
                {
                    continue;
                }

                int ahead = field[i].CompareTo(field[index]);
                if (ahead > 0 || (ahead == 0 && i < index))
                {
                    position++;
                }
            }

            return position;
        }
    }
}
