using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The menu the game opens on, and its second page with the settings.</summary>
    public sealed class MainScreenPanel : MenuPanel
    {
        public const int StartRow = 0;
        public const int CarRow = 1;
        public const int TrackRow = 2;
        public const int SettingsRow = 3;
        public const int QuitRow = 4;

        /// <summary>How many tiles the main page has.</summary>
        public const int Rows = 5;

        public const int VolumeRow = 0;
        public const int SteeringRow = 1;
        public const int ClearBestRow = 2;
        public const int BackRow = 3;

        public const int SettingsRows = 4;

        [SerializeField] private GameObject _mainPage;
        [SerializeField] private GameObject _settingsPage;
        [SerializeField] private MenuTile[] _main = new MenuTile[0];
        [SerializeField] private MenuTile[] _settings = new MenuTile[0];
        [SerializeField] private Text _bestLap;

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        public void Configure(RectTransform top, RectTransform bottom, GameObject mainPage, GameObject settingsPage,
            MenuTile[] main, MenuTile[] settings, Text bestLap)
        {
            Configure(null, top, bottom);
            _mainPage = mainPage;
            _settingsPage = settingsPage;
            _main = main;
            _settings = settings;
            _bestLap = bestLap;
            ShowSettings(GameSettings.Default, VolumeRow);
            ShowMain(CarChoice.Default, default, StartRow);
            ShowBestLap(CarChoice.Default, default, false, 0f);
        }

        public void ShowMain(CarChoice car, TrackChoice track, int selected)
        {
            TurnTo(false);
            _main[CarRow].Write(car.BodyName);
            _main[CarRow].Paint(car.Color);
            _main[TrackRow].Write(track.Name);
            MenuTile.Select(_main, selected);
        }

        public void ShowSettings(GameSettings settings, int selected)
        {
            TurnTo(true);
            MenuTile.WriteSettings(_settings[VolumeRow], _settings[SteeringRow], settings);
            MenuTile.Select(_settings, selected);
        }

        /// <summary>Shows the best Lap of a car on a Track, here and on the tile that clears it.</summary>
        public void ShowBestLap(CarChoice car, TrackChoice track, bool hasBestLap, float seconds)
        {
            _bestLap.text = Time(hasBestLap, seconds);
            _settings[ClearBestRow].WriteCaption(Title(car.BodyName) + " on " + Title(track.Name) + ", " +
                (hasBestLap ? Time(true, seconds) : "no time yet"));
        }

        private void TurnTo(bool settings)
        {
            _mainPage.SetActive(!settings);
            _settingsPage.SetActive(settings);
        }
    }
}
