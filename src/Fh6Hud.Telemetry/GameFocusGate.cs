namespace Fh6Hud;

/// <summary>
/// Decides whether the HUD should be shown given who owns the foreground
/// window (UI-13). Pure state so it is unit-testable; sampling Win32 is the
/// caller's job, at most every <see cref="SampleIntervalSeconds"/>.
/// <list type="bullet">
/// <item>The game or the HUD itself in front: show (dragging and the context
/// menu activate HUD windows).</item>
/// <item>Another app in front: hide, but only while the game is running.
/// Without the game the status panel stays reachable, as before.</item>
/// <item>Unknown (no foreground window mid-switch): keep the last decision,
/// so an Alt+Tab does not flash the panels.</item>
/// </list>
/// </summary>
public sealed class GameFocusGate
{
    /// <summary>How often the foreground window is worth sampling.</summary>
    public const double SampleIntervalSeconds = 0.25;

    private double _lastSampleSeconds = double.NegativeInfinity;

    /// <summary>True while the HUD may be shown; starts true so startup is unchanged.</summary>
    public bool Visible { get; private set; } = true;

    /// <summary>True once <see cref="SampleIntervalSeconds"/> passed since the last sample; marks the sample taken.</summary>
    public bool ShouldSample(double nowSeconds)
    {
        if (nowSeconds - _lastSampleSeconds < SampleIntervalSeconds)
        {
            return false;
        }

        _lastSampleSeconds = nowSeconds;
        return true;
    }

    /// <summary>Applies one sample. Returns true when <see cref="Visible"/> changed.</summary>
    public bool Update(bool enabled, ForegroundOwner owner, bool gameRunning)
    {
        bool visible = !enabled || owner switch
        {
            ForegroundOwner.Game or ForegroundOwner.Hud => true,
            ForegroundOwner.Other => !gameRunning,
            _ => Visible,
        };

        bool changed = visible != Visible;
        Visible = visible;
        return changed;
    }

    /// <summary>
    /// True when <paramref name="processName"/> (with or without ".exe") is one
    /// of <paramref name="gameProcessNames"/>, ignoring case.
    /// </summary>
    public static bool IsGameProcess(string? processName, IEnumerable<string>? gameProcessNames)
    {
        if (string.IsNullOrWhiteSpace(processName) || gameProcessNames is null)
        {
            return false;
        }

        string name = StripExe(processName.Trim());
        foreach (string candidate in gameProcessNames)
        {
            if (!string.IsNullOrWhiteSpace(candidate)
                && string.Equals(name, StripExe(candidate.Trim()), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string StripExe(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}
