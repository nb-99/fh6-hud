using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class GearingTableTests
{
    private const float WheelRadiusM = 0.33f;

    private static void Drive(LearnedCarData car, byte gear, float rpm, float speedMs)
    {
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear; i++)
        {
            var bytes = new Fh6PacketBuilder()
                .IsRaceOn(1).EngineMaxRpm(8000f).CurrentEngineRpm(rpm).Gear(gear).DrivetrainType(1)
                .RollingAt(speedMs, WheelRadiusM)
                .Build();
            car.GearRatios.AddSample(Fh6Packet.Parse(bytes)!);
        }
    }

    [Fact]
    public void TopSpeedPerGear_FromLearnedRatios_AtTheReachedRpm()
    {
        var car = new LearnedCarData();
        Drive(car, gear: 1, rpm: 4000f, speedMs: 10f);  // 8000 RPM = 20 m/s = 72 km/h
        Drive(car, gear: 2, rpm: 3000f, speedMs: 10f);  // 8000 RPM = 96 km/h

        // FH6's limiter cuts in below EngineMaxRpm: the top speed per gear is
        // taken at the RPM actually reached (in game: 168 shown vs 148 driven).
        var rows = GearingTable.Compute(car.GearRatios, maxRpm: 8000f, reachedRpm: 7000f);

        Assert.Equal(2, rows.Count);
        Assert.Equal(63f, rows[0].TopSpeedKmh!.Value, 1);
        Assert.Equal(84f, rows[1].TopSpeedKmh!.Value, 1);
    }

    [Fact]
    public void UnlearnedGear_HasNoValues()
    {
        var car = new LearnedCarData();
        Drive(car, gear: 1, rpm: 4000f, speedMs: 10f);
        var shiftedInto3 = new Fh6PacketBuilder().IsRaceOn(1).Gear(3).Build();
        car.GearRatios.AddSample(Fh6Packet.Parse(shiftedInto3)!);

        var rows = GearingTable.Compute(car.GearRatios, maxRpm: 8000f, reachedRpm: 0f);

        Assert.Equal(3, rows.Count);
        Assert.Null(rows[0].TopSpeedKmh); // no full-throttle RPM reached yet
        Assert.Null(rows[1].TopSpeedKmh);

        rows = GearingTable.Compute(car.GearRatios, maxRpm: 8000f, reachedRpm: 7000f);
        Assert.NotNull(rows[0].TopSpeedKmh);
        Assert.Null(rows[1].TopSpeedKmh); // gear 2 never driven
    }
}
