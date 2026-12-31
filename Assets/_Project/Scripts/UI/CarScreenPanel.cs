using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// The menu for choosing a car: a panel at the left edge, so the car itself
    /// is in full view beside it. It has a canvas of its own, because the whole
    /// HUD is hidden while it is up.
    /// </summary>
    public sealed class CarScreenPanel : MonoBehaviour
    {
        public const int CarRow = 0;
        public const int ColourRow = 1;
        public const int RaceRow = 2;
        public const int Rows = 3;

        private static readonly Color SelectedColor = new Color(1f, 0.93f, 0.55f);

        [SerializeField] private RectTransform _panel;
        [SerializeField] private Text[] _labels = new Text[0];
        [SerializeField] private Text[] _values = new Text[0];
        [SerializeField] private Image _swatch;

        /// <summary>The share of the screen's width, from 0 to 1, up to the panel's right edge.</summary>
        public float Share
        {
            get
            {
                float width = ((RectTransform)transform).rect.width;
                return width > 0f ? Mathf.Clamp01((_panel.anchoredPosition.x + _panel.rect.width) / width) : 0f;
            }
        }

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        public void Configure(RectTransform panel, Text[] labels, Text[] values, Image swatch)
        {
            _panel = panel;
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
            _labels[RaceRow].text = selected == RaceRow ? "> RACE" : "RACE";
            _swatch.color = choice.Color;
        }

        private static string Between(string value, bool selected) => selected ? "<  " + value + "  >" : value;

        private void OnEnable() => ScreenShape.Fit(this);

        private void OnRectTransformDimensionsChange() => ScreenShape.Fit(this);
    }
}
