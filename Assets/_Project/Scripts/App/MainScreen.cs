using Unbounded.Core;
using Unbounded.UI;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// The screen the game opens on, with the player's car circling beside it.
    /// It only reads the menu: the Race flow decides what a choice leads to and
    /// owns the settings. Moving a row or a page never acts on the row it lands on.
    /// </summary>
    public sealed class MainScreen : MonoBehaviour
    {
        public enum Outcome
        {
            StillChoosing,
            StartRace,
            ChooseCar,
            StepTrack,
            Adjust,
            ClearBestLap,
            Quit
        }

        [SerializeField] private MainScreenPanel _panel;
        [SerializeField] private CarPreviewCamera _preview;

        // The throttle key is Up too, so neither page wraps round to its last row.
        private readonly MenuCursor _main = new MenuCursor(MainScreenPanel.Rows, row => row != MainScreenPanel.TrackRow, false);
        private readonly MenuCursor _settings =
            new MenuCursor(MainScreenPanel.SettingsRows, row => row > MainScreenPanel.SteeringRow, false);

        public bool IsOpen { get; private set; }

        /// <summary>Whether the settings page is up instead of the main one.</summary>
        public bool ShowsSettings { get; private set; }

        /// <summary>The selected row of the page that is up.</summary>
        public int Row => ShowsSettings ? _settings.Row : _main.Row;

        /// <summary>Which way the value on the selected row goes, after <see cref="Outcome.Adjust"/> or
        /// <see cref="Outcome.StepTrack"/>.</summary>
        public int Direction { get; private set; }

        /// <summary>Wires the screen when the scene is built from the editor.</summary>
        public void Configure(MainScreenPanel panel, CarPreviewCamera preview)
        {
            _panel = panel;
            _preview = preview;
        }

        public void Open(PlayerCarLook look, int row = MainScreenPanel.StartRow)
        {
            _main.Reset(row);
            ShowsSettings = false;
            IsOpen = true;
            _panel.gameObject.SetActive(true);
            _preview.Begin(look);
            _preview.Step(0f, _panel.Share);
        }

        public void Close()
        {
            IsOpen = false;
            _panel.gameObject.SetActive(false);
            _preview.End();
        }

        /// <summary>Writes the page that is up.</summary>
        public void Show(CarChoice car, TrackChoice track, GameSettings settings, bool hasBestLap, float bestLap)
        {
            if (ShowsSettings)
            {
                _panel.ShowSettings(settings, _settings.Row);
            }
            else
            {
                _panel.ShowMain(car, track, _main.Row);
            }

            _panel.ShowBestLap(hasBestLap, bestLap);
        }

        /// <summary>Says that another Track is on its way. Its own main screen takes over from this one.</summary>
        public void ShowLoading() => _panel.ShowLoading();

        /// <summary>Reads one frame of input and moves the camera on.</summary>
        public Outcome Step(PlayerInputReader input)
        {
            _preview.Step(Time.unscaledDeltaTime, _panel.Share);
            return ShowsSettings ? StepSettings(input) : StepMain(input);
        }

        private Outcome StepMain(PlayerInputReader input)
        {
            if (input.QuitPressed)
            {
                return Outcome.Quit;
            }

            Direction = _main.Step(input.MenuNavigate, Time.unscaledDeltaTime);
            bool sideways = Direction != 0;

            // Steering keys are sideways too, so only Confirm ends the game.
            if (!input.ConfirmPressed && (!sideways || _main.Row == MainScreenPanel.QuitRow))
            {
                return Outcome.StillChoosing;
            }

            switch (_main.Row)
            {
                case MainScreenPanel.StartRow:
                    return Outcome.StartRace;
                case MainScreenPanel.CarRow:
                    return Outcome.ChooseCar;
                case MainScreenPanel.TrackRow:
                    Direction = sideways ? Direction : 1;
                    return Outcome.StepTrack;
                case MainScreenPanel.SettingsRow:
                    TurnTo(true, input);
                    return Outcome.StillChoosing;
                default:
                    return Outcome.Quit;
            }
        }

        private Outcome StepSettings(PlayerInputReader input)
        {
            if (input.BackPressed || input.PausePressed)
            {
                TurnTo(false, input);
                return Outcome.StillChoosing;
            }

            Direction = _settings.Step(input.MenuNavigate, Time.unscaledDeltaTime);
            if (_settings.Row <= MainScreenPanel.SteeringRow)
            {
                return Direction != 0 ? Outcome.Adjust : Outcome.StillChoosing;
            }

            // A best Lap cannot be brought back, so it takes Confirm as well.
            if (_settings.Row == MainScreenPanel.ClearBestRow)
            {
                return input.ConfirmPressed ? Outcome.ClearBestLap : Outcome.StillChoosing;
            }

            if (Direction != 0 || input.ConfirmPressed)
            {
                TurnTo(false, input);
            }

            return Outcome.StillChoosing;
        }

        private void TurnTo(bool settings, PlayerInputReader input)
        {
            ShowsSettings = settings;
            _settings.Reset();
            _main.Reset(MainScreenPanel.SettingsRow);

            // The press that turned the page is still down.
            input.IgnoreHeldMenuControls();
        }
    }
}
