using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unbounded.AI;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>Changes the Track on the main screen, and opens the scene of each one.</summary>
    public sealed class TrackSwitchTests
    {
        private const string TrackKey = "track";

        private BestLapBackup _bestLap;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private Keyboard _keyboard;

        private static RaceController Race => Object.FindAnyObjectByType<RaceController>();

        private static MainScreen Screen => Object.FindAnyObjectByType<MainScreen>();

        [SetUp]
        public void SetUp()
        {
            _bestLap = new BestLapBackup();
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            TestInputPump.Pending.Clear();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            TestInputPump.Pending.Clear();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            PlayerPrefs.DeleteKey(TrackKey);
            _bestLap.Restore();
        }

        [UnityTest]
        public IEnumerator TheTrackScreenOpensTheChosenTrack()
        {
            PlayerSettingsStore.SaveBestLap(81.5f);
            PlayerSettingsStore.SaveBestLap(132.25f, null, default, TrackChoice.RedCanyon);
            yield return MainScene.Open();
            AddPump();
            Assert.That(Line("Main/Row/Track/Value"), Is.EqualTo("GREEN VALLEY"));
            Assert.That(Line("Main/Strip/Best lap/Value"), Is.EqualTo(RaceClock.Format(81.5f)));

            yield return Tap(Key.RightArrow);
            yield return Tap(Key.RightArrow);
            Assert.That(Screen.Row, Is.EqualTo(MainScreenPanel.TrackRow));
            yield return Tap(Key.Enter);
            Assert.That(Race.IsChoosingTrack, Is.True);

            // Looking at a Track must not open it.
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.RightArrow);
            Assert.That(Object.FindAnyObjectByType<TrackScreen>().Choice, Is.EqualTo(TrackChoice.RedCanyon));
            Assert.That(Fact("Best lap"), Is.EqualTo(RaceClock.Format(132.25f)));
            Assert.That(Fact("Lap"), Is.EqualTo("6.0 km"));
            Assert.That(Fact("Corners"), Is.EqualTo("20"));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Main"));

            yield return Tap(Key.Enter);
            yield return WaitForScene("RedCanyon");
            AddPump();
            Assert.That(Race.Track, Is.EqualTo(TrackChoice.RedCanyon));
            Assert.That(Race.IsInMainMenu, Is.True);
            Assert.That(Screen.Row, Is.EqualTo(MainScreenPanel.TrackRow), "The player must still be on the same tile.");
            Assert.That(Line("Main/Strip/Best lap/Value"), Is.EqualTo(RaceClock.Format(132.25f)));
            Assert.That(PlayerSettingsStore.LoadTrack(), Is.EqualTo(TrackChoice.RedCanyon));

            yield return Tap(Key.LeftArrow);
            yield return Tap(Key.LeftArrow);
            yield return Tap(Key.Enter);
            Assert.That(Race.IsInMainMenu, Is.False);
            Assert.That(Race.Race.Phase, Is.EqualTo(RacePhase.Countdown));
        }

        [UnityTest]
        public IEnumerator BackKeepsTheTrack()
        {
            yield return MainScene.Open();
            AddPump();
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.Enter);
            yield return Tap(Key.LeftArrow);
            Assert.That(Object.FindAnyObjectByType<TrackScreen>().Choice, Is.EqualTo(TrackChoice.PalmCoast));
            yield return Tap(Key.Escape);
            Assert.That(Race.IsChoosingTrack, Is.False);
            Assert.That(Screen.IsOpen, Is.True);
            Assert.That(Screen.Row, Is.EqualTo(MainScreenPanel.TrackRow));
            Assert.That(Race.Track, Is.EqualTo(TrackChoice.GreenValley));
            Assert.That(PlayerPrefs.HasKey(TrackKey), Is.False);
        }

        [UnityTest]
        public IEnumerator EveryTrackRacesWithItsOwnScenery([Values(1, 2, 3, 4)] int index)
        {
            var track = new TrackChoice(index);
            SceneManager.LoadScene(track.Scene);
            yield return null;
            yield return null;

            Assert.That(Race.Track, Is.EqualTo(track));
            var root = Object.FindAnyObjectByType<TrackRoot>();
            Assert.That(root.Path.Length, Is.GreaterThan(5000f));
            MeshRenderer[] scenery = Object.FindAnyObjectByType<TrackScenery>().GetComponentsInChildren<MeshRenderer>();
            Assert.That(scenery.Length, Is.GreaterThan(20));
            Assert.That(scenery.All(part => part.sharedMaterial != null), Is.True, "A part has nothing to cover it.");
            Assert.That(Object.FindObjectsByType<AiDriver>().Length, Is.EqualTo(RaceGrid.OpponentCount));

            Race.SkipMainMenu();
            float whole = Race.Race.CountdownRemaining;
            yield return new WaitForSeconds(whole + 5f);
            Assert.That(Race.Race.Phase, Is.EqualTo(RacePhase.Racing));
            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                TrackProjection at = root.Project(driver.transform.position);
                Assert.That(Mathf.Abs(at.LateralOffset), Is.LessThan(root.Shape.HalfWidth), driver.name + " left the Road.");
                Assert.That(at.Distance, Is.InRange(40f, 400f), driver.name + " did not get away.");
                Assert.That(driver.transform.position.y, Is.InRange(-0.3f, 0.5f));
            }
        }

        private static IEnumerator WaitForScene(string name)
        {
            float until = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
            yield return null;
            yield return null;
        }

        private IEnumerator Tap(Key key)
        {
            foreach (KeyboardState state in new[] { new KeyboardState(key), new KeyboardState() })
            {
                TestInputPump.Pending.Enqueue(() => InputSystem.QueueStateEvent(_keyboard, state));
                for (int i = 0; i < 3; i++)
                {
                    yield return null;
                }
            }
        }

        private static void AddPump() => new GameObject("Test Input Pump").AddComponent<TestInputPump>();

        private static string Line(string name) =>
            GameObject.Find("Main Menu/" + name).GetComponent<Text>().text;

        private static string Fact(string name) =>
            GameObject.Find("Track Menu/Panel/" + name).GetComponent<Text>().text;
    }
}
