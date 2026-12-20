using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class CarInfoTests
{
    [Theory]
    [InlineData(0, "D")]
    [InlineData(1, "C")]
    [InlineData(2, "B")]
    [InlineData(3, "A")]
    [InlineData(4, "S1")]
    [InlineData(5, "S2")]
    [InlineData(6, "R")]
    [InlineData(7, "X")]
    public void ClassLabel_MapsSpecRange(int carClass, string expected)
    {
        Assert.Equal(expected, CarInfo.ClassLabel(carClass));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public void ClassLabel_IsNullOutsideSpecRange(int carClass)
    {
        Assert.Null(CarInfo.ClassLabel(carClass));
    }

    [Theory]
    [InlineData(0, "FWD")]
    [InlineData(1, "RWD")]
    [InlineData(2, "AWD")]
    public void DrivetrainLabel_MapsSpecValues(int drivetrain, string expected)
    {
        Assert.Equal(expected, CarInfo.DrivetrainLabel(drivetrain));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void DrivetrainLabel_IsNullForUnknownValues(int drivetrain)
    {
        Assert.Null(CarInfo.DrivetrainLabel(drivetrain));
    }

    [Theory]
    [InlineData(4, 845, 2, 8, "S1 845 · AWD · 8 CYL")]
    [InlineData(0, 100, 0, 4, "D 100 · FWD · 4 CYL")]
    [InlineData(7, 999, 1, 12, "X 999 · RWD · 12 CYL")]
    [InlineData(3, 0, 1, 6, "A · RWD · 6 CYL")]
    [InlineData(9, 845, 2, 8, "AWD · 8 CYL")]
    [InlineData(4, 845, 9, 0, "S1 845")]
    [InlineData(-1, 0, -1, 0, "")]
    public void Format_JoinsKnownParts(int carClass, int pi, int drivetrain, int cylinders, string expected)
    {
        Assert.Equal(expected, CarInfo.Format(carClass, pi, drivetrain, cylinders));
    }
}
