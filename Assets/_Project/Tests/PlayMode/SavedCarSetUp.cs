using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// Runs every test in the default car on the first Track, whichever ones the
    /// player has saved, because each car drives differently and each Track has a
    /// scene of its own. The saved ones are put back at the end.
    /// </summary>
    [SetUpFixture]
    public sealed class SavedCarSetUp
    {
        private readonly Dictionary<string, int> _saved = new Dictionary<string, int>();

        [OneTimeSetUp]
        public void Remember()
        {
            foreach (string key in new[] { "car.body", "track" })
            {
                if (PlayerPrefs.HasKey(key))
                {
                    _saved[key] = PlayerPrefs.GetInt(key);
                    PlayerPrefs.DeleteKey(key);
                }
            }
        }

        [OneTimeTearDown]
        public void Restore()
        {
            foreach (KeyValuePair<string, int> saved in _saved)
            {
                PlayerPrefs.SetInt(saved.Key, saved.Value);
            }

            PlayerPrefs.Save();
        }
    }
}
