using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The menu for choosing a car.</summary>
    public sealed class CarScreenPanel : SideMenuPanel
    {
        public const int CarRow = 0;
        public const int ColourRow = 1;
        public const int RaceRow = 2;
        public const int Rows = 3;

        [SerializeField] private Text[] _labels = new Text[0];
        [SerializeField] private Text[] _values = new Text[0];
        [SerializeField] private Image _swatch;

        /// <summary>What the last row says: what happens once the car is chosen.</summary>
        public string DoneLabel { get; set; } = "RACE";

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        public void Configure(RectTransform panel, Text[] labels, Text[] values, Image swatch)
        {
            Configure(panel);
            _labels = labels;
            _values = values;
            _swatch = swatch;
            Show(CarChoice.Default, CarRow);
        }

        public void Show(CarChoice choice, int selected)
        {
            for (int i = 0; i < _labels.Length; i++)
            {
                _labels[i].color = i == selected ? SelectedColor : Color.white;
                _values[i].color = _labels[i].color;
            }

            _values[CarRow].text = Between(choice.BodyName, selected == CarRow);
            _values[ColourRow].text = Between(choice.PaintName, selected == ColourRow);
            _labels[RaceRow].text = selected == RaceRow ? "> " + DoneLabel : DoneLabel;
            _swatch.color = choice.Color;
        }
    }
}
