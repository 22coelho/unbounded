using Unbounded.Track;
using UnityEngine;

namespace Unbounded.UI
{
    /// <summary>
    /// A small map of the Track with a dot for every car. The outline comes from
    /// the Centreline itself, seen from above, so it always matches the circuit.
    /// </summary>
    public sealed class TrackMap : MonoBehaviour
    {
        /// <summary>Metres between two points of the outline.</summary>
        private const float SampleSpacing = 6f;

        /// <summary>Room left round the outline for the dots and the start line.</summary>
        private const float Margin = 14f;

        [SerializeField] private TrackRoot _track;
        [SerializeField] private TrackOutline _outline;
        [SerializeField] private Transform[] _cars = new Transform[0];
        [SerializeField] private MapDot[] _dots = new MapDot[0];

        private TrackPath _drawn;
        private Vector2 _centre;
        private float _scale;

        /// <summary>Wires the map when the scene is built from the editor.</summary>
        public void Configure(TrackRoot track, TrackOutline outline, Transform[] cars, MapDot[] dots)
        {
            _track = track;
            _outline = outline;
            _cars = cars;
            _dots = dots;
        }

        /// <summary>Colours the player's dot, which is the last one.</summary>
        public void SetPlayerColor(Color color)
        {
            if (_dots.Length > 0)
            {
                _dots[_dots.Length - 1].color = color;
            }
        }

        /// <summary>Where a place in the world is on the map, from the map's centre.</summary>
        public Vector2 PointOf(Vector3 world)
        {
            Vector3 local = _track.transform.InverseTransformPoint(world);
            return (new Vector2(local.x, local.z) - _centre) * _scale;
        }

        // After the cars have moved.
        private void LateUpdate()
        {
            TrackPath path = _track != null ? _track.Path : null;
            if (path == null || _outline == null)
            {
                return;
            }

            if (path != _drawn)
            {
                Draw(path);
            }

            for (int i = 0; i < _dots.Length; i++)
            {
                bool there = _cars[i] != null;
                if (_dots[i].enabled != there)
                {
                    _dots[i].enabled = there;
                }

                if (there)
                {
                    _dots[i].rectTransform.anchoredPosition = PointOf(_cars[i].position);
                }
            }
        }

        private void Draw(TrackPath path)
        {
            _drawn = path;
            _outline.Show(OutlineOf(
                path, ((RectTransform)transform).rect.size - 2f * Margin * Vector2.one, out _centre, out _scale));
        }

        /// <summary>The Centreline from above, as large as fits in a room round the middle.</summary>
        public static Vector2[] OutlineOf(TrackPath path, Vector2 room, out Vector2 centre, out float scale)
        {
            var points = new Vector2[Mathf.Max(8, Mathf.CeilToInt(path.Length / SampleSpacing))];
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 at = path.SamplePosition(path.Length * i / points.Length);
                points[i] = new Vector2(at.x, at.z);
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }

            Vector2 size = max - min;
            centre = (min + max) * 0.5f;
            scale = Mathf.Min(room.x / size.x, room.y / size.y);
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = (points[i] - centre) * scale;
            }

            return points;
        }
    }
}
