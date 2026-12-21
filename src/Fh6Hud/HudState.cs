using System.Net.Sockets;
using Fh6Hud.Telemetry;

namespace Fh6Hud;

/// <summary>
/// Central telemetry state shared by all panel windows: owns the UDP listener,
/// the latest packet, and the stateful trackers (power curve, gear ratios,
/// shift points, interval timers). <see cref="Tick"/> runs once per UI frame
/// from the App's CompositionTarget.Rendering handler; panels then render
/// their slice via <c>PanelWindow.RenderTick</c>.
/// </summary>
/// <remarks>
/// Listener callbacks arrive on a background thread — only the latest-packet
/// reference crosses threads (atomic reference assignment), exactly like the
/// previous single-window version.
/// </remarks>
public sealed class HudState : IDisposable
{
    private const double StaleAfterSeconds = 2.0;

    private int _lastCarOrdinal = int.MinValue;

    // The frame loop runs faster than telemetry arrives; each packet is a new
    // object, so this keeps one packet from counting as several samples.
    private Fh6Packet? _lastSample;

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

    /// <summary>
    /// Manual resets of the learned car data, as UI-agnostic commands so the
    /// panel context menu and the tray menu can list them.
    /// </summary>
    public IReadOnlyList<HudMenuItem> LearnedDataActions { get; }

    public SpeedIntervalTimer Timer0To100 { get; } = new(3f, 100f);

    public SpeedIntervalTimer Timer100To200 { get; } = new(100f, 200f);

    public SpeedIntervalTimer Timer200To300 { get; } = new(200f, 300f);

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
        ApplyCompound(Config.TireCompound, save: false);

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
            return; // timers hold: Update() is not called while there is no live data
        }

        if (packet!.CarOrdinal != _lastCarOrdinal)
        {
            _lastCarOrdinal = packet.CarOrdinal;
            Learned.ResetAll();
        }

        PowerCurve.Configure(packet.EngineMaxRpm);
        PowerCurve.Observe(packet);
        if (!ReferenceEquals(packet, _lastSample))
        {
            _lastSample = packet;
            GearRatios.AddSample(packet);
            Grip.Update(packet);
        }

        ShiftAdvisor.Recalculate(packet.EngineMaxRpm);

        Timer0To100.Update(packet.SpeedKmh, packet.TimestampMs);
        Timer100To200.Update(packet.SpeedKmh, packet.TimestampMs);
        Timer200To300.Update(packet.SpeedKmh, packet.TimestampMs);
    }

    public void ApplyCompound(string name, bool save = true)
    {
        var preset = TireCompound.Find(name);
        if (preset is null)
        {
            return;
        }

        Config.TireCompound = preset.Name;
        Config.TireOptMinC = preset.MinC;
        Config.TireOptMaxC = preset.MaxC;
        if (save)
        {
            Config.Save();
        }
    }

    public void ResetTimers()
    {
        Timer0To100.ResetAll();
        Timer100To200.ResetAll();
        Timer200To300.ResetAll();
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
        Latest = packet;
        LastPacketAtUtc = DateTime.UtcNow;
    }

    public void Dispose() => Listener?.Dispose();
}
