using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Moves along the tiles of a menu. Sideways steps to the next tile on each
    /// push. Up and down change the value of the selected tile at once, and
    /// repeat while held. A push that selected a tile changes nothing until it
    /// is back at centre.
    /// </summary>
    public sealed class MenuCursor
    {
        private const float Threshold = 0.5f;
        private const float RepeatDelay = 0.35f;
        private const float RepeatInterval = 0.1f;

        private readonly int _rows;
        private readonly bool _wraps;
        private bool _valueHeld;
        private bool _selectHeld;
        private bool _pushSpent;
        private float _repeat;

        /// <param name="wraps">Whether a step past the last tile goes to the first, and the other way round.</param>
        public MenuCursor(int rows, bool wraps = true)
        {
            _rows = rows;
            _wraps = wraps;
        }

        /// <summary>The selected tile, counting from zero on the left.</summary>
        public int Row { get; private set; }

        /// <summary>Goes to a tile and forgets every push so far.</summary>
        public void Reset(int row = 0)
        {
            Row = row;
            _valueHeld = false;
            _selectHeld = false;
            _pushSpent = false;
            _repeat = 0f;
        }

        /// <summary>Reads one frame of input. Returns 1 when the value is to go up, -1 when it is to go down.</summary>
        public int Step(Vector2 navigate, float seconds)
        {
            if (navigate == Vector2.zero)
            {
                _pushSpent = false;
            }

            // In a diagonal push the larger axis counts, and a tie selects,
            // because moving along loses nothing.
            if (Mathf.Abs(navigate.x) > Threshold)
            {
                if (!_selectHeld && Mathf.Abs(navigate.x) >= Mathf.Abs(navigate.y))
                {
                    _selectHeld = true;
                    _pushSpent = true;
                    int next = Row + (navigate.x > 0f ? 1 : -1);
                    Row = _wraps ? (next + _rows) % _rows : Mathf.Clamp(next, 0, _rows - 1);
                }
            }
            else
            {
                _selectHeld = false;
            }

            if (_pushSpent || Mathf.Abs(navigate.y) <= Threshold)
            {
                _valueHeld = false;
                return 0;
            }

            int direction = navigate.y > 0f ? 1 : -1;
            if (!_valueHeld)
            {
                _valueHeld = true;
                _repeat = RepeatDelay;
                return direction;
            }

            _repeat -= seconds;
            if (_repeat > 0f)
            {
                return 0;
            }

            _repeat = RepeatInterval;
            return direction;
        }
    }
}
