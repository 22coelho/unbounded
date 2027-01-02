using System.Collections.Generic;
using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The finish screen: the whole field in a table, the player's own Race beside it, and what to do next.</summary>
    public sealed class FinishPanel : MonoBehaviour
    {
        public const int AgainRow = 0;
        public const int MainMenuRow = 1;
        public const int QuitRow = 2;
        public const int Rows = 3;

        private static readonly string[] Endings = { "TH", "ST", "ND", "RD" };

        [SerializeField] private MenuTile[] _tiles = new MenuTile[0];
        [SerializeField] private ResultsTable _results;
        [SerializeField] private Text _track;
        [SerializeField] private Text _place;
        [SerializeField] private Text _ending;
        [SerializeField] private Text _time;
        [SerializeField] private Text[] _laps = new Text[0];
        [SerializeField] private GameObject[] _tags = new GameObject[0];

        private int _shownPlace;

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        /// <param name="laps">The time of each Lap.</param>
        /// <param name="tags">The mark beside each Lap's time that says it is the best one.</param>
        public void Configure(MenuTile[] tiles, ResultsTable results, Text track, Text place, Text ending, Text time,
            Text[] laps, GameObject[] tags)
        {
            _tiles = tiles;
            _results = results;
            _track = track;
            _place = place;
            _ending = ending;
            _time = time;
            _laps = laps;
            _tags = tags;
        }

        public void Select(int selected) => MenuTile.Select(_tiles, selected);

        /// <summary>Keeps the table up to date while the others are still racing.</summary>
        public void ShowResults(IReadOnlyList<RaceResult> results)
        {
            _results.Show(results);
            for (int i = 0; i < (results?.Count ?? 0); i++)
            {
                if (results[i].IsPlayer)
                {
                    ShowPlace(i + 1);
                }
            }
        }

        private void ShowPlace(int place)
        {
            if (place == _shownPlace)
            {
                return;
            }

            _shownPlace = place;
            _place.text = place.ToString();
            bool teen = place / 10 % 10 == 1;
            _ending.text = Endings[teen || place % 10 > 3 ? 0 : place % 10];
        }

        /// <summary>Writes the player's own times. The Lap that equals a new best Lap is marked.</summary>
        public void ShowTimes(string track, float total, IReadOnlyList<float> laps, bool newBest, float bestLap)
        {
            _track.text = MenuPanel.Title(track);
            _time.text = RaceClock.Format(total);
            for (int i = 0; i < _laps.Length; i++)
            {
                bool driven = laps != null && i < laps.Count;
                _laps[i].text = MenuPanel.Time(driven, driven ? laps[i] : 0f);
                _tags[i].SetActive(driven && newBest &&
                    RaceClock.Hundredths(laps[i]) == RaceClock.Hundredths(bestLap));
            }
        }
    }
}
