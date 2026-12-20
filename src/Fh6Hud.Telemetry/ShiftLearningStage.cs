namespace Fh6Hud.Telemetry;

/// <summary>What the shift advisor still needs before it can advise a gear.</summary>
public enum ShiftLearningStage
{
    /// <summary>No advice is possible: reverse, neutral, or the highest gear FH6 reports.</summary>
    NotApplicable,

    /// <summary>The shift point for this gear is known.</summary>
    Learned,

    /// <summary>The ratio of the current gear is not learned yet.</summary>
    CurrentGearRatio,

    /// <summary>The ratio of the next gear is not learned yet.</summary>
    NextGearRatio,

    /// <summary>Both ratios are known; the power curve does not cover the shift range yet.</summary>
    PowerCurve,
}
