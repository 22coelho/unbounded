using UnityEditor;
using UnityEngine;

namespace Unbounded.Editor
{
    /// <summary>
    /// Keeps every batch-mode editor silent, so a test run never plays engine
    /// noise over someone's work. It mutes the editor's output alone: volumes
    /// and audio sources keep their values for the tests that check them. An
    /// interactive editor is left as the person set it.
    /// </summary>
    internal static class SilentBatchRuns
    {
        /// <summary>Where Unity stores the mute, for every project on the machine.</summary>
        private const string StoredMuteKey = "AudioMasterMute";

        /// <summary>Runs again after every domain reload, so entering Play mode cannot undo it.</summary>
        [InitializeOnLoadMethod]
        private static void Mute()
        {
            if (!Application.isBatchMode)
            {
                return;
            }

            // Put the stored value back at once, not on quit: a killed run would
            // otherwise leave the person's own editor muted.
            bool stored = EditorPrefs.GetBool(StoredMuteKey, false);
            EditorUtility.audioMasterMute = true;
            EditorPrefs.SetBool(StoredMuteKey, stored);
        }
    }
}
