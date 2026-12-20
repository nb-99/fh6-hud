using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// The live upshift/downshift recommendation in its own draggable panel. The
/// advisor thresholds remain the same as the original engine-panel cue.
/// </summary>
public partial class ShiftCuePanel : PanelWindow
{
    private enum CueDirection
    {
        Upshift,
        Downshift,
    }

    /// <summary>Throttle input (0-255) above which the upshift light is shown.</summary>
    private const byte UpshiftThrottleThreshold = 200;

    /// <summary>Throttle input (0-255) above which the downshift light is shown.</summary>
    private const byte DownshiftThrottleThreshold = 128;

    private readonly SolidColorBrush _shiftLightInactiveBrush;
    private readonly SolidColorBrush _shiftLightYellowBrush;
    private readonly SolidColorBrush _shiftLightOrangeBrush;
    private readonly SolidColorBrush _shiftLightRedBrush;
    private readonly Ellipse[] _approachLights;
    private readonly Func<long> _clock;
    private MenuItem? _forceUpshiftMenuItem;
    private MenuItem? _forceDownshiftMenuItem;
    private CueDirection? _forcedCue;
    private CueDirection? _activeCue;
    private string _lastDiagnosticKey = "";
    private long _lastDiagnosticAt;
    private string _lastHealthKey = "";
    private long _lastHealthAt;

    public ShiftCuePanel(HudState state, Func<long>? clock = null)
        : base(state, PanelKeys.ShiftCue)
    {
        InitializeComponent();

        _shiftLightInactiveBrush = (SolidColorBrush)FindResource("ShiftLightInactiveBrush");
        _shiftLightYellowBrush = (SolidColorBrush)FindResource("ShiftLightYellowBrush");
        _shiftLightOrangeBrush = (SolidColorBrush)FindResource("ShiftLightOrangeBrush");
        _shiftLightRedBrush = (SolidColorBrush)FindResource("ShiftLightRedBrush");
        _approachLights = new[]
        {
            ApproachLight1,
            ApproachLight2,
            ApproachLight3,
            ApproachLight4,
            ApproachLight5,
            ApproachLight6,
        };
        _clock = clock ?? (() => Environment.TickCount64);
        AddForceCueMenuItems();
    }

    protected override bool HideWhenNoData => false;

    protected override bool SupportsAutoHide => true;

    protected override float ActivityTolerance => 25f;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) =>
        new(packet.CurrentEngineRpm, packet.Gear);

    protected override void Render(Fh6Packet packet)
    {
        bool forceUp = _forcedCue == CueDirection.Upshift;
        bool forceDown = _forcedCue == CueDirection.Downshift;
        float? upRpm = State.ShiftAdvisor.GetShiftRpm(packet.Gear);
        float? downRpm = State.ShiftAdvisor.GetDownshiftRpm(packet.Gear);
        bool upAdvice = !forceUp && !forceDown
                         && State.ShiftAdvisor.ShouldUpshift(packet.Gear, packet.CurrentEngineRpm);
        bool upGate = forceUp || packet.Accel >= UpshiftThrottleThreshold;
        bool up = forceUp || (!forceDown && upAdvice && upGate);

        // Progressive approach cue: an early, throttle-gated warning while the
        // engine is inside the final 20% RPM window below the advisor's shift
        // point. The terminal latch (up) owns the shift point itself, so the
        // cue stops exactly where the unified terminal state begins. Priority
        // over downshift advice mirrors the terminal upshift arbitration —
        // one clear action.
        bool approach = !up && !forceDown
                        && upRpm is { } target
                        && upGate
                        && UpshiftApproach.IsInWindow(packet.CurrentEngineRpm, target);

        bool downEvaluated = !up && !approach;
        bool downAdvice = downEvaluated
                           && (forceDown || State.ShiftAdvisor.ShouldDownshift(packet.Gear, packet.CurrentEngineRpm));
        bool downGate = forceDown || packet.Accel >= DownshiftThrottleThreshold;
        bool down = downEvaluated && (forceDown || downAdvice && downGate);

        if (!up && !approach && !down)
        {
            _activeCue = null;

            // Learning indicator: at full throttle the driver expects a cue,
            // so say why there is none yet. Only once a higher gear has been
            // seen: before that, this may be the car's top gear.
            ShiftLearningStatus learning = State.ShiftAdvisor.GetLearningStatus(packet.Gear);
            if (_forcedCue is null
                && learning.IsLearning
                && learning.NextGearSeen
                && packet.Accel >= UpshiftThrottleThreshold)
            {
                ShowLearning(packet.Gear, learning.Progress);
                LogDiagnostic(
                    packet,
                    mode: "LEARNING",
                    upAdvice,
                    upGate,
                    downEvaluated,
                    downAdvice,
                    downGate,
                    upRpm,
                    downRpm,
                    approachLights: 0);
                return;
            }

            ShowPlaceholderOrHide();
            LogDiagnostic(
                packet,
                mode: "NONE",
                upAdvice,
                upGate,
                downEvaluated,
                downAdvice,
                downGate,
                upRpm,
                downRpm,
                approachLights: 0);
            return;
        }

        Visibility = Visibility.Visible;
        ShiftPlaceholder.Visibility = Visibility.Collapsed;
        ShiftLearning.Visibility = Visibility.Collapsed;

        if (up)
        {
            CueDirection direction = CueDirection.Upshift;
            long now = _clock();
            bool newlyActivated = _activeCue != direction;
            _activeCue = direction;

            // Terminal state: the unified component keeps its six lights (now
            // all red) and reveals the triangle + UPSHIFT text inside the same
            // border. The whole component blinks with the established cadence.
            // Always expose the first frame of a new recommendation: a re-entry
            // from the approach cue or a blink-off phase must never blank it.
            ShiftApproach.Visibility = Visibility.Visible;
            ShiftApproach.Opacity = newlyActivated || (now / 200) % 2 == 0 ? 1 : 0;
            ShiftDownPill.Visibility = Visibility.Collapsed;
            ShiftDownPill.Opacity = 1;

            for (int i = 0; i < _approachLights.Length; i++)
            {
                _approachLights[i].Fill = _shiftLightRedBrush;
            }

            ShiftApproachTerminal.Visibility = Visibility.Visible;
        }
        else if (approach)
        {
            // The approach cue is a steady (non-blinking) countdown; the
            // established blink cadence applies only to the terminal state.
            _activeCue = null;
            ShiftApproach.Visibility = Visibility.Visible;
            ShiftApproach.Opacity = 1;
            ShiftApproachTerminal.Visibility = Visibility.Collapsed;
            ShiftDownPill.Visibility = Visibility.Collapsed;
            ShiftDownPill.Opacity = 1;

            int activeLights = UpshiftApproach.ActiveLightCount(packet.CurrentEngineRpm, upRpm!.Value);
            for (int i = 0; i < _approachLights.Length; i++)
            {
                _approachLights[i].Fill = i < activeLights
                    ? BrushForGroup(UpshiftApproach.GroupOf(i))
                    : _shiftLightInactiveBrush;
            }
        }
        else
        {
            CueDirection direction = CueDirection.Downshift;
            long now = _clock();
            bool newlyActivated = _activeCue != direction;
            _activeCue = direction;

            ShiftDownPill.Visibility = Visibility.Visible;
            ShiftDownPill.Opacity = newlyActivated || (now / 200) % 2 == 0 ? 1 : 0;
            ShiftApproach.Visibility = Visibility.Collapsed;
            ShiftApproach.Opacity = 1;
        }

        LogDiagnostic(
            packet,
            mode: up ? "UP" : approach ? "APPROACH" : "DOWN",
            upAdvice,
            upGate,
            downEvaluated,
            downAdvice,
            downGate,
            upRpm,
            downRpm,
            approachLights: up
                ? UpshiftApproach.LightCount
                : approach
                    ? UpshiftApproach.ActiveLightCount(packet.CurrentEngineRpm, upRpm!.Value)
                    : 0);
    }

    protected override void RenderNoData()
    {
        // A forced cue is an explicit visual probe. Keep it visible over the
        // last packet while telemetry briefly goes stale so the probe does not
        // disappear during the exact transition being investigated.
        if (_forcedCue is not null && State.Latest is { } packet)
        {
            Render(packet);
            return;
        }

        ShowPlaceholderOrHide();
        LogNoDataHealth();
        string key = $"NODATA|{State.Live}|{ClickThrough}|{Visibility}|{ShiftPlaceholder.Visibility}|{ShiftApproach.Visibility}|{ShiftDownPill.Visibility}|{ShiftLearning.Visibility}";
        if (string.Equals(key, _lastDiagnosticKey, StringComparison.Ordinal))
        {
            return;
        }

        _lastDiagnosticKey = key;
        _lastDiagnosticAt = Environment.TickCount64;
        HudLog.Debug(
            $"[SHIFT-DIAG] mode=NODATA live={State.Live} clickThrough={ClickThrough} " +
            $"window={Visibility} placeholder={ShiftPlaceholder.Visibility} " +
            $"cue={ShiftApproach.Visibility} down={ShiftDownPill.Visibility}");
    }

    private void LogDiagnostic(
        Fh6Packet packet,
        string mode,
        bool upAdvice,
        bool upGate,
        bool downEvaluated,
        bool downAdvice,
        bool downGate,
        float? upRpm,
        float? downRpm,
        int approachLights)
    {
        string key =
            $"{mode}|{packet.Gear}|{upRpm.HasValue}|{downRpm.HasValue}|{upAdvice}|{upGate}|" +
            $"{downEvaluated}|{downAdvice}|{downGate}|{approachLights}|{ClickThrough}|{Visibility}";
        long now = Environment.TickCount64;
        LogHealth(
            packet,
            mode,
            upAdvice,
            upGate,
            downEvaluated,
            downAdvice,
            downGate,
            now);
        if (string.Equals(key, _lastDiagnosticKey, StringComparison.Ordinal)
            && (string.Equals(mode, "NONE", StringComparison.Ordinal)
                || now - _lastDiagnosticAt < 1000))
        {
            return;
        }

        _lastDiagnosticKey = key;
        _lastDiagnosticAt = now;
        HudLog.Debug(
            $"[SHIFT-DIAG] mode={mode} live={State.Live} clickThrough={ClickThrough} " +
            $"window={Visibility} cue={ShiftApproach.Visibility} down={ShiftDownPill.Visibility} gear={packet.Gear} " +
            $"rpm={packet.CurrentEngineRpm.ToString("F0", CultureInfo.InvariantCulture)} " +
            $"maxRpm={packet.EngineMaxRpm.ToString("F0", CultureInfo.InvariantCulture)} " +
            $"accel={packet.Accel} brake={packet.Brake} clutch={packet.Clutch} " +
            $"speedMs={packet.SpeedMs.ToString("F1", CultureInfo.InvariantCulture)} " +
            $"upAdvice={upAdvice} upGate={upGate} " +
            $"upRpm={FormatRpm(upRpm)} downEvaluated={downEvaluated} " +
            $"downAdvice={downAdvice} downGate={downGate} downRpm={FormatRpm(downRpm)} " +
            $"approachLights={approachLights} " +
            $"forcedCue={_forcedCue?.ToString().ToUpperInvariant() ?? "NONE"} " +
            $"ratioSamples={State.GearRatios.GetSampleCount(packet.Gear)} " +
            $"powerBuckets={State.PowerCurve.BucketCount} " +
            $"maxPower={State.PowerCurve.MaxPowerW.ToString("F0", CultureInfo.InvariantCulture)}");
    }

    private void LogHealth(
        Fh6Packet packet,
        string mode,
        bool upAdvice,
        bool upGate,
        bool downEvaluated,
        bool downAdvice,
        bool downGate,
        long now)
    {
        string key =
            $"{mode}|{State.Live}|{ClickThrough}|{Visibility}|{IsVisible}|" +
            $"{ShiftApproach.Visibility}|{ShiftPlaceholder.Visibility}|{ShiftDownPill.Visibility}|{_forcedCue}|" +
            GetNativePresentationDiagnostics();
        if (string.Equals(key, _lastHealthKey, StringComparison.Ordinal)
            && now - _lastHealthAt < 5000)
        {
            return;
        }

        _lastHealthKey = key;
        _lastHealthAt = now;
        HudLog.Health(
            $"[SHIFT-HEALTH] mode={mode} live={State.Live} clickThrough={ClickThrough} " +
            $"wpfVisibility={Visibility} isVisible={IsVisible} " +
            $"cue={ShiftApproach.Visibility} opacity={ShiftApproach.Opacity.ToString("F2", CultureInfo.InvariantCulture)} " +
            $"placeholder={ShiftPlaceholder.Visibility} down={ShiftDownPill.Visibility} forcedCue={_forcedCue?.ToString().ToUpperInvariant() ?? "NONE"} " +
            $"gear={packet.Gear} rpm={packet.CurrentEngineRpm.ToString("F0", CultureInfo.InvariantCulture)} " +
            $"accel={packet.Accel} upAdvice={upAdvice} upGate={upGate} " +
            $"downEvaluated={downEvaluated} downAdvice={downAdvice} downGate={downGate} " +
            GetNativePresentationDiagnostics());
    }

    private void LogNoDataHealth()
    {
        string key =
            $"NODATA|{State.Live}|{ClickThrough}|{Visibility}|{IsVisible}|" +
            $"{ShiftApproach.Visibility}|{ShiftPlaceholder.Visibility}|{ShiftDownPill.Visibility}|{_forcedCue}|" +
            GetNativePresentationDiagnostics();
        long now = Environment.TickCount64;
        if (string.Equals(key, _lastHealthKey, StringComparison.Ordinal)
            && now - _lastHealthAt < 5000)
        {
            return;
        }

        _lastHealthKey = key;
        _lastHealthAt = now;
        HudLog.Health(
            $"[SHIFT-HEALTH] mode=NODATA live={State.Live} clickThrough={ClickThrough} " +
            $"wpfVisibility={Visibility} isVisible={IsVisible} " +
            $"cue={ShiftApproach.Visibility} opacity={ShiftApproach.Opacity.ToString("F2", CultureInfo.InvariantCulture)} " +
            $"placeholder={ShiftPlaceholder.Visibility} down={ShiftDownPill.Visibility} forcedCue={_forcedCue?.ToString().ToUpperInvariant() ?? "NONE"} " +
            GetNativePresentationDiagnostics());
    }

    private static string FormatRpm(float? rpm) =>
        rpm is { } value
            ? value.ToString("F0", CultureInfo.InvariantCulture)
            : "-";

    private void AddForceCueMenuItems()
    {
        _forceUpshiftMenuItem = new MenuItem
        {
            Header = "Force UPSHIFT cue",
            IsCheckable = true,
        };
        _forceUpshiftMenuItem.Click += (_, _) => SetForcedCue(CueDirection.Upshift);

        _forceDownshiftMenuItem = new MenuItem
        {
            Header = "Force DOWNSHIFT cue",
            IsCheckable = true,
        };
        _forceDownshiftMenuItem.Click += (_, _) => SetForcedCue(CueDirection.Downshift);

        // BuildMenu places the separator and Quit entries last. Insert these
        // immediately before them so the probe stays with the panel controls.
        int insertIndex = Math.Max(0, ContextMenu!.Items.Count - 2);
        ContextMenu.Items.Insert(insertIndex, _forceUpshiftMenuItem);
        ContextMenu.Items.Insert(insertIndex + 1, _forceDownshiftMenuItem);
        ContextMenu.Opened += (_, _) => SyncForcedCueChecks();
    }

    private void SetForcedCue(CueDirection direction)
    {
        _forcedCue = _forcedCue == direction ? null : direction;
        _activeCue = null;
        SyncForcedCueChecks();
        RenderTick();
    }

    private void SyncForcedCueChecks()
    {
        if (_forceUpshiftMenuItem is not null)
        {
            _forceUpshiftMenuItem.IsChecked = _forcedCue == CueDirection.Upshift;
        }

        if (_forceDownshiftMenuItem is not null)
        {
            _forceDownshiftMenuItem.IsChecked = _forcedCue == CueDirection.Downshift;
        }
    }

    private void ShowLearning(int gear, float progress)
    {
        Visibility = Visibility.Visible;
        ShiftPlaceholder.Visibility = Visibility.Collapsed;
        ShiftApproach.Visibility = Visibility.Collapsed;
        ShiftApproach.Opacity = 1;
        ShiftDownPill.Visibility = Visibility.Collapsed;
        ShiftDownPill.Opacity = 1;
        ShiftLearning.Visibility = Visibility.Visible;

        SetText(ShiftLearningText, string.Create(CultureInfo.InvariantCulture, $"LEARNING {gear}→{gear + 1}"));
        SetText(ShiftLearningPercent, string.Create(CultureInfo.InvariantCulture, $"{progress * 100f:F0}%"));
        ShiftLearningFill.Width = ShiftLearningTrack.Width * Math.Clamp(progress, 0f, 1f);
    }

    private void ShowPlaceholderOrHide()
    {
        ShiftLearning.Visibility = Visibility.Collapsed;
        if (ClickThrough)
        {
            // Keep the layered HWND mounted while passing input through to the
            // game. Collapsing the Window itself leaves a blank compositor
            // surface when the next cue tries to bring it back.
            Visibility = Visibility.Visible;
            ShiftApproach.Visibility = Visibility.Collapsed;
            ShiftApproach.Opacity = 1;
            ShiftDownPill.Visibility = Visibility.Collapsed;
            ShiftDownPill.Opacity = 1;
            ShiftPlaceholder.Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        ShiftApproach.Visibility = Visibility.Collapsed;
        ShiftApproach.Opacity = 1;
        ShiftDownPill.Visibility = Visibility.Collapsed;
        ShiftDownPill.Opacity = 1;
        ShiftPlaceholder.Visibility = Visibility.Visible;
    }

    private SolidColorBrush BrushForGroup(UpshiftApproach.LightGroup group) => group switch
    {
        UpshiftApproach.LightGroup.Yellow => _shiftLightYellowBrush,
        UpshiftApproach.LightGroup.Orange => _shiftLightOrangeBrush,
        UpshiftApproach.LightGroup.Red => _shiftLightRedBrush,
        _ => _shiftLightInactiveBrush,
    };
}
