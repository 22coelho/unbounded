using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Reads and writes the small persistent slice of the game: the two
    /// settings, the player's car, and each car's best Lap with its Checkpoint times. PlayerPrefs is deliberate here —
    /// there is no profile data worth inventing a file format for.
    /// </summary>
    public static class PlayerSettingsStore
    {
        private const string MasterVolumeKey = "settings.masterVolume";
        private const string SteeringSensitivityKey = "settings.steeringSensitivity";
        private const string CarBodyKey = "car.body";
        private const string CarPaintKey = "car.paint";

        // The first car's keys, which were the only ones while all cars drove the
        // same. The others add their number, as it is saved in the body key. Times from
        // before the cars drifted, or from the shorter Track, cannot be compared, so they
        // stay where they were, under no version or the second, and are not shown.
        private const string BestLapKey = "race.bestLapTime.v3";

        // The Lap time the Checkpoint times belong to, then the times themselves.
        private const string BestLapSplitsKey = "race.bestLapSplits.v3";

        /// <summary>Loads the saved settings, or the defaults on a first run.</summary>
        public static GameSettings LoadSettings()
        {
            GameSettings defaults = GameSettings.Default;
            return new GameSettings(
                PlayerPrefs.GetFloat(MasterVolumeKey, defaults.MasterVolume),
                PlayerPrefs.GetFloat(SteeringSensitivityKey, defaults.SteeringSensitivity));
        }

        /// <summary>Writes both settings; call <see cref="Flush"/> when the player leaves pause.</summary>
        public static void SaveSettings(GameSettings settings)
        {
            PlayerPrefs.SetFloat(MasterVolumeKey, settings.MasterVolume);
            PlayerPrefs.SetFloat(SteeringSensitivityKey, settings.SteeringSensitivity);
        }

        /// <summary>Loads the chosen car. A body or colour that does not exist becomes the default one.</summary>
        public static CarChoice LoadCar() =>
            new CarChoice(PlayerPrefs.GetInt(CarBodyKey, 0), PlayerPrefs.GetInt(CarPaintKey, 0));

        public static void SaveCar(CarChoice choice)
        {
            PlayerPrefs.SetInt(CarBodyKey, choice.Body);
            PlayerPrefs.SetInt(CarPaintKey, choice.Paint);
            PlayerPrefs.Save();
        }

        /// <summary>Writes the preferences to disk, so a quit keeps the latest values.</summary>
        public static void Flush()
        {
            PlayerPrefs.Save();
        }

        /// <summary>A car's saved best Lap in seconds, or zero when none is stored. The colour does not matter.</summary>
        public static float LoadBestLap(CarChoice car = default) => PlayerPrefs.GetFloat(KeyFor(BestLapKey, car), 0f);

        /// <summary>
        /// The Checkpoint times of the saved best Lap, or none. Times that were
        /// saved with another Lap are ignored: an older version of the game
        /// replaces the best Lap without touching them.
        /// </summary>
        public static float[] LoadBestLapSplits(CarChoice car = default)
        {
            string[] saved = PlayerPrefs.GetString(KeyFor(BestLapSplitsKey, car), string.Empty).Split(';');
            var times = new float[saved.Length];
            for (int i = 0; i < saved.Length; i++)
            {
                if (!float.TryParse(saved[i], NumberStyles.Float, CultureInfo.InvariantCulture, out times[i]))
                {
                    return Array.Empty<float>();
                }
            }

            return times[0] == LoadBestLap(car) ? times.Skip(1).ToArray() : Array.Empty<float>();
        }

        public static void SaveBestLap(float seconds, IReadOnlyList<float> splits = null,
            CarChoice car = default)
        {
            PlayerPrefs.SetFloat(KeyFor(BestLapKey, car), seconds);
            if (splits != null && splits.Count > 0)
            {
                PlayerPrefs.SetString(KeyFor(BestLapSplitsKey, car), string.Join(";",
                    splits.Prepend(seconds).Select(time => time.ToString("R", CultureInfo.InvariantCulture))));
            }
            else
            {
                PlayerPrefs.DeleteKey(KeyFor(BestLapSplitsKey, car));
            }

            PlayerPrefs.Save();
        }

        /// <summary>Removes a car's stored best Lap, for a deliberate reset.</summary>
        public static void ClearBestLap(CarChoice car = default)
        {
            PlayerPrefs.DeleteKey(KeyFor(BestLapKey, car));
            PlayerPrefs.DeleteKey(KeyFor(BestLapSplitsKey, car));
            PlayerPrefs.Save();
        }

        private static string KeyFor(string key, CarChoice car) => car.Body == 0 ? key : key + "." + car.Body;
    }
}
