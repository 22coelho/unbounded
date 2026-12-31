using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>A round dot with a rim, drawn without a sprite. Its size is that of its rectangle.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapDot : MaskableGraphic
    {
        private const int Sides = 24;
        private const float Fade = 1.2f;

        [SerializeField] private Color _rimColor = Color.black;
        [SerializeField] private float _rimWidth = 2f;

        /// <summary>Sets the look when the scene is built from the editor.</summary>
        public void Configure(Color fill, Color rim, float rimWidth)
        {
            color = fill;
            _rimColor = rim;
            _rimWidth = rimWidth;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = rectTransform.rect.width * 0.5f;
            Color clear = _rimColor;
            clear.a = 0f;
            AddRing(mesh, 0f, radius - _rimWidth, color, color);
            AddRing(mesh, radius - _rimWidth, radius, _rimColor, _rimColor);
            AddRing(mesh, radius, radius + Fade, _rimColor, clear);
        }

        private static void AddRing(VertexHelper mesh, float inner, float outer, Color inside, Color outside)
        {
            int first = mesh.currentVertCount;
            for (int i = 0; i < Sides; i++)
            {
                float angle = i * 2f * Mathf.PI / Sides;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(direction * inner, inside, Vector2.zero);
                mesh.AddVert(direction * outer, outside, Vector2.zero);
            }

            for (int i = 0; i < Sides; i++)
            {
                int here = first + i * 2;
                int next = first + (i + 1) % Sides * 2;
                mesh.AddTriangle(here, here + 1, next + 1);
                mesh.AddTriangle(here, next + 1, next);
            }
        }
    }
}
