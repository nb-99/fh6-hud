using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class GearRatioTrackerTests
{
    private const float WheelRadiusM = 0.33f;

    /// <summary>Packet where the driven wheels turn at <paramref name="wheelRadPerSec"/>
    /// (defaults to rolling without slip at <paramref name="speedMs"/>).</summary>
    private static Fh6Packet Packet(
        byte gear,
        float rpm,
        float speedMs,
        byte clutch = 0,
        int drivetrain = 1,
        float? wheelRadPerSec = null,
        float? frontWheelRadPerSec = null)
    {
        float rear = wheelRadPerSec ?? speedMs / WheelRadiusM;
        float front = frontWheelRadPerSec ?? rear;
        var bytes = new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(7000f)
            .CurrentEngineRpm(rpm)
            .SpeedMs(speedMs)
            .WheelRotationSpeed(front, front, rear, rear)
            .Gear(gear)
            .Clutch(clutch)
            .DrivetrainType(drivetrain)
            .Build();
        return Fh6Packet.Parse(bytes)!;
    }

    private static void Feed(GearRatioTracker tracker, byte gear, float rpm, float speedMs, int count)
    {
        for (int i = 0; i < count; i++)
        {
            tracker.AddSample(Packet(gear, rpm, speedMs));
        }
    }

    [Fact]
    public void LearnsRatioAsRpmPerWheelSpeed()
    {
        var tracker = new GearRatioTracker();
        Feed(tracker, gear: 1, rpm: 6000f, speedMs: 20f, count: GearRatioTracker.MinSamplesPerGear);

        Assert.Equal(6000f / (20f / WheelRadiusM), tracker.GetRatio(1)!.Value, 3);
        Assert.Equal(GearRatioTracker.MinSamplesPerGear, tracker.GetSampleCount(1));
    }

    [Fact]
    public void ReturnsNull_UntilMinimumSamplesReached()
    {
        var tracker = new GearRatioTracker();
        Feed(tracker, gear: 1, rpm: 6000f, speedMs: 20f, count: GearRatioTracker.MinSamplesPerGear - 1);

        Assert.Null(tracker.GetRatio(1));
    }

    [Theory]
    [InlineData((byte)0)]  // reverse
    [InlineData((byte)11)] // neutral
    [InlineData((byte)20)] // invalid/non-forward
    public void IgnoresNonForwardGears(byte gear)
    {
        var tracker = new GearRatioTracker();
        Assert.False(tracker.AddSample(Packet(gear, rpm: 6000f, speedMs: 20f)));
        Assert.Equal(0, tracker.GetSampleCount(gear));
    }

    [Fact]
    public void IgnoresClutchPedal()
    {
        var tracker = new GearRatioTracker();
        Assert.False(tracker.AddSample(Packet(gear: 1, rpm: 6000f, speedMs: 20f, clutch: 200)));
        Assert.Equal(0, tracker.GetSampleCount(1));
    }

    [Fact]
    public void IgnoresNearStandstill()
    {
        var tracker = new GearRatioTracker();
        Assert.False(tracker.AddSample(Packet(gear: 1, rpm: 3000f, speedMs: 0.5f)));
        Assert.Equal(0, tracker.GetSampleCount(1));
    }

    [Fact]
    public void IgnoresStillDrivenWheels()
    {
        // Moving, but the driven wheels barely turn (locked under braking).
        var tracker = new GearRatioTracker();
        Assert.False(tracker.AddSample(Packet(gear: 1, rpm: 1000f, speedMs: 10f, wheelRadPerSec: 1f)));
    }

    [Fact]
    public void Wheelspin_DoesNotBendTheRatio()
    {
        // Rear wheels spin 50% faster than the road: engine and wheels still
        // turn in the gear's ratio, so the ratio matches the no-slip one.
        var clean = new GearRatioTracker();
        var spinning = new GearRatioTracker();
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear; i++)
        {
            clean.AddSample(Packet(gear: 1, rpm: 4000f, speedMs: 10f));
            float wheel = 10f / WheelRadiusM * 1.5f;
            spinning.AddSample(Packet(gear: 1, rpm: 4000f * 1.5f, speedMs: 10f, wheelRadPerSec: wheel));
        }

        Assert.Equal(clean.GetRatio(1)!.Value, spinning.GetRatio(1)!.Value, 3);
    }

    [Theory]
    [InlineData(0)] // FWD: front wheels
    [InlineData(1)] // RWD: rear wheels
    [InlineData(2)] // AWD: all four
    public void UsesTheDrivenWheels(int drivetrain)
    {
        // Front wheels at 60 rad/s, rear at 40 rad/s.
        var tracker = new GearRatioTracker();
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear; i++)
        {
            tracker.AddSample(Packet(gear: 1, rpm: 6000f, speedMs: 15f, drivetrain: drivetrain, wheelRadPerSec: 40f, frontWheelRadPerSec: 60f));
        }

        float expectedWheel = drivetrain switch { 0 => 60f, 1 => 40f, _ => 50f };
        Assert.Equal(6000f / expectedWheel, tracker.GetRatio(1)!.Value, 3);
    }

    [Fact]
    public void LaunchClutchSlip_IsOutvoted()
    {
        // First-gear launch at 60 Hz with the clutch pedal released: for the
        // first 0.5 s the clutch still slips and holds the engine at 3500 RPM,
        // then it locks and the engine follows the wheels up to 6600 RPM.
        const float trueRatio = 300f * WheelRadiusM; // 300 rpm per m/s on a 0.33 m wheel
        var tracker = new GearRatioTracker();
        float speed = 2f;
        for (int frame = 0; speed < 22f; frame++)
        {
            float rpm = trueRatio * (speed / WheelRadiusM);
            if (frame < 30)
            {
                rpm = Math.Max(rpm, 3500f);
            }

            tracker.AddSample(Packet(gear: 1, rpm: rpm, speedMs: speed));
            speed += 0.1f;
        }

        Assert.Equal(trueRatio, tracker.GetRatio(1)!.Value, 1);
    }

    [Fact]
    public void SampleCount_Saturates_AndRatioFollowsAGearingChange()
    {
        var tracker = new GearRatioTracker();
        Feed(tracker, gear: 1, rpm: 6000f, speedMs: 20f, count: GearRatioTracker.MaxSamplesPerGear);
        Assert.Equal(GearRatioTracker.MaxSamplesPerGear, tracker.GetSampleCount(1));

        // Ratio change (e.g. final-drive tuning): once most of the window holds
        // new readings, the median is the new ratio.
        Feed(tracker, gear: 1, rpm: 7000f, speedMs: 20f, count: (GearRatioTracker.MaxSamplesPerGear / 2) + 1);
        Assert.Equal(GearRatioTracker.MaxSamplesPerGear, tracker.GetSampleCount(1));
        Assert.Equal(7000f / (20f / WheelRadiusM), tracker.GetRatio(1)!.Value, 3);
    }

    [Fact]
    public void Reset_ClearsRatios()
    {
        var tracker = new GearRatioTracker();
        Feed(tracker, gear: 1, rpm: 6000f, speedMs: 20f, count: GearRatioTracker.MinSamplesPerGear);
        Assert.NotNull(tracker.GetRatio(1));

        tracker.Reset();
        Assert.Null(tracker.GetRatio(1));
        Assert.Equal(0, tracker.GetSampleCount(1));
    }

    [Fact]
    public void LearnsDrivenWheelRadius_IgnoringWheelspin()
    {
        var tracker = new GearRatioTracker();
        Feed(tracker, gear: 2, rpm: 5000f, speedMs: 20f, count: GearRatioTracker.MinSamplesPerGear);

        // Rear wheels spinning (RWD): road speed per wheel speed is no radius.
        for (int i = 0; i < GearRatioTracker.MinSamplesPerGear * 2; i++)
        {
            var spinning = new Fh6PacketBuilder()
                .IsRaceOn(1).CurrentEngineRpm(6000f).Gear(2).DrivetrainType(1)
                .SpeedMs(15f).WheelRotationSpeed(15f / WheelRadiusM, 15f / WheelRadiusM, 80f, 80f)
                .TireSlipRatio(0f, 0f, 1.5f, 1.5f)
                .Build();
            tracker.AddSample(Fh6Packet.Parse(spinning)!);
        }

        Assert.Equal(WheelRadiusM, tracker.DrivenWheelRadiusM!.Value, 4);

        tracker.Reset();
        Assert.Null(tracker.DrivenWheelRadiusM);
    }
}
