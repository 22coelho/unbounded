using System.Collections.Generic;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Processors;

namespace Unbounded.App
{
    /// <summary>
    /// Reads the Drive action map and feeds the car. Kept in the composition
    /// assembly so the Vehicle assembly stays free of input-system details.
    /// Driving input can be gated off, so the Countdown can hold the car and
    /// the finish or pause screens can take the controls away.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        // Wide, so steering a little or a worn stick never moves the menu.
        private static readonly StickDeadzoneProcessor MenuStickDeadzone =
            new StickDeadzoneProcessor { min = 0.35f, max = 0.9f };

        /// <summary>Brake from which turning becomes a drift, so a light trigger still only slows the car.</summary>
        private const float DriftBrake = 0.5f;

        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private CarController _car;
        [SerializeField] private LapProgressTracker _lapProgress;

        private readonly FinishStop _finishStop = new FinishStop();
        private readonly HashSet<InputControl> _heldFromRace = new HashSet<InputControl>();
        private bool _stopping;

        private InputActionMap _driveMap;
        private InputActionMap _menuMap;
        private InputAction _steer;
        private InputAction _throttle;
        private InputAction _brake;
        private InputAction _nitro;
        private bool _nitroHeldFromMenu;
        private InputAction _handbrake;
        private InputAction _reset;
        private InputAction _pause;
        private InputAction _quit;
        private InputAction _navigate;
        private InputAction _clearBest;
        private InputAction _confirm;
        private InputAction _back;
        private bool _steeringByKey;

        /// <summary>The car this reader drives.</summary>
        public CarController Car => _car;

        /// <summary>Whether throttle, steering, brake, and reset reach the car.</summary>
        public bool ControlsEnabled { get; set; } = true;

        /// <summary>
        /// Whether the car is being brought to rest on the Road, once the Race is
        /// over and the player no longer drives it.
        /// </summary>
        public bool Stopping
        {
            get => _stopping;
            set
            {
                if (value == _stopping)
                {
                    return;
                }

                _stopping = value;
                _finishStop.Reset();
                if (_car != null)
                {
                    _car.SetInput(default);
                }
            }
        }

        /// <summary>
        /// How sharply the car answers steering. It curves the stick, softer near
        /// centre below one and sharper above. A key has no middle to curve, so
        /// it scales how fast the wheels turn instead. One changes neither, and
        /// full lock is always full lock.
        /// </summary>
        public float SteeringSensitivity { get; set; } = 1f;

        /// <summary>The Pause button was pressed this frame. Read while paused too.</summary>
        public bool PausePressed { get; private set; }

        /// <summary>The Quit button was pressed this frame. Read while paused too.</summary>
        public bool QuitPressed { get; private set; }

        /// <summary>The Reset button was pressed this frame.</summary>
        public bool ResetPressed { get; private set; }

        /// <summary>
        /// Menu movement this frame: X moves along the tiles, Y changes a value. It
        /// leaves out the controls <see cref="IgnoreHeldMenuControls"/> silenced.
        /// </summary>
        public Vector2 MenuNavigate { get; private set; }

        /// <summary>The clear-best-Lap button was pressed this frame.</summary>
        public bool ClearBestPressed { get; private set; }

        /// <summary>The confirm button was pressed this frame, for the rows that do something.</summary>
        public bool ConfirmPressed { get; private set; }

        /// <summary>The button that leaves the car screen was pressed this frame. Pause leaves it too.</summary>
        public bool BackPressed { get; private set; }

        /// <summary>Wires the reader when the scene is built from the editor.</summary>
        public void Configure(InputActionAsset actions, CarController car, LapProgressTracker lapProgress)
        {
            _actions = actions;
            _car = car;
            _lapProgress = lapProgress;
        }

        /// <summary>
        /// Silences every menu control held right now until it is released. The
        /// driving controls share the menu's keys and stick, so one still held
        /// from the Race is not a press. Each key, D-pad and stick counts on its
        /// own, because two opposed keys add up to nothing while both are down.
        /// </summary>
        public void IgnoreHeldMenuControls()
        {
            _heldFromRace.Clear();
            if (_navigate == null)
            {
                return;
            }

            foreach (InputControl control in _navigate.controls)
            {
                if (ReadMenuControl(control) != Vector2.zero)
                {
                    _heldFromRace.Add(control);
                }
            }
        }

        /// <summary>
        /// Silences a held Nitro button until it is released: it is Confirm in
        /// the menus, and the press that resumes the Race is not one for Nitro.
        /// </summary>
        public void IgnoreHeldNitro() => _nitroHeldFromMenu = true;

        private Vector2 ReadMenuNavigate()
        {
            Vector2 sum = Vector2.zero;
            if (_navigate == null)
            {
                return sum;
            }

            foreach (InputControl control in _navigate.controls)
            {
                Vector2 value = ReadMenuControl(control);
                if (_heldFromRace.Contains(control))
                {
                    // A key can come up and go down again within one frame.
                    bool pressedAgain = control is ButtonControl key && key.wasPressedThisFrame;
                    if (value != Vector2.zero && !pressedAgain)
                    {
                        continue;
                    }

                    _heldFromRace.Remove(control);
                }

                sum += value;
            }

            return new Vector2(Mathf.Clamp(sum.x, -1f, 1f), Mathf.Clamp(sum.y, -1f, 1f));
        }

        /// <summary>Where one control points the menu, or zero while it is at rest.</summary>
        private Vector2 ReadMenuControl(InputControl control)
        {
            switch (control)
            {
                case StickControl stick:
                    return MenuStickDeadzone.Process(stick.ReadValue());
                case Vector2Control pad:
                    return pad.ReadValue();
                case ButtonControl key when key.isPressed:
                    // The name of a key's binding is the direction it stands for.
                    switch (_navigate.bindings[_navigate.GetBindingIndexForControl(key)].name)
                    {
                        case "up": return Vector2.up;
                        case "down": return Vector2.down;
                        case "left": return Vector2.left;
                        case "right": return Vector2.right;
                    }

                    break;
            }

            return Vector2.zero;
        }

        private void Awake()
        {
            if (_actions == null || _car == null)
            {
                enabled = false;
                return;
            }

            _driveMap = _actions.FindActionMap("Drive", false);
            if (_driveMap == null)
            {
                Debug.LogError("The driving action asset is missing its Drive map.", this);
                enabled = false;
                return;
            }

            _steer = _driveMap.FindAction("Steer", true);
            _throttle = _driveMap.FindAction("Throttle", true);
            _brake = _driveMap.FindAction("Brake", true);
            _nitro = _driveMap.FindAction("Nitro", true);
            _handbrake = _driveMap.FindAction("Handbrake", true);
            _reset = _driveMap.FindAction("Reset", true);
            _pause = _driveMap.FindAction("Pause", true);
            _quit = _driveMap.FindAction("Quit", true);

            _menuMap = _actions.FindActionMap("Menu", false);
            if (_menuMap != null)
            {
                _navigate = _menuMap.FindAction("Navigate", true);
                _clearBest = _menuMap.FindAction("ClearBest", true);
                _confirm = _menuMap.FindAction("Confirm", true);
                _back = _menuMap.FindAction("Back", true);
            }
        }

        private void OnEnable()
        {
            _driveMap?.Enable();
            _menuMap?.Enable();
        }

        private void OnDisable()
        {
            _driveMap?.Disable();
            _menuMap?.Disable();
            if (_car != null)
            {
                _car.SetInput(default);
            }
        }

        private void FixedUpdate()
        {
            if (_stopping && !ControlsEnabled && _car != null && _lapProgress != null)
            {
                _car.SetInput(_finishStop.Step(_lapProgress.Track, _car,
                    _car.GetComponent<Rigidbody>(), Time.fixedDeltaTime));
            }
        }

        private void Update()
        {
            PausePressed = _pause != null && _pause.WasPressedThisFrame();
            QuitPressed = _quit != null && _quit.WasPressedThisFrame();
            ResetPressed = _reset != null && _reset.WasPressedThisFrame();
            MenuNavigate = ReadMenuNavigate();
            ClearBestPressed = _clearBest != null && _clearBest.WasPressedThisFrame();
            ConfirmPressed = _confirm != null && _confirm.WasPressedThisFrame();
            BackPressed = _back != null && _back.WasPressedThisFrame();

            if (_car == null)
            {
                return;
            }

            if (!ControlsEnabled)
            {
                if (!_stopping)
                {
                    _car.SetInput(default);
                }

                return;
            }

            if (ResetPressed && _lapProgress != null)
            {
                _lapProgress.ResetCar();
                _car.GetComponent<DriftEffects>()?.ClearMarks();
            }

            _nitroHeldFromMenu &= _nitro.IsPressed();

            // Only a real reading changes the device, so a released key centres
            // the wheels at the rate it turned them.
            float steer = Mathf.Clamp(_steer.ReadValue<float>(), -1f, 1f);
            if (steer != 0f)
            {
                _steeringByKey = _steer.activeControl?.device is Keyboard;
            }

            float brake = Mathf.Clamp01(_brake.ReadValue<float>());
            _car.SetInput(new HandlingInput
            {
                Steer = SteeringCurve.Apply(steer, SteeringSensitivity),
                SteeringRateScale = _steeringByKey ? SteeringSensitivity : 1f,
                Throttle = Mathf.Clamp01(_throttle.ReadValue<float>()),
                Brake = brake,
                Drift = brake > DriftBrake,
                Nitro = _nitro.IsPressed() && !_nitroHeldFromMenu,
                Handbrake = _handbrake != null && _handbrake.IsPressed()
            });
        }
    }
}
