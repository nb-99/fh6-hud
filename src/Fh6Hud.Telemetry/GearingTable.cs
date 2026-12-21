using System.Runtime.InteropServices;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Top speed per forward gear (FEAT-6), derived from the learned gear ratios
/// and the driven wheels' radius.
/// </summary>
public static class GearingTable
{
    /// <summary>
    /// One gear's top speed. <see cref="TopSpeedKmh"/> is null before any
    /// full-throttle RPM was reached and while the gear's ratio or the wheel
    /// radius is unknown.
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    public readonly record struct Row(int Gear, float? TopSpeedKmh);

    /// <summary>
    /// Rows for gears 1 to <see cref="GearRatioTracker.HighestGearSeen"/>.
    /// The top speed uses <paramref name="reachedRpm"/>, the highest RPM
    /// reached at full throttle, not <paramref name="maxRpm"/>: FH6's limiter
    /// cuts in below <c>EngineMaxRpm</c>, which overstated every gear by the
    /// same ~12% in game. The limiter is the same in every gear, so revving
    /// any gear into it once makes every gear's top speed right; until then
    /// the values are the speeds at the highest RPM reached so far.
    /// </summary>
    public static IReadOnlyList<Row> Compute(GearRatioTracker ratios, float maxRpm, float reachedRpm)
    {
        int gears = ratios.HighestGearSeen;
        if (gears < 1 || !(maxRpm > 0f))
        {
            return [];
        }

        float? radius = ratios.DrivenWheelRadiusM;
        float? limiterRpm = reachedRpm > 0f ? Math.Min(reachedRpm, maxRpm) : null;
        var rows = new Row[gears];
        for (int gear = 1; gear <= gears; gear++)
        {
            float? topSpeedKmh = ratios.GetRatio(gear) is { } ratio && radius is { } radiusM && limiterRpm is { } limiter
                ? limiter / ratio * radiusM * 3.6f
                : null;
            rows[gear - 1] = new Row(gear, topSpeedKmh);
        }

        return rows;
    }
}
