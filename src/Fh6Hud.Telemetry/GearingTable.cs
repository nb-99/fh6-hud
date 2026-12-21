using System.Runtime.InteropServices;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Gearing info per forward gear (FEAT-6), derived from the learned ratios:
/// the road speed at the redline and the RPM drop of the upshift into the
/// next gear.
/// </summary>
public static class GearingTable
{
    /// <summary>
    /// One gear's row. <see cref="RedlineKmh"/> is the speed at the highest
    /// RPM reached (see <see cref="Compute"/>), null before any full-throttle
    /// RPM was reached and while the gear's ratio or the wheel radius is unknown; <see cref="UpshiftDropRpm"/> is
    /// null in the highest gear seen and while either ratio is unknown.
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    public readonly record struct Row(int Gear, float? RedlineKmh, float? UpshiftDropRpm);

    /// <summary>
    /// Rows for gears 1 to <see cref="GearRatioTracker.HighestGearSeen"/>.
    /// The top speed per gear uses <paramref name="reachedRpm"/>, the highest
    /// RPM reached at full throttle, not <paramref name="maxRpm"/>: FH6's
    /// limiter cuts in below <c>EngineMaxRpm</c>, which overstated every gear
    /// by the same ~12% in game. The limiter is the same in every gear, so
    /// revving any gear into it once makes every gear's top speed right; until
    /// then the values are the speeds at the highest RPM reached so far.
    /// The upshift drop is taken at the learned shift point of the gear, or at
    /// the reached RPM while there is none: the RPM the driver
    /// actually lifts at, so the RPM after the shift is that minus the drop.
    /// </summary>
    public static IReadOnlyList<Row> Compute(
        GearRatioTracker ratios, ShiftPointAdvisor advisor, float maxRpm, float reachedRpm)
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
            float? ratio = ratios.GetRatio(gear);
            float? redlineKmh = ratio is { } r && radius is { } radiusM && limiterRpm is { } limiter
                ? limiter / r * radiusM * 3.6f
                : null;

            float? drop = null;
            if (gear < gears && ratio is { } current && ratios.GetRatio(gear + 1) is { } next)
            {
                float shiftRpm = advisor.GetShiftRpm(gear) ?? limiterRpm ?? maxRpm;
                drop = shiftRpm * (1f - next / current);
            }

            rows[gear - 1] = new Row(gear, redlineKmh, drop);
        }

        return rows;
    }
}
