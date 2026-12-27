using System.Globalization;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class HudThemeTests
{
    // Colors that say something on their own and are shown in the same place.
    private static readonly (string A, string B)[] StatePairs =
    [
        ("ColdBrush", "OkBrush"),
        ("OkBrush", "HotBrush"),
        ("ColdBrush", "HotBrush"),
        ("OkBrush", "TimingBrush"),
        ("TimingBrush", "HotBrush"),
        ("ReadyBrush", "TimingBrush"),
        ("ReadyBrush", "DoneBrush"),
        ("TimingBrush", "DoneBrush"),
        ("ShiftLightInactiveBrush", "ShiftLightYellowBrush"),
        ("ShiftLightYellowBrush", "ShiftLightOrangeBrush"),
        ("ShiftLightOrangeBrush", "ShiftLightRedBrush"),
        ("ShiftLightInactiveBrush", "ShiftLightRedBrush"),
    ];

    // Machado et al. 2009, full protanopia and deuteranopia, linear RGB.
    private static readonly double[][] ColorBlindness =
    [
        [0.152286, 1.052583, -0.204868, 0.114503, 0.786281, 0.099216, -0.003882, -0.048116, 1.051998],
        [0.367322, 0.860646, -0.227968, 0.280085, 0.672501, 0.047413, -0.011820, 0.042940, 0.968881],
    ];

    [Fact]
    public void AllThemes_DefineTheSameRolesWithValidColors()
    {
        Assert.Equal(HudTheme.All.Count, HudTheme.All.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var theme in HudTheme.All)
        {
            // An override with a misspelled role would add one.
            Assert.Equal(HudTheme.Default.Colors.Keys.Order(StringComparer.Ordinal), theme.Colors.Keys.Order(StringComparer.Ordinal));
            Assert.All(theme.Colors.Values, color => Assert.Matches("^#([0-9A-F]{2})?[0-9A-F]{6}$", color));
        }
    }

    [Fact]
    public void Find_IgnoresCase_AndReturnsNullForUnknown()
    {
        Assert.Equal("High contrast", HudTheme.Find("high CONTRAST")?.Name);
        Assert.Null(HudTheme.Find("neon"));
        Assert.Null(HudTheme.Find(null));
    }

    [Fact]
    public void ColorBlindSafe_KeepsStatesApart()
    {
        var problems = CloseStatePairs(HudTheme.Find("Color-blind safe")!);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));

        // The check has teeth: the default colors do not pass it.
        Assert.NotEmpty(CloseStatePairs(HudTheme.Default));
    }

    [Theory]
    [InlineData("High contrast", 7.0)]
    [InlineData("Default", 4.5)]
    [InlineData("Carbon", 4.5)]
    [InlineData("Violet", 4.5)]
    [InlineData("Color-blind safe", 4.5)]
    public void Text_IsReadableOnThePanel(string name, double minimumContrast)
    {
        var colors = HudTheme.Find(name)!.Colors;
        string[] text = ["TextBrush", "SecondaryBrush", "MutedBrush", "AccentBrush", "ColdBrush", "OkBrush", "HotBrush", "TimingBrush", "DoneBrush", "ReadyBrush"];

        Assert.All(text, role =>
        {
            double contrast = (Luminance(colors[role]) + 0.05) / (Luminance(colors["PanelBrush"]) + 0.05);
            Assert.True(contrast >= minimumContrast, $"{role}: {contrast:F1}");
        });
    }

    private static List<string> CloseStatePairs(HudTheme theme)
    {
        const double minimumDistance = 0.12;
        var close = new List<string>();
        foreach (var (a, b) in StatePairs)
        {
            foreach (var matrix in ColorBlindness)
            {
                double distance = Distance(Simulate(theme.Colors[a], matrix), Simulate(theme.Colors[b], matrix));
                if (distance < minimumDistance)
                {
                    close.Add(string.Create(CultureInfo.InvariantCulture, $"{a} / {b}: {distance:F3}"));
                }
            }
        }

        return close;
    }

    private static double[] Linear(string hex)
    {
        string rgb = hex[^6..];
        return Enumerable.Range(0, 3)
            .Select(i => int.Parse(rgb.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0)
            .Select(c => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4))
            .ToArray();
    }

    private static double Luminance(string hex)
    {
        var c = Linear(hex);
        return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
    }

    private static double[] Simulate(string hex, double[] m)
    {
        var c = Linear(hex);
        return Enumerable.Range(0, 3)
            .Select(row => Math.Clamp(m[row * 3] * c[0] + m[row * 3 + 1] * c[1] + m[row * 3 + 2] * c[2], 0, 1))
            .ToArray();
    }

    /// <summary>Euclidean distance in OKLab, where equal steps look about equal.</summary>
    private static double Distance(double[] a, double[] b)
    {
        var x = OkLab(a);
        var y = OkLab(b);
        return Math.Sqrt(x.Zip(y, (p, q) => (p - q) * (p - q)).Sum());
    }

    private static double[] OkLab(double[] c)
    {
        double l = Math.Cbrt(0.4122214708 * c[0] + 0.5363325363 * c[1] + 0.0514459929 * c[2]);
        double m = Math.Cbrt(0.2119034982 * c[0] + 0.6806995451 * c[1] + 0.1073969566 * c[2]);
        double s = Math.Cbrt(0.0883024619 * c[0] + 0.2817188376 * c[1] + 0.6299787005 * c[2]);
        return
        [
            0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s,
        ];
    }
}
