using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class LearnedCarDataTests
{
    private const float MaxRpm = 7000f;

    /// <summary>Same synthetic curve as ShiftPointAdvisorTests: peak at 5000 RPM, shift 1→2 at 6250 RPM.</summary>
    private static float SyntheticPower(float rpm) =>
        rpm <= 5000f
            ? 120_000f + (rpm - 1000f) * 45f
            : 300_000f - (rpm - 5000f) * 30f;

    private static LearnedCarData Learned()
    {
        var data = new LearnedCarData();
        Teach(data);
        return data;
    }

    /// <summary>Feeds a full power curve and gear 1/2 ratios, then recalculates the shift points.</summary>
    private static void Teach(LearnedCarData data)
    {
        data.PowerCurve.Configure(MaxRpm);
        for (float rpm = 25f; rpm <= MaxRpm; rpm += 25f)
        {
            data.PowerCurve.AddSample(rpm, SyntheticPower(rpm));
        }

        Feed(data.GearRatios, gear: 1, rpm: 6000f, speedMs: 20f);
        Feed(data.GearRatios, gear: 2, rpm: 6000f, speedMs: 30f);
        data.ShiftAdvisor.Recalculate(MaxRpm);
    }

    private static void Feed(GearRatioTracker tracker, byte gear, float rpm, float speedMs)
    {
        var bytes = new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(MaxRpm)
            .CurrentEngineRpm(rpm)
            .RollingAt(speedMs)
            .Gear(gear)
            .Build();
        var packet = Fh6Packet.Parse(bytes)!;
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear; i++)
        {
            tracker.AddSample(packet);
        }
    }

    [Fact]
    public void ResetPowerCurve_ClearsCurveAndShiftAdvice_KeepsGearRatios()
    {
        var data = Learned();
        Assert.True(data.ShiftAdvisor.ShouldUpshift(1, 6500f));

        data.ResetPowerCurve();

        Assert.Equal(0, data.PowerCurve.BucketCount);
        Assert.Equal(0f, data.PowerCurve.MaxPowerW);
        Assert.NotNull(data.GearRatios.GetRatio(1));
        Assert.NotNull(data.GearRatios.GetRatio(2));
        Assert.Null(data.ShiftAdvisor.GetShiftRpm(1));
        Assert.False(data.ShiftAdvisor.ShouldUpshift(1, 6500f));
    }

    [Fact]
    public void ResetAll_ClearsCurveRatiosAndShiftAdvice()
    {
        var data = Learned();
        Assert.NotNull(data.ShiftAdvisor.GetShiftRpm(1));

        data.ResetAll();

        Assert.Equal(0, data.PowerCurve.BucketCount);
        Assert.Null(data.GearRatios.GetRatio(1));
        Assert.Null(data.GearRatios.GetRatio(2));
        Assert.Null(data.ShiftAdvisor.GetShiftRpm(1));
        Assert.Null(data.ShiftAdvisor.GetDownshiftRpm(2));
    }

    [Fact]
    public void AfterReset_RelearnedDataProducesShiftAdviceAgain()
    {
        var data = Learned();
        float? before = data.ShiftAdvisor.GetShiftRpm(1);

        data.ResetAll();
        Teach(data);

        Assert.NotNull(before);
        Assert.Equal(before, data.ShiftAdvisor.GetShiftRpm(1));
    }
}
