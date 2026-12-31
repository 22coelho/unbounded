using System;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// A decaying, deterministic camera shake. It is pure so the feel can be
    /// tested without a scene: an impact adds amplitude, every step decays it,
    /// and the offsets are sine waves in three axes so the camera does not
    /// visibly repeat. The chase rig applies the result to Cinemachine's final
    /// camera state.
    /// </summary>
    public sealed class CameraShake
    {
        [Serializable]
        public struct Settings
        {
            /// <summary>Oscillation frequency, in hertz.</summary>
            public float Frequency;

            /// <summary>Time constant of the decay, in seconds.</summary>
            public float Decay;

            /// <summary>Peak positional offset at full amplitude, in metres.</summary>
            public float MaxPosition;

            /// <summary>Peak angular offset at full amplitude, in degrees.</summary>
            public float MaxAngle;

            /// <summary>Amplitude of the steady tremor at full rush, where one is a hard hit.</summary>
            public float MaxTremor;

            /// <summary>Closing speed below which an impact does not shake the camera.</summary>
            public float MinImpactSpeed;

            /// <summary>Closing speed at which an impact reaches full amplitude.</summary>
            public float MaxImpactSpeed;

            public static Settings Default => new Settings
            {
                Frequency = 24f,
                Decay = 0.16f,
                MaxPosition = 0.22f,
                MaxAngle = 1.4f,
                MaxTremor = 0.09f,
                MinImpactSpeed = 3f,
                MaxImpactSpeed = 28f
            };
        }

        private readonly Settings _settings;
        private float _amplitude;
        private float _time;

        public CameraShake(Settings settings)
        {
            _settings = settings;
        }

        /// <summary>Current amplitude, from zero at rest to one after a hard hit.</summary>
        public float Amplitude => _amplitude;

        /// <summary>
        /// How much of the steady tremor to add, from zero to one. It lies under
        /// the impacts and never decays by itself, so <see cref="Amplitude"/>
        /// stays a measure of impacts alone.
        /// </summary>
        public float Tremor { get; set; }

        /// <summary>Position offset for the frame, in world metres.</summary>
        public Vector3 PositionOffset { get; private set; }

        /// <summary>Euler angle offset for the frame, in degrees.</summary>
        public Vector3 AngleOffset { get; private set; }

        /// <summary>Adds an impact, where one is the hardest hit the camera handles.</summary>
        public void Impulse(float strength)
        {
            _amplitude = Mathf.Clamp01(_amplitude + Mathf.Clamp01(strength));
        }

        /// <summary>Maps a collision's closing speed onto an impact strength.</summary>
        public float StrengthForClosingSpeed(float metresPerSecond)
        {
            float span = Mathf.Max(0.01f, _settings.MaxImpactSpeed - _settings.MinImpactSpeed);
            return Mathf.Clamp01((metresPerSecond - _settings.MinImpactSpeed) / span);
        }

        /// <summary>Advances the shake by one frame.</summary>
        public void Step(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);
            _time += dt;

            if (_amplitude <= 0.0005f)
            {
                _amplitude = 0f;
            }

            float strength = Mathf.Max(_amplitude, Mathf.Clamp01(Tremor) * _settings.MaxTremor);
            if (strength <= 0.0005f)
            {
                PositionOffset = Vector3.zero;
                AngleOffset = Vector3.zero;
                return;
            }

            float phase = _time * _settings.Frequency * Mathf.PI * 2f;
            PositionOffset = new Vector3(
                Mathf.Sin(phase) * _settings.MaxPosition * strength,
                Mathf.Sin(phase * 1.37f + 1.1f) * _settings.MaxPosition * strength,
                0f);
            AngleOffset = new Vector3(
                Mathf.Sin(phase * 0.83f + 0.4f) * _settings.MaxAngle * strength,
                Mathf.Sin(phase * 1.11f + 2.2f) * _settings.MaxAngle * strength,
                Mathf.Sin(phase * 0.67f) * _settings.MaxAngle * strength);

            _amplitude *= Mathf.Exp(-dt / Mathf.Max(0.001f, _settings.Decay));
        }
    }
}
