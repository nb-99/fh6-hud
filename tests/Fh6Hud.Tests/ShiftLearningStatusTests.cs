using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class ShiftLearningStatusTests
{
    private const float MaxRpm = 7000f;

    private static float SyntheticPower(float rpm) =>
        rpm <= 5000f
            ? 120_000f + (rpm - 1000f) * 45f
            : 300_000f - (rpm - 5000f) * 30f;

    private static PowerCurveTracker Curve(float fromRpm = 25f, float toRpm = MaxRpm, Func<float, float>? power = null)
    {
        var curve = new PowerCurveTracker();
        curve.Configure(MaxRpm);
        for (float rpm = fromRpm; rpm <= toRpm; rpm += 25f)
        {
            curve.AddSample(rpm, (power ?? SyntheticPower)(rpm));
        }

        return curve;
    }

    private static void Feed(GearRatioTracker tracker, byte gear, float rpm, float speedMs, int count)
    {
        var packet = Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(MaxRpm)
            .CurrentEngineRpm(rpm)
            .RollingAt(speedMs)
            .Gear(gear)
            .Build())!;
        for (int i = 0; i < count; i++)
        {
            tracker.AddSample(packet);
        }
    }

    /// <summary>Gear 1 = 300, gear 2 = 200 rpm per m/s (step-down 2/3).</summary>
    private static GearRatioTracker Gears1And2()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 30f, GearRatioTracker.MinSamplesPerGear);
        return ratios;
    }

    private static ShiftLearningStatus StatusFor(PowerCurveTracker curve, GearRatioTracker ratios, int gear)
    {
        var advisor = new ShiftPointAdvisor(curve, ratios);
        advisor.Recalculate(MaxRpm);
        return advisor.GetLearningStatus(gear);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(11)]
    public void NonAdvisableGears_AreNotApplicable(int gear)
    {
        var status = StatusFor(Curve(), new GearRatioTracker(), gear);

        Assert.Equal(ShiftLearningStage.NotApplicable, status.Stage);
        Assert.False(status.IsLearning);
        Assert.Equal(string.Empty, status.Hint(gear));
    }

    [Fact]
    public void LearnedGear_IsNotLearning()
    {
        var status = StatusFor(Curve(), Gears1And2(), gear: 1);

        Assert.Equal(ShiftLearningStage.Learned, status.Stage);
        Assert.False(status.IsLearning);
    }

    [Fact]
    public void MissingCurrentRatio_AsksToDriveThatGear()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, count: 3);

        var status = StatusFor(new PowerCurveTracker(), ratios, gear: 1);

        Assert.Equal(ShiftLearningStage.CurrentGearRatio, status.Stage);
        Assert.True(status.IsLearning);
        Assert.False(status.NextGearSeen);
        Assert.Equal("DRIVE GEAR 1", status.Hint(1));
    }

    [Fact]
    public void MissingNextRatio_AsksToDriveTheNextGear()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 30f, count: 5);

        var status = StatusFor(Curve(), ratios, gear: 1);

        Assert.Equal(ShiftLearningStage.NextGearRatio, status.Stage);
        Assert.True(status.NextGearSeen);
        Assert.Equal("DRIVE GEAR 2", status.Hint(1));
    }

    [Fact]
    public void NextGearNeverSeen_MayBeTopGear()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 6, rpm: 6000f, speedMs: 60f, GearRatioTracker.MinSamplesPerGear);

        var status = StatusFor(Curve(), ratios, gear: 6);

        Assert.True(status.IsLearning);
        Assert.False(status.NextGearSeen);
    }

    [Fact]
    public void NextGearSeen_CountsPacketsThatWereNotLearned()
    {
        // A packet with the clutch pressed is rejected for learning, but it
        // still proves the gear exists.
        var ratios = new GearRatioTracker();
        var clutched = Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .CurrentEngineRpm(4000f)
            .RollingAt(30f)
            .Clutch(255)
            .Gear(3)
            .Build())!;

        Assert.False(ratios.AddSample(clutched));
        Assert.Equal(3, ratios.HighestGearSeen);
        Assert.Equal(0, ratios.GetSampleCount(3));

        ratios.Reset();
        Assert.Equal(0, ratios.HighestGearSeen);
    }

    [Fact]
    public void CurveEndingBelowRedline_AsksToRevToTheTarget()
    {
        // BUG-4: sampled only up to 4000 RPM, the scan found no crossover
        // because it had no data. That is not a redline shift point: the
        // driver has to rev to 90% of 7000 once.
        var status = StatusFor(Curve(toRpm: 4000f), Gears1And2(), gear: 1);

        Assert.Equal(ShiftLearningStage.RevHigher, status.Stage);
        Assert.True(status.IsLearning);
        Assert.Equal(6300f, status.TargetRpm);
        Assert.Equal("REV TO 6300", status.Hint(1));
    }

    [Fact]
    public void RevvingToTheTarget_LearnsTheGear()
    {
        // Power rising to redline: no crossover anywhere, so the shift point
        // is the redline once the curve reaches the target RPM.
        static float Rising(float rpm) => 50_000f + rpm * 40f;

        var below = StatusFor(Curve(toRpm: 6200f, power: Rising), Gears1And2(), gear: 1);
        var reached = StatusFor(Curve(toRpm: 6300f, power: Rising), Gears1And2(), gear: 1);

        Assert.Equal(ShiftLearningStage.RevHigher, below.Stage);
        Assert.Equal(ShiftLearningStage.Learned, reached.Stage);
    }

    [Theory]
    [InlineData(7000f, 6300f)]
    [InlineData(8000f, 7200f)]
    [InlineData(8150f, 7400f)]
    public void RevTarget_Is90PercentRoundedUpToTheBucket(float maxRpm, float expected)
    {
        Assert.Equal(expected, ShiftPointAdvisor.RevTargetRpm(maxRpm));
    }

    [Fact]
    public void UnsampledPostShiftRange_AsksForFullThrottle()
    {
        // Samples only from 5500 RPM: at the crossover (~6250) the post-shift
        // RPM (~4170) is unsampled and the current gear already makes less
        // than the lowest sampled power, so more full-throttle data is needed.
        var status = StatusFor(Curve(fromRpm: 5500f), Gears1And2(), gear: 1);

        Assert.Equal(ShiftLearningStage.PowerCurve, status.Stage);
        Assert.Equal("FULL THROTTLE", status.Hint(1));
    }

    [Fact]
    public void InconsistentRatios_StayLearning()
    {
        // Next gear lower than the current one (e.g. mid-relearn after a
        // tune): no shift point, and no false "learned".
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 30f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);

        var status = StatusFor(Curve(), ratios, gear: 1);

        Assert.True(status.IsLearning);
        Assert.Equal(ShiftLearningStage.PowerCurve, status.Stage);
    }
}
