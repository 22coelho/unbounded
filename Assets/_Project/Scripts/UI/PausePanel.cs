using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The pause screen: how the Race stands, and a row of tiles with the two settings among them.</summary>
    public sealed class PausePanel : MonoBehaviour
    {
        public const int ResumeRow = 0;
        public const int RestartRow = 1;
        public const int VolumeRow = 2;
        public const int SteeringRow = 3;
        public const int MainMenuRow = 4;
        public const int Rows = 5;

        [SerializeField] private MenuTile[] _tiles = new MenuTile[0];
        [SerializeField] private Text _lap;
        [SerializeField] private Text _position;
        [SerializeField] private Text _time;
        [SerializeField] private Text _bestLap;

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        public void Configure(MenuTile[] tiles, Text lap, Text position, Text time, Text bestLap)
        {
            _tiles = tiles;
            _lap = lap;
            _position = position;
            _time = time;
            _bestLap = bestLap;
        }

        public void ShowStandings(string track, int lap, int laps, int position, int field, float time)
        {
            _tiles[ResumeRow].WriteCaption(MenuPanel.Title(track));
            _lap.text = lap + " of " + laps;
            _position.text = position + " of " + field;
            _time.text = MenuPanel.Time(true, time);
        }

        public void ShowMenu(GameSettings settings, int selected, bool hasBestLap, float bestLap)
        {
            MenuTile.WriteSettings(_tiles[VolumeRow], _tiles[SteeringRow], settings);
            MenuTile.Select(_tiles, selected);
            _bestLap.text = MenuPanel.Time(hasBestLap, bestLap);
        }
    }
}
