using System;
using Unbounded.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unbounded.App
{
    /// <summary>
    /// Opens the program on the right Track. The first scene is always the first
    /// Track's, so a player who last drove another one is taken there before the
    /// main screen opens. An automated run drives the first Track, or the one
    /// that <c>-track N</c> names, whatever the player has saved.
    /// </summary>
    public static class OpeningTrack
    {
        /// <summary>Runs once when the program starts, never when a scene is loaded later.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Open()
        {
            string[] args = Environment.GetCommandLineArgs();
            var race = UnityEngine.Object.FindAnyObjectByType<RaceController>();
            TrackChoice track = AutomationMode.TrackFor(args) ?? PlayerSettingsStore.LoadTrack();

            // A test run starts in an empty scene of its own.
            if (race == null || race.Track.Equals(track) || !Application.CanStreamedLevelBeLoaded(track.Scene))
            {
                AutomationMode.Begin(args);
                return;
            }

            void Arrive(Scene scene, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= Arrive;
                EffectWarmup.Install();
                AutomationMode.Begin(args);
            }

            SceneManager.sceneLoaded += Arrive;
            SceneManager.LoadScene(track.Scene);
        }
    }
}
