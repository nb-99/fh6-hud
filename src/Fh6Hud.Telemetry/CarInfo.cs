using System.Globalization;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Formats the general car info line for the status panel, e.g.
/// "S1 845 · AWD · 8 CYL".
/// </summary>
/// <remarks>
/// The FH6 spec only states that <c>CarClass</c> runs from 0 (D, worst) to 7
/// (X, best). The letters in between follow the Horizon class ladder and are
/// community-sourced `[SRC]`; index 6 ("R") is the least certain and should be
/// checked against a capture. <c>DrivetrainType</c> is 0 = FWD, 1 = RWD,
/// 2 = AWD per the spec.
/// </remarks>
public static class CarInfo
{
    private const string Separator = " · ";

    private static readonly string[] ClassLabels = { "D", "C", "B", "A", "S1", "S2", "R", "X" };

    private static readonly string[] DrivetrainLabels = { "FWD", "RWD", "AWD" };

    /// <summary>Class letter for a raw <c>CarClass</c> value, or null when outside 0-7.</summary>
    public static string? ClassLabel(int carClass) =>
        carClass >= 0 && carClass < ClassLabels.Length ? ClassLabels[carClass] : null;

    /// <summary>"FWD", "RWD" or "AWD" for a raw <c>DrivetrainType</c>, or null when unknown.</summary>
    public static string? DrivetrainLabel(int drivetrainType) =>
        drivetrainType >= 0 && drivetrainType < DrivetrainLabels.Length ? DrivetrainLabels[drivetrainType] : null;

    /// <summary>
    /// Joins the known parts: class with PI ("S1 845", or the class alone when
    /// the PI is outside 100-999), drivetrain, and cylinder count ("8 CYL").
    /// Unknown parts (and 0 cylinders) are left out; an empty string when
    /// nothing is known.
    /// </summary>
    public static string Format(int carClass, int performanceIndex, int drivetrainType, int numCylinders)
    {
        var parts = new List<string>(3);

        if (ClassLabel(carClass) is { } label)
        {
            parts.Add(performanceIndex is >= 100 and <= 999
                ? $"{label} {performanceIndex.ToString(CultureInfo.InvariantCulture)}"
                : label);
        }

        if (DrivetrainLabel(drivetrainType) is { } drivetrain)
        {
            parts.Add(drivetrain);
        }

        if (numCylinders is > 0 and <= 16)
        {
            parts.Add($"{numCylinders.ToString(CultureInfo.InvariantCulture)} CYL");
        }

        return string.Join(Separator, parts);
    }
}
