using NUnit.Framework;
using Unbounded.App;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The impact shake is pure, so its decay and its mapping from a collision
    /// speed are tested without a scene or a camera.
    /// </summary>
    public sealed class CameraShakeTests
    {
        private const float Step = 1f / 60f;

        private static CameraShake Shake() => new CameraShake(CameraShake.Settings.Default);

        [Test]
        public void AGentleTouchDoesNotShakeTheCamera()
        {
            CameraShake shake = Shake();
            Assert.That(shake.StrengthForClosingSpeed(1f), Is.Zero);
            Assert.That(shake.StrengthForClosingSpeed(2.9f), Is.Zero);
        }

        [Test]
        public void AHardImpactReachesFullAmplitude()
        {
            CameraShake shake = Shake();
            Assert.That(shake.StrengthForClosingSpeed(60f), Is.EqualTo(1f));
            Assert.That(shake.StrengthForClosingSpeed(30f), Is.GreaterThan(0.9f));
        }

        [Test]
        public void ShakeOffsetsFollowTheAmplitudeAndSettleToRest()
        {
            CameraShake shake = Shake();
            shake.Impulse(1f);
            shake.Step(Step);

            Assert.That(shake.Amplitude, Is.GreaterThan(0.5f));
            Assert.That(shake.PositionOffset.sqrMagnitude, Is.GreaterThan(0f));
            Assert.That(shake.AngleOffset.sqrMagnitude, Is.GreaterThan(0f));

            for (int i = 0; i < 240; i++)
            {
                shake.Step(Step);
            }

            Assert.That(shake.Amplitude, Is.Zero);
            Assert.That(shake.PositionOffset, Is.EqualTo(UnityEngine.Vector3.zero));
            Assert.That(shake.AngleOffset, Is.EqualTo(UnityEngine.Vector3.zero));
        }

        [Test]
        public void RepeatedImpactsAreCapped()
        {
            CameraShake shake = Shake();
            for (int i = 0; i < 10; i++)
            {
                shake.Impulse(1f);
            }

            Assert.That(shake.Amplitude, Is.EqualTo(1f));
        }
    }
}
