using NUnit.Framework;
using UnityEngine;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// Runs every test in the default car, whichever one the player has saved,
    /// because each car drives differently. The saved one is put back at the end.
    /// </summary>
    [SetUpFixture]
    public sealed class SavedCarSetUp
    {
        private const string BodyKey = "car.body";
        private int? _body;

        [OneTimeSetUp]
        public void Remember()
        {
            _body = PlayerPrefs.HasKey(BodyKey) ? PlayerPrefs.GetInt(BodyKey) : null;
            PlayerPrefs.DeleteKey(BodyKey);
        }

        [OneTimeTearDown]
        public void Restore()
        {
            if (_body.HasValue)
            {
                PlayerPrefs.SetInt(BodyKey, _body.Value);
                PlayerPrefs.Save();
            }
        }
    }
}
