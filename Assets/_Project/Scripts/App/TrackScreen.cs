using System;
using System.Linq;
using Unbounded.Core;
using Unbounded.UI;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// The screen for choosing a Track. It shows a picture of each, because
    /// opening a Track's scene takes a moment and is only done for the chosen one.
    /// </summary>
    public sealed class TrackScreen : MonoBehaviour
    {
        [SerializeField] private TrackScreenPanel _panel;

        private readonly MenuCursor _tracks = new MenuCursor(TrackChoice.All.Count());

        private Func<TrackChoice, float> _bestLapOf;

        public bool IsOpen { get; private set; }

        /// <summary>The Track that is shown.</summary>
        public TrackChoice Choice => new TrackChoice(_tracks.Row);

        /// <summary>Wires the screen when the scene is built from the editor.</summary>
        public void Configure(TrackScreenPanel panel) => _panel = panel;

        /// <param name="bestLapOf">The player's best Lap on a Track, or zero.</param>
        public void Open(TrackChoice track, Func<TrackChoice, float> bestLapOf)
        {
            _bestLapOf = bestLapOf;
            _tracks.Reset(track.Index);
            IsOpen = true;
            _panel.gameObject.SetActive(true);
            Show();
        }

        public void Close()
        {
            IsOpen = false;
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Says that the chosen Track is on its way. Its own main screen takes over from this one.</summary>
        public void ShowLoading() => _panel.ShowLoading();

        /// <summary>Reads one frame of input.</summary>
        public ChoiceOutcome Step(PlayerInputReader input)
        {
            if (input.BackPressed || input.PausePressed)
            {
                return ChoiceOutcome.Back;
            }

            if (input.ConfirmPressed)
            {
                return ChoiceOutcome.Done;
            }

            int before = _tracks.Row;
            _tracks.Step(input.MenuNavigate, Time.unscaledDeltaTime);
            if (_tracks.Row != before)
            {
                Show();
            }

            return ChoiceOutcome.StillChoosing;
        }

        private void Show()
        {
            float best = _bestLapOf(Choice);
            _panel.Show(Choice, best > 0f, best);
        }
    }
}
