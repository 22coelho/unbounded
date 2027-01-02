using System.Globalization;
using Unbounded.Core;
using Unbounded.Track;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// The menu for choosing a Track: a picture of each, its map, and its
    /// facts. Nothing is loaded until the player has chosen.
    /// </summary>
    public sealed class TrackScreenPanel : MenuPanel
    {
        private const float MapMargin = 12f;

        [SerializeField] private MenuTile[] _tracks = new MenuTile[0];
        [SerializeField] private RawImage _picture;
        [SerializeField] private Texture2D[] _pictures = new Texture2D[0];
        [SerializeField] private TrackOutline _map;
        [SerializeField] private Text _about;
        [SerializeField] private Text _length;
        [SerializeField] private Text _corners;
        [SerializeField] private Text _bestLap;
        [SerializeField] private Text _done;

        private int _shown = -1;

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        /// <param name="pictures">A picture of each Track, in the order of <see cref="TrackChoice.All"/>.</param>
        public void Configure(RectTransform left, RectTransform bottom, MenuTile[] tracks, RawImage picture,
            Texture2D[] pictures, TrackOutline map, Text about, Text length, Text corners, Text bestLap, Text done)
        {
            Configure(left, null, bottom);
            _tracks = tracks;
            _picture = picture;
            _pictures = pictures;
            _map = map;
            _about = about;
            _length = length;
            _corners = corners;
            _bestLap = bestLap;
            _done = done;
        }

        public void Show(TrackChoice track, bool hasBestLap, float bestLap)
        {
            _bestLap.text = Time(hasBestLap, bestLap);
            if (track.Index == _shown)
            {
                return;
            }

            _shown = track.Index;
            MenuTile.Select(_tracks, track.Index);
            _picture.texture = _pictures[track.Index];
            _about.text = track.About;
            _corners.text = TrackLayout.CornerCount(track).ToString();
            _done.text = "DONE";

            TrackPath path = TrackPath.FromControlPoints(TrackLayout.For(track));
            _length.text = (path.Length / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km";
            _map.Show(TrackMap.OutlineOf(path, _map.rectTransform.rect.size - 2f * MapMargin * Vector2.one, out _, out _));
        }

        /// <summary>Says that the chosen Track is on its way, which takes a moment.</summary>
        public void ShowLoading() => _done.text = "LOADING";
    }
}
