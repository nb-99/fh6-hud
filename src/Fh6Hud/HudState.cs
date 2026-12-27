using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Sockets;
using Fh6Hud.Telemetry;

namespace Fh6Hud;

/// <summary>
/// Central telemetry state shared by all panel windows: owns the UDP listener,
/// the latest packet, and the stateful trackers (power curve, gear ratios,
/// shift points, interval timers). <see cref="Tick"/> runs once per UI frame
/// from the App's frame timer; panels then render
/// their slice via <c>PanelWindow.RenderTick</c>.
/// </summary>
/// <remarks>
/// Listener callbacks arrive on a background thread. Only the latest-packet
/// reference (atomic assignment) and the queue for <see cref="Suspension"/>
/// cross threads.
/// </remarks>
public sealed class HudState : IDisposable
{
    private const double StaleAfterSeconds = 2.0;
    private const uint LapLogIntervalMs = 5000;

    private int _lastCarOrdinal = int.MinValue;

    // The frame loop runs faster than telemetry arrives; each packet is a new
    // object, so this keeps one packet from counting as several samples.
    private Fh6Packet? _lastSample;

    // The UI can draw fewer frames than packets arrive (about 40 to 60 per
    // second), and a bottom-out can last a single packet, so the suspension
    // counter gets every packet instead of the latest one.
    private readonly ConcurrentQueue<Fh6Packet> _suspensionPackets = new();

    private Fh6Packet? _lastLapSample;
    private uint _lastLapLogMs;

    public HudState()
    {
        LearnedDataActions =
        [
            new HudMenuItem("Reset power curve (this car)") { Execute = ResetPowerCurve },
            new HudMenuItem("Reset learned shift data") { Execute = ResetLearnedShiftData },
        ];
    }

    public HudConfig Config { get; private set; } = null!;

    public UdpTelemetryListener? Listener { get; private set; }

    public long PacketsReceived => Listener?.PacketsReceived ?? 0;

    public long ParseFailures => Listener?.ParseFailures ?? 0;

    public long ReceiveErrors => Listener?.ReceiveErrors ?? 0;

    /// <summary>Set when the configured port could not be bound.</summary>
    public string? ListenerError { get; private set; }

    public Fh6Packet? Latest { get; private set; }

    public DateTime LastPacketAtUtc { get; private set; } = DateTime.MinValue;

    /// <summary>Power curve, gear ratios and shift points learned for the current car.</summary>
    public LearnedCarData Learned { get; } = new();

    public PowerCurveTracker PowerCurve => Learned.PowerCurve;

    public GearRatioTracker GearRatios => Learned.GearRatios;

    public ShiftPointAdvisor ShiftAdvisor => Learned.ShiftAdvisor;

    /// <summary>Per-wheel grip states and the understeer/oversteer balance.</summary>
    public GripAnalyzer Grip { get; } = new();

    /// <summary>Suspension travel and bottom-out counts per corner.</summary>
    public SuspensionTracker Suspension { get; } = new();

    /// <summary>
    /// Manual resets of the learned car data, as UI-agnostic commands so the
    /// panel context menu and the tray menu can list them.
    /// </summary>
    public IReadOnlyList<HudMenuItem> LearnedDataActions { get; }

    /// <summary>The configured timers, in display order.</summary>
    public IReadOnlyList<IntervalTimer> Timers { get; private set; } = [];

    /// <summary>Names in <see cref="HudConfig.Timers"/> that are not valid timers.</summary>
    public IReadOnlyList<string> UnknownTimers { get; private set; } = [];

    /// <summary>Live delta to the best lap of the race.</summary>
    public LapTracker Laps { get; } = new();

    /// <summary>True while fresh race telemetry flows (driving, not in menus).</summary>
    public bool Live { get; private set; }

    /// <summary>
    /// False while another app is in front of the game (UI-13); every panel,
    /// the status panel included, then hides. Set by the App frame loop.
    /// </summary>
    public bool GameFocused { get; set; } = true;

    /// <summary>Reason the HUD is not live, for the status panel.</summary>
    public string NoDataMessage { get; private set; } = "WAITING FOR TELEMETRY";

    /// <summary>
    /// Loads the config and starts the UDP listener.
    /// </summary>
    /// <param name="portOverride">
    /// Binds this port instead of <see cref="HudConfig.Port"/> (CLI
    /// <c>--port</c> for test instances). <c>Config.Port</c> is deliberately
    /// left untouched so a later <c>Save()</c> cannot persist the test port
    /// into config.json.
    /// </param>
    public void Initialize(int? portOverride = null, string? configPath = null)
    {
        Config = HudConfig.Load(configPath);
        CreateTimers();

        int bindPort = portOverride ?? Config.Port;
        try
        {
            Listener = new UdpTelemetryListener(bindPort);
            Listener.PacketReceived += OnPacketReceived;
        }
        catch (SocketException)
        {
            ListenerError = $"PORT {bindPort} UNAVAILABLE";
        }
    }

    /// <summary>Advances all per-frame state from the latest packet. Call once per UI frame.</summary>
    public void Tick()
    {
        var packet = Latest;
        bool stale = (DateTime.UtcNow - LastPacketAtUtc).TotalSeconds > StaleAfterSeconds;
        bool live = packet is not null && !stale && packet.IsRaceOn != 0;
        string noDataMessage = packet is null
            ? "WAITING FOR TELEMETRY"
            : !stale && packet.IsRaceOn == 0 ? "IN MENU" : "NO DATA";
        bool liveChanged = live != Live;
        bool noDataMessageChanged = !live && !string.Equals(noDataMessage, NoDataMessage, StringComparison.Ordinal);

        if (liveChanged || noDataMessageChanged)
        {
            Live = live;
            if (!live)
            {
                NoDataMessage = noDataMessage;
            }

            HudLog.Info(live
                ? "telemetry live=True"
                : $"telemetry live=False ({NoDataMessage})");
        }

        if (!Live)
        {
            // A full-throttle run must not span a menu or loading screen.
            PowerCurve.EndRun();
            _suspensionPackets.Clear();
            return; // timers hold: Update() is not called while there is no live data
        }

        if (packet!.CarOrdinal != _lastCarOrdinal)
        {
            _lastCarOrdinal = packet.CarOrdinal;
            Learned.ResetAll();
            Suspension.Reset();
        }

        UpdateSuspension(packet.CarOrdinal);
        PowerCurve.Configure(packet.EngineMaxRpm);
        PowerCurve.Observe(packet);
        if (!ReferenceEquals(packet, _lastSample))
        {
            _lastSample = packet;
            GearRatios.AddSample(packet);
            Grip.Update(packet);
            UpdateTimers(packet);
            UpdateLaps(packet);
        }

        ShiftAdvisor.Recalculate(packet.EngineMaxRpm);
    }

    private void CreateTimers()
    {
        var timers = new List<IntervalTimer>();
        var unknown = new List<string>();
        foreach (string name in Config.Timers)
        {
            if (TimerCatalogue.Create(name) is { } timer)
            {
                timers.Add(timer);
            }
            else
            {
                unknown.Add(name);
            }
        }

        Timers = timers;
        UnknownTimers = unknown;
    }

    /// <summary>Feeds the packets received since the last frame, without those of menus or a previous car.</summary>
    private void UpdateSuspension(int carOrdinal)
    {
        while (_suspensionPackets.TryDequeue(out var packet))
        {
            if (packet.IsRaceOn != 0
                && packet.CarOrdinal == carOrdinal
                && Suspension.Update(packet)
                && HudLog.Enabled)
            {
                HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
                    $"suspension bottomed travel={Suspension.FrontLeft.Travel:F3}/{Suspension.FrontRight.Travel:F3}/" +
                    $"{Suspension.RearLeft.Travel:F3}/{Suspension.RearRight.Travel:F3} " +
                    $"count={Suspension.FrontLeft.BottomOuts}/{Suspension.FrontRight.BottomOuts}/" +
                    $"{Suspension.RearLeft.BottomOuts}/{Suspension.RearRight.BottomOuts} speed={packet.SpeedKmh:F0}"));
            }
        }
    }

    private void UpdateTimers(Fh6Packet packet)
    {
        foreach (var timer in Timers)
        {
            bool wasRunning = timer.CurrentState == IntervalTimer.State.Running;
            timer.Update(packet);
            if (wasRunning && timer.CurrentState == IntervalTimer.State.Done)
            {
                HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
                    $"timer {timer.Label} time={timer.Elapsed.TotalSeconds:F3} distance={timer.DistanceM:F1} speed={packet.SpeedKmh:F1}"));
            }
        }
    }

    /// <summary>
    /// Advances the lap tracker. The debug log gets the raw lap fields on
    /// every lap, position or clock change and every few seconds in a race.
    /// </summary>
    private void UpdateLaps(Fh6Packet packet)
    {
        Fh6Packet? last = _lastLapSample;
        _lastLapSample = packet;
        Laps.Update(packet);
        if (!HudLog.Enabled || last is null)
        {
            return;
        }

        bool racing = LapTracker.IsInRace(packet);
        bool changed = racing != LapTracker.IsInRace(last)
            || (racing && (packet.LapNumber != last.LapNumber
                || packet.RacePosition != last.RacePosition
                || packet.CurrentLap < last.CurrentLap
                || packet.DistanceTraveled < last.DistanceTraveled));
        bool due = racing
            && unchecked(packet.TimestampMs - _lastLapLogMs) >= LapLogIntervalMs;
        if (!changed && !due)
        {
            return;
        }

        _lastLapLogMs = packet.TimestampMs;
        if (changed)
        {
            LogLapFields("lap before", last);
        }

        LogLapFields("lap", packet);
        HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
            $"lap state delta={Laps.DeltaSeconds:F3} lapDistance={Laps.LapDistanceM:F1} refTime={Laps.ReferenceSeconds:F3} refLength={Laps.ReferenceLengthM:F1}"));
    }

    private static void LogLapFields(string prefix, Fh6Packet packet) =>
        HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
            $"{prefix} ts={packet.TimestampMs} number={packet.LapNumber} position={packet.RacePosition} " +
            $"current={packet.CurrentLap:F3} last={packet.LastLap:F3} best={packet.BestLap:F3} " +
            $"race={packet.CurrentRaceTime:F3} distance={packet.DistanceTraveled:F1}"));

    /// <summary>The selected compound; its preset is the only source of the temperature range.</summary>
    public TireCompound.Preset Compound => TireCompound.Find(Config.TireCompound) ?? TireCompound.Default;

    public void ApplyCompound(string name)
    {
        var preset = TireCompound.Find(name);
        if (preset is null)
        {
            return;
        }

        Config.TireCompound = preset.Name;
        Config.Save();
    }

    /// <summary>The selected color theme; an unknown name in the config falls back to the default.</summary>
    public HudTheme Theme => HudTheme.Find(Config.Theme) ?? HudTheme.Default;

    public void ApplyTheme(HudTheme theme)
    {
        Config.Theme = theme.Name;
        Config.Save();
    }

    public void SetBackgroundOpacity(double opacity)
    {
        Config.BackgroundOpacity = opacity;
        Config.Save();
    }

    /// <summary>Overrides the background opacity of one panel; null follows the global setting again.</summary>
    public void SetPanelBackgroundOpacity(string key, double? opacity)
    {
        Config.Panels[key].BackgroundOpacity = opacity;
        Config.Save();
    }

    public void ResetTimers()
    {
        foreach (var timer in Timers)
        {
            timer.ResetAll();
        }
    }

    public void TogglePanelHidden(string key)
    {
        var placement = Config.Panels[key];
        placement.Hidden = !placement.Hidden;
        Config.Save();
    }

    public void TogglePanelAutoHide(string key)
    {
        var placement = Config.Panels[key];
        placement.AutoHide = !placement.AutoHide;
        Config.Save();
    }

    /// <summary>Switches auto-hide on for all given panels, or off when it is already on for all.</summary>
    public void ToggleAutoHideAll(IEnumerable<string> keys)
    {
        var placements = keys.Select(key => Config.Panels[key]).ToList();
        bool enable = !placements.All(p => p.AutoHide);
        foreach (var placement in placements)
        {
            placement.AutoHide = enable;
        }

        Config.Save();
    }

    public void ShowPanels(IEnumerable<string> keys)
    {
        foreach (var key in keys)
        {
            Config.Panels[key].Hidden = false;
        }

        Config.Save();
    }

    /// <summary>Clears the current car's power curve (e.g. after an engine tune).</summary>
    public void ResetPowerCurve()
    {
        Learned.ResetPowerCurve();
        HudLog.Info("learned data reset: power curve");
    }

    /// <summary>Clears the current car's power curve, gear ratios and shift advice.</summary>
    public void ResetLearnedShiftData()
    {
        Learned.ResetAll();
        HudLog.Info("learned data reset: power curve, gear ratios, shift advice");
    }

    private void OnPacketReceived(object? sender, Fh6Packet packet)
    {
        _suspensionPackets.Enqueue(packet);
        Latest = packet;
        LastPacketAtUtc = DateTime.UtcNow;
    }

    public void Dispose() => Listener?.Dispose();
}
