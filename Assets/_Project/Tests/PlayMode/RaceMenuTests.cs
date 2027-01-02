using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unbounded.AI;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// Steps the Input System once per frame, before the game reads it, because
    /// batch mode has no native input pump.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class TestInputPump : MonoBehaviour
    {
        public static readonly Queue<System.Action> Pending = new Queue<System.Action>();

        private void Update()
        {
            while (Pending.Count > 0)
            {
                Pending.Dequeue()();
            }

            InputSystem.Update();
        }
    }

    /// <summary>Presses real keys and sticks through the pause and finish screens.</summary>
    public sealed class RaceMenuTests
    {
        private const string VolumeKey = "settings.masterVolume";
        private const string SteeringKey = "settings.steeringSensitivity";
        private const string BestLapKey = BestLapBackup.TimeKey;
        private static readonly string[] SavedKeys = { VolumeKey, SteeringKey };

        private readonly Dictionary<string, float> _savedPrefs = new Dictionary<string, float>();
        private BestLapBackup _bestLap;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private Keyboard _keyboard;
        private Gamepad _gamepad;
        private RaceController _race;

        [SetUp]
        public void SetUp()
        {
            _bestLap = new BestLapBackup();
            _savedPrefs.Clear();
            foreach (string key in SavedKeys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    _savedPrefs[key] = PlayerPrefs.GetFloat(key);
                }
            }

            PlayerPrefs.SetFloat(VolumeKey, 0.5f);
            PlayerPrefs.SetFloat(SteeringKey, 1f);
            PlayerPrefs.SetFloat(BestLapKey, 30f);

            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            TestInputPump.Pending.Clear();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_race != null)
            {
                _race.SetPaused(false);
            }

            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            TestInputPump.Pending.Clear();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_gamepad);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;

            foreach (string key in SavedKeys)
            {
                if (_savedPrefs.TryGetValue(key, out float value))
                {
                    PlayerPrefs.SetFloat(key, value);
                }
                else
                {
                    PlayerPrefs.DeleteKey(key);
                }
            }

            _bestLap.Restore();
        }

        [UnityTest]
        public IEnumerator PausingWithThrottleAndSteeringHeldKeepsTheRace()
        {
            yield return LoadRacing();
            yield return Hold(Key.W, Key.D);
            yield return Hold(Key.W, Key.D, Key.Escape);
            yield return Hold(Key.W, Key.D);

            // Longer than the hold repeat, so a held key cannot sneak in late.
            yield return new WaitForSecondsRealtime(0.6f);
            AssertPausedAndUntouched();
        }

        [UnityTest]
        public IEnumerator PausingWithSteeringHeldKeepsTheSettings()
        {
            yield return LoadRacing();
            yield return Hold(Key.D);
            yield return Hold(Key.D, Key.Escape);
            yield return Hold(Key.D);
            yield return new WaitForSecondsRealtime(0.6f);
            AssertPausedAndUntouched();
        }

        [UnityTest]
        public IEnumerator PausingWithTheStickHeldKeepsTheRace()
        {
            yield return LoadRacing();
            var held = new GamepadState { leftStick = new Vector2(0.7f, 0.7f) };
            yield return Pad(held);
            yield return Pad(held.WithButton(GamepadButton.Start));
            yield return Pad(held);
            yield return new WaitForSecondsRealtime(0.6f);
            AssertPausedAndUntouched();

            yield return Pad(new GamepadState());
            yield return Pad(new GamepadState { leftStick = Vector2.right });
            Assert.That(Selected, Is.EqualTo("Restart"), "A fresh stick push must move on.");
        }

        [UnityTest]
        public IEnumerator PausingAgainOpensOnTheFirstRow()
        {
            yield return LoadRacing();
            yield return Tap(Key.Escape);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.Escape);
            Assert.That(_race.IsPaused, Is.False);

            yield return Hold(Key.D);
            yield return Hold(Key.D, Key.Escape);
            yield return Hold(Key.D);
            AssertPausedAndUntouched();

            yield return Hold();
            yield return Tap(Key.D);
            AssertPausedAndUntouched("Restart");
        }

        [UnityTest]
        public IEnumerator ButtonsHeldOrPressedWhileTheMenuOpensDoNothing()
        {
            yield return LoadRacing();
            yield return Hold(Key.R);
            yield return Hold(Key.R, Key.Backspace, Key.Escape);
            yield return Hold(Key.R, Key.Backspace);
            AssertPausedAndUntouched();
            Assert.That(PlayerPrefs.GetFloat(BestLapKey, 0f), Is.EqualTo(30f),
                "Opening the menu must not clear the best Lap.");

            yield return Hold(Key.R, Key.Backspace, Key.RightArrow);
            Assert.That(_race.IsPaused, Is.True, "A held reset button must not restart the Race.");

            yield return Hold();
            yield return Tap(Key.R);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown), "A fresh press must restart the Race.");
        }

        [UnityTest]
        public IEnumerator ReleasingThenPressingUsesTheMenu()
        {
            yield return LoadRacing();
            yield return Hold(Key.W, Key.D);
            yield return Hold(Key.W, Key.D, Key.Escape);

            // Each axis is released on its own: steering is free while the
            // throttle is still held.
            yield return Hold(Key.W);
            yield return Hold(Key.W, Key.D);
            AssertPausedAndUntouched("Restart");

            yield return Hold();
            yield return Tap(Key.W);
            AssertPausedAndUntouched("Restart");
            yield return Tap(Key.D);
            yield return Hold(Key.W);
            Assert.That(Volume, Is.EqualTo(0.55f).Within(0.001f), "A fresh press must adjust the volume.");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(Volume, Is.GreaterThan(0.6f), "Holding a fresh press must repeat.");

            yield return Hold();
            yield return Tap(Key.D);
            yield return Tap(Key.W);
            Assert.That(PlayerPrefs.GetFloat(SteeringKey), Is.EqualTo(1.05f).Within(0.001f),
                "Right must reach the steering.");

            yield return Tap(Key.A);
            yield return Tap(Key.A);
            yield return Tap(Key.Enter);
            Assert.That(_race.IsPaused, Is.False);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown), "Enter on RESTART must restart the Race.");
        }

        [UnityTest]
        public IEnumerator ReleasingOneOfTwoOpposedKeysDoesNothing(
            [Values("W S", "S W", "A D", "D A")] string keys)
        {
            Key released = KeyOf(keys[0]);
            Key held = KeyOf(keys[2]);
            yield return LoadRacing();
            yield return Hold(released, held);
            yield return Hold(released, held, Key.Escape);
            yield return Hold(released, held);
            yield return Hold(held);
            yield return new WaitForSecondsRealtime(0.6f);
            AssertPausedAndUntouched();

            // On to the volume, where each of the four keys does something.
            for (int i = 0; i < 2; i++)
            {
                yield return Pad(new GamepadState().WithButton(GamepadButton.DpadRight));
                yield return Pad(new GamepadState());
            }

            AssertPausedAndUntouched("Volume");

            // The released key works at once, against the one still held.
            yield return Hold(released, held);
            AssertFreshPress(released);
        }

        [UnityTest]
        public IEnumerator RollingBetweenThePedalsNeverChangesTheVolume()
        {
            yield return LoadRacing();
            yield return Hold(Key.W, Key.S, Key.D);
            yield return Hold(Key.W, Key.S, Key.D, Key.Escape);
            yield return Hold(Key.W, Key.D);
            yield return Hold(Key.W);
            yield return Hold(Key.W, Key.D);
            AssertPausedAndUntouched("Restart");
            yield return Hold(Key.W);
            yield return Hold(Key.W, Key.D);
            yield return Hold(Key.W);
            AssertPausedAndUntouched("Volume");
        }

        [UnityTest]
        public IEnumerator AFreshPressWorksWhileAnotherControlIsHeld(
            [Values("same way", "opposite", "d-pad")] string press)
        {
            Key held = press == "opposite" ? Key.A : Key.D;
            yield return LoadRacing();
            yield return Hold(held);
            yield return Hold(held, Key.Escape);
            yield return Hold(held);
            AssertPausedAndUntouched();

            switch (press)
            {
                case "same way":
                    yield return Hold(held, Key.RightArrow);
                    break;
                case "opposite":
                    yield return Hold(held, Key.D);
                    break;
                default:
                    yield return Pad(new GamepadState().WithButton(GamepadButton.DpadRight));
                    break;
            }

            AssertPausedAndUntouched("Restart");
        }

        [UnityTest]
        public IEnumerator AHeldKeyPressedAgainWithinOneFrameIsAFreshPress()
        {
            yield return LoadRacing();
            yield return Hold(Key.D);
            yield return Hold(Key.D, Key.Escape);
            yield return Hold(Key.D);
            AssertPausedAndUntouched();

            TestInputPump.Pending.Enqueue(() => InputSystem.QueueStateEvent(_keyboard, new KeyboardState()));
            yield return Hold(Key.D);
            AssertPausedAndUntouched("Restart");
        }

        [UnityTest]
        public IEnumerator AHeldStickMustComeBackToCentre([Values(0.6f, 0.9f)] float held)
        {
            yield return LoadRacing();
            var state = new GamepadState { leftStick = new Vector2(held, 0f) };
            yield return Pad(state);
            yield return Pad(state.WithButton(GamepadButton.Start));
            yield return Pad(state);

            // Moved about, but never near centre.
            foreach (float x in new[] { 0.68f, 0.5f, 1f })
            {
                yield return Pad(new GamepadState { leftStick = new Vector2(x, 0f) });
                AssertPausedAndUntouched();
            }

            // The D-pad is another control, so it works at once.
            yield return Pad(new GamepadState { leftStick = Vector2.right }.WithButton(GamepadButton.DpadRight));
            AssertPausedAndUntouched("Restart");

            // A worn stick rests a little off centre.
            yield return Pad(new GamepadState { leftStick = new Vector2(0.2f, 0f) });
            yield return Pad(new GamepadState { leftStick = Vector2.right });
            AssertPausedAndUntouched("Volume");
        }

        [UnityTest]
        public IEnumerator ADiagonalPushSelectsATileWithoutChangingIt(
            [Values("d-pad", "keys", "stick 40", "stick 35")] string push)
        {
            yield return LoadRacing();
            yield return Tap(Key.Escape);
            yield return Tap(Key.RightArrow);
            yield return PushUpAndRight(push);
            AssertPausedAndUntouched("Volume");

            // Longer than the hold repeat, then rolled upwards without letting go.
            yield return new WaitForSecondsRealtime(0.6f);
            yield return PushUp(push);
            yield return new WaitForSecondsRealtime(0.6f);
            AssertPausedAndUntouched("Volume");

            yield return Hold();
            yield return Pad(new GamepadState());
            yield return PushUp(push);
            Assert.That(Volume, Is.EqualTo(0.55f).Within(0.001f), "A fresh push must change it.");
        }

        [UnityTest]
        public IEnumerator AMostlyUpwardPushAdjustsWithoutChangingTheTile()
        {
            yield return LoadRacing();
            yield return Tap(Key.Escape);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.RightArrow);
            yield return Pad(new GamepadState { leftStick = new Vector2(0.6f, 0.8f) });
            Assert.That(_race.IsPaused, Is.True);
            Assert.That(Volume, Is.EqualTo(0.55f).Within(0.001f));
            Assert.That(Selected, Is.EqualTo("Volume"));
        }

        [UnityTest]
        public IEnumerator ResumeGoesOnWithoutSpendingNitro([Values] bool gamepad)
        {
            yield return LoadRacing();
            CarController car = Object.FindAnyObjectByType<PlayerInputReader>().Car;
            yield return Tap(Key.Escape);
            var confirm = new GamepadState().WithButton(GamepadButton.A);
            yield return gamepad ? Pad(confirm) : Hold(Key.Enter);
            Assert.That(_race.IsPaused, Is.False);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
            Assert.That(car.CurrentInput.Nitro, Is.False, "The press that resumed is not one for Nitro.");
            if (gamepad)
            {
                yield return Pad(new GamepadState());
                yield return Pad(confirm);
                Assert.That(car.CurrentInput.Nitro, Is.True);
            }
        }

        [UnityTest]
        public IEnumerator TheFinishTilesListenOnlyAfterAMoment([Values("Again", "Main Menu", "Quit")] string choice)
        {
            yield return LoadRacing();
            int quits = 0;
            _race.ExitGame = () => quits++;
            for (int lap = 0; lap < _race.Race.TotalLaps; lap++)
            {
                _race.Race.CompleteLap();
            }

            yield return Tap(Key.D);
            yield return Tap(Key.Enter);
            yield return Hold(Key.D);
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished), "A press for the car must choose nothing.");
            Assert.That(Selected, Is.EqualTo("Again"));

            yield return Hold();
            while (Selected != choice)
            {
                string before = Selected;
                yield return Tap(Key.RightArrow);
                Assert.That(Selected, Is.Not.EqualTo(before));
            }

            yield return Tap(Key.Enter);
            Assert.That(quits, Is.EqualTo(choice == "Quit" ? 1 : 0));
            Assert.That(_race.IsInMainMenu, Is.EqualTo(choice == "Main Menu"));
            Assert.That(_race.Race.Phase, Is.EqualTo(choice == "Quit" ? RacePhase.Finished : RacePhase.Countdown));
        }

        [UnityTest]
        public IEnumerator PausingNeitherAddsNorLosesRaceTime()
        {
            yield return LoadRacing();
            Time.captureDeltaTime = 1f / 15f;
            yield return Frames();
            double start = Time.timeAsDouble - _race.Race.RaceTime;

            for (int i = 0; i < 5; i++)
            {
                yield return Tap(Key.Escape);
                Assert.That(_race.IsPaused, Is.True);
                float held = _race.Race.RaceTime;
                yield return new WaitForSecondsRealtime(0.1f);
                Assert.That(_race.Race.RaceTime, Is.EqualTo(held), "The clock must stand still while paused.");
                yield return Tap(Key.Escape);
            }

            Assert.That(_race.Race.RaceTime, Is.EqualTo(Time.timeAsDouble - start).Within(0.002),
                "The clock must count exactly the time the cars could drive.");
        }

        [UnityTest]
        public IEnumerator QuitLeavesFromTheFinishScreenOnly()
        {
            yield return LoadRacing(keepOpponents: true);
            int quits = 0;
            _race.ExitGame = () => quits++;

            yield return Tap(Key.Q);
            yield return Pad(new GamepadState().WithButton(GamepadButton.Select));
            yield return Pad(new GamepadState());
            Assert.That(quits, Is.Zero, "Quit must do nothing while racing.");

            for (int lap = 0; lap < _race.Race.TotalLaps; lap++)
            {
                _race.Race.CompleteLap();
            }

            yield return Frames();
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished));

            // A different value on disk shows that quitting writes the settings.
            PlayerPrefs.SetFloat(VolumeKey, 0.9f);
            yield return Tap(Key.Q);
            Assert.That(quits, Is.EqualTo(1), "Q must quit from the finish screen, once.");
            Assert.That(Volume, Is.EqualTo(0.5f).Within(0.001f), "Quitting must save the settings.");

            yield return Pad(new GamepadState().WithButton(GamepadButton.Select));
            Assert.That(quits, Is.EqualTo(2), "Select must quit from the finish screen.");

            yield return Tap(Key.R);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown), "R must still restart.");
        }

        [UnityTest]
        public IEnumerator QuitStillLeavesFromThePauseMenu()
        {
            yield return LoadRacing();
            int quits = 0;
            _race.ExitGame = () => quits++;

            yield return Tap(Key.Escape);
            yield return Tap(Key.Q);
            Assert.That(quits, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TheFinishScreenMarksANewBestLap([Values] bool newBest)
        {
            yield return LoadRacing();
            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            hud.ShowFinish("PALM COAST", 3599.99f, 1199.99f, new[] { 1200f, 1200f, 1199.99f }, newBest, null, 0);
            Transform screen = hud.transform.Find("Finish Screen");
            Assert.That(screen.Find("Strip/Track/Value").GetComponent<Text>().text, Is.EqualTo("Palm Coast"));
            for (int lap = 1; lap <= 3; lap++)
            {
                Assert.That(screen.Find("Your Race/Tag " + lap).gameObject.activeSelf, Is.EqualTo(newBest && lap == 3));
            }
        }

        [UnityTest]
        public IEnumerator ResetRestartsFromEveryPauseRow([Values(0, 1, 2, 3, 4)] int row)
        {
            yield return LoadRacing();
            yield return Tap(Key.Escape);
            for (int i = 0; i < row; i++)
            {
                yield return Tap(Key.RightArrow);
            }

            AssertPausedAndUntouched(new[] { "Resume", "Restart", "Volume", "Steering", "Main Menu" }[row]);
            yield return Tap(Key.R);
            Assert.That(_race.IsPaused, Is.False);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown), "R must restart from tile " + row + ".");
        }

        [UnityTest]
        public IEnumerator TheGamepadResetButtonRestartsFromTheFirstRow()
        {
            yield return LoadRacing();
            var held = new GamepadState().WithButton(GamepadButton.Y);
            yield return Pad(held);
            yield return Pad(new GamepadState().WithButton(GamepadButton.Y).WithButton(GamepadButton.Start));
            yield return Pad(held);
            AssertPausedAndUntouched();

            yield return Pad(new GamepadState());
            yield return Pad(held);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown), "A fresh Y press must restart.");
        }

        [UnityTest]
        public IEnumerator EveryTimeOnScreenIsRoundedTheSameWay()
        {
            yield return LoadRacing();
            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            Text timer = hud.transform.Find("Race Timer").GetComponent<Text>();
            Text best = hud.transform.Find("Best Lap").GetComponent<Text>();
            Text finish = hud.transform.Find("Finish Screen/Your Race/Time").GetComponent<Text>();
            Text finishLap = hud.transform.Find("Finish Screen/Your Race/Lap 1").GetComponent<Text>();
            Text pauseTime = hud.transform.Find("Pause Screen/Strip/Time/Value").GetComponent<Text>();
            Text pause = hud.transform.Find("Pause Screen/Strip/Best lap/Value").GetComponent<Text>();

            var cases = new (float seconds, string shown)[]
            {
                (59.994f, "0:59.99"), (59.996f, "0:59.99"), (60f, "1:00.00"),
                (119.998f, "1:59.99"), (75.236f, "1:15.23")
            };

            foreach ((float seconds, string shown) in cases)
            {
                hud.SetRaceTime(seconds);
                hud.SetBestLap(seconds, true);
                hud.HideFinish();
                hud.ShowFinish("PALM COAST", seconds, seconds, new[] { seconds }, false, null, 0);
                hud.ShowPauseMenu("PALM COAST", GameSettings.Default, 0, true, seconds);
                hud.SetPaused(false);

                Assert.That(timer.text, Does.EndWith(shown), "timer");
                Assert.That(finish.text, Is.EqualTo(shown), "finish time");
                Assert.That(finishLap.text, Is.EqualTo(shown), "finish Lap");
                Assert.That(pauseTime.text, Is.EqualTo(shown), "pause time");
                Assert.That(best.text, Is.EqualTo("BEST " + shown), "best Lap");
                Assert.That(pause.text, Is.EqualTo(shown), "pause best Lap");
            }

            // Two thousandths apart but shown a hundredth apart: only one is the best.
            hud.HideFinish();
            hud.ShowFinish("PALM COAST", 125f, 62.349f, new[] { 62.351f, 62.349f }, true, null, 0);
            Assert.That(finishLap.text, Is.EqualTo("1:02.35"));
            Assert.That(hud.transform.Find("Finish Screen/Your Race/Tag 1").gameObject.activeSelf, Is.False);
            Assert.That(hud.transform.Find("Finish Screen/Your Race/Tag 2").gameObject.activeSelf, Is.True);
            hud.HideFinish();
        }

        [UnityTest]
        public IEnumerator TheSteeringSettingReachesTheKeyboardOnly()
        {
            yield return LoadRacing(keepOpponents: true);
            PlayerInputReader reader = Object.FindAnyObjectByType<PlayerInputReader>();
            CarController car = reader.Car;

            foreach (float setting in new[] { 0.5f, 1f, 2f })
            {
                reader.SteeringSensitivity = setting;
                yield return Hold(Key.D);
                Assert.That(car.CurrentInput.Steer, Is.EqualTo(1f), "A held key must be full lock.");
                Assert.That(car.CurrentInput.SteeringRateScale, Is.EqualTo(setting));

                yield return Hold();
                Assert.That(car.CurrentInput.Steer, Is.Zero);
                Assert.That(car.CurrentInput.SteeringRateScale, Is.EqualTo(setting),
                    "A released key must centre at the same rate.");

                yield return Pad(new GamepadState { leftStick = new Vector2(0.6f, 0f) });
                Assert.That(car.CurrentInput.Steer, Is.InRange(0.2f, 0.9f));
                Assert.That(car.CurrentInput.SteeringRateScale, Is.EqualTo(1f), "The stick keeps its rate.");
                yield return Pad(new GamepadState());
                Assert.That(car.CurrentInput.SteeringRateScale, Is.EqualTo(1f));

                foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
                {
                    Assert.That(driver.Car.CurrentInput.SteeringRateScale, Is.Zero, "The AI never sees the setting.");
                }
            }
        }

        [UnityTest]
        public IEnumerator AutomatedRunsLeaveThePlayersSavesAlone(
            [Values("-autopilot", "-captureClip")] string flag)
        {
            yield return LoadRacing();
            bool background = Application.runInBackground;
            string clip = Path.Combine(Application.temporaryCachePath, "automation-test");
            AutomationMode run = AutomationMode.Begin(new[] { flag, "-capturePath", clip });
            try
            {
                yield return Frames();

                // A Lap that beats the stored 30 seconds, by the event the car raises.
                RaiseLapCompleted();
                Assert.That(_race.Race.LastLapTime, Is.GreaterThan(0f).And.LessThan(30f));
                Assert.That(PlayerPrefs.GetFloat(BestLapKey), Is.EqualTo(30f),
                    "An automated Lap must not replace the player's best Lap.");

                // Different values on disk show any write of the run's own settings.
                PlayerPrefs.SetFloat(VolumeKey, 0.9f);
                PlayerPrefs.SetFloat(SteeringKey, 1.4f);
                _race.SetPaused(true);
                _race.SetPaused(false);
                _race.SendMessage("OnApplicationQuit");
                Assert.That(Volume, Is.EqualTo(0.9f), "An automated run must not save the volume.");
                Assert.That(PlayerPrefs.GetFloat(SteeringKey), Is.EqualTo(1.4f),
                    "An automated run must not save the steering.");
            }
            finally
            {
                Object.DestroyImmediate(run.gameObject);
                Application.runInBackground = background;
                if (Directory.Exists(clip))
                {
                    Directory.Delete(clip, true);
                }
            }
        }

        [UnityTest]
        public IEnumerator APlayersFasterLapIsSaved()
        {
            yield return LoadRacing();
            yield return Frames();
            RaiseLapCompleted();
            Assert.That(PlayerPrefs.GetFloat(BestLapKey), Is.EqualTo(_race.Race.LastLapTime));
        }

        private void RaiseLapCompleted() => _race.SendMessage("OnLapCompleted", Time.timeAsDouble);

        private static float Volume => PlayerPrefs.GetFloat(VolumeKey);

        /// <summary>The name of the selected tile of the pause or finish screen.</summary>
        private static string Selected => Object.FindAnyObjectByType<RaceHud>()
            .GetComponentsInChildren<MenuTile>().Single(tile => tile.IsSelected).name;

        private void AssertPausedAndUntouched(string tile = "Resume")
        {
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing), "Pausing must not restart the Race.");
            Assert.That(_race.IsPaused, Is.True, "The pause menu must stay open.");
            Assert.That(Selected, Is.EqualTo(tile));
            Assert.That(Volume, Is.EqualTo(0.5f).Within(0.001f), "Pausing must not change the volume.");
            Assert.That(PlayerPrefs.GetFloat(SteeringKey), Is.EqualTo(1f).Within(0.001f),
                "Pausing must not change the steering.");
        }

        private IEnumerator LoadRacing(bool keepOpponents = false)
        {
            Time.timeScale = 1f;
            yield return MainScene.LoadRace();

            new GameObject("Test Input Pump").AddComponent<TestInputPump>();
            _race = Object.FindAnyObjectByType<RaceController>();
            Assert.That(_race, Is.Not.Null);

            if (!keepOpponents)
            {
                foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
                {
                    Object.Destroy(driver.gameObject);
                }
            }

            float deadline = Time.unscaledTime + 8f;
            while (_race.Race.Phase == RacePhase.Countdown && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
        }

        private static Key KeyOf(char letter) => (Key)System.Enum.Parse(typeof(Key), letter.ToString());

        /// <summary>One fresh W, S, A or D press on the volume tile had its usual effect.</summary>
        private void AssertFreshPress(Key key)
        {
            Assert.That(_race.IsPaused, Is.True);
            string tile = key == Key.D ? "Steering" : key == Key.A ? "Restart" : "Volume";
            float volume = key == Key.W ? 0.55f : key == Key.S ? 0.45f : 0.5f;
            Assert.That(Selected, Is.EqualTo(tile));
            Assert.That(Volume, Is.EqualTo(volume).Within(0.001f));
        }

        /// <summary>Holds exactly these keys, releasing any others.</summary>
        private IEnumerator Hold(params Key[] keys)
        {
            TestInputPump.Pending.Enqueue(
                () => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys)));
            yield return Frames();
        }

        private IEnumerator Tap(Key key)
        {
            yield return Hold(key);
            yield return Hold();
        }

        private IEnumerator PushUpAndRight(string push)
        {
            switch (push)
            {
                case "keys":
                    yield return Hold(Key.UpArrow, Key.RightArrow);
                    break;
                case "d-pad":
                    yield return Pad(new GamepadState()
                        .WithButton(GamepadButton.DpadUp).WithButton(GamepadButton.DpadRight));
                    break;
                default:
                    // A thumb takes some frames, so one axis crosses the threshold first.
                    float angle = float.Parse(push.Substring("stick ".Length)) * Mathf.Deg2Rad;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    for (int i = 1; i <= 12; i++)
                    {
                        var state = new GamepadState { leftStick = direction * (i / 12f) };
                        TestInputPump.Pending.Enqueue(() => InputSystem.QueueStateEvent(_gamepad, state));
                        yield return null;
                    }

                    yield return Frames();
                    break;
            }
        }

        private IEnumerator PushUp(string push)
        {
            switch (push)
            {
                case "keys":
                    return Hold(Key.UpArrow);
                case "d-pad":
                    return Pad(new GamepadState().WithButton(GamepadButton.DpadUp));
                default:
                    return Pad(new GamepadState { leftStick = Vector2.up });
            }
        }

        private IEnumerator Pad(GamepadState state)
        {
            TestInputPump.Pending.Enqueue(() => InputSystem.QueueStateEvent(_gamepad, state));
            yield return Frames();
        }

        private static IEnumerator Frames()
        {
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }
        }
    }
}
