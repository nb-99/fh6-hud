using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class ShiftLearningStatusTests
{
    private const float MaxRpm = 7000f;

    private static float SyntheticPower(float rpm) =>
        rpm <= 5000f
            ? 120_000f + (rpm - 1000f) * 45f
            : 300_000f - (rpm - 5000f) * 30f;

    private static PowerCurveTracker Curve(float fromRpm = 25f, float toRpm = MaxRpm)
    {
        var curve = new PowerCurveTracker();
        curve.Configure(MaxRpm);
        for (float rpm = fromRpm; rpm <= toRpm; rpm += 25f)
        {
            curve.AddSample(rpm, SyntheticPower(rpm));
        }

        return curve;
    }

    private static void Feed(GearRatioTracker tracker, byte gear, float rpm, float speedMs, int count)
    {
        var packet = Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(MaxRpm)
            .CurrentEngineRpm(rpm)
            .SpeedMs(speedMs)
            .Gear(gear)
            .Build())!;
        for (int i = 0; i < count; i++)
        {
            tracker.AddSample(packet);
        }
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
    }

    [Fact]
    public void LearnedGear_ReportsFullProgress()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 30f, GearRatioTracker.MinSamplesPerGear);

        var status = StatusFor(Curve(), ratios, gear: 1);

        Assert.Equal(ShiftLearningStage.Learned, status.Stage);
        Assert.Equal(1f, status.Progress);
        Assert.False(status.IsLearning);
    }

    [Fact]
    public void MissingCurrentRatio_IsFirstStage()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, count: 3);

        var status = StatusFor(new PowerCurveTracker(), ratios, gear: 1);

        Assert.Equal(ShiftLearningStage.CurrentGearRatio, status.Stage);
        Assert.True(status.IsLearning);
        Assert.False(status.NextGearSeen);
        Assert.Equal(0.2f * 0.3f, status.Progress, 3);
    }

    [Fact]
    public void MissingNextRatio_ReportsNextGearStageOnceThatGearWasSeen()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 30f, count: 5);

        var status = StatusFor(new PowerCurveTracker(), ratios, gear: 1);

        Assert.Equal(ShiftLearningStage.NextGearRatio, status.Stage);
        Assert.True(status.NextGearSeen);
        Assert.Equal(0.2f + 0.2f * 0.5f, status.Progress, 3);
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
            .SpeedMs(30f)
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
    public void PowerCurveStage_ProgressFollowsUpperRangeCoverage()
    {
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 30f, GearRatioTracker.MinSamplesPerGear);

        // Samples only from 5000 RPM: the post-shift range (5000 * 2/3) is
        // missing, so there is no shift point yet.
        var partial = StatusFor(Curve(fromRpm: 5000f), ratios, gear: 1);
        var empty = StatusFor(new PowerCurveTracker(), ratios, gear: 1);

        Assert.Equal(ShiftLearningStage.PowerCurve, partial.Stage);
        Assert.Equal(0.4f, empty.Progress, 3);
        Assert.InRange(partial.Progress, empty.Progress + 0.01f, 0.95f);
    }

    [Fact]
    public void CurveEndingBelowRedline_IsStillLearning()
    {
        // BUG-4: sampled only up to 4000 RPM, the scan above it found no
        // crossover because it had no data. That must not count as a
        // redline shift point.
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 30f, GearRatioTracker.MinSamplesPerGear);
        var curve = Curve(toRpm: 4000f);
        var advisor = new ShiftPointAdvisor(curve, ratios);
        advisor.Recalculate(MaxRpm);

        Assert.Null(advisor.GetShiftRpm(1));
        var status = advisor.GetLearningStatus(1);
        Assert.Equal(ShiftLearningStage.PowerCurve, status.Stage);
        Assert.True(status.IsLearning);
    }

    [Fact]
    public void Progress_StaysBelowOneWithoutAShiftPoint()
    {
        // Full curve and full ratios, but the ratios are inconsistent
        // (next gear lower than current), so no shift point is computed.
        var ratios = new GearRatioTracker();
        Feed(ratios, gear: 1, rpm: 6000f, speedMs: 30f, GearRatioTracker.MinSamplesPerGear);
        Feed(ratios, gear: 2, rpm: 6000f, speedMs: 20f, GearRatioTracker.MinSamplesPerGear);

        var status = StatusFor(Curve(), ratios, gear: 1);

        Assert.True(status.IsLearning);
        Assert.Equal(0.95f, status.Progress, 3);
    }
}
