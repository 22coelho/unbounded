using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// Writes one line smaller when it is too wide for its place, on a narrow
    /// screen. Unity's own best fit would rather break the line in two.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class ShrinkText : MonoBehaviour
    {
        [SerializeField] private Text _text;
        [SerializeField] private int _size;
        [SerializeField] private int _least;

        private string _shown;
        private int _shownSize;
        private float _shownWidth;

        /// <summary>The size of the letters where there is room.</summary>
        public int Size
        {
            set => _size = value;
        }

        /// <summary>Wires the text when the scene is built from the editor. Its size now is the largest.</summary>
        public void Configure(Text text, int least)
        {
            _text = text;
            _size = text.fontSize;
            _least = least;
        }

        // After the menu has written its tiles, and before they are drawn.
        private void LateUpdate()
        {
            float room = _text.rectTransform.rect.width;
            if (_text.text == _shown && _size == _shownSize && room == _shownWidth)
            {
                return;
            }

            _shown = _text.text;
            _shownSize = _size;
            _shownWidth = room;
            TextGenerationSettings settings = _text.GetGenerationSettings(Vector2.zero);
            settings.fontSize = _size;
            float width = _text.cachedTextGeneratorForLayout.GetPreferredWidth(_shown, settings) / _text.pixelsPerUnit;
            _text.fontSize = width <= room ? _size : Mathf.Max(_least, Mathf.FloorToInt(_size * room / width));
        }
    }
}
