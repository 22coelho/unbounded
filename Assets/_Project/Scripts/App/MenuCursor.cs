using System;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Moves through the rows of a menu. The vertical axis steps the row on each
    /// push. The horizontal axis acts on the row at once, and repeats while held
    /// if the row is a value. A push that selected a row does nothing sideways
    /// until it is back at centre.
    /// </summary>
    public sealed class MenuCursor
    {
        private const float Threshold = 0.5f;
        private const float RepeatDelay = 0.35f;
        private const float RepeatInterval = 0.1f;

        private readonly int _rows;
        private readonly Predicate<int> _isAction;
        private readonly bool _wraps;
        private bool _axisHeld;
        private bool _verticalHeld;
        private bool _pushSpent;
        private float _repeat;

        /// <param name="isAction">Tells the rows that do something once from those that hold a value.</param>
        /// <param name="wraps">Whether a step past the last row goes to the first, and the other way round.</param>
        public MenuCursor(int rows, Predicate<int> isAction, bool wraps = true)
        {
            _rows = rows;
            _isAction = isAction;
            _wraps = wraps;
        }

        public int Row { get; private set; }

        /// <summary>Goes to a row and forgets every push so far.</summary>
        public void Reset(int row = 0)
        {
            Row = row;
            _axisHeld = false;
            _verticalHeld = false;
            _pushSpent = false;
            _repeat = 0f;
        }

        /// <summary>Reads one frame of input. Returns -1 or 1 when the row is to act in that direction.</summary>
        public int Step(Vector2 navigate, float seconds)
        {
            if (navigate == Vector2.zero)
            {
                _pushSpent = false;
            }

            // In a diagonal push the larger axis counts, and a tie selects,
            // because moving a row loses nothing.
            if (Mathf.Abs(navigate.y) > Threshold)
            {
                if (!_verticalHeld && Mathf.Abs(navigate.y) >= Mathf.Abs(navigate.x))
                {
                    _verticalHeld = true;
                    _pushSpent = true;
                    int next = Row + (navigate.y > 0f ? -1 : 1);
                    Row = _wraps ? (next + _rows) % _rows : Mathf.Clamp(next, 0, _rows - 1);
                }
            }
            else
            {
                _verticalHeld = false;
            }

            if (_pushSpent || Mathf.Abs(navigate.x) <= Threshold)
            {
                _axisHeld = false;
                return 0;
            }

            int direction = navigate.x > 0f ? 1 : -1;
            if (!_axisHeld)
            {
                _axisHeld = true;
                _repeat = RepeatDelay;
                return direction;
            }

            _repeat -= seconds;
            if (_isAction(Row) || _repeat > 0f)
            {
                return 0;
            }

            _repeat = RepeatInterval;
            return direction;
        }
    }
}
