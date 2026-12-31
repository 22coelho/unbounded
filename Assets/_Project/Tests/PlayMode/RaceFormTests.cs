using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unbounded.AI;
using Unbounded.App;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>The form each opponent brings to a Race, in the real Main scene.</summary>
    public sealed class RaceFormTests
    {
        private RaceController _race;
        private AiDriver[] _field;

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _race = Object.FindAnyObjectByType<RaceController>();
            _race.SavesProgress = false;
            _field = Object.FindObjectsByType<AiDriver>().OrderBy(driver => driver.name).ToArray();
        }

        private float[] Forms() => _field.Select(driver => driver.Form).ToArray();

        [UnityTest]
        public IEnumerator EveryRestartDrawsNewFormAndASeedRepeatsIt()
        {
            yield return Load();
            float[] first = Forms();
            Assert.That(first.Distinct().Count(), Is.EqualTo(RaceGrid.OpponentCount),
                "Every opponent needs a form of its own from the first Race.");

            _race.SeedForm(7);
            float[] seeded = Forms();
            _race.RestartRace();
            float[] second = Forms();
            Assert.That(second, Is.Not.EqualTo(seeded), "A restart must be a new Race, not the same one again.");

            yield return Load();
            Assert.That(Forms(), Is.Not.EqualTo(first), "A new session must not repeat the last one's Race.");

            _race.SeedForm(7);
            Assert.That(Forms(), Is.EqualTo(seeded));
            _race.RestartRace();
            Assert.That(Forms(), Is.EqualTo(second), "The same seed must give the same run of Races.");
        }

        [UnityTest]
        public IEnumerator AnAutomatedRunAlwaysHasTheSameRaces()
        {
            float volume = AudioListener.volume;
            bool background = Application.runInBackground;
            float[] first = null;
            for (int run = 0; run < 2; run++)
            {
                yield return Load();
                AutomationMode mode = AutomationMode.Begin(new[] { "-autopilot" });
                try
                {
                    if (first == null)
                    {
                        first = Forms();
                    }

                    Assert.That(Forms(), Is.EqualTo(first), "Two captures could not be compared.");
                    Assert.That(Object.FindObjectsByType<AiDriver>().Single(driver => !_field.Contains(driver)).Form,
                        Is.Zero, "The autopilot keeps its tuned pace.");
                }
                finally
                {
                    Object.Destroy(mode.gameObject);
                    AudioListener.volume = volume;
                    Application.runInBackground = background;
                }
            }
        }
    }
}
