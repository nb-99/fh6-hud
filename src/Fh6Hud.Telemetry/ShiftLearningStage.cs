namespace Fh6Hud.Telemetry;

/// <summary>What the shift advisor still needs before it can advise a gear.</summary>
public enum ShiftLearningStage
{
    /// <summary>No advice is possible: reverse, neutral, or the highest gear FH6 reports.</summary>
    NotApplicable,

    /// <summary>The shift point for this gear is known.</summary>
    Learned,

    /// <summary>The ratio of the current gear is not learned yet (takes a moment of driving in it).</summary>
    CurrentGearRatio,

    /// <summary>The ratio of the next gear is not learned yet: drive it.</summary>
    NextGearRatio,

    /// <summary>
    /// No crossover in the sampled power curve, and the curve does not reach
    /// the top of the rev range yet: rev to <see cref="ShiftLearningStatus.TargetRpm"/>
    /// once at full throttle, in any gear.
    /// </summary>
    RevHigher,

    /// <summary>The power curve lacks full-throttle data the shift point needs (e.g. the post-shift range).</summary>
    PowerCurve,
}
