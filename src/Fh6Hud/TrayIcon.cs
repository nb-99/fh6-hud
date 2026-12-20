using System.Drawing;
using Forms = System.Windows.Forms;

namespace Fh6Hud;

/// <summary>
/// Notification-area icon with the same menu as the panels (UI-12). In
/// click-through mode a right-click on a panel goes to the game, and while
/// another app is in front (UI-13) every panel is hidden; the tray icon is
/// reachable in both cases. A double-click toggles click-through.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const string BaseTooltip = "FH6 HUD";

    private readonly Forms.NotifyIcon _icon;
    private readonly Icon _image;

    public TrayIcon(IReadOnlyList<HudMenuItem> menu)
    {
        using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("Fh6Hud.Assets.fh6-hud.ico")
            ?? throw new InvalidOperationException("tray icon resource missing");
        _image = new Icon(stream, Forms.SystemInformation.SmallIconSize);

        var strip = new Forms.ContextMenuStrip();
        foreach (var item in menu)
        {
            strip.Items.Add(ToToolStrip(item));
        }

        strip.Opening += (_, _) =>
        {
            SyncChecks(strip.Items);
            UpdateTooltip();
        };

        _icon = new Forms.NotifyIcon
        {
            Icon = _image,
            ContextMenuStrip = strip,
            Text = BaseTooltip,
            Visible = true,
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                PanelWindow.ToggleClickThroughAll();
                UpdateTooltip();
            }
        };
    }

    /// <summary>Shows the click-through state in the tooltip.</summary>
    public void UpdateTooltip()
    {
        string text = PanelWindow.ClickThrough ? BaseTooltip + " (click-through)" : BaseTooltip;
        if (!string.Equals(_icon.Text, text, StringComparison.Ordinal))
        {
            _icon.Text = text;
        }
    }

    private static Forms.ToolStripItem ToToolStrip(HudMenuItem item)
    {
        if (item.IsSeparator)
        {
            return new Forms.ToolStripSeparator();
        }

        var menuItem = new Forms.ToolStripMenuItem(item.Header) { Tag = item };
        foreach (var child in item.Children)
        {
            menuItem.DropDownItems.Add(ToToolStrip(child));
        }

        if (item.Execute is { } execute)
        {
            menuItem.Click += (_, _) => execute();
        }

        return menuItem;
    }

    private static void SyncChecks(Forms.ToolStripItemCollection items)
    {
        foreach (var entry in items)
        {
            if (entry is Forms.ToolStripMenuItem { Tag: HudMenuItem item } menuItem)
            {
                if (item.IsChecked is { } isChecked)
                {
                    menuItem.Checked = isChecked();
                }

                SyncChecks(menuItem.DropDownItems);
            }
        }
    }

    public void Dispose()
    {
        // Hide first, or the icon lingers in the tray until the mouse passes over it.
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
        _image.Dispose();
    }
}
