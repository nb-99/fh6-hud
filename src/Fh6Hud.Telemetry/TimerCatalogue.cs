using System.Globalization;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Turns the timer names from the config into timers. A name is
/// <c>quarter-mile</c> or two speeds, in km/h unless it ends in <c>mph</c>:
/// <c>0-100</c>, <c>0-60mph</c>, <c>80-120</c>. A falling pair such as
/// <c>100-0</c> is a braking run.
/// </summary>
public static class TimerCatalogue
{
    public const string QuarterMile = "quarter-mile";

    private const string MphSuffix = "mph";
    private const float KmhPerMph = 1.609344f;
    private const float QuarterMileM = 402.336f;

    // The speed never sits at exactly 0, so runs from or to a standstill use
    // the smallest speeds that reliably mean "moving off" and "stopped".
    private const float LaunchKmh = 3f;
    private const float StoppedKmh = 1f;

    /// <summary>The timers shown when the config names none.</summary>
    public static IReadOnlyList<string> Defaults { get; } = ["0-100", "100-200", "200-300"];

    /// <summary>Creates the timer for a config name; null when the name is not valid.</summary>
    public static IntervalTimer? Create(string? name)
    {
        string text = (name ?? "").Replace(" ", "", StringComparison.Ordinal);
        if (text.Equals(QuarterMile, StringComparison.OrdinalIgnoreCase))
        {
            return new DistanceTimer(QuarterMileM, "1/4 MILE");
        }

        bool mph = text.EndsWith(MphSuffix, StringComparison.OrdinalIgnoreCase);
        string[] speeds = (mph ? text[..^MphSuffix.Length] : text).Split('-');
        if (speeds.Length != 2
            || !int.TryParse(speeds[0], NumberStyles.None, CultureInfo.InvariantCulture, out int from)
            || !int.TryParse(speeds[1], NumberStyles.None, CultureInfo.InvariantCulture, out int to)
            || from == to)
        {
            return null;
        }

        string label = string.Create(CultureInfo.InvariantCulture, $"{from}-{to}{(mph ? " MPH" : "")}");
        float unit = mph ? KmhPerMph : 1f;
        return from < to
            ? new SpeedIntervalTimer(from == 0 ? LaunchKmh : from * unit, to * unit, label: label)
            : new BrakingTimer(from * unit, to == 0 ? StoppedKmh : to * unit, label);
    }
}
