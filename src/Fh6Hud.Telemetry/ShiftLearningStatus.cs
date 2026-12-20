namespace Fh6Hud.Telemetry;

/// <summary>
/// Learning state of the upshift from one gear to the next, for the HUD to
/// show how far the advisor is from a shift point.
/// </summary>
/// <param name="Stage">The first missing input, or <see cref="ShiftLearningStage.Learned"/>.</param>
/// <param name="Progress">0..1 estimate of how much of the needed data is in. 1 only when learned.</param>
/// <param name="NextGearSeen">
/// True when telemetry has reported a higher gear for this car. While false,
/// the current gear may be the car's top gear, which can never be learned.
/// </param>
public readonly record struct ShiftLearningStatus(ShiftLearningStage Stage, float Progress, bool NextGearSeen)
{
    public static ShiftLearningStatus NotApplicable => new(ShiftLearningStage.NotApplicable, 0f, NextGearSeen: false);

    /// <summary>True while the advisor is still collecting data for this gear.</summary>
    public bool IsLearning => Stage is ShiftLearningStage.CurrentGearRatio
        or ShiftLearningStage.NextGearRatio
        or ShiftLearningStage.PowerCurve;
}
