using System;
using System.Globalization;

namespace Unbounded.Core
{
    /// <summary>
    /// How every Race and Lap time is shown: whole hundredths, always rounded
    /// down, so the same time reads the same wherever it appears and the
    /// seconds never reach sixty.
    /// </summary>
    public static class RaceClock
    {
        /// <summary>The whole hundredths of a second in a time; negative times count as zero.</summary>
        public static int Hundredths(float seconds) => (int)MathF.Floor(MathF.Max(0f, seconds) * 100f);

        /// <summary>Writes a time as minutes, seconds, and hundredths, such as 1:02.34.</summary>
        public static string Format(float seconds)
        {
            int hundredths = Hundredths(seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}.{2:00}",
                hundredths / 6000, hundredths / 100 % 60, hundredths % 100);
        }
    }
}
