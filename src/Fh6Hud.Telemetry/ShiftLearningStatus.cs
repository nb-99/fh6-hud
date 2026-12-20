using System.Globalization;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Learning state of the upshift from one gear to the next: whether a shift
/// point exists and, if not, which input is still missing.
/// </summary>
/// <param name="Stage">The first missing input, or <see cref="ShiftLearningStage.Learned"/>.</param>
/// <param name="NextGearSeen">
/// True when telemetry has reported a higher gear for this car. While false,
/// the current gear may be the car's top gear, which can never be learned.
/// </param>
/// <param name="TargetRpm">For <see cref="ShiftLearningStage.RevHigher"/>: the RPM to reach once at full throttle.</param>
public readonly record struct ShiftLearningStatus(ShiftLearningStage Stage, bool NextGearSeen, float TargetRpm = 0f)
{
    public static ShiftLearningStatus NotApplicable => new(ShiftLearningStage.NotApplicable, NextGearSeen: false);

    /// <summary>True while the advisor is still collecting data for this gear.</summary>
    public bool IsLearning => Stage is ShiftLearningStage.CurrentGearRatio
        or ShiftLearningStage.NextGearRatio
        or ShiftLearningStage.RevHigher
        or ShiftLearningStage.PowerCurve;

    /// <summary>
    /// What the driver can do to finish learning the upshift from
    /// <paramref name="gear"/>, e.g. "REV TO 7200" or "DRIVE GEAR 4".
    /// Empty when not learning.
    /// </summary>
    public string Hint(int gear) => Stage switch
    {
        ShiftLearningStage.CurrentGearRatio => string.Create(CultureInfo.InvariantCulture, $"DRIVE GEAR {gear}"),
        ShiftLearningStage.NextGearRatio => string.Create(CultureInfo.InvariantCulture, $"DRIVE GEAR {gear + 1}"),
        ShiftLearningStage.RevHigher => string.Create(CultureInfo.InvariantCulture, $"REV TO {TargetRpm:F0}"),
        ShiftLearningStage.PowerCurve => "FULL THROTTLE",
        _ => string.Empty,
    };
}
