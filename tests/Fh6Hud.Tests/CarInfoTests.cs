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
    [InlineData(4, 845, "S1 845")]
    [InlineData(0, 100, "D 100")]
    [InlineData(7, 999, "X 999")]
    [InlineData(3, 0, "A")]
    [InlineData(9, 845, "")]
    public void Format_CombinesClassAndPi(int carClass, int pi, string expected)
    {
        Assert.Equal(expected, CarInfo.Format(carClass, pi));
    }
}
