using System.Runtime.InteropServices;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Top speed per forward gear (FEAT-6), from the learned gearing.
/// </summary>
public static class GearingTable
{
    /// <summary>
    /// Ratio readings a gear needs before its top speed is estimated (~1 s at
    /// 60 Hz). Right after a shift the clutch still slips; with the advisor's
    /// minimum of 10 readings the estimate started ~5% low and climbed to
    /// its value over the next quarter second in game.
    /// </summary>
    public const int MinRatioSamples = 60;

    /// <summary>
    /// One gear's top speed. <see cref="TopSpeedKmh"/> is null before any
    /// full-throttle RPM was reached and while the gear cannot be estimated.
    /// <see cref="Measured"/> is true when the gear was driven at full
    /// throttle near its top, false for an estimate from the wheel ratio.
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    public readonly record struct Row(int Gear, float? TopSpeedKmh, bool Measured);

    /// <summary>
    /// Rows for gears 1 to <see cref="GearRatioTracker.HighestGearSeen"/>.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>RPM: <paramref name="reachedRpm"/>, the highest RPM reached at
    /// full throttle, not <paramref name="maxRpm"/>: FH6's limiter cuts in
    /// below <c>EngineMaxRpm</c>, which overstated every gear by ~12% in game.
    /// The limiter is the same in every gear, so revving any gear into it once
    /// is enough.</item>
    /// <item>Measured gear: limiter RPM × the road speed per RPM seen at full
    /// throttle near the top of that gear, which includes the tire slip under
    /// power.</item>
    /// <item>Other gears: limiter RPM ÷ wheel ratio × wheel radius assumes no
    /// slip and read 3-4% high in game, so it is scaled by the slip of the
    /// nearest measured gear (a lower one first: the gears above it are the
    /// ones a driver has not revved out yet).</item>
    /// </list>
    /// </remarks>
    public static IReadOnlyList<Row> Compute(GearRatioTracker ratios, float maxRpm, float reachedRpm)
    {
        int gears = ratios.HighestGearSeen;
        if (gears < 1 || !(maxRpm > 0f))
        {
            return [];
        }

        float? limiterRpm = reachedRpm > 0f ? Math.Min(reachedRpm, maxRpm) : null;
        var rows = new Row[gears];
        for (int gear = 1; gear <= gears; gear++)
        {
            float? speedPerRpm = ratios.GetPoweredSpeedPerRpm(gear);
            bool measured = speedPerRpm is not null;
            speedPerRpm ??= NoSlipSpeedPerRpm(ratios, gear) * SlipFactorNear(ratios, gear, gears);
            float? topSpeedKmh = limiterRpm * speedPerRpm * 3.6f;
            rows[gear - 1] = new Row(gear, topSpeedKmh, measured);
        }

        return rows;
    }

    /// <summary>Road speed per RPM if the driven tires did not slip (m/s per rpm).</summary>
    private static float? NoSlipSpeedPerRpm(GearRatioTracker ratios, int gear) =>
        ratios.GetSampleCount(gear) >= MinRatioSamples
        && ratios.GetRatio(gear) is { } ratio && ratios.DrivenWheelRadiusM is { } radius
            ? radius / ratio
            : null;

    /// <summary>
    /// Measured ÷ no-slip speed per RPM of the nearest measured gear, lower
    /// gears first; 1 when no gear is measured yet.
    /// </summary>
    private static float SlipFactorNear(GearRatioTracker ratios, int gear, int gears)
    {
        for (int distance = 1; distance < gears; distance++)
        {
            foreach (int other in (ReadOnlySpan<int>)[gear - distance, gear + distance])
            {
                if (other >= 1 && other <= gears
                    && ratios.GetPoweredSpeedPerRpm(other) is { } measured
                    && NoSlipSpeedPerRpm(ratios, other) is { } noSlip)
                {
                    return measured / noSlip;
                }
            }
        }

        return 1f;
    }
}
