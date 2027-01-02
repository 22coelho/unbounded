using System;
using System.Linq;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.Track;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unbounded.App
{
    /// <summary>
    /// Runs the Race flow around the pure <see cref="RaceState"/>: the Countdown
    /// that holds the car, the race clock, the finish screen, restart without a
    /// scene reload, pause with resume or quit, and the main screen before it all. It is the one object that
    /// knows the Race, the car's Lap progress, the drive input, and the HUD.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class RaceController : MonoBehaviour
    {
        private const float GoDisplaySeconds = 0.8f;
        private const float VolumeStep = 0.05f;
        private const float SensitivityStep = 0.05f;
        private const float HintSeconds = 6f;

        /// <summary>
        /// How long after the finish its menu starts to listen. Nitro and Confirm
        /// are one button, and a press meant for the car must not choose anything.
        /// </summary>
        private const float FinishMenuDelay = 1.5f;

        private const string ControlHint = "SPACE / B  DRIFT    |    R / Y  RESET";

        [SerializeField] private LapProgressTracker _lapProgress;
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private RaceHud _hud;
        [SerializeField] private AiDriver[] _opponents = new AiDriver[0];
        [SerializeField] private PlayerCarLook _look;
        [SerializeField] private CarScreen _carScreen;
        [SerializeField] private MainScreen _mainScreen;
        [SerializeField] private TrackScreen _trackScreen;
        [SerializeField] private int _track;
        [SerializeField] private int _totalLaps = RaceState.DefaultLaps;
        [SerializeField] private float _countdownSeconds = RaceState.DefaultCountdown;

        private RaceState _race;
        private RacePhase _lastPhase;
        private double _steppedAt;
        private bool _paused;
        private float _goRemaining;
        private float _hintRemaining;
        private bool _hintShown;
        private bool _bestLapImprovedThisRace;
        private RacerProgress[] _field;
        private double?[] _finishTimes;
        private int _formSeed;
        private string[] _racerNames;
        private bool _placesSettled;
        private RaceResult[] _results;

        // When the clock started, and each car's Laps, on the physics clock.
        private double _startedAt;
        private int[] _lapsSeen;
        private double[] _lapEndedAt;
        private float[] _bestLaps;

        private FinishParking _parking;
        private FinishedCars _finishedCars;
        private float[] _distances;
        private float[] _laterals;
        private float[] _speeds;
        private bool[] _finished;
        private int[] _order;
        private PassingTimes[] _passing;
        private readonly GapReading _gapAhead = new GapReading();
        private readonly GapReading _gapBehind = new GapReading();
        private int _playerPosition = 1;

        private GameSettings _settings = GameSettings.Default;

        // One for each car, because each drives differently.
        private readonly BestLapRecord[] _records =
            CarChoice.Bodies.Select(_ => new BestLapRecord()).ToArray();

        private readonly MenuCursor _pauseMenu = new MenuCursor(PausePanel.Rows, false);
        private readonly MenuCursor _finishMenu = new MenuCursor(FinishPanel.Rows, false);
        private float _finishMenuIn = FinishMenuDelay;

        // The car the Race is driven in; the car screen may show another.
        private CarChoice _car;
        private bool _skipMainMenu;

        // The next Track's scene opens its main menu on the tile the player left.
        private static int _arrivalRow = MainScreenPanel.StartRow;
        private bool _leaving;

        /// <summary>The best Lap in the car the Race is driven in.</summary>
        private BestLapRecord BestLap => _records[_car.Body];

        /// <summary>The Track this scene holds.</summary>
        public TrackChoice Track => new TrackChoice(_track);

        /// <summary>The Race being run.</summary>
        public RaceState Race => _race;

        /// <summary>Whether the simulation is frozen on the pause screen.</summary>
        public bool IsPaused => _paused;

        /// <summary>
        /// Whether the main screen is up, or the car or Track screen opened from it. The
        /// cars stand on the Grid and the Countdown waits.
        /// </summary>
        public bool IsInMainMenu { get; private set; }

        /// <summary>Whether the player is choosing a car. The cars stand on the Grid then.</summary>
        public bool IsChoosingCar => _carScreen != null && _carScreen.IsOpen;

        /// <summary>Whether the player is choosing a Track.</summary>
        public bool IsChoosingTrack => _trackScreen != null && _trackScreen.IsOpen;

        /// <summary>
        /// Whether best Laps and settings are written to disk. Off while the
        /// autopilot drives, so its Laps never replace the player's.
        /// </summary>
        public bool SavesProgress { get; set; } = true;

        /// <summary>
        /// Ends the program once the settings are written. Replaceable, so a
        /// test can watch a quit without stopping itself.
        /// </summary>
        public Action ExitGame { get; set; } = ExitApplication;

        /// <summary>Wires the flow when the scene is built from the editor.</summary>
        public void Configure(LapProgressTracker lapProgress, PlayerInputReader input, RaceHud hud,
            int totalLaps = RaceState.DefaultLaps, AiDriver[] opponents = null)
        {
            _lapProgress = lapProgress;
            _input = input;
            _hud = hud;
            _opponents = opponents ?? new AiDriver[0];
            _totalLaps = Mathf.Max(1, totalLaps);
            BuildRace();
        }

        /// <summary>Wires the player's car and its screen when the scene is built from the editor.</summary>
        public void ConfigureCar(PlayerCarLook look, CarScreen carScreen)
        {
            _look = look;
            _carScreen = carScreen;
        }

        /// <summary>Wires the screen the game opens on, and the one for the Track, when the scene is built from the editor.</summary>
        public void ConfigureMainScreen(MainScreen mainScreen, TrackScreen trackScreen)
        {
            _mainScreen = mainScreen;
            _trackScreen = trackScreen;
        }

        /// <summary>Tells the Race which Track it is on when the scene is built from the editor.</summary>
        public void ConfigureTrack(TrackChoice track) => _track = track.Index;

        /// <summary>
        /// Goes straight to the Countdown, for runs without a player. Called before
        /// the first frame, the main screen never opens.
        /// </summary>
        public void SkipMainMenu()
        {
            _skipMainMenu = true;
            if (IsInMainMenu)
            {
                CloseMainMenu();
                AudioListener.pause = false;
            }
        }

        /// <summary>
        /// Drives the default car, whatever is saved, so automated runs always
        /// look the same. The saved choice stays as it is.
        /// </summary>
        public void UseDefaultCar() => ShowCar(CarChoice.Default);

        /// <summary>
        /// Gives every opponent the <see cref="DriverForm"/> of this seed, for the
        /// Race on the Grid. Each restart moves on to the next seed, so a session
        /// that starts from a fixed one always runs the same Races.
        /// </summary>
        public void SeedForm(int seed)
        {
            _formSeed = seed;
            int opponents = _opponents?.Length ?? 0;
            for (int i = 0; i < opponents; i++)
            {
                if (_opponents[i] != null)
                {
                    _opponents[i].SetForm(seed, i);
                }
            }
        }

        /// <summary>
        /// Starts the Race again from the Countdown, returning the car to the
        /// Grid and clearing every Lap and time. The scene is not reloaded.
        /// </summary>
        public void RestartRace()
        {
            if (_race == null)
            {
                return;
            }

            _race.Restart();
            _paused = false;
            _goRemaining = 0f;
            _hintRemaining = 0f;
            _bestLapImprovedThisRace = false;
            _finishMenuIn = FinishMenuDelay;
            _finishMenu.Reset();
            _lastPhase = _race.Phase;
            ForgetResults();
            ForgetGaps();
            Time.timeScale = 1f;
            AudioListener.pause = false;

            _lapProgress?.RestartLap();
            _input?.Car?.ResetNitro();
            _input?.Car?.GetComponent<DriftEffects>()?.ClearMarks();
            ResetCarAudio();
            ReturnOpponentsToTheGrid();
            SeedForm(unchecked(_formSeed + 1));
            ApplyControls(false);

            _hud?.HideSplit();
            _hud?.HideFinish();
            _hud?.SetPaused(false);
            RefreshHud();
        }

        private void Awake()
        {
            AudioListener.pause = false;
            _settings = PlayerSettingsStore.LoadSettings();
            for (int body = 0; body < _records.Length; body++)
            {
                var car = new CarChoice(body, 0);
                _records[body] = new BestLapRecord(
                    PlayerSettingsStore.LoadBestLap(car, Track), PlayerSettingsStore.LoadBestLapSplits(car, Track));
            }

            if (_lapProgress == null)
            {
                _lapProgress = FindAnyObjectByType<LapProgressTracker>();
            }

            if (_input == null)
            {
                _input = FindAnyObjectByType<PlayerInputReader>();
            }

            if (_hud == null)
            {
                _hud = FindAnyObjectByType<RaceHud>();
            }

            ApplySettings();
            ShowCar(PlayerSettingsStore.LoadCar());

            if (_opponents == null || _opponents.Length == 0)
            {
                _opponents = FindObjectsByType<AiDriver>();
            }

            // The opponents wake before the Track builds its path, so their
            // Grid distance is seeded here, once the Track is ready.
            if (_opponents != null)
            {
                foreach (AiDriver opponent in _opponents)
                {
                    if (opponent != null)
                    {
                        opponent.SeedGridProgress();
                    }
                }
            }

            BuildRace();

            // A new session starts anywhere, so its Races are not the last one's.
            SeedForm(Guid.NewGuid().GetHashCode());
        }

        private void Start()
        {
            int row = _arrivalRow;
            _arrivalRow = MainScreenPanel.StartRow;
            if (!_skipMainMenu)
            {
                OpenMainMenu(row);
            }
        }

        private void OnEnable()
        {
            if (_lapProgress != null)
            {
                _lapProgress.LapCompleted += OnLapCompleted;
                _lapProgress.CheckpointPassed += OnCheckpointPassed;
                _lapProgress.CarPlaced += OnCarPlaced;
            }
        }

        private void OnDisable()
        {
            if (_lapProgress != null)
            {
                _lapProgress.LapCompleted -= OnLapCompleted;
                _lapProgress.CheckpointPassed -= OnCheckpointPassed;
                _lapProgress.CarPlaced -= OnCarPlaced;
            }

            if (_paused || IsChoosingCar || IsInMainMenu)
            {
                _paused = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        private void Update()
        {
            if (_race == null)
            {
                return;
            }

            if (IsInMainMenu)
            {
                RunMainMenu();
                return;
            }

            // Before the pause button is read: the cars have already driven this
            // frame, so its time counts even when the Race is paused in it.
            _race.Step(Time.deltaTime);
            _steppedAt = Time.timeAsDouble;
            if (_race.Phase == RacePhase.Racing)
            {
                _startedAt = _steppedAt - _race.RaceTime;
            }

            if (_input != null && _input.PausePressed && _race.Phase != RacePhase.Finished)
            {
                SetPaused(!_paused);

                // Whatever went down together with Pause was meant for the car,
                // so the menu starts reading on the next frame.
                if (_paused)
                {
                    RefreshHud();
                    return;
                }
            }

            if (_input != null && _input.QuitPressed && (_paused || _race.Phase == RacePhase.Finished))
            {
                Quit();
                return;
            }

            if (_paused)
            {
                HandlePauseMenu();
                RefreshHud();
                return;
            }

            if (_lastPhase == RacePhase.Countdown && _race.Phase == RacePhase.Racing)
            {
                _goRemaining = GoDisplaySeconds;
                if (!_hintShown)
                {
                    _hintRemaining = HintSeconds;
                    _hintShown = true;
                }
            }

            _lastPhase = _race.Phase;
            if (_goRemaining > 0f)
            {
                _goRemaining = Mathf.Max(0f, _goRemaining - Time.deltaTime);
            }

            if (_hintRemaining > 0f)
            {
                _hintRemaining = Mathf.Max(0f, _hintRemaining - Time.deltaTime);
            }

            if (_race.Phase == RacePhase.Finished && RunFinishMenu())
            {
                return;
            }

            // The same button resets to the Track while racing and restarts the
            // Race when the finish screen is up, where there is nothing to reset.
            if (_race.Phase == RacePhase.Finished && _input != null && _input.ResetPressed)
            {
                RestartRace();
                return;
            }

            // The Pause button never drives the car, so a press meant for the car
            // just after the line cannot throw the results away.
            if (_race.Phase == RacePhase.Finished && _input != null && _input.PausePressed)
            {
                ReturnToMainMenu();
                return;
            }

            ApplyControls(_race.Phase == RacePhase.Racing);

            RefreshHud();
        }

        /// <summary>
        /// Shows the main screen over the Grid. Time runs on, so the cars settle
        /// on the Road, but the Race is not stepped and nobody has the controls.
        /// </summary>
        private void OpenMainMenu(int row = MainScreenPanel.StartRow)
        {
            if (_mainScreen == null || _look == null || _input == null)
            {
                return;
            }

            IsInMainMenu = true;
            AudioListener.pause = true;
            _input.IgnoreHeldMenuControls();
            _hud?.SetVisible(false);
            _mainScreen.Open(_look, row);
            ShowMainScreen();
        }

        private void ReturnToMainMenu()
        {
            RestartRace();
            SaveSettings();
            OpenMainMenu();
        }

        private void CloseMainMenu()
        {
            IsInMainMenu = false;
            if (IsChoosingCar)
            {
                _carScreen.Close();
                ShowCar(_car);
            }
            else if (IsChoosingTrack)
            {
                _trackScreen.Close();
            }
            else
            {
                _mainScreen.Close();
            }

            _hud?.SetVisible(true);
        }

        private void RunMainMenu()
        {
            if (_leaving)
            {
                return;
            }

            if (IsChoosingCar)
            {
                ChooseCar();
                return;
            }

            if (IsChoosingTrack)
            {
                ChooseTrack();
                return;
            }

            switch (_mainScreen.Step(_input))
            {
                case MainScreen.Outcome.StartRace:
                    CloseMainMenu();
                    RestartRace();
                    return;
                case MainScreen.Outcome.ChooseCar:
                    _mainScreen.Close();
                    _input.IgnoreHeldMenuControls();
                    _carScreen.Open(_look);
                    return;
                case MainScreen.Outcome.ChooseTrack:
                    _mainScreen.Close();
                    _input.IgnoreHeldMenuControls();
                    _trackScreen.Open(Track, track => track.Equals(Track)
                        ? BestLap.Time
                        : PlayerSettingsStore.LoadBestLap(_car, track));
                    return;
                case MainScreen.Outcome.Quit:
                    Quit();
                    return;
                case MainScreen.Outcome.Adjust:
                    Adjust(_mainScreen.Row == MainScreenPanel.VolumeRow, _mainScreen.Direction);
                    break;
                case MainScreen.Outcome.ClearBestLap:
                    ClearBestLap();
                    break;
            }

            ShowMainScreen();
        }

        private void ShowMainScreen() =>
            _mainScreen.Show(_car, Track, _settings, BestLap.HasTime, BestLap.Time);

        private void ChooseTrack()
        {
            ChoiceOutcome outcome = _trackScreen.Step(_input);
            if (outcome == ChoiceOutcome.StillChoosing)
            {
                return;
            }

            if (outcome == ChoiceOutcome.Back || _trackScreen.Choice.Equals(Track))
            {
                _trackScreen.Close();
                OpenMainMenu(MainScreenPanel.TrackRow);
                return;
            }

            _leaving = true;
            _arrivalRow = MainScreenPanel.TrackRow;
            SaveSettings();
            if (SavesProgress)
            {
                PlayerSettingsStore.SaveTrack(_trackScreen.Choice);
            }

            _trackScreen.ShowLoading();
            SceneManager.LoadScene(_trackScreen.Choice.Scene);
        }

        private void ChooseCar()
        {
            ChoiceOutcome outcome = _carScreen.Step(_input);
            if (outcome == ChoiceOutcome.StillChoosing)
            {
                return;
            }

            bool chosen = outcome == ChoiceOutcome.Done;
            _carScreen.Close();
            ShowCar(chosen ? _look.Choice : _car);
            if (chosen && SavesProgress)
            {
                PlayerSettingsStore.SaveCar(_car);
            }

            OpenMainMenu(MainScreenPanel.CarRow);
        }

        private void ShowCar(CarChoice choice)
        {
            _car = choice;
            _look?.Show(choice);
            _hud?.SetPlayerColor(choice.Color);
            if (_input != null && _input.Car != null)
            {
                _input.Car.Config = CarStats.For(choice).ToHandling();
            }
        }

        /// <summary>
        /// Laps end within a physics step, which runs before this frame's clock
        /// step, so the Race is told how far from its clock the line was crossed.
        /// </summary>
        private void OnLapCompleted(double crossedAt)
        {
            if (_race == null)
            {
                return;
            }

            int lapsBefore = _race.LapsCompleted;
            _race.CompleteLap(crossedAt - _steppedAt);
            if (_race.LapsCompleted > lapsBefore && BestLap.Splits.Count > 0)
            {
                ShowSplit(_race.LastLapTime, BestLap.Time);
            }

            // The player's Lap event is the only one that reaches here, so a
            // faster Lap replaces the stored record and is written out at once.
            if (_race.LastLapTime > 0f && BestLap.TryRecord(_race.LastLapTime, _race.LastLapSplits))
            {
                _bestLapImprovedThisRace = true;
                if (SavesProgress)
                {
                    PlayerSettingsStore.SaveBestLap(BestLap.Time, BestLap.Splits, _car, Track);
                }
            }
        }

        /// <summary>Times a Checkpoint like the line, and compares it with the best Lap.</summary>
        private void OnCheckpointPassed(int checkpoint, double passedAt)
        {
            if (_race != null && _race.PassCheckpoint(checkpoint, passedAt - _steppedAt) &&
                checkpoint < BestLap.Splits.Count)
            {
                ShowSplit(_race.Splits[checkpoint], BestLap.Splits[checkpoint]);
            }
        }

        /// <summary>
        /// The player was put back on the Track, so when it first drove past the
        /// points behind it says nothing about the cars that follow it now.
        /// </summary>
        private void OnCarPlaced() => _passing?[0]?.Clear();

        private void ShowSplit(float time, float best)
        {
            _hud?.ShowSplit(RaceClock.HundredthsBetween(time, best));
        }

        private void OnApplicationQuit()
        {
            SaveSettings();
        }

        /// <summary>
        /// Freezes or resumes the simulation. Pausing leaves the Race state
        /// untouched, so resuming continues from the same moment.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (_race == null || paused == _paused)
            {
                return;
            }

            _paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;

            if (paused)
            {
                _pauseMenu.Reset();
                _input?.IgnoreHeldMenuControls();
            }
            else
            {
                SaveSettings();
            }

            ApplyControls(!paused && _race.Phase == RacePhase.Racing);

            _hud?.SetPaused(paused);
        }

        private void Quit()
        {
            Time.timeScale = 1f;
            _paused = false;
            AudioListener.pause = false;
            SaveSettings();
            ExitGame();
        }

        private static void ExitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void BuildRace()
        {
            _race = new RaceState(Mathf.Max(1, _totalLaps), _countdownSeconds);
            _lastPhase = _race.Phase;
            _paused = false;
            _goRemaining = 0f;
            _hintRemaining = 0f;
            _bestLapImprovedThisRace = false;

            BuildRacerField();
            ApplyControls(_race.Phase == RacePhase.Racing);
        }

        private void BuildRacerField()
        {
            int opponents = _opponents?.Length ?? 0;
            _field = new RacerProgress[opponents + 1];
            _finishTimes = new double?[opponents + 1];
            _racerNames = new string[opponents + 1];
            _racerNames[0] = "You";
            _order = new int[opponents + 1];
            _results = new RaceResult[opponents + 1];
            _lapsSeen = new int[opponents + 1];
            _lapEndedAt = new double[opponents + 1];
            _bestLaps = new float[opponents + 1];
            _parking = new FinishParking(opponents + 1);
            _finishedCars?.MakeSolid();
            _finishedCars = null;
            _distances = new float[opponents + 1];
            _laterals = new float[opponents + 1];
            _speeds = new float[opponents + 1];
            _finished = new bool[opponents + 1];
            _placesSettled = false;
            _passing = null;
            ForgetGaps();

            for (int i = 0; i < opponents; i++)
            {
                _racerNames[i + 1] = RaceGrid.NameFor(i);
            }

            _playerPosition = 1;
        }

        /// <summary>
        /// Reads every car's live progress into the field and works out the
        /// player's place. Read every frame, so a place changes as cars pass
        /// each other rather than only when a Checkpoint is crossed. A car's
        /// finish is noted once, so driving on does not cost it its place. The
        /// player's place, and those ahead of it, are settled at the finish.
        /// </summary>
        private void RefreshStandings()
        {
            if (_field == null || _lapProgress == null || _race == null)
            {
                return;
            }

            _field[0] = ReadProgress(0, _lapProgress.LapsCompleted, _lapProgress.LapsBehindLine,
                _lapProgress.StandingCheckpoints, _lapProgress.TrackDistance, _lapProgress.LapCompletedAt);

            int opponents = Mathf.Min(_opponents?.Length ?? 0, _field.Length - 1);
            for (int i = 0; i < opponents; i++)
            {
                AiDriver opponent = _opponents[i];
                _field[i + 1] = opponent == null
                    ? default
                    : ReadProgress(i + 1, opponent.LapsCompleted, opponent.LapsBehindLine,
                        opponent.StandingCheckpoints, opponent.TrackDistance, opponent.LapCompletedAt);
            }

            if (!_placesSettled)
            {
                _playerPosition = Standings.PositionOf(_field, 0);
            }

            RefreshGaps();
        }

        /// <summary>
        /// Works out the time gaps to the cars placed directly ahead of and
        /// behind the player, from when each car passed each point of the Track.
        /// Read after the physics steps of a frame, so all cars are seen at the
        /// same moment.
        /// </summary>
        private void RefreshGaps()
        {
            float lap = _lapProgress.Track?.Path?.Length ?? 0f;
            if (_race.Phase != RacePhase.Racing || lap <= 0f)
            {
                _gapAhead.Clear();
                _gapBehind.Clear();
                return;
            }

            if (_passing == null)
            {
                _passing = new PassingTimes[_field.Length];
                for (int i = 0; i < _passing.Length; i++)
                {
                    _passing[i] = new PassingTimes(lap);
                }
            }

            double now = Time.fixedTimeAsDouble;
            _passing[0].Record(
                (_lapProgress.LapsCompleted - _lapProgress.LapsBehindLine) * lap + _lapProgress.TrackDistance, now);
            for (int i = 1; i < _passing.Length; i++)
            {
                AiDriver opponent = _opponents[i - 1];
                if (opponent != null)
                {
                    _passing[i].Record(
                        (opponent.LapsCompleted - opponent.LapsBehindLine) * lap + opponent.TrackDistance, now);
                }
            }

            Standings.Order(_field, _order);
            int player = Array.IndexOf(_order, 0);
            int ahead = Neighbour(player, -1);
            int behind = Neighbour(player, 1);
            _gapAhead.Follow(ahead, ahead < 0 ? null : _passing[ahead], _passing[0], lap, Time.deltaTime);
            _gapBehind.Follow(behind, _passing[0], behind < 0 ? null : _passing[behind], lap, Time.deltaTime);
        }

        /// <summary>The next car in the order that is really there, or none.</summary>
        private int Neighbour(int place, int step)
        {
            for (int i = place + step; i >= 0 && i < _order.Length; i += step)
            {
                if (_opponents[_order[i] - 1] != null)
                {
                    return _order[i];
                }
            }

            return GapReading.NoCar;
        }

        private void ForgetGaps()
        {
            _gapAhead.Clear();
            _gapBehind.Clear();
            if (_passing == null)
            {
                return;
            }

            foreach (PassingTimes car in _passing)
            {
                car.Clear();
            }
        }

        private void ShowGaps()
        {
            _hud.SetGapAhead(NameOf(_gapAhead), _gapAhead.Laps, _gapAhead.Tenths);
            _hud.SetGapBehind(NameOf(_gapBehind), _gapBehind.Laps, _gapBehind.Tenths);
        }

        private string NameOf(GapReading gap) => gap.Car == GapReading.NoCar ? null : _racerNames[gap.Car];

        private RacerProgress ReadProgress(int index, int laps, int lapsBehindLine, int checkpoints,
            float distance, double lapCompletedAt)
        {
            if (laps > _lapsSeen[index] && laps <= _race.TotalLaps)
            {
                float lapTime = (float)(lapCompletedAt - (_lapsSeen[index] == 0 ? _startedAt : _lapEndedAt[index]));
                _bestLaps[index] = _lapsSeen[index] == 0 ? lapTime : Mathf.Min(_bestLaps[index], lapTime);
                _lapsSeen[index] = laps;
                _lapEndedAt[index] = lapCompletedAt;
            }

            if (laps >= _race.TotalLaps && _finishTimes[index] == null)
            {
                _finishTimes[index] = lapCompletedAt;
            }

            return new RacerProgress(Mathf.Min(laps, _race.TotalLaps), checkpoints, distance,
                _finishTimes[index], lapsBehindLine);
        }

        /// <summary>
        /// Lists the field for the finish screen. The cars behind the player are
        /// still racing for their places, and their rows fill in as they finish.
        /// </summary>
        private void RefreshResults()
        {
            if (!_placesSettled)
            {
                _placesSettled = true;
                Standings.Order(_field, _order);
            }
            else
            {
                Standings.OrderFrom(_field, _order, _playerPosition);
            }

            for (int i = 0; i < _order.Length; i++)
            {
                int car = _order[i];
                _results[i] = car == 0
                    ? new RaceResult(_racerNames[0], true, _race.RaceTime, _race.BestLapTime)
                    : new RaceResult(_racerNames[car], false,
                        _finishTimes[car].HasValue ? (float)(_finishTimes[car].Value - _startedAt) : 0f,
                        _bestLaps[car]);
            }
        }

        private void ForgetResults()
        {
            _placesSettled = false;
            _parking.Reset();
            _finishedCars?.MakeSolid();
            Array.Clear(_finishTimes, 0, _finishTimes.Length);
            Array.Clear(_lapsSeen, 0, _lapsSeen.Length);
            Array.Clear(_bestLaps, 0, _bestLaps.Length);
        }

        private void ApplyControls(bool enabled)
        {
            // Nobody drives the player's car after the finish, so it brings
            // itself to rest instead of coasting into the first Barrier. The
            // opponents do the same, each after its own finish.
            bool over = _race.Phase == RacePhase.Finished;
            if (over)
            {
                ParkFinishedCars();
            }

            if (_input != null)
            {
                _input.ControlsEnabled = enabled;
                _input.Stopping = over;
            }

            if (_opponents == null)
            {
                return;
            }

            for (int i = 0; i < _opponents.Length; i++)
            {
                if (_opponents[i] != null)
                {
                    bool parked = over && _parking.IsParked(i + 1);
                    _opponents[i].ControlsEnabled = enabled || over && !parked;
                    _opponents[i].Stopping = parked;
                }
            }
        }

        private void ParkFinishedCars()
        {
            TrackRoot track = _lapProgress != null ? _lapProgress.Track : null;
            if (track == null || track.Path == null)
            {
                return;
            }

            _distances[0] = _lapProgress.TrackDistance;
            _laterals[0] = track.Project(_lapProgress.transform.position).LateralOffset;
            _speeds[0] = 0f;
            _finished[0] = true;
            for (int i = 1; i < _distances.Length; i++)
            {
                AiDriver opponent = _opponents[i - 1];
                bool there = opponent != null && opponent.Car != null;

                // A stopping car no longer follows its own distance.
                TrackProjection at = there ? track.Project(opponent.Car.transform.position) : default;
                _distances[i] = there ? at.Distance : float.NaN;
                _laterals[i] = at.LateralOffset;
                _speeds[i] = there ? opponent.Car.SpeedMetresPerSecond : 0f;
                _finished[i] = there && opponent.LapsCompleted >= _race.TotalLaps;
            }

            // A reset just before the finish would make the player solid again.
            if (!_parking.IsParked(0) && _lapProgress.TryGetComponent(out ResetGhost ghost))
            {
                ghost.End();
            }

            for (int i = 0; i < _finished.Length; i++)
            {
                if (_finished[i])
                {
                    FinishedCars().LetThrough(i);
                }
            }

            _parking.Step(_distances, _laterals, _speeds, _finished, track.Path.Length);
        }

        private FinishedCars FinishedCars()
        {
            if (_finishedCars == null)
            {
                var cars = new Collider[_field.Length];
                cars[0] = _lapProgress.GetComponent<Collider>();
                for (int i = 1; i < cars.Length; i++)
                {
                    cars[i] = _opponents[i - 1] != null ? _opponents[i - 1].GetComponent<Collider>() : null;
                }

                _finishedCars = new FinishedCars(cars);
            }

            return _finishedCars;
        }

        private void ReturnOpponentsToTheGrid()
        {
            if (_opponents == null)
            {
                return;
            }

            foreach (AiDriver opponent in _opponents)
            {
                if (opponent != null)
                {
                    opponent.ReturnToGrid();
                }
            }
        }

        /// <summary>
        /// Drops every car back to its idle engine note, so a restart does not
        /// carry the previous Lap's pitch into the Countdown.
        /// </summary>
        private void ResetCarAudio()
        {
            _input?.Car?.GetComponent<CarAudio>()?.ResetSound();

            if (_opponents == null)
            {
                return;
            }

            foreach (AiDriver opponent in _opponents)
            {
                if (opponent?.Car != null)
                {
                    opponent.Car.GetComponent<CarAudio>()?.ResetSound();
                }
            }
        }

        private void RefreshHud()
        {
            if (_hud == null || _race == null)
            {
                return;
            }

            if (_race.Phase == RacePhase.Countdown)
            {
                _hud.HideCountdown();
                float fraction = _race.CountdownRemaining / Mathf.Max(0.01f, _countdownSeconds);
                int lit = Mathf.Clamp(Mathf.CeilToInt((1f - fraction) * 5f), 1, 5);
                _hud.ShowStartLights(lit, false);
            }
            else if (_goRemaining > 0f)
            {
                _hud.ShowStartLights(5, true);
                _hud.ShowCountdown("GO!");
            }
            else
            {
                _hud.HideStartLights();
                _hud.HideCountdown();
            }

            if (_hintRemaining > 0f && _race.Phase == RacePhase.Racing && !_paused)
            {
                _hud.ShowHint(ControlHint);
            }
            else
            {
                _hud.HideHint();
            }

            _hud.SetRaceTime(_race.RaceTime);
            _hud.SetLapTime(_race.CurrentLapTime);
            _hud.SetBestLap(BestLap.Time, BestLap.HasTime);
            _hud.SetPaused(_paused);

            if (_paused)
            {
                _hud.ShowPauseMenu(Track.Name, _settings, _pauseMenu.Row, BestLap.HasTime, BestLap.Time);
            }

            RefreshStandings();
            _hud.SetPosition(_playerPosition, _field.Length);
            ShowGaps();

            if (_race.Phase == RacePhase.Finished)
            {
                RefreshResults();
                _hud.ShowFinish(Track.Name, _race.RaceTime, BestLap.Time,
                    _race.LapTimes, _bestLapImprovedThisRace, _results, _finishMenu.Row);
            }
            else
            {
                _hud.HideFinish();
            }
        }

        /// <summary>
        /// Moves between the tiles of the pause screen: nudges the selected
        /// setting, goes on with the Race, restarts it, or leaves it.
        /// </summary>
        private void HandlePauseMenu()
        {
            if (_input == null)
            {
                return;
            }

            if (_input.ClearBestPressed)
            {
                ClearBestLap();
            }

            // The reset button restarts the Race whichever tile is selected.
            if (_input.ResetPressed)
            {
                RestartRace();
                return;
            }

            int direction = _pauseMenu.Step(_input.MenuNavigate, Time.unscaledDeltaTime);
            switch (_pauseMenu.Row)
            {
                case PausePanel.VolumeRow:
                case PausePanel.SteeringRow:
                    if (direction != 0)
                    {
                        Adjust(_pauseMenu.Row == PausePanel.VolumeRow, direction);
                    }

                    break;
                case PausePanel.ResumeRow when _input.ConfirmPressed:
                    SetPaused(false);
                    _input.IgnoreHeldNitro();
                    break;
                case PausePanel.RestartRow when _input.ConfirmPressed:
                    RestartRace();
                    break;
                case PausePanel.MainMenuRow when _input.ConfirmPressed:
                    ReturnToMainMenu();
                    break;
            }
        }

        /// <summary>Moves between the tiles of the finish screen. Returns whether one of them was chosen.</summary>
        private bool RunFinishMenu()
        {
            if (_input == null)
            {
                return false;
            }

            if (_finishMenuIn > 0f)
            {
                _finishMenuIn -= Time.unscaledDeltaTime;
                _input.IgnoreHeldMenuControls();
                return false;
            }

            _finishMenu.Step(_input.MenuNavigate, Time.unscaledDeltaTime);
            if (!_input.ConfirmPressed)
            {
                return false;
            }

            switch (_finishMenu.Row)
            {
                case FinishPanel.AgainRow:
                    RestartRace();
                    break;
                case FinishPanel.MainMenuRow:
                    ReturnToMainMenu();
                    break;
                default:
                    Quit();
                    break;
            }

            return true;
        }

        /// <summary>Nudges the volume or the steering.</summary>
        private void Adjust(bool volume, float direction)
        {
            _settings = volume
                ? _settings.WithMasterVolume(_settings.MasterVolume + direction * VolumeStep)
                : _settings.WithSteeringSensitivity(
                    _settings.SteeringSensitivity + direction * SensitivityStep);

            ApplySettings();
            if (SavesProgress)
            {
                PlayerSettingsStore.SaveSettings(_settings);
            }
        }

        private void SaveSettings()
        {
            if (!SavesProgress)
            {
                return;
            }

            PlayerSettingsStore.SaveSettings(_settings);
            PlayerSettingsStore.Flush();
        }

        private void ApplySettings()
        {
            AudioListener.volume = _settings.MasterVolume;

            if (_input != null)
            {
                _input.SteeringSensitivity = _settings.SteeringSensitivity;
            }
        }

        /// <summary>Drops this car's stored best Lap, but only when the player asks for it.</summary>
        private void ClearBestLap()
        {
            if (!BestLap.Clear())
            {
                return;
            }

            if (SavesProgress)
            {
                PlayerSettingsStore.ClearBestLap(_car, Track);
            }

            _hud?.HideSplit();
        }
    }
}
