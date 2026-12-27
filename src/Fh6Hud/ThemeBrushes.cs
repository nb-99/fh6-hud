using System.Windows;
using System.Windows.Media;
using Fh6Hud.Telemetry;

namespace Fh6Hud;

/// <summary>
/// The brushes of one panel, colored by the selected theme (UI-16). A theme or
/// opacity change recolors the existing brushes instead of replacing them, so
/// everything that already uses one follows, brushes cached in code included.
/// </summary>
/// <remarks>
/// Each panel has its own set, because the background opacity can differ per
/// panel. The brushes must not move to <c>App.xaml</c>: WPF freezes brushes in
/// application resources, and a frozen brush cannot be recolored. It also
/// freezes brushes set by a <c>Style</c>, so XAML sets them on the elements
/// themselves, with <c>DynamicResource</c>.
/// </remarks>
public sealed class ThemeBrushes
{
    // Cards are translucent on top of the panel; this keeps their share of
    // the opacity at every setting.
    private const double CardOpacityRatio = 0.8;

    private readonly Dictionary<string, SolidColorBrush> _brushes = new(StringComparer.Ordinal);
    private readonly LinearGradientBrush _redline = new() { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
    private HudTheme? _theme;
    private double _opacity;

    /// <summary>Adds the brushes to a panel's resources, under the theme's role names.</summary>
    public ThemeBrushes(ResourceDictionary resources, HudTheme theme, double backgroundOpacity)
    {
        foreach (string role in theme.Colors.Keys.Where(role => role.EndsWith("Brush", StringComparison.Ordinal)))
        {
            var brush = new SolidColorBrush();
            _brushes.Add(role, brush);
            resources.Add(role, brush);
        }

        for (int i = 0; i < 3; i++)
        {
            _redline.GradientStops.Add(new GradientStop { Offset = i / 2.0 });
        }

        resources.Add("RedlineBrush", _redline);
        Apply(theme, backgroundOpacity);
    }

    /// <summary>Recolors the brushes. Called every frame; no-op while unchanged.</summary>
    public void Apply(HudTheme theme, double backgroundOpacity)
    {
        if (ReferenceEquals(theme, _theme) && backgroundOpacity == _opacity)
        {
            return;
        }

        _theme = theme;
        _opacity = backgroundOpacity;
        foreach (var (role, brush) in _brushes)
        {
            brush.Color = Parse(theme, role);
        }

        _brushes["PanelBrush"].Color = WithOpacity(Parse(theme, "PanelBrush"), backgroundOpacity);
        _brushes["CardBrush"].Color = WithOpacity(Parse(theme, "CardBrush"), backgroundOpacity * CardOpacityRatio);
        _redline.GradientStops[0].Color = Parse(theme, "RedlineStart");
        _redline.GradientStops[1].Color = Parse(theme, "RedlineMiddle");
        _redline.GradientStops[2].Color = Parse(theme, "RedlineEnd");
    }

    private static Color Parse(HudTheme theme, string role) =>
        (Color)ColorConverter.ConvertFromString(theme.Colors[role]);

    private static Color WithOpacity(Color color, double opacity) =>
        Color.FromArgb((byte)Math.Round(opacity * 255), color.R, color.G, color.B);
}
