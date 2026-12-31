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

        /// <summary>
        /// Writes a running time as minutes, seconds, and tenths, such as 1:02.3,
        /// for a number that is only glanced at. Its digits match <see cref="Format"/>.
        /// </summary>
        public static string FormatTenths(float seconds)
        {
            int tenths = Hundredths(seconds) / 10;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}.{2}",
                tenths / 600, tenths / 10 % 60, tenths % 10);
        }

        /// <summary>
        /// The whole hundredths between two times as they are shown, so the
        /// difference is the one a player would work out from the screen.
        /// Negative when <paramref name="seconds"/> is the faster one.
        /// </summary>
        public static int HundredthsBetween(float seconds, float reference) =>
            Hundredths(seconds) - Hundredths(reference);

        /// <summary>Writes a difference with its sign, such as -0.42 or +1:02.34.</summary>
        public static string FormatDifference(int hundredths)
        {
            int size = Math.Abs(hundredths);
            string sign = hundredths < 0 ? "-" : "+";
            return sign + (size < 6000
                ? string.Format(CultureInfo.InvariantCulture, "{0}.{1:00}", size / 100, size % 100)
                : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}.{2:00}",
                    size / 6000, size / 100 % 60, size % 100));
        }
    }
}
