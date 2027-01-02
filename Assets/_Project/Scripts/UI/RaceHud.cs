using System.Collections.Generic;
using System.Globalization;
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
        [SerializeField] private FinishPanel _finish;
        [SerializeField] private PausePanel _pause;
        [SerializeField] private CanvasGroup[] _instruments = new CanvasGroup[0];
        [SerializeField] private MonoBehaviour _readoutSource;
        [SerializeField] private RectTransform _nitroFill;
        [SerializeField] private Image _nitroFillImage;
        [SerializeField] private Text _nitroLabel;
        [SerializeField] private MonoBehaviour _nitroSource;
        [SerializeField] private MonoBehaviour _speedSource;
        [SerializeField] private Image[] _startLights = new Image[0];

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
        private float _raceTime;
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
        /// <param name="instruments">Everything that makes way for the two overlays.</param>
        public void ConfigureRace(Text countdownText, Text timerText, FinishPanel finish, PausePanel pause,
            CanvasGroup[] instruments)
        {
            _countdownText = countdownText;
            _timerText = timerText;
            _finish = finish;
            _pause = pause;
            _instruments = instruments;

            if (_countdownText != null)
            {
                _countdownText.gameObject.SetActive(false);
            }

            if (_finish != null)
            {
                _finish.gameObject.SetActive(false);
            }

            if (_pause != null)
            {
                _pause.gameObject.SetActive(false);
            }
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

        /// <summary>Marks the player on the map in the colour of their car.</summary>
        public void SetPlayerColor(Color color)
        {
            GetComponentInChildren<TrackMap>(true)?.SetPlayerColor(color);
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
            _raceTime = seconds;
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
        /// Shows the finish screen with the total time, every Lap time, and the
        /// results in the order given by the Race flow. It may be called every
        /// frame: the results are kept up to date, and the rest is written once.
        /// </summary>
        public void ShowFinish(string track, float totalTime, float bestLapTime,
            IReadOnlyList<float> lapTimes, bool newBest, IReadOnlyList<RaceResult> results, int selected)
        {
            if (_finish == null)
            {
                return;
            }

            _finish.ShowResults(results);
            _finish.Select(selected);
            if (_finishShown)
            {
                return;
            }

            _finishShown = true;
            _finish.gameObject.SetActive(true);
            _finish.ShowTimes(track, totalTime, lapTimes, newBest, bestLapTime);
            ShowInstruments();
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

        /// <summary>Shows the pause screen: how the Race stands, the two settings, and the selected tile.</summary>
        public void ShowPauseMenu(string track, GameSettings settings, int selected, bool hasBestLap, float bestLapTime)
        {
            if (_pause == null)
            {
                return;
            }

            SetPaused(true);
            _pause.ShowStandings(track, _readout?.CurrentLap ?? 1, _readout?.TotalLaps ?? 1,
                Mathf.Max(1, _shownPosition), Mathf.Max(1, _shownField), _raceTime);
            _pause.ShowMenu(settings, selected, hasBestLap, bestLapTime);
        }

        public void HideFinish()
        {
            _finishShown = false;
            if (_finish != null && _finish.gameObject.activeSelf)
            {
                _finish.gameObject.SetActive(false);
                ShowInstruments();
            }
        }

        /// <summary>Shows or hides the pause screen.</summary>
        public void SetPaused(bool paused)
        {
            if (_pause != null && _pause.gameObject.activeSelf != paused)
            {
                _pause.gameObject.SetActive(paused);
                ShowInstruments();
            }
        }

        /// <summary>
        /// The driving instruments make way for the pause and finish screens.
        /// They are only made clear, so each still knows whether it is in use.
        /// </summary>
        private void ShowInstruments()
        {
            bool visible = !_finishShown && !(_pause != null && _pause.gameObject.activeSelf);
            foreach (CanvasGroup instrument in _instruments)
            {
                instrument.alpha = visible ? 1f : 0f;
            }
        }

        private void Awake()
        {
            _readout = _readoutSource as IRaceReadout;
            _nitro = _nitroSource as INitroReadout;
            _speed = _speedSource as ISpeedReadout;
            ScreenShape.Fit(this);
            if (_readout == null)
            {
                Debug.LogWarning("The HUD has no race readout to display.", this);
                enabled = false;
            }
        }

        private void OnRectTransformDimensionsChange() => ScreenShape.Fit(this);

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
