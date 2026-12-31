using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// Thin, pale lines that rush outward past the left and right edges of the
    /// screen at speed. They stay out of the middle, where the Road and the
    /// other cars are, and each one fades in and out along its way, so nothing
    /// pops or flashes. Drawn as one mesh on a canvas under the HUD.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpeedStreaks : MaskableGraphic
    {
        /// <summary>Half the width of the clear middle, as a share of half the screen's width.</summary>
        public const float ClearMiddle = 0.6f;

        private const int Count = 44;
        private const float MaxAlpha = 0.34f;
        private const float InvisibleIntensity = 0.01f;
        private const float GoldenRatio = 0.618034f;

        private float _intensity;
        private float _travel;
        private Canvas _canvas;

        /// <summary>How strongly the streaks show, from 0 to 1.</summary>
        public float Intensity
        {
            get => _intensity;
            set
            {
                _intensity = Mathf.Clamp01(value);
                Canvas own = OwnCanvas;
                if (own != null)
                {
                    own.enabled = _intensity > InvisibleIntensity;
                }
            }
        }

        private Canvas OwnCanvas => _canvas != null ? _canvas : _canvas = GetComponentInParent<Canvas>(true);

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            Intensity = 0f;
        }

        private void Update()
        {
            if (_intensity <= InvisibleIntensity || Time.deltaTime <= 0f)
            {
                return;
            }

            // The lines run faster as well as brighter, so the rush builds up.
            _travel += Time.deltaTime * Mathf.Lerp(0.9f, 1.7f, _intensity);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            Fill(mesh, rectTransform.rect);
        }

        /// <summary>Draws the streaks for a screen of any shape.</summary>
        public void Fill(VertexHelper mesh, Rect screen)
        {
            mesh.Clear();
            if (_intensity <= InvisibleIntensity)
            {
                return;
            }

            for (int i = 0; i < Count; i++)
            {
                AddStreak(mesh, screen, i);
            }
        }

        private void AddStreak(VertexHelper mesh, Rect screen, int index)
        {
            // The golden ratio spreads the starts evenly, and every trip runs at
            // a new, scattered height, so no pattern shows.
            float life = _travel + index * GoldenRatio;
            int trip = Mathf.FloorToInt(life);
            float phase = life - trip;
            float height = Mathf.Repeat(Mathf.Sin(index * 12.99f + trip * 78.23f) * 43758.55f, 1f) * 2f - 1f;
            int side = (index + trip) % 2 == 0 ? 1 : -1;

            var half = new Vector2(screen.width * 0.5f, screen.height * 0.5f);
            var edge = new Vector2(side * half.x, height * half.y);

            // Lines start at the edge of the clear middle and speed up outward,
            // as things beside a fast car do.
            float from = Mathf.Lerp(ClearMiddle, 1.15f, phase * phase);
            float to = from + Mathf.Lerp(0.07f, 0.26f, phase) * (0.6f + 0.4f * _intensity);
            Vector2 tail = screen.center + edge * from;
            Vector2 head = screen.center + edge * to;

            float thickness = screen.height * Mathf.Lerp(0.0008f, 0.0022f, phase);
            Vector2 aside = Vector2.Perpendicular((head - tail).normalized) * thickness;
            Color32 bright = color * new Color(1f, 1f, 1f, MaxAlpha * _intensity * Mathf.Sin(phase * Mathf.PI));
            Color32 clear = bright;
            clear.a = 0;

            int first = mesh.currentVertCount;
            mesh.AddVert(tail, clear, Vector4.zero);
            mesh.AddVert(head + aside, bright, Vector4.zero);
            mesh.AddVert(head - aside, bright, Vector4.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
        }
    }
}
