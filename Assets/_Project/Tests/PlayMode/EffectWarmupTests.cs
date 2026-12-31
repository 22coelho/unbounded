using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// The first Nitro burst and the first drift must not be the first time
    /// their materials are drawn, or the game freezes while the GPU work is built.
    /// </summary>
    public sealed class EffectWarmupTests
    {
        [UnityTest]
        public IEnumerator WarmupDrawsEveryEffectOnceAndLeavesNoTrace()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            NitroBoostEffect nitro = Object.FindAnyObjectByType<DriftEffects>().GetComponent<NitroBoostEffect>();
            DriftEffects drift = nitro.GetComponent<DriftEffects>();
            GrassEffects grass = nitro.GetComponent<GrassEffects>();
            var expected = new HashSet<string>
            {
                nitro.Flames.GetComponentInChildren<Renderer>(true).sharedMaterial.name,
                drift.Smoke.GetComponent<Renderer>().sharedMaterial.name,
                drift.Mark.sharedMaterial.name,
                grass.Dust.GetComponent<Renderer>().sharedMaterial.name,
                grass.Blades.GetComponent<Renderer>().sharedMaterial.name
            };
            Assert.That(expected.Count, Is.EqualTo(4), "The Grass dust shares the tyre smoke's material.");
            int children = nitro.GetComponentsInChildren<Transform>(true).Length;

            EffectWarmup warmup = EffectWarmup.Begin(nitro.gameObject);
            var drawn = new HashSet<string>();
            bool lit = false;
            for (int i = 0; i < EffectWarmup.Frames + 4; i++)
            {
                if (warmup != null)
                {
                    // An unattended editor does not draw the Game view by itself.
                    Camera.main.Render();
                    lit |= warmup.GetComponentsInChildren<Light>().Any(light => light.enabled);
                    foreach (Renderer renderer in warmup.GetComponentsInChildren<Renderer>())
                    {
                        if (renderer.isVisible)
                        {
                            drawn.Add(renderer.sharedMaterial.name);
                        }
                    }
                }

                Assert.That(nitro.Flames.activeSelf, Is.False, "The warmup must not show a burst.");
                Assert.That(drift.SmokeParticles, Is.Zero, "The warmup must not show smoke.");
                yield return null;
            }

            Assert.That(drawn, Is.EquivalentTo(expected), "Every effect must be drawn before it is needed.");
            Assert.That(lit, Is.True, "The burst's light must be warmed up too.");
            Assert.That(warmup == null, Is.True, "The warmup must remove itself.");
            Assert.That(nitro.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(children));
        }
    }
}
