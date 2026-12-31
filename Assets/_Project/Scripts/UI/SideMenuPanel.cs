using UnityEngine;

namespace Unbounded.UI
{
    /// <summary>
    /// A menu in a panel at the left edge, so the car itself is in full view
    /// beside it. It has a canvas of its own, because the whole HUD is hidden
    /// while it is up.
    /// </summary>
    public abstract class SideMenuPanel : MonoBehaviour
    {
        protected static readonly Color SelectedColor = new Color(1f, 0.93f, 0.55f);

        [SerializeField] private RectTransform _panel;

        /// <summary>The share of the screen's width, from 0 to 1, up to the panel's right edge.</summary>
        public float Share
        {
            get
            {
                float width = ((RectTransform)transform).rect.width;
                return width > 0f ? Mathf.Clamp01((_panel.anchoredPosition.x + _panel.rect.width) / width) : 0f;
            }
        }

        protected void Configure(RectTransform panel) => _panel = panel;

        protected static string Between(string value, bool selected) =>
            selected ? "<  " + value + "  >" : value;

        private void OnEnable() => ScreenShape.Fit(this);

        private void OnRectTransformDimensionsChange() => ScreenShape.Fit(this);
    }
}
