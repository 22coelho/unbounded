using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// Scales a canvas by height alone on screens wider than 16:9. Scaling by
    /// width as well would enlarge it there, until the overlays no longer fit
    /// from top to bottom.
    /// </summary>
    internal static class ScreenShape
    {
        /// <summary>The widest shape, 16:9, that the overlays were laid out for.</summary>
        private const float DesignAspect = 16f / 9f;

        public static void Fit(Component canvas)
        {
            if (!canvas.TryGetComponent(out CanvasScaler scaler))
            {
                return;
            }

            Rect screen = ((RectTransform)canvas.transform).rect;
            scaler.matchWidthOrHeight = screen.width > screen.height * DesignAspect ? 1f : 0.5f;
        }
    }
}
