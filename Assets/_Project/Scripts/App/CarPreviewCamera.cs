using System.Collections.Generic;
using Unbounded.UI;
using Unbounded.Vehicle;
using Unity.Cinemachine;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Circles the player's car while it is being chosen. The Race stands still
    /// meanwhile, so this runs on real time. Before it starts it looks for a way
    /// round the car where nothing comes between: beside a Barrier it rises to
    /// look over it. Everything but the car itself steps out of the picture.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class CarPreviewCamera : MonoBehaviour
    {
        /// <summary>From the middle of the car to the lens, in metres.</summary>
        public const float Distance = 4.5f;

        public const float DegreesPerSecond = 14f;
        private const float StartAngle = 35f;
        private const float AimHeight = 0.45f;
        private const float LensRadius = 0.3f;

        // The way round the car: one height for every step of the circle.
        private const int Steps = 72;
        private const float LowestElevation = 14f;
        private const float HighestElevation = 62f;
        private const float ElevationStep = 4f;
        private const int Smoothing = 4;

        // The car is smaller, but its near end looks larger, and it has to fit in
        // what the menu leaves free. Seen from above, its length takes height too.
        private const float VisibleWidth = 6.6f;
        private const float VisibleHeight = 1.7f;
        private const float VisibleLength = 4.6f;
        private const float NarrowestLens = 40f;
        private const float WidestLens = 90f;

        // Points on the car that must be in sight.
        private static readonly Vector3[] Sights =
        {
            new Vector3(0f, 0.7f, 0f),
            new Vector3(0.7f, 0.35f, 1.5f), new Vector3(-0.7f, 0.35f, 1.5f),
            new Vector3(0.7f, 0.35f, -1.5f), new Vector3(-0.7f, 0.35f, -1.5f)
        };

        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly Collider[] Touching = new Collider[16];

        private readonly float[] _elevations = new float[Steps];
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<Light> _darkened = new List<Light>();

        private CinemachineCamera _camera;
        private CinemachineBrain _brain;
        private Canvas _streaks;
        private Transform _car;
        private float _angle = StartAngle;

        /// <summary>
        /// Starts circling a car, and clears the picture around it. It goes on from
        /// where it last stood, so the view does not jump from one menu to the next.
        /// </summary>
        public void Begin(PlayerCarLook look)
        {
            _car = look.transform;
            _camera = GetComponent<CinemachineCamera>();
            HideEverythingBut(look);
            FindTheWayRound();

            _brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (_brain != null)
            {
                _brain.IgnoreTimeScale = true;
            }

            gameObject.SetActive(true);
        }

        /// <summary>Gives the picture back to the chase camera, as it was.</summary>
        public void End()
        {
            gameObject.SetActive(false);
            if (_brain != null)
            {
                _brain.IgnoreTimeScale = false;
            }

            foreach (Renderer part in _hidden)
            {
                if (part != null)
                {
                    part.enabled = true;
                }
            }

            foreach (Light glow in _darkened)
            {
                if (glow != null)
                {
                    glow.enabled = true;
                }
            }

            if (_streaks != null)
            {
                _streaks.enabled = true;
            }

            _hidden.Clear();
            _darkened.Clear();
        }

        /// <summary>
        /// Moves on by real seconds. The car stands in the middle of the part of
        /// the screen, from 0 to 1 each way, that the menu leaves free.
        /// </summary>
        public void Step(float seconds, Rect free)
        {
            _angle = Mathf.Repeat(_angle + DegreesPerSecond * seconds, 360f);

            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            float elevation = ElevationAt(_angle) * Mathf.Deg2Rad;
            float height = VisibleHeight * Mathf.Cos(elevation) + VisibleLength * Mathf.Sin(elevation);
            float halfHeight = Mathf.Max(
                VisibleWidth / Mathf.Max(0.2f, free.width) / aspect, height / Mathf.Max(0.2f, free.height)) *
                0.5f / Distance;
            float lens = Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Atan(halfHeight), NarrowestLens, WidestLens);
            _camera.Lens.FieldOfView = lens;

            Vector3 position = PositionAt(_angle, ElevationAt(_angle));
            float edge = Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad);
            float aside = Mathf.Rad2Deg * Mathf.Atan((2f * free.center.x - 1f) * aspect * edge);
            float above = Mathf.Rad2Deg * Mathf.Atan((2f * free.center.y - 1f) * edge);
            Quaternion look = Quaternion.LookRotation(Aim() - position);
            transform.SetPositionAndRotation(
                position, Quaternion.Euler(0f, -aside, 0f) * look * Quaternion.Euler(above, 0f, 0f));
        }

        private Vector3 Aim() => _car.position + Vector3.up * AimHeight;

        private Vector3 PositionAt(float angle, float elevation) =>
            Aim() + Quaternion.Euler(-elevation, _car.eulerAngles.y + angle, 0f) * Vector3.forward * Distance;

        private float ElevationAt(float angle)
        {
            float at = angle / 360f * Steps;
            int step = (int)at;
            return Mathf.Lerp(_elevations[step % Steps], _elevations[(step + 1) % Steps], at - step);
        }

        /// <summary>
        /// Takes the lowest clear height at every angle, then the highest of its
        /// neighbours, and their average, so the camera has risen in time and
        /// never jumps.
        /// </summary>
        private void FindTheWayRound()
        {
            var clear = new float[Steps];
            for (int i = 0; i < Steps; i++)
            {
                clear[i] = LowestElevation;
                while (clear[i] < HighestElevation && !IsClear(PositionAt(i * 360f / Steps, clear[i])))
                {
                    clear[i] += ElevationStep;
                }
            }

            var raised = new float[Steps];
            for (int i = 0; i < Steps; i++)
            {
                for (int near = -Smoothing; near <= Smoothing; near++)
                {
                    raised[i] = Mathf.Max(raised[i], clear[(i + near + Steps) % Steps]);
                }
            }

            for (int i = 0; i < Steps; i++)
            {
                float sum = 0f;
                for (int near = -Smoothing; near <= Smoothing; near++)
                {
                    sum += raised[(i + near + Steps) % Steps];
                }

                _elevations[i] = sum / (2 * Smoothing + 1);
            }
        }

        private bool IsClear(Vector3 position)
        {
            int touching = Physics.OverlapSphereNonAlloc(position, LensRadius, Touching, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < touching; i++)
            {
                if (IsInTheWay(Touching[i]))
                {
                    return false;
                }
            }

            foreach (Vector3 sight in Sights)
            {
                Vector3 toCar = _car.TransformPoint(sight) - position;
                int hits = Physics.RaycastNonAlloc(position, toCar.normalized, Hits, toCar.magnitude, ~0,
                    QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits; i++)
                {
                    if (IsInTheWay(Hits[i].collider))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>The cars are not: the player's is the subject and the others are hidden.</summary>
        private static bool IsInTheWay(Collider other) => other.GetComponentInParent<CarController>() == null;

        /// <summary>
        /// The game opens on a menu, so the effects warm up in this picture. Their
        /// copies are too small to see, but they must be drawn.
        /// </summary>
        private static bool IsWarmingUp(Component part) => part.GetComponentInParent<EffectWarmup>(true) != null;

        private void HideEverythingBut(PlayerCarLook look)
        {
            foreach (CarController car in FindObjectsByType<CarController>())
            {
                foreach (Renderer part in car.GetComponentsInChildren<Renderer>(true))
                {
                    if (part.enabled && !IsWarmingUp(part) && part.GetComponentInParent<WheelVisuals>(true) is var body &&
                        (body == null || car.gameObject != look.gameObject))
                    {
                        part.enabled = false;
                        _hidden.Add(part);
                    }
                }

                foreach (Light glow in car.GetComponentsInChildren<Light>(true))
                {
                    if (glow.enabled && !IsWarmingUp(glow))
                    {
                        glow.enabled = false;
                        _darkened.Add(glow);
                    }
                }
            }

            SpeedStreaks streaks = FindAnyObjectByType<SpeedStreaks>();
            _streaks = streaks != null ? streaks.GetComponentInParent<Canvas>() : null;
            if (_streaks != null)
            {
                _streaks.enabled = false;
            }
        }
    }
}
