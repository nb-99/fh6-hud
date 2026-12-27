using System.Globalization;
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
        (PanelKeys.Tires, "Tires / grip"),
        (PanelKeys.Engine, "Engine / RPM"),
        (PanelKeys.ShiftCue, "Shift cue"),
        (PanelKeys.Intervals, "Intervals"),
        (PanelKeys.Speedo, "Speedometer"),
        (PanelKeys.Laps, "Laps"),
        (PanelKeys.Suspension, "Suspension"),
    ];

    private static readonly double[] OpacityChoices = [1.0, 0.9, 0.75, 0.6, 0.45, 0.3];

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
            new("Reset bottom-out counts") { Execute = state.Suspension.Reset },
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

        items.Add(BuildAutoHideMenu(state));

        items.Add(BuildThemeMenu(state));
        items.Add(BuildOpacityMenu(state));

        items.Add(HudMenuItem.Separator);
        items.Add(new HudMenuItem("Quit") { Execute = () => Application.Current.Shutdown() });
        return items;
    }

    private static HudMenuItem BuildAutoHideMenu(HudState state)
    {
        var items = HideablePanels
            .Select(panel => new HudMenuItem(panel.Label)
            {
                Execute = () => state.TogglePanelAutoHide(panel.Key),
                IsChecked = () => state.Config.Panels[panel.Key].AutoHide,
            })
            .ToList();
        items.Add(HudMenuItem.Separator);
        items.Add(new HudMenuItem("All panels")
        {
            Execute = () => state.ToggleAutoHideAll(HideablePanels.Select(p => p.Key)),
            IsChecked = () => HideablePanels.All(p => state.Config.Panels[p.Key].AutoHide),
        });
        return new HudMenuItem("Auto-hide when idle") { Children = items };
    }

    private static HudMenuItem BuildThemeMenu(HudState state) => new("Theme")
    {
        Children = HudTheme.All
            .Select(theme => new HudMenuItem(theme.Name)
            {
                Execute = () => state.ApplyTheme(theme),
                IsChecked = () => ReferenceEquals(theme, state.Theme),
            })
            .ToList(),
    };

    /// <summary>The opacity for all panels, then a submenu per panel to override it.</summary>
    private static HudMenuItem BuildOpacityMenu(HudState state)
    {
        var items = OpacityItems(() => state.Config.BackgroundOpacity, state.SetBackgroundOpacity);
        items.Add(HudMenuItem.Separator);
        foreach (var (key, label) in HideablePanels.Append((PanelKeys.Status, "Status")))
        {
            var choices = OpacityItems(
                () => state.Config.Panels[key].BackgroundOpacity,
                opacity => state.SetPanelBackgroundOpacity(key, opacity));
            choices.Insert(0, new HudMenuItem("Same as all panels")
            {
                Execute = () => state.SetPanelBackgroundOpacity(key, opacity: null),
                IsChecked = () => state.Config.Panels[key].BackgroundOpacity is null,
            });
            items.Add(new HudMenuItem(label) { Children = choices });
        }

        return new HudMenuItem("Background opacity") { Children = items };
    }

    private static List<HudMenuItem> OpacityItems(Func<double?> current, Action<double> apply) =>
        OpacityChoices
            .Select(opacity => new HudMenuItem(string.Create(CultureInfo.InvariantCulture, $"{opacity * 100:F0}%"))
            {
                Execute = () => apply(opacity),
                IsChecked = () => current() is { } value && Math.Abs(value - opacity) < 0.001,
            })
            .ToList();
}
