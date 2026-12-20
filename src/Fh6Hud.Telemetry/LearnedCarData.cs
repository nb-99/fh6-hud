namespace Fh6Hud.Telemetry;

/// <summary>
/// The data the HUD learns about the current car while driving: the power
/// curve, the gear ratios, and the shift points derived from both. Owns the
/// single reset path used on a car switch (<c>CarOrdinal</c> change) and by
/// the manual "reset learned data" commands.
/// </summary>
public sealed class LearnedCarData
{
    public LearnedCarData()
    {
        ShiftAdvisor = new ShiftPointAdvisor(PowerCurve, GearRatios);
    }

    public PowerCurveTracker PowerCurve { get; } = new();

    public GearRatioTracker GearRatios { get; } = new();

    public ShiftPointAdvisor ShiftAdvisor { get; }

    /// <summary>
    /// Clears the power curve, e.g. after a tune changed the engine. Gear
    /// ratios are kept; the shift points built on the old curve are dropped.
    /// </summary>
    public void ResetPowerCurve()
    {
        PowerCurve.Reset();
        ShiftAdvisor.Reset();
    }

    /// <summary>
    /// Clears everything learned about the car: power curve, gear ratios, and
    /// the shift advisor's latches and cached shift points.
    /// </summary>
    public void ResetAll()
    {
        PowerCurve.Reset();
        GearRatios.Reset();
        ShiftAdvisor.Reset();
    }
}
