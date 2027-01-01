using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// The Lap time, the split at each Checkpoint, and what is kept on disk, in
    /// the real Main scene. The player's car is carried round the Track.
    /// </summary>
    public sealed class SplitTests
    {
        private const string BodyKey = "car.body";
        private const float Stride = 20f;

        /// <summary>A best Lap that no carried Lap can beat, and one that every carried Lap beats.</summary>
        private const float Fast = 0.5f;
        private const float Slow = 300f;

        private static readonly float[] FastSplits = { 0.1f, 0.2f, 0.3f, 0.4f };
        private static readonly float[] SlowSplits = { 60f, 120f, 180f, 240f };

        private BestLapBackup _saved;
        private TrackRoot _track;
        private RaceController _race;
        private LapProgressTracker _player;
        private Rigidbody _body;
        private RaceHud _hud;
        private float _at;
        private List<double> _passedAt;

        private Text Split => _hud.transform.Find("Split").GetComponent<Text>();

        [SetUp]
        public void RememberTheBestLap() => _saved = new BestLapBackup();

        [TearDown]
        public void RestoreTheBestLap()
        {
            _saved.Restore();
            PlayerPrefs.DeleteKey(BodyKey);
            Time.timeScale = 1f;
        }

        private IEnumerator StartRace()
        {
            yield return MainScene.LoadRace();

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _player = Object.FindAnyObjectByType<LapProgressTracker>();
            _body = _player.GetComponent<Rigidbody>();
            _body.detectCollisions = false;
            _hud = Object.FindAnyObjectByType<RaceHud>();
            _passedAt = new List<double>();
            _player.CheckpointPassed += (_, at) => _passedAt.Add(at);
            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                Object.Destroy(driver.gameObject);
            }

            float deadline = Time.unscaledTime + 10f;
            while (_race.Race.Phase == RacePhase.Countdown && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
            _at = 2f;
        }

        private IEnumerator CarryTo(float distance)
        {
            while (_at < distance)
            {
                _at = Mathf.MoveTowards(_at, distance, Stride);
                Pose pose = _track.SamplePose(_track.Path.WrapDistance(_at));
                _body.position = pose.position + Vector3.up * 0.05f;
                _body.rotation = pose.rotation;
                _body.linearVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
            }

            yield return null;
            yield return null;
        }

        private float Gate(int checkpoint) => _track.Checkpoints.DistanceAt(checkpoint);

        [UnityTest]
        public IEnumerator EachCheckpointShowsTheDifferenceToTheBestLap([Values(true, false)] bool faster)
        {
            PlayerSettingsStore.SaveBestLap(faster ? Slow : Fast, faster ? SlowSplits : FastSplits);
            yield return StartRace();
            double start = Time.timeAsDouble - _race.Race.RaceTime;
            float[] best = faster ? SlowSplits : FastSplits;
            Color color = Color.clear;

            for (int i = 0; i < _track.Checkpoints.Count; i++)
            {
                yield return CarryTo(Gate(i) - 3f);
                yield return CarryTo(Gate(i) + 3f);

                float time = _race.Race.Splits[i];
                Assert.That(time, Is.EqualTo(_passedAt[i] - start).Within(0.003), "Checkpoint " + i);
                Assert.That(Split.gameObject.activeSelf, Is.True);
                Assert.That(Split.text, Does.StartWith(faster ? "-" : "+"));
                Assert.That(Split.text, Is.EqualTo(
                    RaceClock.FormatDifference(RaceClock.HundredthsBetween(time, best[i]))));

                color = Split.color;
            }

            Assert.That(faster ? color.g > color.r : color.r > color.g, Is.True, "Green is faster, red is slower.");
            Text lapTime = _hud.transform.Find("Lap Time").GetComponent<Text>();
            Assert.That(lapTime.text, Does.StartWith("LAP 0:0"));

            // The line has its split too, against the best Lap as it was.
            _hud.HideSplit();
            yield return CarryTo(_track.Path.Length + 3f);
            Assert.That(Split.gameObject.activeSelf, Is.True, "The line shows the whole Lap's difference.");
            Assert.That(Split.text, Does.StartWith(faster ? "-" : "+"));

            Time.timeScale = 4f;
            yield return new WaitForSeconds(3.2f);
            Assert.That(Split.gameObject.activeSelf, Is.False, "The split goes away by itself.");
        }

        [UnityTest]
        public IEnumerator ANewBestLapIsSavedWithItsCheckpoints([Values(0, 3)] int body)
        {
            var car = new CarChoice(body, 0);
            var other = new CarChoice(body + 1, 0);
            PlayerPrefs.SetInt(BodyKey, body);
            PlayerSettingsStore.SaveBestLap(Slow, SlowSplits, car);
            PlayerSettingsStore.SaveBestLap(Slow, SlowSplits, other);
            yield return StartRace();
            yield return CarryTo(_track.Path.Length + 3f);

            Assert.That(PlayerSettingsStore.LoadBestLap(car), Is.EqualTo(_race.Race.LastLapTime));
            Assert.That(PlayerSettingsStore.LoadBestLapSplits(car), Is.EqualTo(_race.Race.LastLapSplits.ToArray()));
            Assert.That(_race.Race.LastLapSplits.Count, Is.EqualTo(_track.Checkpoints.Count));

            _race.SendMessage("ClearBestLap");
            Assert.That(PlayerSettingsStore.LoadBestLap(car), Is.Zero);
            Assert.That(PlayerSettingsStore.LoadBestLapSplits(car), Is.Empty, "Clearing takes the splits too.");
            Assert.That(PlayerSettingsStore.LoadBestLap(other), Is.EqualTo(Slow), "Another car keeps its own.");
            Assert.That(PlayerSettingsStore.LoadBestLapSplits(other), Is.EqualTo(SlowSplits));
            Assert.That(Split.gameObject.activeSelf, Is.False);
            yield return CarryTo(_track.Path.Length + Gate(0) + 3f);
            Assert.That(Split.gameObject.activeSelf, Is.False, "There is nothing left to compare with.");
        }

        [UnityTest]
        public IEnumerator ABestLapWithoutSplitsIsKeptAndShowsNone()
        {
            // As an older version leaves it: a time alone, or beside the
            // Checkpoint times of a Lap that has been beaten since.
            PlayerSettingsStore.SaveBestLap(Slow, SlowSplits);
            PlayerPrefs.SetFloat(BestLapBackup.TimeKey, Fast);
            Assert.That(PlayerSettingsStore.LoadBestLapSplits(), Is.Empty);

            yield return StartRace();
            for (int i = 0; i < _track.Checkpoints.Count; i++)
            {
                yield return CarryTo(Gate(i) + 3f);
                Assert.That(Split.gameObject.activeSelf, Is.False);
            }

            yield return CarryTo(_track.Path.Length + 3f);
            Assert.That(Split.gameObject.activeSelf, Is.False);
            Assert.That(_race.Race.LapsCompleted, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetFloat(BestLapBackup.TimeKey), Is.EqualTo(Fast));
        }

        [Test]
        public void TimesFromBeforeTheCarsDriftedOrTheLongerTrackAreHiddenAndKept(
            [Values("race.bestLapTime", "race.bestLapTime.v2")] string old)
        {
            bool had = PlayerPrefs.HasKey(old);
            float before = PlayerPrefs.GetFloat(old);
            try
            {
                PlayerSettingsStore.ClearBestLap();
                PlayerPrefs.SetFloat(old, Fast);
                Assert.That(PlayerSettingsStore.LoadBestLap(), Is.Zero);

                PlayerSettingsStore.SaveBestLap(Slow);
                PlayerSettingsStore.ClearBestLap();
                Assert.That(PlayerPrefs.GetFloat(old), Is.EqualTo(Fast));
            }
            finally
            {
                if (had)
                {
                    PlayerPrefs.SetFloat(old, before);
                }
                else
                {
                    PlayerPrefs.DeleteKey(old);
                }
            }
        }

        [UnityTest]
        public IEnumerator AnAutomatedRunSavesNoSplits()
        {
            PlayerSettingsStore.SaveBestLap(Slow, SlowSplits);
            string saved = PlayerPrefs.GetString(BestLapBackup.SplitsKey);
            yield return StartRace();
            bool background = Application.runInBackground;
            AutomationMode run = AutomationMode.Begin(new[] { "-autopilot" });
            try
            {
                yield return CarryTo(_track.Path.Length + 3f);
                Assert.That(_race.Race.LastLapTime, Is.GreaterThan(0f).And.LessThan(Slow));
                Assert.That(PlayerPrefs.GetFloat(BestLapBackup.TimeKey), Is.EqualTo(Slow));
                Assert.That(PlayerPrefs.GetString(BestLapBackup.SplitsKey), Is.EqualTo(saved));
            }
            finally
            {
                Object.DestroyImmediate(run.gameObject);
                Application.runInBackground = background;
            }
        }
    }
}
