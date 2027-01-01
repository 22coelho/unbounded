using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.TestTools;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>The tail lamps follow the brake on every car in the real Main scene.</summary>
    public sealed class BrakeLightsTests
    {
        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator EveryBodyLightsItsTailLampsWithTheBrakeAndTheHandbrake()
        {
            yield return MainScene.LoadRace();
            PlayerCarLook look = Object.FindAnyObjectByType<PlayerCarLook>();
            look.GetComponent<PlayerInputReader>().enabled = false;
            CarController car = look.GetComponent<CarController>();
            BrakeLights lights = look.GetComponent<BrakeLights>();

            for (int body = 0; body < CarChoice.Bodies.Count; body++)
            {
                look.Show(new CarChoice(body, 1));
                string name = CarChoice.Bodies[body];
                yield return Drive(car, new HandlingInput { Throttle = 1f });
                Assert.That(ShowsLitLamps(lights), Is.False, name + " must not light up on the throttle.");

                car.SetInput(new HandlingInput { Brake = 0.2f });
                yield return null;
                yield return null;
                Assert.That(ShowsLitLamps(lights), Is.True, name + " must light up at once, on a light brake.");

                yield return Drive(car, default);
                Assert.That(ShowsLitLamps(lights), Is.False, name + " must go dark when the brake is released.");

                yield return Drive(car, new HandlingInput { Throttle = 1f, Handbrake = true });
                Assert.That(ShowsLitLamps(lights), Is.True, name + " must light up on the handbrake.");
            }
        }

        [UnityTest]
        public IEnumerator OpponentsLightUpWhenTheyBrakeAndOnlyThen()
        {
            yield return MainScene.LoadRace();
            BrakeLights[] field = Object.FindObjectsByType<AiDriver>()
                .Select(driver => driver.GetComponent<BrakeLights>()).ToArray();
            Assert.That(field.Length, Is.EqualTo(RaceGrid.OpponentCount));
            var cars = field.Select(lights => lights.GetComponent<CarController>()).ToArray();
            var released = new float[field.Length];
            var lit = new bool[field.Length];
            var dark = new bool[field.Length];

            RaceController race = Object.FindAnyObjectByType<RaceController>();
            float deadline = Time.time + 60f;
            Time.timeScale = 3f;
            while (Time.time < deadline && !(lit.All(seen => seen) && dark.All(seen => seen)))
            {
                yield return null;
                for (int i = 0; i < field.Length; i++)
                {
                    if (cars[i].IsBraking)
                    {
                        released[i] = Time.time;
                        Assert.That(ShowsLitLamps(field[i]), Is.True, cars[i].name + " braked with dark lamps.");
                        lit[i] = true;
                    }
                    else if (Time.time > released[i] + BrakeLights.HoldSeconds)
                    {
                        Assert.That(ShowsLitLamps(field[i]), Is.False, cars[i].name + " stayed lit off the brake.");
                        dark[i] |= race.Race.Phase == RacePhase.Racing;
                    }
                }
            }

            Assert.That(lit, Is.All.True, "Every opponent must brake within a minute of racing.");
            Assert.That(dark, Is.All.True, "Every opponent must come off the brake as well.");
        }

        /// <summary>Holds an input for longer than the lamps outlast the brake.</summary>
        private static IEnumerator Drive(CarController car, HandlingInput input)
        {
            car.SetInput(input);
            yield return new WaitForSeconds(BrakeLights.HoldSeconds * 2f);
            yield return null;
        }

        /// <summary>Whether the body on show is drawn with lit lamps. It must carry some.</summary>
        private static bool ShowsLitLamps(BrakeLights lights)
        {
            MeshRenderer[] shown = lights.Lamps.Where(lamp => lamp.gameObject.activeInHierarchy).ToArray();
            Assert.That(shown, Is.Not.Empty, lights.name + " has no tail lamps on show.");
            bool lit = shown[0].sharedMaterials.Contains(lights.LitMaterial);
            Assert.That(shown.All(lamp => lamp.sharedMaterials.Contains(lights.LitMaterial) == lit), Is.True);
            return lit;
        }
    }
}
