using System;
using System.Collections.Generic;
using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// The table on the finish screen: place, driver, time, and best Lap, with
    /// the winner's total and everybody else's gap to it. It is given the whole
    /// field every frame and only rewrites the rows that changed.
    /// </summary>
    public sealed class ResultsTable : MonoBehaviour
    {
        /// <summary>The parts of one row, wired by the scene builder.</summary>
        [Serializable]
        public struct Row
        {
            public Image Background;
            public Text Place;
            public Text Driver;
            public Text Time;
            public Text BestLap;
        }

        private const float PlayerRowAlpha = 0.42f;
        private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.05f);
        private static readonly Color FinishedColor = Color.white;
        private static readonly Color RacingColor = new Color(0.68f, 0.73f, 0.79f);

        [SerializeField] private Row[] _rows = new Row[0];

        private Color _playerColor = new Color(0.12f, 0.75f, 0.69f);
        private RaceResult[] _shown;
        private float _shownWinner = -1f;

        /// <summary>Wires the rows when the scene is built from the editor.</summary>
        public void Configure(Row[] rows)
        {
            _rows = rows;
        }

        /// <summary>Marks the player's row in the colour of their car, from the next result on.</summary>
        public void SetPlayerColor(Color color)
        {
            _playerColor = color;
            _shown = null;
        }

        /// <summary>Shows the field in the order given, first place first.</summary>
        public void Show(IReadOnlyList<RaceResult> results)
        {
            int count = Mathf.Min(results?.Count ?? 0, _rows.Length);
            float winner = count > 0 ? results[0].TotalTime : 0f;
            bool everything = _shown == null || winner != _shownWinner;
            _shown ??= new RaceResult[_rows.Length];
            _shownWinner = winner;

            for (int i = 0; i < _rows.Length; i++)
            {
                RaceResult result = i < count ? results[i] : default;
                if (everything || !result.Equals(_shown[i]))
                {
                    _shown[i] = result;
                    Write(_rows[i], i, result, winner);
                }
            }
        }

        private void Write(Row row, int index, RaceResult result, float winner)
        {
            bool used = result.Driver != null;
            row.Background.gameObject.SetActive(used);
            if (!used)
            {
                return;
            }

            row.Background.color = result.IsPlayer
                ? new Color(_playerColor.r, _playerColor.g, _playerColor.b, PlayerRowAlpha)
                : RowColor;
            row.Place.text = (index + 1).ToString();
            row.Driver.text = result.Driver.ToUpperInvariant();
            row.Driver.fontStyle = result.IsPlayer ? FontStyle.Bold : FontStyle.Normal;
            row.Time.text = !result.HasFinished ? "STILL RACING"
                : index == 0 || winner <= 0f ? RaceClock.Format(result.TotalTime)
                : RaceClock.FormatDifference(RaceClock.HundredthsBetween(result.TotalTime, winner));
            row.Time.color = result.HasFinished ? FinishedColor : RacingColor;
            row.BestLap.text = result.BestLap > 0f ? RaceClock.Format(result.BestLap) : "--:--.--";
        }
    }
}
