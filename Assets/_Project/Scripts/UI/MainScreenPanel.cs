using System.Globalization;
using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The menu the game opens on, and its settings page in the same panel.</summary>
    public sealed class MainScreenPanel : SideMenuPanel
    {
        public const int StartRow = 0;
        public const int CarRow = 1;
        public const int SettingsRow = 2;
        public const int QuitRow = 3;

        // The first two match the rows of the pause menu.
        public const int VolumeRow = 0;
        public const int SteeringRow = 1;
        public const int ClearBestRow = 2;
        public const int BackRow = 3;

        /// <summary>How many rows each page has.</summary>
        public const int Rows = 4;

        private static readonly string[] MainLabels = { "START RACE", "YOUR CAR", "SETTINGS", "QUIT" };
        private static readonly string[] SettingsLabels = { "VOLUME", "STEERING", "CLEAR BEST LAP", "BACK" };

        [SerializeField] private Text _title;
        [SerializeField] private Text[] _labels = new Text[0];
        [SerializeField] private Text[] _values = new Text[0];
        [SerializeField] private Image _swatch;
        [SerializeField] private Text _bestLap;
        [SerializeField] private Text _hint;

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        public void Configure(RectTransform panel, Text title, Text[] labels, Text[] values, Image swatch,
            Text bestLap, Text hint)
        {
            Configure(panel);
            _title = title;
            _labels = labels;
            _values = values;
            _swatch = swatch;
            _bestLap = bestLap;
            _hint = hint;
            ShowMain(CarChoice.Default, StartRow);
            ShowBestLap(false, 0f);
        }

        public void ShowMain(CarChoice car, int selected)
        {
            _title.text = "UNBOUNDED";
            _hint.text = "UP / DOWN SELECT\nENTER / A CONFIRM    Q / SELECT QUIT";
            ShowRows(MainLabels, selected, -1);
            _values[CarRow].text = car.BodyName;
            _swatch.color = car.Color;
            _swatch.enabled = true;
        }

        public void ShowSettings(GameSettings settings, int selected)
        {
            _title.text = "SETTINGS";
            _hint.text = "UP / DOWN SELECT    LEFT / RIGHT CHANGE\nENTER / A CONFIRM    ESC / B BACK";
            ShowRows(SettingsLabels, selected, SteeringRow);
            _values[VolumeRow].text =
                Between(Mathf.RoundToInt(settings.MasterVolume * 100f) + "%", selected == VolumeRow);
            _values[SteeringRow].text = Between(
                settings.SteeringSensitivity.ToString("0.00", CultureInfo.InvariantCulture) + "x",
                selected == SteeringRow);
            _swatch.enabled = false;
        }

        public void ShowBestLap(bool hasBestLap, float seconds) =>
            _bestLap.text = "BEST LAP   " + (hasBestLap ? RaceClock.Format(seconds) : "--:--.--");

        /// <summary>Rows up to the last value are changed sideways; an arrow marks the others when selected.</summary>
        private void ShowRows(string[] labels, int selected, int lastValue)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                _labels[i].text = i == selected && i > lastValue ? "> " + labels[i] : labels[i];
                _labels[i].color = i == selected ? SelectedColor : Color.white;
                _values[i].color = _labels[i].color;
                _values[i].text = string.Empty;
            }
        }
    }
}
