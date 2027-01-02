using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>Opens the game like a player and walks through the main screen with real keys and buttons.</summary>
    public sealed class MainScreenTests
    {
        private const string VolumeKey = "settings.masterVolume";
        private const string SteeringKey = "settings.steeringSensitivity";
        private const string BodyKey = "car.body";
        private const string PaintKey = "car.paint";

        private readonly Dictionary<string, float> _savedFloats = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _savedInts = new Dictionary<string, int>();
        private BestLapBackup _bestLap;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private Keyboard _keyboard;
        private Gamepad _gamepad;
        private RaceController _race;
        private MainScreen _screen;
        private PlayerCarLook _look;

        [SetUp]
        public void SetUp()
        {
            _bestLap = new BestLapBackup();
            _savedFloats.Clear();
            _savedInts.Clear();
            foreach (string key in new[] { VolumeKey, SteeringKey })
            {
                if (PlayerPrefs.HasKey(key))
                {
                    _savedFloats[key] = PlayerPrefs.GetFloat(key);
                }
            }

            foreach (string key in new[] { BodyKey, PaintKey })
            {
                if (PlayerPrefs.HasKey(key))
                {
                    _savedInts[key] = PlayerPrefs.GetInt(key);
                }

                PlayerPrefs.DeleteKey(key);
            }

            PlayerPrefs.SetFloat(VolumeKey, 0.5f);
            PlayerPrefs.SetFloat(SteeringKey, 1f);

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
            Time.timeScale = 1f;
            AudioListener.pause = false;
            TestInputPump.Pending.Clear();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_gamepad);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            foreach (string key in new[] { VolumeKey, SteeringKey, BodyKey, PaintKey })
            {
                PlayerPrefs.DeleteKey(key);
            }

            foreach (KeyValuePair<string, float> saved in _savedFloats)
            {
                PlayerPrefs.SetFloat(saved.Key, saved.Value);
            }

            foreach (KeyValuePair<string, int> saved in _savedInts)
            {
                PlayerPrefs.SetInt(saved.Key, saved.Value);
            }

            _bestLap.Restore();
        }

        [UnityTest]
        public IEnumerator TheGameOpensHereAndTheRaceWaits()
        {
            PlayerPrefs.SetInt(BodyKey, 1);
            PlayerPrefs.SetInt(PaintKey, 4);
            yield return Open();
            AssertOnMainScreen(MainScreenPanel.StartRow);
            Assert.That(_look.Choice, Is.EqualTo(new CarChoice(1, 4)), "The player's own car must be on show.");
            Assert.That(Line("Row 1 Value"), Is.EqualTo("KAMURO"));
            Assert.That(Object.FindAnyObjectByType<RaceHud>().GetComponent<Canvas>().enabled, Is.False);

            float countdown = _race.Race.CountdownRemaining;
            yield return new WaitForSecondsRealtime(1f);
            CarController[] cars = Object.FindObjectsByType<CarController>();
            Vector3[] places = cars.Select(car => car.transform.position).ToArray();
            Vector3 lens = Camera.main.transform.position;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_race.Race.CountdownRemaining, Is.EqualTo(countdown), "The Countdown must wait.");
            Assert.That(Vector3.Distance(Camera.main.transform.position, lens), Is.GreaterThan(0.2f),
                "The camera must circle the car.");
            for (int i = 0; i < cars.Length; i++)
            {
                Assert.That(Vector3.Distance(cars[i].transform.position, places[i]), Is.LessThan(0.005f),
                    cars[i].name + " must stand still.");
            }

            yield return Tap(Key.Escape);
            yield return Button(GamepadButton.B);
            yield return Tap(Key.R);
            AssertOnMainScreen(MainScreenPanel.StartRow);
        }

        [UnityTest]
        public IEnumerator TheCarStandsOnTheRoad()
        {
            yield return Open();
            yield return new WaitForSecondsRealtime(0.5f);
            Bounds body = _look.GetComponent<BoxCollider>().bounds;
            float road = Physics.RaycastAll(body.center, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore)
                .Where(hit => hit.collider.GetComponentInParent<CarController>() == null).Max(hit => hit.point.y);
            Assert.That(body.min.y - road, Is.EqualTo(0f).Within(0.01f), "The car must not float.");
        }

        [UnityTest]
        public IEnumerator StartRaceRunsTheWholeCountdown([Values("enter", "A", "right")] string confirm)
        {
            yield return Open();
            float whole = _race.Race.CountdownRemaining;
            yield return confirm == "A" ? Button(GamepadButton.A) : Tap(confirm == "enter" ? Key.Enter : Key.RightArrow);
            Assert.That(_race.IsInMainMenu, Is.False);
            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(Object.FindAnyObjectByType<RaceHud>().GetComponent<Canvas>().enabled, Is.True);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
            Assert.That(_race.Race.CountdownRemaining, Is.GreaterThan(whole - 0.5f));
            Assert.That(Object.FindObjectsByType<CarController>()
                .All(car => car.GetComponentsInChildren<MeshRenderer>().Any(part => part.enabled)), Is.True,
                "The opponents must be back in the picture.");

            yield return new WaitForSeconds(whole + 0.5f);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
        }

        [UnityTest]
        public IEnumerator YourCarSavesTheChoiceAndComesBack()
        {
            yield return Open();
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(_race.IsChoosingCar, Is.True);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.Escape);
            AssertOnMainScreen(MainScreenPanel.CarRow);
            Assert.That(_look.Choice, Is.EqualTo(CarChoice.Default), "Back must leave the car as it was.");
            Assert.That(PlayerPrefs.HasKey(BodyKey), Is.False);

            yield return Tap(Key.Enter);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);
            Assert.That(GameObject.Find("Car Menu/Panel/DONE").GetComponent<Text>().text, Is.EqualTo("> DONE"));

            // Held on, the press must not open the car screen again.
            yield return Hold(Key.RightArrow);
            yield return new WaitForSecondsRealtime(0.6f);
            AssertOnMainScreen(MainScreenPanel.CarRow);
            yield return Hold();
            Assert.That(_look.Choice, Is.EqualTo(new CarChoice(1, 1)));
            Assert.That(PlayerSettingsStore.LoadCar(), Is.EqualTo(new CarChoice(1, 1)));
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
        }

        [UnityTest]
        public IEnumerator ThePressThatTurnsThePageChangesNothing([Values(Key.RightArrow, Key.LeftArrow)] Key key)
        {
            yield return Open();
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Hold(key);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(_screen.ShowsSettings, Is.True);
            Assert.That(Volume, Is.EqualTo(0.5f).Within(0.001f));
            yield return Hold();

            for (int i = 0; i < 3; i++)
            {
                yield return Tap(Key.DownArrow);
            }

            Assert.That(_screen.Row, Is.EqualTo(MainScreenPanel.BackRow));
            yield return Hold(key);
            yield return new WaitForSecondsRealtime(0.6f);
            AssertOnMainScreen(MainScreenPanel.SettingsRow);
            Assert.That(Volume, Is.EqualTo(0.5f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator SettingsAreSavedAndTheBestLapTakesConfirm()
        {
            PlayerSettingsStore.SaveBestLap(61.5f);
            yield return Open();
            Assert.That(Line("Best Lap"), Does.Contain(RaceClock.Format(61.5f)));
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Tap(Key.RightArrow);
            Assert.That(Volume, Is.EqualTo(0.55f).Within(0.001f));
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.LeftArrow);
            Assert.That(PlayerPrefs.GetFloat(SteeringKey), Is.EqualTo(0.95f).Within(0.001f));

            yield return Tap(Key.DownArrow);
            yield return Tap(Key.RightArrow);
            Assert.That(PlayerSettingsStore.LoadBestLap(), Is.EqualTo(61.5f), "A sideways push must not clear it.");
            yield return Tap(Key.Enter);
            Assert.That(PlayerSettingsStore.LoadBestLap(), Is.Zero);
            Assert.That(Line("Best Lap"), Does.Contain("--:--.--"));

            yield return Button(GamepadButton.B);
            AssertOnMainScreen(MainScreenPanel.SettingsRow);
        }

        [UnityTest]
        public IEnumerator EachCarHasItsOwnBestLap()
        {
            var other = new CarChoice(1, 0);
            PlayerSettingsStore.SaveBestLap(61.5f);
            PlayerSettingsStore.SaveBestLap(72.25f, null, other);
            yield return Open();
            Assert.That(Line("Best Lap"), Does.Contain(RaceClock.Format(61.5f)));

            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(_look.Choice, Is.EqualTo(other));
            Assert.That(Line("Best Lap"), Does.Contain(RaceClock.Format(72.25f)));

            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(PlayerSettingsStore.LoadBestLap(other), Is.Zero);
            Assert.That(PlayerSettingsStore.LoadBestLap(), Is.EqualTo(61.5f), "Only this car's may be cleared.");
        }

        [UnityTest]
        public IEnumerator OnlyConfirmOnQuitOrTheQuitKeyEndsTheGame()
        {
            yield return Open();
            int quits = 0;
            _race.ExitGame = () => quits++;

            yield return Tap(Key.W);
            AssertOnMainScreen(MainScreenPanel.StartRow);
            for (int i = 0; i < 4; i++)
            {
                yield return Tap(Key.S);
            }

            AssertOnMainScreen(MainScreenPanel.QuitRow);
            yield return Tap(Key.D);
            yield return Tap(Key.A);
            Assert.That(quits, Is.Zero, "The steering keys must not end the game.");
            yield return Tap(Key.Enter);
            Assert.That(quits, Is.EqualTo(1));
            yield return Tap(Key.Q);
            Assert.That(quits, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator ThePauseMenuLeadsBackHere()
        {
            yield return OpenAndRace();
            yield return Tap(Key.Escape);
            yield return Tap(Key.UpArrow);
            yield return Tap(Key.Enter);
            AssertOnMainScreen(MainScreenPanel.StartRow);
            Assert.That(_race.IsPaused, Is.False);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
            Assert.That(_race.Race.RaceTime, Is.Zero);

            yield return Tap(Key.Enter);
            Assert.That(_race.IsInMainMenu, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator TheFinishScreenLeadsBackHereButNoDrivingButtonDoes([Values] bool gamepad)
        {
            yield return OpenAndRace();
            for (int lap = 0; lap < _race.Race.TotalLaps; lap++)
            {
                _race.Race.CompleteLap();
            }

            yield return Frames();
            Assert.That(GameObject.Find("Finish Screen/Prompt").GetComponent<Text>().text, Does.Contain("MAIN MENU"));
            yield return Button(GamepadButton.B);
            yield return Button(GamepadButton.A);
            yield return Tap(Key.Space);
            yield return Tap(Key.LeftShift);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished), "The results must stay up.");

            yield return gamepad ? Button(GamepadButton.Start) : Tap(Key.Escape);
            AssertOnMainScreen(MainScreenPanel.StartRow);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
        }

        [UnityTest]
        public IEnumerator TheEffectsWarmUpBehindTheMainScreen()
        {
            // The scene has woken but not started, as when the program starts.
            EffectWarmup warmup = null;
            void Begin(Scene scene, LoadSceneMode mode) =>
                warmup = EffectWarmup.Begin(Object.FindAnyObjectByType<DriftEffects>().gameObject);

            SceneManager.sceneLoaded += Begin;
            SceneManager.LoadScene("Main");
            yield return null;
            SceneManager.sceneLoaded -= Begin;

            var drawn = new HashSet<string>();
            var expected = new HashSet<string>();
            bool lit = false;
            for (int i = 0; i < EffectWarmup.Frames + 4 && warmup != null; i++)
            {
                Camera.main.Render();
                lit |= warmup.GetComponentsInChildren<Light>().Any(light => light.enabled);
                foreach (Renderer part in warmup.GetComponentsInChildren<Renderer>())
                {
                    expected.Add(part.sharedMaterial.name);
                    if (part.enabled && part.isVisible)
                    {
                        drawn.Add(part.sharedMaterial.name);
                    }
                }

                yield return null;
            }

            Assert.That(Object.FindAnyObjectByType<RaceController>().IsInMainMenu, Is.True);
            Assert.That(expected.Count, Is.EqualTo(4), "Flames, smoke, skid marks and blades of grass.");
            Assert.That(drawn, Is.EquivalentTo(expected), "Every effect must be drawn before it is needed.");
            Assert.That(lit, Is.True, "The burst's light must be warmed up too.");
            Assert.That(warmup == null, Is.True);
        }

        [UnityTest]
        public IEnumerator AutomatedRunsLeaveTheMainScreen()
        {
            yield return Open();
            bool background = Application.runInBackground;
            AutomationMode run = AutomationMode.Begin(new[] { "-autopilot" });
            try
            {
                yield return Frames();
                Assert.That(_race.IsInMainMenu, Is.False);
                Assert.That(_screen.IsOpen, Is.False);
                yield return new WaitForSeconds(3.5f);
                Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
            }
            finally
            {
                Object.DestroyImmediate(run.gameObject);
                Application.runInBackground = background;
            }
        }

        private static float Volume => PlayerPrefs.GetFloat(VolumeKey);

        private static string Line(string name) =>
            GameObject.Find("Main Menu/Panel/" + name).GetComponent<Text>().text;

        private void AssertOnMainScreen(int row)
        {
            Assert.That(_race.IsInMainMenu, Is.True);
            Assert.That(_race.IsChoosingCar, Is.False);
            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.ShowsSettings, Is.False);
            Assert.That(_screen.Row, Is.EqualTo(row));
            Assert.That(AudioListener.pause, Is.True);
        }

        private IEnumerator Open()
        {
            Time.timeScale = 1f;
            yield return MainScene.Open();
            new GameObject("Test Input Pump").AddComponent<TestInputPump>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _screen = Object.FindAnyObjectByType<MainScreen>();
            _look = Object.FindAnyObjectByType<PlayerCarLook>();
        }

        private IEnumerator OpenAndRace()
        {
            yield return Open();
            yield return Tap(Key.Enter);
            float deadline = Time.unscaledTime + 8f;
            while (_race.Race.Phase == RacePhase.Countdown && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
        }

        private IEnumerator Hold(params Key[] keys)
        {
            TestInputPump.Pending.Enqueue(() => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys)));
            yield return Frames();
        }

        private IEnumerator Tap(Key key)
        {
            yield return Hold(key);
            yield return Hold();
        }

        private IEnumerator Button(GamepadButton button)
        {
            foreach (GamepadState state in new[] { new GamepadState().WithButton(button), new GamepadState() })
            {
                TestInputPump.Pending.Enqueue(() => InputSystem.QueueStateEvent(_gamepad, state));
                yield return Frames();
            }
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
