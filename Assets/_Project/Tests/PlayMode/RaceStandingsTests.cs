using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// The places the HUD and the finish screen show, in the real Main scene.
    /// Cars are carried along the Track a few metres per physics step, so a
    /// whole Race passes in seconds and every finish is decided by the test.
    /// </summary>
    public sealed class RaceStandingsTests
    {
        private const float Stride = 20f;

        private readonly Dictionary<Rigidbody, float> _carried = new Dictionary<Rigidbody, float>();

        private TrackRoot _track;
        private RaceController _race;
        private LapProgressTracker _player;
        private Rigidbody _body;
        private AiDriver[] _field;
        private RaceHud _hud;
        private float _bestLap;

        private string Position => _hud.transform.Find("Position").GetComponent<Text>().text;

        [SetUp]
        public void RememberTheBestLap() => _bestLap = PlayerSettingsStore.LoadBestLap();

        [TearDown]
        public void RestoreTheBestLap()
        {
            if (_bestLap > 0f)
            {
                PlayerSettingsStore.SaveBestLap(_bestLap);
            }
            else
            {
                PlayerSettingsStore.ClearBestLap();
            }

            PlayerSettingsStore.Flush();
            Time.captureDeltaTime = 0f;
        }

        private IEnumerator StartRace()
        {
            _carried.Clear();
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _race = Object.FindAnyObjectByType<RaceController>();
            _player = Object.FindAnyObjectByType<LapProgressTracker>();
            _body = _player.GetComponent<Rigidbody>();
            _hud = Object.FindAnyObjectByType<RaceHud>();
            _field = Object.FindObjectsByType<AiDriver>().OrderBy(driver => driver.name).ToArray();
            foreach (PlayerInputReader reader in Object.FindObjectsByType<PlayerInputReader>())
            {
                reader.enabled = false;
            }

            yield return WaitForTheStart();
        }

        private IEnumerator WaitForTheStart()
        {
            float deadline = Time.unscaledTime + 10f;
            while (_race.Race.Phase == RacePhase.Countdown && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Racing));
        }

        /// <summary>Puts a car on the Track at a distance measured from the start of the Race.</summary>
        private void Carry(Rigidbody body, float distance)
        {
            body.detectCollisions = false;
            _carried[body] = distance;
            Pose pose = _track.SamplePose(_track.Path.WrapDistance(distance));
            body.position = pose.position + Vector3.up * 0.05f;
            body.rotation = pose.rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        /// <summary>Moves the given cars to their targets together, in strides a Lap counter accepts.</summary>
        private IEnumerator CarryAll(params (Rigidbody Body, float Target)[] moves)
        {
            bool arrived = false;
            while (!arrived)
            {
                arrived = true;
                foreach ((Rigidbody body, float target) in moves)
                {
                    float next = Mathf.MoveTowards(_carried[body], target, Stride);
                    Carry(body, next);
                    arrived &= Mathf.Approximately(next, target);
                }

                // Hold the cars nobody moves this time, so they do not drift.
                foreach (Rigidbody body in _carried.Keys.ToArray())
                {
                    if (moves.All(move => move.Body != body))
                    {
                        Carry(body, _carried[body]);
                    }
                }

                yield return new WaitForFixedUpdate();
            }

            yield return null;
            yield return null;
        }

        private Rigidbody BodyOf(int opponent) => _field[opponent].GetComponent<Rigidbody>();

        private void PickUpTheWholeField()
        {
            Carry(_body, 2f);
            for (int i = 0; i < _field.Length; i++)
            {
                Carry(BodyOf(i), 10f + i * 5f);
            }
        }

        private string[] FinishRows()
        {
            string text = _hud.transform.Find("Finish Screen").Find("Summary").GetComponent<Text>().text;
            string rows = text.Substring(text.IndexOf("\n\n1   ", System.StringComparison.Ordinal) + 2);
            return rows.Split('\n').Take(_field.Length + 1).Select(row => row.Substring(4)).ToArray();
        }

        private string NameOf(int opponent) => _field[opponent].name.ToUpperInvariant();

        [UnityTest]
        public IEnumerator CarsThatFinishedKeepTheOrderTheyFinishedIn()
        {
            yield return StartRace();
            PickUpTheWholeField();
            float end = _track.Path.Length * _race.Race.TotalLaps;

            // Opponent 4 wins and drives on into a fourth Lap.
            yield return CarryAll((BodyOf(3), end + 5f), (_body, end - 200f), (BodyOf(0), end - 120f),
                (BodyOf(1), end - 120f), (BodyOf(2), end - 700f), (BodyOf(4), end - 400f));
            yield return CarryAll((BodyOf(3), end + 6f));

            // Opponents 1 and 2 cross in the same step, and 2 crosses earlier in it.
            yield return CarryAll((BodyOf(0), end - 10f), (BodyOf(1), end - 2f));
            yield return CarryAll((BodyOf(0), end + 10f), (BodyOf(1), end + 18f));
            yield return CarryAll((BodyOf(0), end + 40f));

            // A Lap beyond the finish must not count for or against anybody.
            Assert.That(Position, Is.EqualTo("POS 4/6"));
            yield return CarryAll((_body, end + 15f));

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished));
            Assert.That(FinishRows(), Is.EqualTo(new[]
            {
                NameOf(3), NameOf(1), NameOf(0), "YOU", NameOf(4), NameOf(2)
            }), "Finished cars rank by their own finish, the rest by how far they have come.");
            Assert.That(Position, Is.EqualTo("POS 4/6"), "The HUD must agree with the finish screen.");

            _race.RestartRace();
            yield return null;
            Assert.That(Position, Is.EqualTo("POS 6/6"), "A restart must forget the previous finishes.");
        }

        /// <summary>
        /// The player finishes behind a rival and coasts on past it, over the
        /// next Checkpoint, while the rest of the field stands still.
        /// </summary>
        [UnityTest]
        public IEnumerator ThePositionIsSettledAtTheFinish([Values(true, false)] bool drivenToTheLine)
        {
            yield return StartRace();
            PickUpTheWholeField();
            float end = _track.Path.Length * _race.Race.TotalLaps;
            float place = drivenToTheLine ? end : 200f;

            yield return CarryAll((BodyOf(0), place + 20f), (BodyOf(1), place + 25f), (_body, place - 5f),
                (BodyOf(2), place - 40f), (BodyOf(3), place - 60f), (BodyOf(4), place - 80f));

            if (drivenToTheLine)
            {
                yield return CarryAll((_body, place + 2f));
            }
            else
            {
                // The Race flow ends without the car's own Lap count behind it.
                for (int lap = 0; lap < _race.Race.TotalLaps; lap++)
                {
                    _race.Race.CompleteLap();
                }

                yield return null;
            }

            Assert.That(_race.Race.Phase, Is.EqualTo(RacePhase.Finished));
            Assert.That(System.Array.IndexOf(FinishRows(), "YOU"), Is.EqualTo(2));
            Assert.That(Position, Is.EqualTo("POS 3/6"));

            for (float beyond = 60f; beyond <= 300f; beyond += 60f)
            {
                yield return CarryAll((_body, place + beyond));
                Assert.That(Position, Is.EqualTo("POS 3/6"),
                    "Coasting after the finish must not change the place.");
            }

            _race.RestartRace();
            yield return null;
            Assert.That(Position, Is.EqualTo("POS 6/6"), "The next Race must have live places again.");

            _carried.Clear();
            yield return WaitForTheStart();
            Carry(_body, 2f);
            yield return CarryAll((_body, 60f));
            Assert.That(Position, Is.Not.EqualTo("POS 6/6"));
        }

        [UnityTest]
        public IEnumerator ReversingOffTheGridKeepsThePlayerLast()
        {
            yield return StartRace();
            Carry(_body, 2f);

            for (int i = 0; i < 3; i++)
            {
                yield return CarryAll((_body, -30f));
                Assert.That(Position, Is.EqualTo("POS 6/6"), "Reversing over the line must not gain a place.");
                yield return CarryAll((_body, 5f));
                Assert.That(Position, Is.EqualTo("POS 6/6"));
            }

            Assert.That(_player.LapsCompleted, Is.Zero);
            Assert.That(_player.Progress, Is.LessThan(10f), "The player has driven a few metres.");
            Assert.That(_field.All(opponent => opponent.Progress > _player.Progress), Is.True,
                "Catch-up must not see the player ahead.");
        }

        [UnityTest]
        public IEnumerator BackingOverTheLineAfterALapCostsOnlyThePlacesLost()
        {
            yield return StartRace();
            PickUpTheWholeField();
            float lap = _track.Path.Length;

            yield return CarryAll((_body, lap + 10f), (BodyOf(0), lap + 30f), (BodyOf(1), lap + 5f),
                (BodyOf(2), lap - 20f), (BodyOf(3), lap - 60f), (BodyOf(4), lap - 100f));
            Assert.That(Position, Is.EqualTo("POS 2/6"));
            Assert.That(_player.Progress, Is.EqualTo(lap + 10f).Within(0.5f));

            yield return CarryAll((_body, lap - 40f));
            Assert.That(Position, Is.EqualTo("POS 4/6"), "Three cars are further round the Track.");
            Assert.That(_player.Progress, Is.EqualTo(lap - 40f).Within(0.5f),
                "Catch-up must measure from where the player is.");
            Assert.That(_player.LapsCompleted, Is.EqualTo(1), "The Lap that was driven stays banked.");

            // An opponent pushed back over the line gives its place up too.
            yield return CarryAll((_body, lap + 10f), (BodyOf(0), lap - 10f));
            Assert.That(Position, Is.EqualTo("POS 1/6"));
            Assert.That(_player.LapsCompleted, Is.EqualTo(1), "Crossing back must not count a Lap.");
        }

        [UnityTest]
        public IEnumerator AnOpponentPushedOffTheGridFallsBehindThePlayer()
        {
            yield return StartRace();
            PickUpTheWholeField();

            yield return CarryAll((BodyOf(0), -10f));

            Assert.That(Position, Is.EqualTo("POS 5/6"));
        }

        /// <summary>
        /// The player and a rival cross every line within one frame of each
        /// other, so only the exact crossing tells their times apart.
        /// </summary>
        [UnityTest]
        public IEnumerator LapTimesComeFromTheLineCrossing([Values(15, 30, 60)] int fps)
        {
            yield return StartRace();
            Time.captureDeltaTime = 1f / fps;
            yield return null;
            yield return null;
            double start = Time.timeAsDouble - _race.Race.RaceTime;
            PickUpTheWholeField();

            var crossings = new List<double> { 0d };
            float lap = _track.Path.Length;
            for (int i = 1; i <= _race.Race.TotalLaps; i++)
            {
                yield return CarryAll((_body, i * lap - 11f - i * 2f), (BodyOf(0), i * lap - 9f - i * 2f));

                // Cross in a different physics step of the frame on each Lap.
                for (int step = 0; step < i; step++)
                {
                    Carry(_body, _carried[_body]);
                    Carry(BodyOf(0), _carried[BodyOf(0)]);
                    yield return new WaitForFixedUpdate();
                }

                yield return CarryAll((_body, i * lap + 5f), (BodyOf(0), i * lap + 7f));
                crossings.Add(_player.LapCompletedAt - start);
            }

            RaceState race = _race.Race;
            Assert.That(race.Phase, Is.EqualTo(RacePhase.Finished));
            for (int i = 0; i < race.LapTimes.Count; i++)
            {
                Assert.That(race.LapTimes[i], Is.EqualTo(crossings[i + 1] - crossings[i]).Within(0.003),
                    "Lap " + (i + 1));
            }

            Assert.That(race.RaceTime, Is.EqualTo(crossings[race.TotalLaps]).Within(0.003));
            Assert.That(race.LapTimes.Sum(), Is.EqualTo(race.RaceTime).Within(0.001f),
                "The Laps must add up to the Race.");
            Assert.That(_field[0].LapCompletedAt - start, Is.LessThan(race.RaceTime),
                "The rival crossed first, so its time must be the shorter one.");
            Assert.That(FinishRows()[0], Is.EqualTo(NameOf(0)));
        }

        [UnityTest]
        public IEnumerator AResetAfterHalfALapTheWrongWayRestoresThePlace()
        {
            yield return StartRace();
            PickUpTheWholeField();
            float lap = _track.Path.Length;

            yield return CarryAll((_body, -lap * 0.6f));
            Assert.That(Position, Is.EqualTo("POS 6/6"), "The player really is behind the line.");

            _carried.Remove(_body);
            _player.ResetCar();
            yield return new WaitForFixedUpdate();
            Carry(_body, 2f);
            yield return CarryAll((_body, lap * 0.5f));
            Assert.That(Position, Is.EqualTo("POS 1/6"), "The player is half a Lap ahead of the field.");
            Assert.That(_player.LapsCompleted, Is.Zero, "A reset must not give a Lap.");

            yield return CarryAll((_body, lap + 5f));
            Assert.That(_player.LapsCompleted, Is.EqualTo(1), "The Lap driven after the reset must count.");
        }
    }
}
