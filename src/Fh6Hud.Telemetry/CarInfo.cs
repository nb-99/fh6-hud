using System.Globalization;

namespace Fh6Hud.Telemetry;

/// <summary>
/// Formats the car class and performance index for the speed panel's gear
/// chip, e.g. "S1 845".
/// </summary>
/// <remarks>
/// The FH6 spec only states that <c>CarClass</c> runs from 0 (D, worst) to 7
/// (X, best). The letters in between follow the Horizon class ladder and are
/// community-sourced `[SRC]`; index 6 ("R") is the least certain and should be
/// checked against a capture.
/// </remarks>
public static class CarInfo
{
    private static readonly string[] ClassLabels = { "D", "C", "B", "A", "S1", "S2", "R", "X" };

    /// <summary>Class letter for a raw <c>CarClass</c> value, or null when outside 0-7.</summary>
    public static string? ClassLabel(int carClass) =>
        carClass >= 0 && carClass < ClassLabels.Length ? ClassLabels[carClass] : null;

    /// <summary>
    /// "S1 845" for a known class and a PI in 100-999; the class alone when the
    /// PI is out of range; an empty string when the class is unknown.
    /// </summary>
    public static string Format(int carClass, int performanceIndex)
    {
        string? label = ClassLabel(carClass);
        if (label is null)
        {
            return string.Empty;
        }

        return performanceIndex is >= 100 and <= 999
            ? $"{label} {performanceIndex.ToString(CultureInfo.InvariantCulture)}"
            : label;
    }
}
