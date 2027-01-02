using System.Collections.Generic;
using System.Linq;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>Every car's saved best Lap on every Track and its Checkpoint times, put back as they were after a test.</summary>
    internal sealed class BestLapBackup
    {
        // The first car's on the first Track; the others have their numbers behind them.
        public const string TimeKey = "race.bestLapTime.v3";
        public const string SplitsKey = "race.bestLapSplits.v3";

        private readonly Dictionary<string, float> _times;
        private readonly Dictionary<string, string> _splits;

        public BestLapBackup()
        {
            _times = Keys(TimeKey).Where(PlayerPrefs.HasKey).ToDictionary(key => key, key => PlayerPrefs.GetFloat(key));
            _splits = Keys(SplitsKey).Where(PlayerPrefs.HasKey).ToDictionary(key => key, key => PlayerPrefs.GetString(key));
        }

        public void Restore()
        {
            foreach (string key in Keys(TimeKey).Concat(Keys(SplitsKey)))
            {
                PlayerPrefs.DeleteKey(key);
            }

            foreach (KeyValuePair<string, float> time in _times)
            {
                PlayerPrefs.SetFloat(time.Key, time.Value);
            }

            foreach (KeyValuePair<string, string> splits in _splits)
            {
                PlayerPrefs.SetString(splits.Key, splits.Value);
            }

            PlayerPrefs.Save();
        }

        private static IEnumerable<string> Keys(string first) =>
            from track in TrackChoice.All
            from body in Enumerable.Range(0, CarChoice.Bodies.Count)
            select first + (body == 0 ? "" : "." + body) + (track.Index == 0 ? "" : ".track" + track.Index);
    }
}
