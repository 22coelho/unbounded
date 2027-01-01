using Unbounded.Core;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The menu for choosing a car, with a bar for each of its stats.</summary>
    public sealed class CarScreenPanel : SideMenuPanel
    {
        public const int CarRow = 0;
        public const int ColourRow = 1;
        public const int RaceRow = 2;
        public const int Rows = 3;

        [SerializeField] private Text[] _labels = new Text[0];
        [SerializeField] private Text[] _values = new Text[0];
        [SerializeField] private Image _swatch;
        [SerializeField] private RectTransform[] _bars = new RectTransform[0];

        /// <summary>What the last row says: what happens once the car is chosen.</summary>
        public string DoneLabel { get; set; } = "RACE";

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        /// <param name="bars">A fill for each stat, in the order of <see cref="CarStats.Names"/>.</param>
        public void Configure(RectTransform panel, Text[] labels, Text[] values, Image swatch, RectTransform[] bars)
        {
            Configure(panel);
            _labels = labels;
            _values = values;
            _swatch = swatch;
            _bars = bars;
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

            CarStats stats = CarStats.For(choice);
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i].anchorMax = new Vector2(stats.Bar(i), 1f);
            }
        }
    }
}
