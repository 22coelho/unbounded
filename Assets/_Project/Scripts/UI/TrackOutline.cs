using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// Draws the closed outline of the Track map: a light line on a dark one, so
    /// it reads over sky and Grass alike, and a bar across it at the start line.
    /// The mesh is built once, when the outline is given.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TrackOutline : MaskableGraphic
    {
        private const float HalfWidth = 2.6f;
        private const float HalfBacking = 5.4f;
        private const float HalfStartLine = 13f;
        private const float HalfStartThickness = 2.4f;

        /// <summary>The edges fade out over this width, because the HUD has no other smoothing.</summary>
        private const float Fade = 1.2f;

        private static readonly Color BackingColor = new Color(0.02f, 0.03f, 0.05f, 0.75f);

        [SerializeField] private Color _startColor = Color.white;

        private Vector2[] _points = new Vector2[0];

        /// <summary>The points of the outline in order, from the start line, for tests.</summary>
        public Vector2[] Points => _points;

        public void SetStartColor(Color color) => _startColor = color;

        /// <summary>Draws a closed outline that begins at the start line.</summary>
        public void Show(Vector2[] points)
        {
            _points = points;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_points.Length < 3)
            {
                return;
            }

            AddLoop(mesh, HalfBacking, BackingColor);
            AddLoop(mesh, HalfWidth, color);

            Vector2 along = (_points[1] - _points[_points.Length - 1]).normalized;
            AddBar(mesh, along, HalfStartLine + 2.5f, HalfStartThickness + 2.5f, BackingColor);
            AddBar(mesh, along, HalfStartLine, HalfStartThickness, _startColor);
        }

        private void AddLoop(VertexHelper mesh, float half, Color line)
        {
            Color clear = line;
            clear.a = 0f;
            int first = mesh.currentVertCount;
            int count = _points.Length;
            for (int i = 0; i < count; i++)
            {
                Vector2 along = (_points[(i + 1) % count] - _points[(i + count - 1) % count]).normalized;
                var across = new Vector2(along.y, -along.x);
                mesh.AddVert(_points[i] - across * (half + Fade), clear, Vector2.zero);
                mesh.AddVert(_points[i] - across * half, line, Vector2.zero);
                mesh.AddVert(_points[i] + across * half, line, Vector2.zero);
                mesh.AddVert(_points[i] + across * (half + Fade), clear, Vector2.zero);
            }

            for (int i = 0; i < count; i++)
            {
                int here = first + i * 4;
                int next = first + (i + 1) % count * 4;
                for (int strip = 0; strip < 3; strip++)
                {
                    mesh.AddTriangle(here + strip, next + strip, next + strip + 1);
                    mesh.AddTriangle(here + strip, next + strip + 1, here + strip + 1);
                }
            }
        }

        private void AddBar(VertexHelper mesh, Vector2 along, float halfLength, float halfThickness, Color bar)
        {
            Vector2 length = new Vector2(along.y, -along.x) * halfLength;
            Vector2 thickness = along * halfThickness;
            int first = mesh.currentVertCount;
            mesh.AddVert(_points[0] - length - thickness, bar, Vector2.zero);
            mesh.AddVert(_points[0] - length + thickness, bar, Vector2.zero);
            mesh.AddVert(_points[0] + length + thickness, bar, Vector2.zero);
            mesh.AddVert(_points[0] + length - thickness, bar, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
