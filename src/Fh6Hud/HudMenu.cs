using System.Windows;
using Fh6Hud.Telemetry;

namespace Fh6Hud;

/// <summary>
/// The HUD menu shared by every panel's right-click menu and the tray icon.
/// </summary>
public static class HudMenu
{
    /// <summary>
    /// Panels offered in the Panels and Auto-hide submenus. The status panel
    /// is deliberately absent: it is the only panel that cannot be hidden.
    /// </summary>
    public static readonly IReadOnlyList<(string Key, string Label)> HideablePanels =
    [
        (PanelKeys.Tires, "Tire temps"),
        (PanelKeys.Grip, "Grip / balance"),
        (PanelKeys.Engine, "Engine / RPM"),
        (PanelKeys.ShiftCue, "Shift cue"),
        (PanelKeys.Intervals, "Intervals"),
        (PanelKeys.Speedo, "Speedometer"),
    ];

    public static IReadOnlyList<HudMenuItem> Build(HudState state)
    {
        var items = new List<HudMenuItem>
        {
            new("Tire compound")
            {
                Children = TireCompound.All
                    .Select(preset => new HudMenuItem(preset.Name)
                    {
                        Execute = () => state.ApplyCompound(preset.Name),
                        IsChecked = () => preset.Name.Equals(state.Config.TireCompound, StringComparison.OrdinalIgnoreCase),
                    })
                    .ToList(),
            },
            new("Reset all timers") { Execute = state.ResetTimers },
        };

        items.AddRange(state.LearnedDataActions);
        items.Add(new HudMenuItem("Click-through (pass input to game)")
        {
            Execute = PanelWindow.ToggleClickThroughAll,
            IsChecked = () => PanelWindow.ClickThrough,
        });

        var panels = HideablePanels
            .Select(panel => new HudMenuItem(panel.Label)
            {
                Execute = () => state.TogglePanelHidden(panel.Key),
                IsChecked = () => !state.Config.Panels[panel.Key].Hidden,
            })
            .ToList();
        panels.Add(HudMenuItem.Separator);
        panels.Add(new HudMenuItem("Show all panels")
        {
            Execute = () => state.ShowPanels(HideablePanels.Select(p => p.Key)),
        });
        items.Add(new HudMenuItem("Panels") { Children = panels });

        items.Add(new HudMenuItem("Auto-hide when idle")
        {
            Children = HideablePanels
                .Select(panel => new HudMenuItem(panel.Label)
                {
                    Execute = () => state.TogglePanelAutoHide(panel.Key),
                    IsChecked = () => state.Config.Panels[panel.Key].AutoHide,
                })
                .ToList(),
        });

        items.Add(HudMenuItem.Separator);
        items.Add(new HudMenuItem("Quit") { Execute = () => Application.Current.Shutdown() });
        return items;
    }
}
