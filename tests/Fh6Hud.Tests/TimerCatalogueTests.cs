using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class TimerCatalogueTests
{
    [Theory]
    [InlineData("0-100", typeof(SpeedIntervalTimer), "0-100")]
    [InlineData("80-120", typeof(SpeedIntervalTimer), "80-120")]
    [InlineData("0-60 MPH", typeof(SpeedIntervalTimer), "0-60 MPH")]
    [InlineData("100-0", typeof(BrakingTimer), "100-0")]
    [InlineData("Quarter-Mile", typeof(DistanceTimer), "1/4 MILE")]
    public void Create_KnownNames(string name, Type type, string label)
    {
        var timer = TimerCatalogue.Create(name);

        Assert.IsType(type, timer);
        Assert.Equal(label, timer.Label);
    }

    [Theory]
    [InlineData("")]
    [InlineData("100")]
    [InlineData("100-100")]
    [InlineData("0-fast")]
    [InlineData(null)]
    public void Create_InvalidNames_ReturnsNull(string? name) => Assert.Null(TimerCatalogue.Create(name));

    [Fact]
    public void MphTimer_StopsAtTheMphTarget()
    {
        var timer = TimerCatalogue.Create("0-60mph")!;
        timer.Update(Packet(0, 0f));
        timer.Update(Packet(100, 10f));
        for (uint ms = 1000; ms <= 3000; ms += 1000)
        {
            timer.Update(Packet(ms, 32f * ms / 1000f));
        }

        Assert.Equal(IntervalTimer.State.Running, timer.CurrentState);

        timer.Update(Packet(3100, 97f));
        Assert.Equal(IntervalTimer.State.Done, timer.CurrentState);
        Assert.Equal(3.0, timer.Elapsed.TotalSeconds, 3);
    }

    [Fact]
    public void Braking_MeasuresTimeAndDistance_AndKeepsTheResultWhileDrivingOff()
    {
        var timer = TimerCatalogue.Create("100-0")!;
        uint end = Brake(timer, fromKmh: 108f, stepMs: 20);

        // 36 km/h per second from 100 km/h: 2.78 s and v²/2a = 38.6 m.
        Assert.Equal(IntervalTimer.State.Done, timer.CurrentState);
        Assert.InRange(timer.Elapsed.TotalSeconds, 2.70, 2.80);
        Assert.InRange(timer.DistanceM, 37.5f, 39f);
        Assert.Equal(timer.DistanceM, timer.BestDistanceM);

        timer.Update(Packet(end + 500, 50f));
        Assert.Equal(IntervalTimer.State.Done, timer.CurrentState);
    }

    [Fact]
    public void Braking_NeedsTheBrake_AndIsDroppedOnRelease()
    {
        var timer = TimerCatalogue.Create("100-0")!;
        timer.Update(Packet(0, 101f));
        timer.Update(Packet(20, 99f));
        Assert.Equal(IntervalTimer.State.Waiting, timer.CurrentState);

        timer.Update(Packet(40, 101f, brake: 255));
        timer.Update(Packet(60, 99f, brake: 255));
        Assert.Equal(IntervalTimer.State.Running, timer.CurrentState);

        timer.Update(Packet(80, 95f));
        Assert.Equal(IntervalTimer.State.Waiting, timer.CurrentState);
        Assert.False(timer.HasBest);
    }

    [Fact]
    public void Braking_DoesNotStartAcrossALoadingScreen()
    {
        // Seen in game: a race ended at speed, and the car stood still after
        // the loading screen. That counted as 100-0 in 0.05 s.
        var timer = TimerCatalogue.Create("100-0")!;
        timer.Update(Packet(0, 180f, brake: 255));
        timer.Update(Packet(21_000, 20f, brake: 255));
        timer.Update(Packet(21_047, 0f, brake: 255));

        Assert.False(timer.HasBest);
    }

    [Fact]
    public void QuarterMile_StopsAfter402Meters_AndReArmsAtStandstill()
    {
        var timer = TimerCatalogue.Create("quarter-mile")!;
        timer.Update(Packet(0, 0f));
        for (uint ms = 20; timer.CurrentState != IntervalTimer.State.Done && ms < 60_000; ms += 20)
        {
            timer.Update(Packet(ms, 36f * ms / 1000f)); // 10 m/s²
        }

        // sqrt(2 * 402.3 / 10) = 8.97 s from standstill, clock from 3 km/h.
        Assert.InRange(timer.Elapsed.TotalSeconds, 8.85, 8.95);
        Assert.True(timer.HasBest);

        timer.Update(Packet(20_000, 0f));
        Assert.Equal(IntervalTimer.State.Waiting, timer.CurrentState);
    }

    [Fact]
    public void QuarterMile_NeedsAStandingStart_AndUnbrokenTelemetry()
    {
        var timer = TimerCatalogue.Create("quarter-mile")!;
        timer.Update(Packet(0, 50f));
        timer.Update(Packet(20, 60f));
        Assert.Equal(IntervalTimer.State.Waiting, timer.CurrentState);

        timer.Update(Packet(1000, 0f));
        timer.Update(Packet(1020, 5f));
        Assert.Equal(IntervalTimer.State.Running, timer.CurrentState);

        timer.Update(Packet(9000, 100f));
        Assert.Equal(IntervalTimer.State.Waiting, timer.CurrentState);
    }

    private static uint Brake(IntervalTimer timer, float fromKmh, uint stepMs)
    {
        uint ms = 0;
        for (float speed = fromKmh; speed > 0f; speed -= 36f * stepMs / 1000f)
        {
            timer.Update(Packet(ms, speed, brake: 255));
            ms += stepMs;
        }

        timer.Update(Packet(ms, 0f, brake: 255));
        return ms;
    }

    private static Fh6Packet Packet(uint ms, float speedKmh, byte brake = 0) =>
        Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .TimestampMs(ms)
            .SpeedMs(speedKmh / 3.6f)
            .Brake(brake)
            .Build())!;
}
