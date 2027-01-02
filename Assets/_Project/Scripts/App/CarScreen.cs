using Unbounded.Core;
using Unbounded.UI;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// The screen for choosing a car: sideways for the car, up and down for its
    /// colour. Every change shows on the player's own car at once. It opens from
    /// the main screen only, where the cars stand on the Grid, so nobody changes
    /// car in the middle of a Race.
    /// </summary>
    public sealed class CarScreen : MonoBehaviour
    {
        [SerializeField] private CarScreenPanel _panel;
        [SerializeField] private CarPreviewCamera _preview;

        private readonly MenuCursor _cars = new MenuCursor(CarChoice.Bodies.Count);

        private PlayerCarLook _look;

        public bool IsOpen { get; private set; }

        /// <summary>Wires the screen when the scene is built from the editor.</summary>
        public void Configure(CarScreenPanel panel, CarPreviewCamera preview)
        {
            _panel = panel;
            _preview = preview;
        }

        public void Open(PlayerCarLook look)
        {
            _look = look;
            _cars.Reset(look.Choice.Body);
            IsOpen = true;
            _panel.gameObject.SetActive(true);
            _panel.Show(_look.Choice);
            _preview.Begin(_look);
            _preview.Step(0f, _panel.Free);
        }

        public void Close()
        {
            IsOpen = false;
            _panel.gameObject.SetActive(false);
            _preview.End();
        }

        /// <summary>Reads one frame of input and moves the camera on.</summary>
        public ChoiceOutcome Step(PlayerInputReader input)
        {
            if (input.BackPressed || input.PausePressed)
            {
                return ChoiceOutcome.Back;
            }

            if (input.ConfirmPressed)
            {
                return ChoiceOutcome.Done;
            }

            // Down goes on to the next colour, as it goes down a list.
            int up = _cars.Step(input.MenuNavigate, Time.unscaledDeltaTime);
            CarChoice choice = new CarChoice(_cars.Row, _look.Choice.Paint).StepPaint(-up);
            if (!choice.Equals(_look.Choice))
            {
                _look.Show(choice);
                _panel.Show(choice);
            }

            _preview.Step(Time.unscaledDeltaTime, _panel.Free);
            return ChoiceOutcome.StillChoosing;
        }
    }

    /// <summary>What one frame on the car or Track screen came to.</summary>
    public enum ChoiceOutcome
    {
        StillChoosing,
        Back,
        Done
    }
}
