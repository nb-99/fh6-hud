namespace Fh6Hud;

/// <summary>
/// A HUD command independent of any menu technology: the panel context menu
/// turns it into a WPF <c>MenuItem</c>, and a future tray menu can list the
/// same commands.
/// </summary>
public sealed record HudMenuAction(string Header, Action Execute);
