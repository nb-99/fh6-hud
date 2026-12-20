namespace Fh6Hud;

/// <summary>
/// One entry of the HUD menu, independent of any menu technology: the panel
/// context menu turns it into a WPF <c>MenuItem</c> and the tray icon (UI-12)
/// into a WinForms <c>ToolStripMenuItem</c>, so both list the same commands.
/// </summary>
public sealed record HudMenuItem(string Header)
{
    /// <summary>A separator line between groups of entries.</summary>
    public static HudMenuItem Separator { get; } = new("-") { IsSeparator = true };

    public bool IsSeparator { get; private init; }

    /// <summary>Runs when the entry is clicked; null for submenu headers.</summary>
    public Action? Execute { get; init; }

    /// <summary>Check-mark state, read each time the menu opens; null for plain commands.</summary>
    public Func<bool>? IsChecked { get; init; }

    public IReadOnlyList<HudMenuItem> Children { get; init; } = [];
}
