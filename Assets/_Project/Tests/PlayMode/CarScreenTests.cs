using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using Unbounded.Vehicle;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>Chooses a car with real keys and buttons, from the main screen and from nowhere else.</summary>
    public sealed class CarScreenTests
    {
        private const string BodyKey = "car.body";
        private const string PaintKey = "car.paint";
        private static readonly string[] SavedKeys = { BodyKey, PaintKey };

        private readonly Dictionary<string, int> _saved = new Dictionary<string, int>();
        private BestLapBackup _bestLap;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private Keyboard _keyboard;
        private Gamepad _gamepad;
        private RaceController _race;
        private PlayerCarLook _look;

        [SetUp]
        public void SetUp()
        {
            _bestLap = new BestLapBackup();
            _saved.Clear();
            foreach (string key in SavedKeys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    _saved[key] = PlayerPrefs.GetInt(key);
                }

                PlayerPrefs.DeleteKey(key);
            }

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
            foreach (string key in SavedKeys)
            {
                PlayerPrefs.DeleteKey(key);
                if (_saved.TryGetValue(key, out int value))
                {
                    PlayerPrefs.SetInt(key, value);
                }
            }

            _bestLap.Restore();
        }

        [UnityTest]
        public IEnumerator BackLeavesTheCarAsItWas([Values("escape", "B", "start")] string back)
        {
            yield return OpenCarScreen();
            CarController player = _look.GetComponent<CarController>();
            CarController[] cars = Object.FindObjectsByType<CarController>();
            Assert.That(Object.FindAnyObjectByType<RaceHud>().GetComponent<Canvas>().enabled, Is.False);
            Assert.That(Drawn(cars).All(part => part.GetComponentInParent<PlayerCarLook>() != null), Is.True,
                "Only the player's car may be in the picture.");

            yield return Tap(Key.RightArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.RightArrow);
            Assert.That(_look.Choice, Is.EqualTo(new CarChoice(1, 1)), "The preview must follow the menu.");

            Transform view = Camera.main.transform;
            Vector3 circling = view.position;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(Vector3.Distance(view.position, circling), Is.GreaterThan(0.2f), "The camera must circle.");

            yield return Leave(back);
            Assert.That(_race.IsChoosingCar, Is.False);
            Assert.That(_race.IsInMainMenu, Is.True, "Back must return to the main screen.");
            Assert.That(PlayerPrefs.HasKey(BodyKey), Is.False, "Back must not save.");
            AssertShown(CarChoice.Default);
            Assert.That(player.NitroCharge, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator DoneSavesTheChoiceAndTheRaceIsRunInThatCar([Values("enter", "A", "right")] string confirm)
        {
            yield return OpenCarScreen();
            yield return Tap(Key.LeftArrow);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.Enter);
            Assert.That(_race.IsChoosingCar, Is.True, "Enter acts on the DONE row only.");
            yield return Tap(Key.DownArrow);
            yield return Press(confirm);

            var chosen = new CarChoice(CarChoice.Bodies.Count - 1, 2);
            Assert.That(_race.IsChoosingCar, Is.False);
            Assert.That(_race.IsInMainMenu, Is.True);
            Assert.That(PlayerSettingsStore.LoadCar(), Is.EqualTo(chosen));
            AssertShown(chosen);

            yield return Tap(Key.UpArrow);
            yield return Tap(Key.Enter);
            Assert.That(_race.IsInMainMenu, Is.False);
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
            AssertShown(chosen);

            yield return Load();
            AssertShown(chosen);
        }

        /// <summary>Tries everything that used to lead to the car screen, in every part of a Race.</summary>
        [UnityTest]
        public IEnumerator TheCarCannotBeChangedDuringARace()
        {
            yield return LoadRacing();
            yield return PressTheOldButtons("racing");

            yield return Tap(Key.Escape);
            Assert.That(_race.IsPaused, Is.True);
            Assert.That(PauseText, Does.Not.Contain("CAR"), "The pause menu must not offer another car.");
            yield return PressTheOldButtons("paused");

            // Every row that leaves the Race as it is, and then the first that acts.
            yield return Tap(Key.Enter);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(_race.IsPaused, Is.True);
            yield return Tap(Key.DownArrow);
            Assert.That(PauseText, Does.Contain("> RESTART RACE"));
            yield return Tap(Key.Escape);

            for (int lap = 0; lap < _race.Race.TotalLaps; lap++)
            {
                _race.Race.CompleteLap();
            }

            yield return Frames();
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished));
            Text prompt = GameObject.Find("Finish Screen/Prompt").GetComponent<Text>();
            Assert.That(prompt.text, Does.Not.Contain("CAR"), "The finish screen must not offer another car.");
            yield return PressTheOldButtons("finished");
            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished), "The results must stay up.");
        }

        private IEnumerator PressTheOldButtons(string when)
        {
            yield return Tap(Key.C);
            Assert.That(_race.IsChoosingCar, Is.False, "C while " + when);
            yield return Button(GamepadButton.X);
            Assert.That(_race.IsChoosingCar, Is.False, "X while " + when);
            Assert.That(_look.Choice, Is.EqualTo(CarChoice.Default), when);
        }

        [UnityTest]
        public IEnumerator ThePressThatOpensTheScreenDoesNothingInIt()
        {
            yield return OpenGame();
            yield return Tap(Key.DownArrow);
            yield return Hold(Key.RightArrow);
            Assert.That(_race.IsChoosingCar, Is.True, "Right must open it too, as on the start row.");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(_look.Choice, Is.EqualTo(CarChoice.Default));
            yield return Hold();
            yield return Tap(Key.RightArrow);
            Assert.That(_look.Choice, Is.EqualTo(new CarChoice(1, 0)));
        }

        [UnityTest]
        public IEnumerator ABadSaveShowsTheDefaultCar()
        {
            PlayerPrefs.SetInt(BodyKey, 99);
            PlayerPrefs.SetInt(PaintKey, -4);
            yield return Load();
            AssertShown(CarChoice.Default);
        }

        [UnityTest]
        public IEnumerator AutomatedRunsDriveTheDefaultCar(
            [Values("-autopilot", "-captureClip", "-fpsLog", "-sessionMinutes")] string flag)
        {
            PlayerPrefs.SetInt(BodyKey, 2);
            PlayerPrefs.SetInt(PaintKey, 3);
            yield return Load();
            AssertShown(new CarChoice(2, 3));

            bool background = Application.runInBackground;
            string clip = System.IO.Path.Combine(Application.temporaryCachePath, "car-screen-test");
            string[] flags = flag == "-sessionMinutes"
                ? new[] { flag, "5" }
                : new[] { flag, "-capturePath", clip };
            AutomationMode run = AutomationMode.Begin(flags);
            try
            {
                yield return Frames();
                AssertShown(CarChoice.Default);
                Assert.That(PlayerSettingsStore.LoadCar(), Is.EqualTo(new CarChoice(2, 3)), "The save must stay.");
            }
            finally
            {
                Object.DestroyImmediate(run.gameObject);
                Application.runInBackground = background;
                if (System.IO.Directory.Exists(clip))
                {
                    System.IO.Directory.Delete(clip, true);
                }
            }
        }

        [UnityTest]
        public IEnumerator EveryChoiceColoursThePaintAndNothingElse()
        {
            yield return Load();
            Assert.That(_look.Bodies.Length, Is.EqualTo(CarChoice.Bodies.Count));
            Dictionary<Material, Color> others = Slots()
                .Where(slot => !slot.name.StartsWith("CarPaintPlayer")).Distinct()
                .ToDictionary(slot => slot, slot => slot.GetColor("_BaseColor"));

            for (int body = 0; body < CarChoice.Bodies.Count; body++)
            {
                for (int paint = 0; paint < CarChoice.PaintCount; paint++)
                {
                    var choice = new CarChoice(body, paint);
                    _look.Show(choice);
                    Assert.That(_look.Bodies.Count(b => b.gameObject.activeSelf), Is.EqualTo(1));
                    Assert.That(_look.Bodies[body].gameObject.activeSelf, Is.True);
                    Assert.That(_look.Bodies[body].WheelCount, Is.EqualTo(4), choice.BodyName);

                    Material[] painted = _look.Bodies[body].GetComponentsInChildren<MeshRenderer>()
                        .SelectMany(part => part.sharedMaterials)
                        .Where(slot => slot.name.StartsWith("CarPaintPlayer")).ToArray();
                    Assert.That(painted, Is.Not.Empty, choice.BodyName + " has no paint.");
                    Assert.That(painted.All(slot => Same(slot.GetColor("_BaseColor"), choice.Color.linear)), Is.True);
                }
            }

            foreach (KeyValuePair<Material, Color> other in others)
            {
                Assert.That(other.Key.GetColor("_BaseColor"), Is.EqualTo(other.Value), other.Key.name);
            }
        }

        [UnityTest]
        public IEnumerator EveryBodyIsTheOneItsNameSaysAndTheFieldDrivesTheOthers()
        {
            yield return Load();
            string[] names = CarChoice.Bodies.Select(body => "BODY " + body).ToArray();
            Assert.That(_look.Bodies.Select(body => body.name.ToUpperInvariant()), Is.EqualTo(names));

            string[] field = Object.FindObjectsByType<CarController>()
                .Where(car => car.gameObject != _look.gameObject)
                .Select(car => car.GetComponentInChildren<WheelVisuals>().name.ToUpperInvariant()).ToArray();
            Assert.That(field, Is.EquivalentTo(names.Skip(1)));

            foreach (CarController car in Object.FindObjectsByType<CarController>())
            {
                string body = car.gameObject == _look.gameObject
                    ? "BODY " + _look.Choice.BodyName
                    : car.GetComponentInChildren<WheelVisuals>().name.ToUpperInvariant();
                AssertDrivesLike(new CarChoice(System.Array.IndexOf(names, body), 0), car);
            }
        }

        [UnityTest]
        public IEnumerator NothingComesBetweenTheCameraAndTheCarBesideABarrier()
        {
            yield return Load();
            _race.enabled = false;
            var screen = Object.FindAnyObjectByType<CarScreen>();
            var track = Object.FindAnyObjectByType<TrackRoot>();
            Rigidbody body = _look.GetComponent<Rigidbody>();
            int beside = 0;
            for (float distance = 20f; distance < track.Path.Length; distance += 110f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Pose pose = track.SamplePose(distance);
                    Vector3 from = pose.position + Vector3.up * 0.4f;
                    Vector3 out_ = pose.rotation * Vector3.right * side;
                    RaycastHit wall = Physics.RaycastAll(from, out_, 30f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(hit => hit.collider.GetComponentInParent<CarController>() == null)
                        .OrderBy(hit => hit.distance).FirstOrDefault();
                    if (wall.collider == null || wall.distance < 2f)
                    {
                        continue;
                    }

                    beside++;
                    Vector3 place = pose.position + out_ * (wall.distance - 1.1f) + Vector3.up * 0.1f;
                    body.position = place;
                    body.rotation = pose.rotation;
                    _look.transform.SetPositionAndRotation(place, pose.rotation);
                    Physics.SyncTransforms();
                    screen.Open(_look);
                    yield return null;
                    AssertAClearCircle("at " + distance + " m, side " + side);
                    screen.Close();
                }
            }

            Assert.That(beside, Is.GreaterThan(4), "The test must find Barriers to stand beside.");
        }

        private void AssertAClearCircle(string where)
        {
            var preview = Object.FindAnyObjectByType<CarPreviewCamera>();
            for (int i = 0; i < 180; i++)
            {
                preview.Step(2f / 14f, 0.3f);
                Vector3 lens = preview.transform.position;
                Vector3 car = _look.transform.position + Vector3.up * 0.7f;
                Assert.That(Vector3.Distance(lens, car), Is.LessThan(CarPreviewCamera.Distance + 0.5f));
                foreach (RaycastHit hit in Physics.RaycastAll(lens, car - lens, Vector3.Distance(lens, car), ~0,
                             QueryTriggerInteraction.Ignore))
                {
                    Assert.That(hit.collider.GetComponentInParent<CarController>(), Is.Not.Null,
                        hit.collider.name + " hides the car " + where + " after " + i * 2 + " degrees");
                }
            }
        }

        private void AssertShown(CarChoice choice)
        {
            Assert.That(_look.Choice, Is.EqualTo(choice));
            AssertDrivesLike(choice, _look.GetComponent<CarController>());
            MapDot dot = GameObject.FindGameObjectWithTag("Player") != null
                ? Object.FindAnyObjectByType<TrackMap>().transform.Find("Player").GetComponent<MapDot>()
                : null;
            Assert.That(Same(dot.color, choice.Color), Is.True, "The dot on the map must have the car's colour.");
        }

        private static void AssertDrivesLike(CarChoice choice, CarController car)
        {
            HandlingConfig expected = CarStats.For(choice).ToHandling();
            Assert.That(car.Config.MaxSpeed, Is.EqualTo(expected.MaxSpeed).Within(0.01f), choice.BodyName);
            Assert.That(car.Config.EngineForce, Is.EqualTo(expected.EngineForce).Within(1f), choice.BodyName);
            Assert.That(car.Config.NitroDuration, Is.EqualTo(expected.NitroDuration).Within(0.01f), choice.BodyName);
        }

        private static bool Same(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)) < 0.01f;

        private IEnumerable<Material> Slots() => _look.GetComponentsInChildren<MeshRenderer>(true)
            .SelectMany(part => part.sharedMaterials);

        private static HashSet<Renderer> Drawn(CarController[] cars) => new HashSet<Renderer>(cars
            .SelectMany(car => car.GetComponentsInChildren<Renderer>()).Where(part => part.enabled));

        private static string PauseText => Object.FindAnyObjectByType<RaceHud>().transform
            .Find("Pause Screen/Summary").GetComponent<Text>().text;

        private IEnumerator OpenCarScreen()
        {
            yield return OpenGame();
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(_race.IsChoosingCar, Is.True, "Enter on YOUR CAR must open the car screen.");
        }

        private IEnumerator Leave(string how) =>
            how == "escape" ? Tap(Key.Escape) : Button(how == "B" ? GamepadButton.B : GamepadButton.Start);

        private IEnumerator Press(string confirm) =>
            confirm == "A" ? Button(GamepadButton.A) : Tap(confirm == "enter" ? Key.Enter : Key.RightArrow);

        private IEnumerator Load()
        {
            Time.timeScale = 1f;
            yield return MainScene.LoadRace();
            FindTheParts();
        }

        /// <summary>The game as a player opens it, on the main screen.</summary>
        private IEnumerator OpenGame()
        {
            Time.timeScale = 1f;
            yield return MainScene.Open();
            FindTheParts();
        }

        private void FindTheParts()
        {
            new GameObject("Test Input Pump").AddComponent<TestInputPump>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _look = Object.FindAnyObjectByType<PlayerCarLook>();
        }

        private IEnumerator LoadRacing()
        {
            yield return Load();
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
