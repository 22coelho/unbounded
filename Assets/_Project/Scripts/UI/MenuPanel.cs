using System.Globalization;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.UI
{
    /// <summary>
    /// A menu drawn round the edges of the screen, like the graphics of a race
    /// on television, so what it is about stays in full view in the middle. It
    /// has a canvas of its own, because the whole HUD is hidden while it is up.
    /// </summary>
    public abstract class MenuPanel : MonoBehaviour
    {
        public static readonly Color Black = new Color32(0x0B, 0x07, 0x09, 0xFF);
        public static readonly Color Red = new Color32(0xD3, 0x16, 0x31, 0xFF);
        public static readonly Color Muted = new Color32(0xCF, 0xC3, 0xC6, 0xFF);

        private static readonly Vector3[] Corners = new Vector3[4];

        [SerializeField] private RectTransform _left;
        [SerializeField] private RectTransform _top;
        [SerializeField] private RectTransform _bottom;

        /// <summary>The part of the screen, from 0 to 1 each way, that the menu leaves free.</summary>
        public Rect Free
        {
            get
            {
                Rect screen = ((RectTransform)transform).rect;
                if (screen.width <= 0f || screen.height <= 0f)
                {
                    return new Rect(0f, 0f, 1f, 1f);
                }

                float left = _left != null ? BoxOf(_left).xMax : screen.xMin;
                float top = _top != null ? BoxOf(_top).yMin : screen.yMax;
                float bottom = _bottom != null ? BoxOf(_bottom).yMax : screen.yMin;
                return Rect.MinMaxRect(
                    Mathf.Clamp01((left - screen.xMin) / screen.width),
                    Mathf.Clamp01((bottom - screen.yMin) / screen.height),
                    1f,
                    Mathf.Clamp01((top - screen.yMin) / screen.height));
            }
        }

        /// <summary>The name of a car or a Track as it is written in a sentence.</summary>
        public static string Title(string name) =>
            CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());

        public static string Time(bool known, float seconds) => known ? RaceClock.Format(seconds) : "--:--.--";

        /// <summary>Wires what stands at the edges. An edge without anything is null.</summary>
        protected void Configure(RectTransform left, RectTransform top, RectTransform bottom)
        {
            _left = left;
            _top = top;
            _bottom = bottom;
        }

        private Rect BoxOf(RectTransform part)
        {
            part.GetWorldCorners(Corners);
            Vector2 min = transform.InverseTransformPoint(Corners[0]);
            Vector2 max = transform.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void OnEnable() => ScreenShape.Fit(this);

        private void OnRectTransformDimensionsChange() => ScreenShape.Fit(this);
    }
}
