using Unbounded.Core;
using Unbounded.UI;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// The screen for choosing a car. Every change shows on the player's own car
    /// at once; the Race flow decides what a choice leads to. It holds nothing
    /// still by itself: the cars must be standing or frozen while it is open.
    /// </summary>
    public sealed class CarScreen : MonoBehaviour
    {
        public enum Outcome
        {
            StillChoosing,
            Back,
            Done
        }

        [SerializeField] private CarScreenPanel _panel;
        [SerializeField] private CarPreviewCamera _preview;

        private readonly MenuCursor _cursor =
            new MenuCursor(CarScreenPanel.Rows, row => row == CarScreenPanel.RaceRow);

        private PlayerCarLook _look;

        public bool IsOpen { get; private set; }

        /// <summary>Wires the screen when the scene is built from the editor.</summary>
        public void Configure(CarScreenPanel panel, CarPreviewCamera preview)
        {
            _panel = panel;
            _preview = preview;
        }

        /// <param name="doneLabel">What the last row says, which is what choosing leads to.</param>
        public void Open(PlayerCarLook look, string doneLabel = "RACE")
        {
            _panel.DoneLabel = doneLabel;
            _look = look;
            _cursor.Reset();
            IsOpen = true;
            _panel.gameObject.SetActive(true);
            _panel.Show(_look.Choice, _cursor.Row);
            _preview.Begin(_look);
            _preview.Step(0f, _panel.Share);
        }

        public void Close()
        {
            IsOpen = false;
            _panel.gameObject.SetActive(false);
            _preview.End();
        }

        /// <summary>Reads one frame of input and moves the camera on.</summary>
        public Outcome Step(PlayerInputReader input)
        {
            if (input.BackPressed || input.PausePressed)
            {
                return Outcome.Back;
            }

            int direction = _cursor.Step(input.MenuNavigate, Time.unscaledDeltaTime);
            if (_cursor.Row == CarScreenPanel.RaceRow && (direction != 0 || input.ConfirmPressed))
            {
                return Outcome.Done;
            }

            if (direction != 0)
            {
                _look.Show(_cursor.Row == CarScreenPanel.CarRow
                    ? _look.Choice.StepBody(direction)
                    : _look.Choice.StepPaint(direction));
            }

            _panel.Show(_look.Choice, _cursor.Row);
            _preview.Step(Time.unscaledDeltaTime, _panel.Share);
            return Outcome.StillChoosing;
        }
    }
}
