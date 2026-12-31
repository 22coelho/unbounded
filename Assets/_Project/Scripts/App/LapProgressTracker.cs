using System;
using System.Collections.Generic;
using Unbounded.Core;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Projects the car onto the Track once per physics step and feeds the pure
    /// LapCounter, watches for wrong-way travel, and owns the reset. The HUD
    /// reads the result through <see cref="IRaceReadout"/>.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class LapProgressTracker : MonoBehaviour, IRaceReadout
    {
        /// <summary>How far past the start/finish line a car is placed on the Grid.</summary>
        public const float StartDistance = 1.5f;

        [SerializeField] private TrackRoot _track;
        [SerializeField] private Rigidbody _body;
        [SerializeField] private int _totalLaps = 3;

        private readonly WrongWayDetector _wrongWay = new WrongWayDetector();
        private LapCounter _counter;

        /// <summary>
        /// A validated Lap was completed and the next one has begun. Carries
        /// <see cref="LapCompletedAt"/>.
        /// </summary>
        public event Action<double> LapCompleted;

        /// <summary>
        /// A Checkpoint was passed: which one, and when on the physics clock,
        /// interpolated like <see cref="LapCompletedAt"/>.
        /// </summary>
        public event Action<int, double> CheckpointPassed;

        /// <summary>
        /// The car was put somewhere else on the Track instead of driving there,
        /// by a reset or a restart, so anything following it must not catch up.
        /// </summary>
        public event Action CarPlaced;

        /// <summary>Wires the tracker when the scene is built from the editor.</summary>
        public void Configure(TrackRoot track, Rigidbody body, int totalLaps = 3)
        {
            _track = track;
            _body = body;
            _totalLaps = Mathf.Max(1, totalLaps);
            BuildCounter();
        }

        /// <summary>The Track the car is measured against.</summary>
        public TrackRoot Track => _track;

        public int CurrentLap
        {
            get
            {
                int total = Mathf.Max(1, _totalLaps);
                return _counter == null ? 1 : Mathf.Clamp(_counter.Lap + 1, 1, total);
            }
        }

        public int TotalLaps => Mathf.Max(1, _totalLaps);

        public bool IsWrongWay => _wrongWay.IsWrongWay;

        /// <summary>Validated Laps completed this Race.</summary>
        public int LapsCompleted => _counter?.Lap ?? 0;

        /// <summary>
        /// When the last validated Lap ended, on the physics clock and
        /// interpolated within the step that crossed the line.
        /// </summary>
        public double LapCompletedAt { get; private set; }

        /// <summary>Checkpoints taken in order on the current Lap.</summary>
        public int CheckpointsPassed => _counter?.CheckpointsPassed ?? 0;

        /// <summary>Checkpoints that count towards the car's place, also behind the line.</summary>
        public int StandingCheckpoints => _counter?.StandingCheckpoints ?? 0;

        /// <summary>Times the car has backed over the line and not yet returned.</summary>
        public int LapsBehindLine => _counter?.LapsBehindLine ?? 0;

        /// <summary>Metres along the current Lap at the last physics step.</summary>
        public float TrackDistance { get; private set; }

        /// <summary>
        /// Metres along the Track this Race from the start/finish line to where
        /// the car is now, counting completed Laps. A reset or driving backwards
        /// lowers it, so catch-up compares where the cars really are.
        /// </summary>
        public float Progress { get; private set; }

        /// <summary>Where a reset would return the car.</summary>
        public float ResetDistance => _counter?.ResetDistance ?? 0f;

        private void Awake()
        {
            if (_body == null)
            {
                _body = GetComponent<Rigidbody>();
            }

            BuildCounter();
            Progress = StartDistance;
            TrackDistance = StartDistance;
        }

        private void FixedUpdate()
        {
            BuildCounter();
            if (_counter == null || _track == null || _track.Path == null || _body == null)
            {
                return;
            }

            float distance = _track.Project(_body.position).Distance;
            TrackDistance = distance;
            LapUpdate update = _counter.Advance(distance);
            if (update.CheckpointPassed)
            {
                CheckpointPassed?.Invoke(update.CheckpointIndex, CrossedAt(update.CheckpointFraction));
            }

            if (update.LapCompleted)
            {
                LapCompletedAt = CrossedAt(update.LineFraction);
                LapCompleted?.Invoke(LapCompletedAt);
            }

            Progress = (LapsCompleted - LapsBehindLine) * _track.Path.Length + distance;

            Vector3 trackForward = _track.transform.TransformDirection(
                _track.Path.SampleDirection(distance));
            Vector3 carForward = _body.rotation * Vector3.forward;

            _wrongWay.Step(
                Vector3.Dot(carForward, trackForward),
                Vector3.Dot(_body.linearVelocity, trackForward),
                Time.fixedDeltaTime);
        }

        /// <summary>The physics clock at a fraction of the way through this step's movement.</summary>
        private static double CrossedAt(float fraction) =>
            Time.fixedTimeAsDouble - (1f - fraction) * Time.fixedDeltaTime;

        /// <summary>
        /// Returns the car to the last Checkpoint it passed, facing along the
        /// Track and at rest. If other cars are in the way it goes beside or
        /// behind the Checkpoint instead, and cars that arrive before it can
        /// move pass through it.
        /// </summary>
        public void ResetCar()
        {
            BuildCounter();
            if (_track == null || _track.Path == null || _body == null)
            {
                return;
            }

            List<CarController> others = OtherCars();
            Pose spot = ResetSpot.Choose(_track, ResetDistance, others);
            PlaceOnTrack(spot);

            // The Standings may be read before the next physics step.
            TrackDistance = _track.Project(spot.position).Distance;
            _counter?.ResetTo(TrackDistance);
            Ghost().Begin(others);
        }

        /// <summary>
        /// Starts the Lap counter again and puts the car back on the Grid, so a
        /// restarted Race leaves no previous Laps behind. Does not reload the scene.
        /// </summary>
        public void RestartLap()
        {
            if (_track == null || _track.Checkpoints == null)
            {
                return;
            }

            _counter = new LapCounter(_track.Checkpoints);
            _wrongWay.Reset();
            Progress = StartDistance;
            TrackDistance = StartDistance;

            if (_track.Path == null || _body == null)
            {
                return;
            }

            // The whole field returns to the Grid, where every slot is free.
            Ghost().End();
            PlaceOnTrack(_track.SamplePose(StartDistance));
        }

        private List<CarController> OtherCars()
        {
            var others = new List<CarController>(FindObjectsByType<CarController>());
            others.RemoveAll(car => car.gameObject == _body.gameObject);
            return others;
        }

        private ResetGhost Ghost()
        {
            return _body.TryGetComponent(out ResetGhost ghost)
                ? ghost
                : _body.gameObject.AddComponent<ResetGhost>();
        }

        private void PlaceOnTrack(Pose pose)
        {
            Vector3 position = pose.position + Vector3.up * 0.05f;

            // The Transform moves too: the body alone would leave the visible
            // car, and the camera behind it, at the old place until the next
            // physics step.
            _body.transform.SetPositionAndRotation(position, pose.rotation);
            _body.position = position;
            _body.rotation = pose.rotation;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.WakeUp();

            _wrongWay.Reset();
            CarPlaced?.Invoke();
        }

        private void BuildCounter()
        {
            if (_counter != null || _track == null || _track.Checkpoints == null)
            {
                return;
            }

            _counter = new LapCounter(_track.Checkpoints);
        }
    }
}
