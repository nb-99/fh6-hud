using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class GearingTableTests
{
    private const float WheelRadiusM = 0.33f;

    private static void Drive(LearnedCarData car, byte gear, float rpm, float speedMs,
        int samples = GearingTable.MinRatioSamples)
    {
        for (int i = 0; i < samples; i++)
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

    [Fact]
    public void MeasuredGear_IncludesTireSlip_AndScalesTheEstimateOfTheNextGear()
    {
        // In game the no-slip estimate read 154 km/h in 3rd against 148 driven.
        var car = new LearnedCarData();
        Drive(car, gear: 3, rpm: 4000f, speedMs: 20f);
        Drive(car, gear: 4, rpm: 3000f, speedMs: 20f);
        for (int i = 0; i < GearRatioTracker.PoweredSettlePackets + GearRatioTracker.MinSamplesPerGear; i++)
        {
            // 3rd at full throttle near the top: the rear tires slip 4%, so
            // the road is 4% slower than the wheels.
            float wheel = 7000f / 4000f * 20f / WheelRadiusM;
            var bytes = new Fh6PacketBuilder()
                .IsRaceOn(1).EngineMaxRpm(8000f).CurrentEngineRpm(7000f).Gear(3).DrivetrainType(1)
                .Accel(255).SpeedMs(wheel * WheelRadiusM * 0.96f)
                .WheelRotationSpeed(wheel, wheel, wheel, wheel)
                .Build();
            car.GearRatios.AddSample(Fh6Packet.Parse(bytes)!);
        }

        var rows = GearingTable.Compute(car.GearRatios, maxRpm: 8000f, reachedRpm: 7000f);

        Assert.True(rows[2].Measured);
        Assert.Equal(7000f / 4000f * 72f * 0.96f, rows[2].TopSpeedKmh!.Value, 1);
        Assert.False(rows[3].Measured);
        Assert.Equal(7000f / 3000f * 72f * 0.96f, rows[3].TopSpeedKmh!.Value, 1);
    }

    [Fact]
    public void FreshlyEngagedGear_IsNotEstimatedUntilItsRatioSettled()
    {
        // In game the estimate right after an upshift started ~5% low (clutch
        // still slipping) and climbed for a quarter second.
        var car = new LearnedCarData();
        Drive(car, gear: 1, rpm: 4000f, speedMs: 10f);
        Drive(car, gear: 2, rpm: 3000f, speedMs: 10f, samples: GearRatioTracker.MinSamplesPerGear);

        var rows = GearingTable.Compute(car.GearRatios, maxRpm: 8000f, reachedRpm: 7000f);

        Assert.NotNull(rows[0].TopSpeedKmh);
        Assert.Null(rows[1].TopSpeedKmh);
    }

    [Fact]
    public void Wheelspin_IsNotMeasuredAsTopSpeed()
    {
        // In game a launch with wheelspin measured 57 km/h for a 1st gear
        // that tops out at ~134: the road was 58% slower than the wheels.
        var car = new LearnedCarData();
        Drive(car, gear: 1, rpm: 4000f, speedMs: 10f);
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear * 3; i++)
        {
            float wheel = 7000f / 4000f * 10f / WheelRadiusM;
            var bytes = new Fh6PacketBuilder()
                .IsRaceOn(1).EngineMaxRpm(8000f).CurrentEngineRpm(7000f).Gear(1).DrivetrainType(1)
                .Accel(255).SpeedMs(wheel * WheelRadiusM * 0.42f)
                .WheelRotationSpeed(10f / WheelRadiusM, 10f / WheelRadiusM, wheel, wheel)
                .TireSlipRatio(0f, 0f, 3f, 3f)
                .Build();
            car.GearRatios.AddSample(Fh6Packet.Parse(bytes)!);
        }

        var rows = GearingTable.Compute(car.GearRatios, maxRpm: 8000f, reachedRpm: 7000f);

        Assert.False(rows[0].Measured);
        Assert.Equal(7000f / 4000f * 36f, rows[0].TopSpeedKmh!.Value, 1);
    }

    [Fact]
    public void ClutchSlipRightAfterAShift_IsNotMeasured()
    {
        // Upshift into a close gear: the RPM stays above 80% of the max while
        // the clutch still slips, so the engine turns 10% faster than the road.
        var car = new LearnedCarData();
        Drive(car, gear: 3, rpm: 4000f, speedMs: 20f);
        Drive(car, gear: 4, rpm: 3500f, speedMs: 20f);
        Drive(car, gear: 3, rpm: 4000f, speedMs: 20f, samples: 1);
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear * 2; i++) // within the settle window
        {
            float wheel = 7000f / 3500f * 20f / WheelRadiusM;
            var bytes = new Fh6PacketBuilder()
                .IsRaceOn(1).EngineMaxRpm(8000f).CurrentEngineRpm(7700f).Gear(4).DrivetrainType(1)
                .Accel(255).RollingAt(wheel * WheelRadiusM, WheelRadiusM)
                .Build();
            car.GearRatios.AddSample(Fh6Packet.Parse(bytes)!);
        }

        Assert.Null(car.GearRatios.GetPoweredSpeedPerRpm(4));
    }

    [Fact]
    public void LaunchClutchSlip_AfterWaitingInGear_IsNotMeasured()
    {
        // Sitting in 1st before a launch must not use up the settle window:
        // the automatic clutch slips at a high-RPM launch even when the tires grip.
        var car = new LearnedCarData();
        Drive(car, gear: 1, rpm: 4000f, speedMs: 10f);
        for (int i = 0; i < GearRatioTracker.PoweredSettlePackets * 2; i++)
        {
            var waiting = new Fh6PacketBuilder()
                .IsRaceOn(1).EngineMaxRpm(8000f).CurrentEngineRpm(1000f).Gear(1).DrivetrainType(1)
                .RollingAt(0f, WheelRadiusM)
                .Build();
            car.GearRatios.AddSample(Fh6Packet.Parse(waiting)!);
        }

        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear * 2; i++) // within the settle window
        {
            var launch = new Fh6PacketBuilder()
                .IsRaceOn(1).EngineMaxRpm(8000f).CurrentEngineRpm(7000f).Gear(1).DrivetrainType(1)
                .Accel(255).RollingAt(5f, WheelRadiusM)
                .Build();
            car.GearRatios.AddSample(Fh6Packet.Parse(launch)!);
        }

        Assert.Null(car.GearRatios.GetPoweredSpeedPerRpm(1));
    }
}
