using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// One choice in the row at the bottom of a menu: a small caption over a
    /// large name or value. The selected one is red and written larger.
    /// </summary>
    public sealed class MenuTile : MonoBehaviour
    {
        private static readonly Color MeterOff = new Color(1f, 1f, 1f, 0.28f);

        [SerializeField] private Image _background;
        [SerializeField] private Text _caption;
        [SerializeField] private Text _value;
        [SerializeField] private int _plainSize;
        [SerializeField] private int _selectedSize;
        [SerializeField] private Image _swatch;
        [SerializeField] private Image[] _meter = new Image[0];
        [SerializeField] private GameObject _arrows;

        public bool IsSelected { get; private set; }

        public string Caption => _caption != null ? _caption.text : string.Empty;

        public string Value => _value.text;

        /// <summary>Wires the tile when the scene is built from the editor. A part it does not have is null.</summary>
        public void Configure(Image background, Text caption, Text value, int plainSize, int selectedSize,
            Image swatch, Image[] meter, GameObject arrows)
        {
            _background = background;
            _caption = caption;
            _value = value;
            _plainSize = plainSize;
            _selectedSize = selectedSize;
            _swatch = swatch;
            _meter = meter ?? new Image[0];
            _arrows = arrows;
            Select(false);
        }

        public void Select(bool selected)
        {
            IsSelected = selected;
            _background.color = selected ? MenuPanel.Red : MenuPanel.Black;
            int size = selected ? _selectedSize : _plainSize;
            _value.GetComponent<ShrinkText>().Size = size;
            if (_caption != null)
            {
                _caption.color = selected ? Color.white : MenuPanel.Muted;
            }

            if (_arrows != null && _arrows.activeSelf != selected)
            {
                _arrows.SetActive(selected);
            }
        }

        public void Write(string value) => _value.text = value;

        public void WriteCaption(string caption) => _caption.text = caption;

        public void Paint(Color color) => _swatch.color = color;

        /// <summary>Lights the meter from the left, by a share from 0 to 1.</summary>
        public void Fill(float share)
        {
            int lit = Mathf.RoundToInt(Mathf.Clamp01(share) * _meter.Length);
            for (int i = 0; i < _meter.Length; i++)
            {
                _meter[i].color = i < lit ? Color.white : MeterOff;
            }
        }

        /// <summary>Selects one tile of a row.</summary>
        public static void Select(MenuTile[] row, int selected)
        {
            for (int i = 0; i < row.Length; i++)
            {
                row[i].Select(i == selected);
            }
        }

        /// <summary>Writes the two settings, which the main screen and the pause screen both have.</summary>
        internal static void WriteSettings(MenuTile volume, MenuTile steering, Core.GameSettings settings)
        {
            volume.Write(Mathf.RoundToInt(settings.MasterVolume * 100f) + "%");
            volume.Fill(settings.MasterVolume);
            steering.Write(settings.SteeringSensitivity.ToString(
                "0.00", System.Globalization.CultureInfo.InvariantCulture) + "x");
            steering.Fill(Mathf.InverseLerp(Core.GameSettings.MinSteeringSensitivity,
                Core.GameSettings.MaxSteeringSensitivity, settings.SteeringSensitivity));
        }
    }
}
