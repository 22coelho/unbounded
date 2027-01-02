using Unbounded.Core;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>The menu for choosing a car and its colour, with a bar for each of the car's stats.</summary>
    public sealed class CarScreenPanel : MenuPanel
    {
        [SerializeField] private MenuTile[] _cars = new MenuTile[0];
        [SerializeField] private Text _name;
        [SerializeField] private Text _count;
        [SerializeField] private Text _paint;
        [SerializeField] private Image[] _rings = new Image[0];
        [SerializeField] private RectTransform[] _bars = new RectTransform[0];

        /// <summary>Wires the panel when the scene is built from the editor.</summary>
        /// <param name="rings">The edge round each colour, in the order of the colours.</param>
        /// <param name="bars">A fill for each stat, in the order of <see cref="CarStats.Names"/>.</param>
        public void Configure(RectTransform left, RectTransform bottom, MenuTile[] cars, Text name, Text count,
            Text paint, Image[] rings, RectTransform[] bars)
        {
            Configure(left, null, bottom);
            _cars = cars;
            _name = name;
            _count = count;
            _paint = paint;
            _rings = rings;
            _bars = bars;
            Show(CarChoice.Default);
        }

        public void Show(CarChoice choice)
        {
            MenuTile.Select(_cars, choice.Body);
            _name.text = choice.BodyName;
            _count.text = choice.Body + 1 + " of " + CarChoice.Bodies.Count;
            _paint.text = Title(choice.PaintName);
            for (int i = 0; i < _rings.Length; i++)
            {
                _rings[i].enabled = i == choice.Paint;
            }

            CarStats stats = CarStats.For(choice);
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i].anchorMax = new Vector2(stats.Bar(i), 1f);
            }
        }
    }
}
