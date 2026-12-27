using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fh6Hud.Telemetry;

namespace Fh6Hud;

public sealed class HudConfig
{
    public const string FileName = "config.json";
    public const double DefaultBackgroundOpacity = 0.9;

    /// <summary>
    /// Folder for config.json and hud.log: %APPDATA%\Fh6Hud, so a downloaded
    /// exe leaves nothing beside itself. A config.json next to the exe wins,
    /// which keeps development builds and older zip installs on their own files.
    /// </summary>
    public static string DataDirectory { get; } = ResolveDataDirectory(
        AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    public static string ResolveDataDirectory(string exeDirectory, string appDataDirectory) =>
        File.Exists(Path.Combine(exeDirectory, FileName))
            ? exeDirectory
            : Path.Combine(appDataDirectory, "Fh6Hud");

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter<PanelAnchor>() },
    };

    /// <summary>UDP port the game sends Data Out packets to (avoid 5200-5300).</summary>
    public int Port { get; set; } = 45000;

    /// <summary>
    /// Writes diagnostics to hud.log next to the config file (packet rates,
    /// UI frame rates, state changes, errors). The <c>--debug</c> CLI flag
    /// enables it for a single run without editing the config.
    /// </summary>
    public bool DebugLog { get; set; }

    /// <summary>Selected tire compound preset name (see Telemetry/TireCompound.cs).</summary>
    public string TireCompound { get; set; } = "Rally";

    /// <summary>Selected color theme (see <see cref="HudTheme"/>).</summary>
    public string Theme { get; set; } = HudTheme.Default.Name;

    /// <summary>
    /// Opacity of the panel and card backgrounds (0.1-1); text and bars stay
    /// solid. <see cref="PanelPlacement.BackgroundOpacity"/> overrides it per panel.
    /// </summary>
    public double BackgroundOpacity { get; set; } = DefaultBackgroundOpacity;

    /// <summary>
    /// Seconds without a change in a panel's own telemetry before a panel with
    /// <see cref="PanelPlacement.AutoHide"/> enabled hides itself.
    /// </summary>
    public double IdleHideSeconds { get; set; } = 10.0;

    /// <summary>
    /// Hides every panel while another app is in front of the game (UI-13).
    /// The HUD's own windows count as the game, so dragging and the context
    /// menu keep working; without a running game the HUD stays visible.
    /// </summary>
    public bool HideWhenGameNotFocused { get; set; } = true;

    /// <summary>Process names (without ".exe") that count as the game for <see cref="HideWhenGameNotFocused"/>.</summary>
    [SuppressMessage("Meziantou.Analyzer", "MA0016",
        Justification = "List is the JSON-serialized config surface; the concrete type keeps STJ behavior explicit.")]
    public List<string> GameProcessNames { get; set; } = CreateDefaultGameProcessNames();

    /// <summary>The FH6 PC executable is ForzaHorizon6.exe (Steam and Microsoft Store).</summary>
    [SuppressMessage("Meziantou.Analyzer", "MA0016",
        Justification = "Returned as the concrete List so the serializer and callers agree on one type.")]
    public static List<string> CreateDefaultGameProcessNames() => new() { "ForzaHorizon6" };

    /// <summary>
    /// Timers shown in the interval panel, top to bottom; see
    /// <see cref="TimerCatalogue"/> for the names.
    /// </summary>
    [SuppressMessage("Meziantou.Analyzer", "MA0016",
        Justification = "List is the JSON-serialized config surface; the concrete type keeps STJ behavior explicit.")]
    public List<string> Timers { get; set; } = [.. TimerCatalogue.Defaults];

    [SuppressMessage("Meziantou.Analyzer", "MA0016",
        Justification = "Dictionary is the JSON-serialized config surface; callers use the indexer and key set from PanelKeys, and the concrete type keeps STJ behavior explicit.")]
    public Dictionary<string, PanelPlacement> Panels { get; set; } = CreateDefaultPanels();

    /// <summary>
    /// First-run layout, as fractions of the work area. Panels hide while their
    /// data is idle (e.g. in the tuning menu), except the status panel and the
    /// shift cue, which only appears when there is a cue.
    /// </summary>
    [SuppressMessage("Meziantou.Analyzer", "MA0016",
        Justification = "Returned as the concrete Dictionary so the serializer and callers agree on one type; the abstraction adds no value here.")]
    public static Dictionary<string, PanelPlacement> CreateDefaultPanels() => new(StringComparer.Ordinal)
    {
        // Tires bottom-left, 20% in from the left and bottom edges.
        [PanelKeys.Tires] = new() { X = 0.20, Y = 0.80, Anchor = PanelAnchor.BottomLeft, AutoHide = true, IdleHideSeconds = 2.0 },
        // Engine/RPM bottom-right, right edge at 80% of the screen width.
        [PanelKeys.Engine] = new() { X = 0.80, Y = 0.80, Anchor = PanelAnchor.BottomRight, AutoHide = true },
        // Interval timers on the right edge at 25% of the screen height...
        [PanelKeys.Intervals] = new() { X = 1.00, Y = 0.25, Anchor = PanelAnchor.TopRight, AutoHide = true },
        // ...with the speedometer below them.
        [PanelKeys.Speedo] = new() { X = 1.00, Y = 0.42, Anchor = PanelAnchor.TopRight, AutoHide = true },
        // Status line and hints bottom-middle.
        [PanelKeys.Status] = new() { X = 0.50, Y = 0.92, Anchor = PanelAnchor.BottomCenter },
        // Live shift cue centered in the driver's field of view.
        [PanelKeys.ShiftCue] = new() { X = 0.50, Y = 0.50, Anchor = PanelAnchor.Center },
        // Lap times on the left edge, above the tires.
        [PanelKeys.Laps] = new() { X = 0.00, Y = 0.30, Anchor = PanelAnchor.TopLeft, AutoHide = true },
        // Suspension bottom-left, beside the tires. Hidden until switched on in
        // the menu: it is a tuning aid, and the screen is full enough without it.
        [PanelKeys.Suspension] = new() { X = 0.00, Y = 0.80, Anchor = PanelAnchor.BottomLeft, Hidden = true, AutoHide = true },
    };

    [JsonIgnore]
    public string SourcePath { get; private set; } = "";

    /// <summary>
    /// True when the config file existed but could not be parsed; the app then
    /// runs on defaults and should tell the user (see FUNC-5).
    /// </summary>
    [JsonIgnore]
    public bool LoadFailed { get; private set; }

    /// <summary>The parse error when <see cref="LoadFailed"/> is true, for diagnostics.</summary>
    [JsonIgnore]
    public string? LoadError { get; private set; }

    public static HudConfig Load(string? path = null)
    {
        path ??= Path.Combine(DataDirectory, FileName);
        if (!File.Exists(path))
        {
            return new HudConfig { SourcePath = path };
        }

        try
        {
            var config = JsonSerializer.Deserialize<HudConfig>(File.ReadAllText(path), SerializerOptions);
            if (config is null)
            {
                return new HudConfig { SourcePath = path, LoadFailed = true };
            }

            // A hand-edited config may name only some panels; fill in the rest.
            config.Panels ??= CreateDefaultPanels();
            foreach (var (key, placement) in CreateDefaultPanels())
            {
                config.Panels.TryAdd(key, placement);
            }

            config.GameProcessNames ??= CreateDefaultGameProcessNames();
            config.Timers ??= [.. TimerCatalogue.Defaults];
            config.SourcePath = path;
            return config;
        }
        catch (JsonException ex)
        {
            return new HudConfig { SourcePath = path, LoadFailed = true, LoadError = ex.Message };
        }
    }

    /// <summary>
    /// Reads a <c>--port</c> value from command-line args (both
    /// <c>--port 45001</c> and <c>--port=45001</c>). Lets a test/development
    /// instance of the HUD bind a different port than the production app
    /// while the game keeps streaming to the configured one. Returns null
    /// when absent or invalid — callers then use the config value.
    /// </summary>
    public static int? ParsePortOverride(string[] args)
    {
        const string prefix = "--port=";
        for (int i = 0; i < args.Length; i++)
        {
            string? value = null;
            if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = args[i][prefix.Length..];
            }
            else if (args[i].Equals("--port", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                value = args[++i];
            }

            if (value is not null
                && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int port)
                && port is > 0 and <= 65535)
            {
                return port;
            }
        }

        return null;
    }

    /// <summary>Writes the current values back to the config file (default: the loaded path).</summary>
    public void Save(string? path = null)
    {
        path ??= SourcePath;
        if (string.IsNullOrEmpty(path))
        {
            path = Path.Combine(DataDirectory, FileName);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(this, SerializerOptions));
    }
}
