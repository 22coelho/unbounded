using System.Collections;
using Unbounded.App;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>Loads the real Main scene, either as a player opens it or straight into the Countdown.</summary>
    internal static class MainScene
    {
        /// <summary>The game as a player opens it, on the main screen.</summary>
        public static IEnumerator Open()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
        }

        /// <summary>The Race alone: the main screen is skipped before it ever opens.</summary>
        public static IEnumerator LoadRace()
        {
            SceneManager.sceneLoaded += SkipTheMainMenu;
            yield return Open();
            SceneManager.sceneLoaded -= SkipTheMainMenu;
        }

        /// <summary>Runs after every Awake and before the first Start, like an automated run.</summary>
        private static void SkipTheMainMenu(Scene scene, LoadSceneMode mode) =>
            Object.FindAnyObjectByType<RaceController>().SkipMainMenu();
    }
}
