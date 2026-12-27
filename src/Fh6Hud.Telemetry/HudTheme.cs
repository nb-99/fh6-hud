namespace Fh6Hud.Telemetry;

/// <summary>
/// Color presets for the panels (UI-16). A theme names a color for every role
/// in <see cref="Colors"/>; the WPF app turns the roles into brushes with the
/// same keys. How opaque the panel background is, is a separate setting
/// (<see cref="HudConfig.BackgroundOpacity"/>), so it combines with any theme.
/// </summary>
public sealed class HudTheme
{
    /// <summary>
    /// The first-run theme and the base of the others, which list only the
    /// colors they change. <c>#RRGGBB</c>, or <c>#AARRGGBB</c> for lines and
    /// fills that are translucent in themselves.
    /// </summary>
    public static HudTheme Default { get; } = new("Default", new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["PanelBrush"] = "#0F1722",
        ["PanelBorderBrush"] = "#663D5267",
        ["CardBrush"] = "#293645",
        ["CardBorderBrush"] = "#663D5267",
        ["ProgressTrackBrush"] = "#66202B3A",
        ["TextBrush"] = "#F2F6FA",
        ["SecondaryBrush"] = "#C1CEDB",
        ["MutedBrush"] = "#8796A8",
        ["AccentBrush"] = "#39D0FF",
        ["ColdBrush"] = "#4CB8FF",
        ["OkBrush"] = "#50E3A4",
        ["HotBrush"] = "#FF6B6B",
        ["ReadyBrush"] = "#8796A8",
        ["TimingBrush"] = "#FFC857",
        ["DoneBrush"] = "#50E3A4",
        ["ShiftDownFillBrush"] = "#594CB8FF",
        ["ShiftLightInactiveBrush"] = "#3E4D63",
        ["ShiftLightYellowBrush"] = "#FFC857",
        ["ShiftLightOrangeBrush"] = "#FF9500",
        ["ShiftLightRedBrush"] = "#FF5C5C",
        ["RedlineStart"] = "#FFE066",
        ["RedlineMiddle"] = "#FF9500",
        ["RedlineEnd"] = "#FF5C5C",
    });

    public static IReadOnlyList<HudTheme> All { get; } =
    [
        Default,
        Default.With("Carbon", new(StringComparer.Ordinal)
        {
            ["PanelBrush"] = "#141414",
            ["PanelBorderBrush"] = "#665A5A5A",
            ["CardBrush"] = "#303030",
            ["CardBorderBrush"] = "#665A5A5A",
            ["ProgressTrackBrush"] = "#662A2A2A",
            ["TextBrush"] = "#F5F5F5",
            ["SecondaryBrush"] = "#CFCFCF",
            ["MutedBrush"] = "#9A9A9A",
            ["AccentBrush"] = "#E8D5B0",
            ["ReadyBrush"] = "#9A9A9A",
            ["ShiftLightInactiveBrush"] = "#4A4A4A",
        }),
        Default.With("Violet", new(StringComparer.Ordinal)
        {
            ["PanelBrush"] = "#1A1226",
            ["PanelBorderBrush"] = "#666B4F8C",
            ["CardBrush"] = "#3A2B50",
            ["CardBorderBrush"] = "#666B4F8C",
            ["ProgressTrackBrush"] = "#66302244",
            ["TextBrush"] = "#F7F2FC",
            ["SecondaryBrush"] = "#D5C8E4",
            ["MutedBrush"] = "#A192B5",
            ["AccentBrush"] = "#C79BFF",
            ["ReadyBrush"] = "#A192B5",
            ["ShiftLightInactiveBrush"] = "#51406A",
        }),

        // Blue / white / orange instead of blue / green / red, and shift
        // lights that also differ in brightness.
        Default.With("Color-blind safe", new(StringComparer.Ordinal)
        {
            ["ColdBrush"] = "#3D9BFF",
            ["OkBrush"] = "#F2F6FA",
            ["HotBrush"] = "#FF7A1A",
            ["TimingBrush"] = "#F0E442",
            ["DoneBrush"] = "#F2F6FA",
            ["ShiftDownFillBrush"] = "#593D9BFF",
            ["ShiftLightYellowBrush"] = "#FFF7B0",
            ["ShiftLightOrangeBrush"] = "#F5B700",
            ["ShiftLightRedBrush"] = "#F06400",
            ["RedlineStart"] = "#FFF7B0",
            ["RedlineMiddle"] = "#F5B700",
            ["RedlineEnd"] = "#F06400",
        }),
        Default.With("High contrast", new(StringComparer.Ordinal)
        {
            ["PanelBrush"] = "#000000",
            ["PanelBorderBrush"] = "#FFFFFF",
            ["CardBrush"] = "#000000",
            ["CardBorderBrush"] = "#A0A0A0",
            ["ProgressTrackBrush"] = "#404040",
            ["TextBrush"] = "#FFFFFF",
            ["SecondaryBrush"] = "#FFFFFF",
            ["MutedBrush"] = "#D0D0D0",
            ["AccentBrush"] = "#5CE1FF",
            ["ColdBrush"] = "#7CC4FF",
            ["OkBrush"] = "#4DFFA6",
            ["HotBrush"] = "#FF8080",
            ["ReadyBrush"] = "#D0D0D0",
            ["TimingBrush"] = "#FFD84D",
            ["DoneBrush"] = "#4DFFA6",
            ["ShiftDownFillBrush"] = "#FF10304D",
            ["ShiftLightInactiveBrush"] = "#505050",
            ["ShiftLightYellowBrush"] = "#FFE14D",
            ["ShiftLightOrangeBrush"] = "#FFA01F",
            ["ShiftLightRedBrush"] = "#FF5050",
        }),
    ];

    private HudTheme(string name, IReadOnlyDictionary<string, string> colors)
    {
        Name = name;
        Colors = colors;
    }

    public string Name { get; }

    /// <summary>Color per role; every theme has the same roles.</summary>
    public IReadOnlyDictionary<string, string> Colors { get; }

    public static HudTheme? Find(string? name) =>
        All.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private HudTheme With(string name, Dictionary<string, string> changes)
    {
        var colors = new Dictionary<string, string>(Colors, StringComparer.Ordinal);
        foreach (var (role, color) in changes)
        {
            colors[role] = color;
        }

        return new HudTheme(name, colors);
    }
}
