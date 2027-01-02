using System.Collections;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Draws the Nitro, drift, and Grass effects once, too small to see, while the game
    /// is still loading. The GPU programs and pipelines they need are built the
    /// first time they are drawn, which would otherwise freeze the picture on
    /// the first burst and on the first drift.
    /// </summary>
    public sealed class EffectWarmup : MonoBehaviour
    {
        /// <summary>Frames the copies stay in view; the GPU work starts on the first.</summary>
        public const int Frames = 4;

        private const float InvisibleSize = 0.001f;

        /// <summary>Runs once per session: what it builds outlives the scene.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            DriftEffects player = FindAnyObjectByType<DriftEffects>();
            if (player != null)
            {
                Begin(player.gameObject);
            }
        }

        /// <summary>Warms up the effects of one car, which must be in view.</summary>
        public static EffectWarmup Begin(GameObject car)
        {
            var host = new GameObject("Effect Warmup");
            host.transform.SetParent(car.transform, false);
            var warmup = host.AddComponent<EffectWarmup>();
            warmup.StartCoroutine(warmup.Draw(car));
            return warmup;
        }

        private IEnumerator Draw(GameObject car)
        {
            // Copies, so the effects' own state never shows a burst or a slide.
            if (car.TryGetComponent(out NitroBoostEffect nitro))
            {
                CopyNitro(nitro);
            }

            if (car.TryGetComponent(out DriftEffects drift))
            {
                CopyDrift(drift);
            }

            if (car.TryGetComponent(out GrassEffects grass))
            {
                CopyParticles(grass.Dust);
                CopyParticles(grass.Blades);
            }

            for (int i = 0; i < Frames; i++)
            {
                yield return null;
            }

            Destroy(gameObject);
        }

        private void CopyNitro(NitroBoostEffect nitro)
        {
            if (nitro.Flames != null)
            {
                GameObject flames = Instantiate(nitro.Flames, transform, true);
                flames.transform.localScale = Vector3.one * InvisibleSize;
                flames.SetActive(true);
            }

            if (nitro.Glow != null)
            {
                // The light matters most: the first one switches every lit
                // surface in view to a different shader variant.
                Light glow = Instantiate(nitro.Glow, transform, true);
                glow.intensity = InvisibleSize;
                glow.enabled = true;
            }
        }

        private void CopyDrift(DriftEffects drift)
        {
            if (drift.Smoke != null)
            {
                CopyParticles(drift.Smoke);
            }

            if (drift.Mark != null)
            {
                TrailRenderer mark = Instantiate(drift.Mark, transform, true);
                mark.widthMultiplier = InvisibleSize;
                mark.emitting = false;
                for (int i = 0; i < 3; i++)
                {
                    mark.AddPosition(mark.transform.position + mark.transform.forward * (0.2f * i));
                }
            }
        }

        private void CopyParticles(ParticleSystem original)
        {
            ParticleSystem copy = Instantiate(original, transform, true);
            copy.Emit(new ParticleSystem.EmitParams { startSize = InvisibleSize, startLifetime = 5f }, 1);
        }
    }
}
