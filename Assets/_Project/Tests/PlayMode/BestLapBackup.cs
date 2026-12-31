using UnityEngine;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>The saved best Lap and its Checkpoint times, put back as they were after a test.</summary>
    internal sealed class BestLapBackup
    {
        public const string TimeKey = "race.bestLapTime";
        public const string SplitsKey = "race.bestLapSplits";

        private readonly float? _time;
        private readonly string _splits;

        public BestLapBackup()
        {
            _time = PlayerPrefs.HasKey(TimeKey) ? PlayerPrefs.GetFloat(TimeKey) : null;
            _splits = PlayerPrefs.HasKey(SplitsKey) ? PlayerPrefs.GetString(SplitsKey) : null;
        }

        public void Restore()
        {
            PlayerPrefs.DeleteKey(TimeKey);
            PlayerPrefs.DeleteKey(SplitsKey);
            if (_time.HasValue)
            {
                PlayerPrefs.SetFloat(TimeKey, _time.Value);
            }

            if (_splits != null)
            {
                PlayerPrefs.SetString(SplitsKey, _splits);
            }

            PlayerPrefs.Save();
        }
    }
}
