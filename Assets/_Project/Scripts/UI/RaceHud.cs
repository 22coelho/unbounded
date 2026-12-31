using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unbounded.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.UI
{
    /// <summary>
    /// The HUD: lap counter, wrong-way warning, Countdown, Race timer, finish
    /// screen, and pause screen. The lap numbers are polled through the race
    /// readout; the Race flow pushes the Countdown and overlay state in, so the
    /// HUD needs no knowledge of who computes the Race.
    /// </summary>
    public sealed class RaceHud : MonoBehaviour
    {
        private static readonly Color NitroReadyColor = new Color(0.28f, 0.82f, 1f);
        private static readonly Color NitroBoostColor = new Color(1f, 0.63f, 0.1f);
        private static readonly Color NitroEmptyColor = new Color(0.9f, 0.18f, 0.14f);

        [SerializeField] private Text _lapText;
        [SerializeField] private Text _positionText;
        [SerializeField] private Text _gapAheadText;
        [SerializeField] private Text _gapBehindText;
        [SerializeField] private Text _wrongWayText;
        [SerializeField] private Text _countdownText;
        [SerializeField] private Text _timerText;
        [SerializeField] private Text _lapTimeText;
        [SerializeField] private Text _bestLapText;
        [SerializeField] private Text _splitText;
        [SerializeField] private Text _speedValueText;
        [SerializeField] private Text _speedUnitText;
        [SerializeField] private Text _hintText;
        [SerializeField] private GameObject _finishScreen;
        [SerializeField] private Text _finishSummaryText;
        [SerializeField] private ResultsTable _results;
        [SerializeField] private GameObject[] _hiddenAtFinish = new GameObject[0];
        [SerializeField] private GameObject _pauseScreen;
        [SerializeField] private Text _pauseSummaryText;
        [SerializeField] private MonoBehaviour _readoutSource;
        [SerializeField] private RectTransform _nitroFill;
        [SerializeField] private Image _nitroFillImage;
        [SerializeField] private Text _nitroLabel;
        [SerializeField] private MonoBehaviour _nitroSource;
        [SerializeField] private MonoBehaviour _speedSource;
        [SerializeField] private Image[] _startLights = new Image[0];

        /// <summary>The widest shape, 16:9, that the overlays were laid out for.</summary>
        private const float DesignAspect = 16f / 9f;

        private const float PositionFlashSeconds = 0.65f;
        private const float SplitSeconds = 3f;
        private static readonly Color FasterColor = new Color(0.36f, 1f, 0.45f);
        private static readonly Color SlowerColor = new Color(1f, 0.42f, 0.34f);
        private static readonly Color PositionFlashColor = new Color(1f, 0.86f, 0.32f);
        private static readonly Color StartLightOffColor = new Color(0.07f, 0.07f, 0.08f, 0.72f);
        private static readonly Color StartLightRedColor = new Color(1f, 0.09f, 0.06f);
        private static readonly Color StartLightGreenColor = new Color(0.16f, 1f, 0.3f);

        private IRaceReadout _readout;
        private INitroReadout _nitro;
        private ISpeedReadout _speed;
        private int _shownLap = -1;
        private int _shownTotal = -1;
        private int _shownPosition = -1;
        private int _shownField = -1;
        private int _shownWrongWay = -1;
        private (string Name, int Laps, int Tenths) _shownGapAhead;
        private (string Name, int Laps, int Tenths) _shownGapBehind;
        private int _shownTime = -1;
        private int _shownLapTime = -1;
        private int _shownNitro = -1;
        private int _shownSpeed = -1;
        private int _shownBestLap = -2;
        private int _shownLights = -1;
        private bool _shownLightsGreen;
        private bool _lightsVisible;
        private bool _hintVisible;
        private float _positionFlash;
        private float _splitRemaining;
        private string _shownCountdown;
        private string _shownPause;
        private string _shownHint;
        private bool _finishShown;

        /// <summary>Whether the start lights are on screen, for tests.</summary>
        public bool StartLightsVisible => _lightsVisible;

        /// <summary>How many start lights are lit, for tests.</summary>
        public int StartLightsLit => _shownLights;

        /// <summary>Whether the start lights are green rather than red, for tests.</summary>
        public bool StartLightsGreen => _shownLightsGreen;

        /// <summary>Whether the position label is currently flashing, for tests.</summary>
        public bool PositionFlashActive => _positionFlash > 0f;

        /// <summary>The speed the speedometer is showing, in km/h, for tests.</summary>
        public int SpeedKilometresPerHour { get; private set; }

        /// <summary>Wires the permanent HUD labels when the scene is built from the editor.</summary>
        public void Configure(Text lapText, Text positionText, Text wrongWayText)
        {
            _lapText = lapText;
            _positionText = positionText;
            _wrongWayText = wrongWayText;
            Refresh();
        }

        /// <summary>Wires the gaps to the cars around the player when the scene is built from the editor.</summary>
        public void ConfigureGaps(Text ahead, Text behind)
        {
            _gapAheadText = ahead;
            _gapBehindText = behind;
        }

        /// <summary>Wires the Nitro meter when the scene is built from the editor.</summary>
        public void ConfigureNitro(
            RectTransform fill, Image fillImage, Text label, MonoBehaviour nitroSource)
        {
            _nitroFill = fill;
            _nitroFillImage = fillImage;
            _nitroLabel = label;
            _nitroSource = nitroSource;
            _nitro = nitroSource as INitroReadout;
            _shownNitro = -1;
            RefreshNitro();
        }

        /// <summary>Wires the speedometer when the scene is built from the editor.</summary>
        public void ConfigureSpeed(Text value, Text unit, MonoBehaviour speedSource)
        {
            _speedValueText = value;
            _speedUnitText = unit;
            _speedSource = speedSource;
            _speed = speedSource as ISpeedReadout;
            _shownSpeed = -1;
            RefreshSpeed();
        }

        /// <summary>Wires the five start lights when the scene is built from the editor.</summary>
        public void ConfigureStartLights(Image[] lights)
        {
            _startLights = lights ?? new Image[0];
            _shownLights = -1;
            HideStartLights();
        }

        /// <summary>Wires the one-time control hint when the scene is built from the editor.</summary>
        public void ConfigureHint(Text hint)
        {
            _hintText = hint;
            HideHint();
        }

        /// <summary>Wires the Race flow labels and overlays when the scene is built from the editor.</summary>
        public void ConfigureRace(Text countdownText, Text timerText, GameObject finishScreen,
            Text finishSummaryText, GameObject pauseScreen, Text pauseSummaryText)
        {
            _countdownText = countdownText;
            _timerText = timerText;
            _finishScreen = finishScreen;
            _finishSummaryText = finishSummaryText;
            _pauseScreen = pauseScreen;
            _pauseSummaryText = pauseSummaryText;

            if (_countdownText != null)
            {
                _countdownText.gameObject.SetActive(false);
            }

            if (_finishScreen != null)
            {
                _finishScreen.SetActive(false);
            }

            if (_pauseScreen != null)
            {
                _pauseScreen.SetActive(false);
            }
        }

        /// <summary>
        /// Wires the results table, and the items that make way for it, when the
        /// scene is built from the editor.
        /// </summary>
        public void ConfigureResults(ResultsTable results, GameObject[] hiddenAtFinish)
        {
            _results = results;
            _hiddenAtFinish = hiddenAtFinish;
        }

        /// <summary>Wires the Lap time, best Lap, and split when the scene is built from the editor.</summary>
        public void ConfigureLapTimes(Text lapTimeText, Text bestLapText, Text splitText)
        {
            _lapTimeText = lapTimeText;
            _bestLapText = bestLapText;
            _splitText = splitText;
            _shownLapTime = -1;
            _shownBestLap = -2;
            HideSplit();
        }

        /// <summary>Hides everything the HUD shows, or brings it all back as it was.</summary>
        public void SetVisible(bool visible)
        {
            if (TryGetComponent(out Canvas canvas))
            {
                canvas.enabled = visible;
            }
        }

        /// <summary>Marks the player on the map and in the results in the colour of their car.</summary>
        public void SetPlayerColor(Color color)
        {
            GetComponentInChildren<TrackMap>(true)?.SetPlayerColor(color);
            _results?.SetPlayerColor(color);
        }

        /// <summary>Points the HUD at the object that computes the race.</summary>
        public void Bind(MonoBehaviour readoutSource)
        {
            _readoutSource = readoutSource;
            _readout = readoutSource as IRaceReadout;
            _shownLap = -1;
            _shownTotal = -1;
            _shownWrongWay = -1;
            Refresh();
        }

        /// <summary>Shows the Countdown, or a start message, over the Track.</summary>
        public void ShowCountdown(string label)
        {
            if (_countdownText == null)
            {
                return;
            }

            if (!_countdownText.gameObject.activeSelf)
            {
                _countdownText.gameObject.SetActive(true);
            }

            if (label != _shownCountdown)
            {
                _shownCountdown = label;
                _countdownText.text = label;
            }
        }

        public void HideCountdown()
        {
            _shownCountdown = null;
            if (_countdownText != null && _countdownText.gameObject.activeSelf)
            {
                _countdownText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Draws the start lights: a row that fills from the left in red, then
        /// turns every lamp green for the release.
        /// </summary>
        public void ShowStartLights(int lit, bool green)
        {
            lit = Mathf.Clamp(lit, 0, _startLights.Length);
            _lightsVisible = true;
            _shownLights = lit;
            _shownLightsGreen = green;

            for (int i = 0; i < _startLights.Length; i++)
            {
                Image light = _startLights[i];
                if (light == null)
                {
                    continue;
                }

                if (!light.gameObject.activeSelf)
                {
                    light.gameObject.SetActive(true);
                }

                light.color = i < lit
                    ? (green ? StartLightGreenColor : StartLightRedColor)
                    : StartLightOffColor;
            }
        }

        /// <summary>Hides the start lights once the field is under way.</summary>
        public void HideStartLights()
        {
            if (!_lightsVisible && _shownLights < 0)
            {
                return;
            }

            _lightsVisible = false;
            _shownLights = -1;
            _shownLightsGreen = false;

            foreach (Image light in _startLights)
            {
                if (light != null && light.gameObject.activeSelf)
                {
                    light.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Shows the one-time control hint over the road.</summary>
        public void ShowHint(string text)
        {
            if (_hintText == null)
            {
                return;
            }

            if (!_hintText.gameObject.activeSelf)
            {
                _hintText.gameObject.SetActive(true);
            }

            _hintVisible = true;
            if (text != _shownHint)
            {
                _shownHint = text;
                _hintText.text = text;
            }
        }

        /// <summary>Hides the control hint.</summary>
        public void HideHint()
        {
            _hintVisible = false;
            _shownHint = null;
            if (_hintText != null && _hintText.gameObject.activeSelf)
            {
                _hintText.gameObject.SetActive(false);
            }
        }

        /// <summary>Shows seconds since the Countdown ended, to hundredths.</summary>
        public void SetRaceTime(float seconds)
        {
            if (_timerText == null)
            {
                return;
            }

            int hundredths = RaceClock.Hundredths(seconds);
            if (hundredths == _shownTime)
            {
                return;
            }

            _shownTime = hundredths;
            _timerText.text = "TIME " + RaceClock.Format(seconds);
        }

        /// <summary>
        /// Shows seconds since the current Lap began, to tenths: the last digit
        /// of a running time cannot be read, and the text is rebuilt less often.
        /// </summary>
        public void SetLapTime(float seconds)
        {
            int tenths = RaceClock.Hundredths(seconds) / 10;
            if (_lapTimeText == null || tenths == _shownLapTime)
            {
                return;
            }

            _shownLapTime = tenths;
            _lapTimeText.text = "LAP " + RaceClock.FormatTenths(seconds);
        }

        /// <summary>
        /// Shows for a few seconds how the Lap compares with the best one, in
        /// hundredths: green when it is faster, red when it is slower.
        /// </summary>
        public void ShowSplit(int hundredths)
        {
            if (_splitText == null)
            {
                return;
            }

            _splitRemaining = SplitSeconds;
            _splitText.text = RaceClock.FormatDifference(hundredths);
            _splitText.color = hundredths < 0 ? FasterColor : hundredths > 0 ? SlowerColor : Color.white;
            _splitText.gameObject.SetActive(true);
        }

        /// <summary>Hides the split before its time is up, for a restart.</summary>
        public void HideSplit()
        {
            _splitRemaining = 0f;
            if (_splitText != null)
            {
                _splitText.gameObject.SetActive(false);
            }
        }

        /// <summary>Shows the player's place out of the field, counting from one.</summary>
        public void SetPosition(int position, int field)
        {
            if (_positionText == null)
            {
                return;
            }

            if (position == _shownPosition && field == _shownField)
            {
                return;
            }

            bool changed = _shownPosition > 0 && position != _shownPosition;
            _shownPosition = position;
            _shownField = field;
            _positionText.text = "POS " + position + "/" + field;

            if (changed)
            {
                _positionFlash = PositionFlashSeconds;
                _positionText.color = PositionFlashColor;
            }
        }

        /// <summary>
        /// Shows the car one place ahead and the time to it, in tenths of a
        /// second or in whole Laps. A null name shows nothing: there is no such car.
        /// </summary>
        public void SetGapAhead(string driver, int laps, int tenths) =>
            SetGap(_gapAheadText, "AHEAD   ", ref _shownGapAhead, (driver, laps, laps > 0 ? 0 : tenths));

        /// <summary>The same for the car one place behind.</summary>
        public void SetGapBehind(string driver, int laps, int tenths) =>
            SetGap(_gapBehindText, "BEHIND   ", ref _shownGapBehind, (driver, laps, laps > 0 ? 0 : tenths));

        private static void SetGap(Text text, string label, ref (string Name, int Laps, int Tenths) shown,
            (string Name, int Laps, int Tenths) gap)
        {
            if (text == null || gap.Equals(shown))
            {
                return;
            }

            shown = gap;
            text.text = gap.Name == null
                ? string.Empty
                : label + gap.Name.ToUpperInvariant() + "   " + (gap.Laps > 0
                    ? "+" + gap.Laps + (gap.Laps == 1 ? " LAP" : " LAPS")
                    : string.Format(CultureInfo.InvariantCulture, "{0}.{1}", gap.Tenths / 10, gap.Tenths % 10));
        }

        /// <summary>
        /// Shows the finish screen with the total time, every Lap time, the
        /// best Lap, and the results in the order given by the Race flow. It may
        /// be called every frame: the results are kept up to date, and the rest
        /// is written once.
        /// </summary>
        public void ShowFinish(float totalTime, float bestLapTime, bool hasBestLap,
            IReadOnlyList<float> lapTimes, bool newBest, IReadOnlyList<RaceResult> results)
        {
            if (_finishScreen == null || _finishSummaryText == null)
            {
                return;
            }

            if (_results != null)
            {
                _results.Show(results);
            }

            if (_finishShown)
            {
                return;
            }

            _finishShown = true;
            _finishScreen.SetActive(true);
            SetHiddenAtFinish(true);

            var summary = new StringBuilder();
            summary.Append("TIME   ").Append(RaceClock.Format(totalTime));
            if (hasBestLap)
            {
                summary.Append("\nBEST LAP   ").Append(RaceClock.Format(bestLapTime));
            }

            if (newBest)
            {
                summary.Append("\nNEW BEST LAP!");
            }

            if (lapTimes != null && lapTimes.Count > 0)
            {
                summary.Append("\n\n");
                for (int i = 0; i < lapTimes.Count; i++)
                {
                    summary.Append("LAP ").Append(i + 1).Append("   ").Append(RaceClock.Format(lapTimes[i]));
                    if (hasBestLap && RaceClock.Hundredths(lapTimes[i]) == RaceClock.Hundredths(bestLapTime))
                    {
                        summary.Append("   BEST");
                    }

                    if (i < lapTimes.Count - 1)
                    {
                        summary.Append('\n');
                    }
                }
            }

            _finishSummaryText.text = summary.ToString();
        }

        /// <summary>Shows the persistent best Lap, or dashes when none is stored yet.</summary>
        public void SetBestLap(float seconds, bool hasBestLap)
        {
            if (_bestLapText == null)
            {
                return;
            }

            int hundredths = hasBestLap ? RaceClock.Hundredths(seconds) : -1;
            if (hundredths == _shownBestLap)
            {
                return;
            }

            _shownBestLap = hundredths;
            _bestLapText.text = hasBestLap
                ? "BEST " + RaceClock.Format(seconds)
                : "BEST --:--.--";
        }

        /// <summary>
        /// Shows the pause screen as a small settings menu: the two adjustable
        /// preferences, the player's best Lap, and the keys that clear or leave
        /// it. The selected row is marked with an arrow.
        /// </summary>
        public void ShowPauseMenu(GameSettings settings, int selection, bool hasBestLap, float bestLapTime)
        {
            if (_pauseScreen == null || _pauseSummaryText == null)
            {
                return;
            }

            if (!_pauseScreen.activeSelf)
            {
                _pauseScreen.SetActive(true);
                _shownPause = null;
            }

            string text = BuildPauseMenu(settings, selection, hasBestLap, bestLapTime);
            if (text == _shownPause)
            {
                return;
            }

            _shownPause = text;
            _pauseSummaryText.text = text;
        }

        public void HideFinish()
        {
            if (_finishShown)
            {
                SetHiddenAtFinish(false);
            }

            _finishShown = false;
            if (_finishScreen != null && _finishScreen.activeSelf)
            {
                _finishScreen.SetActive(false);
            }
        }

        private void SetHiddenAtFinish(bool hidden)
        {
            foreach (GameObject item in _hiddenAtFinish)
            {
                item.SetActive(!hidden);
            }
        }

        /// <summary>Shows or hides the pause screen.</summary>
        public void SetPaused(bool paused)
        {
            if (_pauseScreen != null && _pauseScreen.activeSelf != paused)
            {
                _pauseScreen.SetActive(paused);
                if (!paused)
                {
                    _shownPause = null;
                }
            }
        }

        private static string BuildPauseMenu(
            GameSettings settings, int selection, bool hasBestLap, float bestLapTime)
        {
            float volume = Mathf.Clamp01(settings.MasterVolume);
            float sensitivity = Mathf.InverseLerp(
                GameSettings.MinSteeringSensitivity,
                GameSettings.MaxSteeringSensitivity,
                settings.SteeringSensitivity);

            var menu = new StringBuilder();
            menu.Append(Row(selection == 0, "MASTER VOLUME", volume,
                Mathf.RoundToInt(volume * 100f) + "%"));
            menu.Append('\n');
            menu.Append(Row(selection == 1, "STEERING      ", sensitivity,
                settings.SteeringSensitivity.ToString("0.00", CultureInfo.InvariantCulture) + "x"));
            menu.Append('\n');
            menu.Append(selection == 2
                ? "> RESTART RACE   PRESS R / Y"
                : "  RESTART RACE");
            menu.Append("\n\nBEST LAP   ");
            menu.Append(hasBestLap ? RaceClock.Format(bestLapTime) : "--:--.--");
            menu.Append("\n\n");
            menu.Append("UP / DOWN SELECT    LEFT / RIGHT ADJUST\n");
            menu.Append("R / Y RESTART RACE    BACKSPACE / X CLEAR BEST LAP\n");
            menu.Append("ESC / START RESUME    Q / SELECT QUIT");
            return menu.ToString();
        }

        private static string Row(bool selected, string label, float fill, string value)
        {
            return (selected ? "> " : "  ") + label + "   " + Meter(fill, 10) + "   " + value;
        }

        /// <summary>A text bar, so the generated UI needs no slider sprites.</summary>
        private static string Meter(float fill, int width)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(fill) * width), 0, width);
            return "[" + new string('#', filled) + new string('-', width - filled) + "]";
        }

        private void Awake()
        {
            _readout = _readoutSource as IRaceReadout;
            _nitro = _nitroSource as INitroReadout;
            _speed = _speedSource as ISpeedReadout;
            FitScreenShape();
            if (_readout == null)
            {
                Debug.LogWarning("The HUD has no race readout to display.", this);
                enabled = false;
            }
        }

        private void OnRectTransformDimensionsChange() => FitScreenShape();

        /// <summary>
        /// Scales the HUD by height alone on screens wider than 16:9. Scaling by
        /// width as well would enlarge it there, until the finish screen no
        /// longer fits from top to bottom.
        /// </summary>
        private void FitScreenShape()
        {
            if (!TryGetComponent(out CanvasScaler scaler))
            {
                return;
            }

            Rect screen = ((RectTransform)transform).rect;
            scaler.matchWidthOrHeight = screen.width > screen.height * DesignAspect ? 1f : 0.5f;
        }

        private void Update()
        {
            if (_positionFlash > 0f && _positionText != null)
            {
                _positionFlash = Mathf.Max(0f, _positionFlash - Time.deltaTime);
                float blend = _positionFlash / PositionFlashSeconds;
                _positionText.color = Color.Lerp(Color.white, PositionFlashColor, blend);
            }

            if (_splitRemaining > 0f)
            {
                _splitRemaining -= Time.deltaTime;
                if (_splitRemaining <= 0f)
                {
                    HideSplit();
                }
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_readout == null || _lapText == null || _wrongWayText == null)
            {
                return;
            }

            int lap = _readout.CurrentLap;
            int total = _readout.TotalLaps;
            if (lap != _shownLap || total != _shownTotal)
            {
                _shownLap = lap;
                _shownTotal = total;
                _lapText.text = "LAP " + lap + "/" + total;
            }

            int wrongWay = _readout.IsWrongWay ? 1 : 0;
            if (wrongWay != _shownWrongWay)
            {
                _shownWrongWay = wrongWay;
                _wrongWayText.gameObject.SetActive(wrongWay == 1);
            }

            RefreshNitro();
            RefreshSpeed();
        }

        /// <summary>
        /// Draws the speedometer in km/h. The handling model and the Track are
        /// in metres per second, so the conversion lives here, at the display.
        /// </summary>
        private void RefreshSpeed()
        {
            if (_speed == null || _speedValueText == null)
            {
                return;
            }

            int kmh = Mathf.Max(0, Mathf.RoundToInt(_speed.SpeedMetresPerSecond * 3.6f));
            if (kmh == _shownSpeed)
            {
                return;
            }

            _shownSpeed = kmh;
            SpeedKilometresPerHour = kmh;
            _speedValueText.text = kmh.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Draws the Nitro charge as a bar that drains and recharges, with a
        /// colour and label for the three states a player has to tell apart:
        /// ready, spending, and locked out after running dry.
        /// </summary>
        private void RefreshNitro()
        {
            if (_nitro == null || _nitroFill == null)
            {
                return;
            }

            float charge = Mathf.Clamp01(_nitro.NitroCharge);
            int thousandths = Mathf.RoundToInt(charge * 1000f);
            if (thousandths != _shownNitro)
            {
                _shownNitro = thousandths;
                _nitroFill.anchorMax = new Vector2(charge, 1f);
            }

            bool boosting = _nitro.IsBoosting;
            bool lockedOut = _nitro.IsNitroLockedOut;

            Color color = lockedOut ? NitroEmptyColor : (boosting ? NitroBoostColor : NitroReadyColor);
            if (_nitroFillImage != null)
            {
                _nitroFillImage.color = color;
            }

            if (_nitroLabel != null)
            {
                _nitroLabel.color = color;
                _nitroLabel.text = lockedOut
                    ? "NITRO EMPTY"
                    : (boosting ? "NITRO BOOST" : (charge >= 0.999f ? "NITRO READY" : "NITRO"));
            }
        }
    }
}
