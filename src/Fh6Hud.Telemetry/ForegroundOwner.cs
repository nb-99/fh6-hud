namespace Fh6Hud;

/// <summary>What owns the foreground window, as classified by the Win32 wrapper.</summary>
public enum ForegroundOwner
{
    /// <summary>No foreground window (e.g. mid Alt+Tab) or it could not be read.</summary>
    Unknown,

    /// <summary>One of the HUD's own windows or its context menu.</summary>
    Hud,

    /// <summary>The game (a process named in <see cref="HudConfig.GameProcessNames"/>).</summary>
    Game,

    /// <summary>Any other application.</summary>
    Other,
}
