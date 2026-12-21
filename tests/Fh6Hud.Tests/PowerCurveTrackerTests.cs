using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class PowerCurveTrackerTests
{
    [Fact]
    public void TracksPerBucketMedian_AndMaxPower()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);

        tracker.AddSample(2000f, 100_000f);
        tracker.AddSample(2000f, 120_000f);
        tracker.AddSample(2000f, 90_000f);
        tracker.AddSample(5000f, 300_000f);

        Assert.Equal(100_000f, tracker.Buckets[20]); // median of 100, 120, 90
        Assert.Equal(300_000f, tracker.Buckets[50]);
        Assert.Equal(300_000f, tracker.MaxPowerW);
    }

    [Fact]
    public void MaxPower_IgnoresAOneOffSpike()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        for (int i = 0; i < 4; i++)
        {
            tracker.AddSample(3000f, 300_000f);
        }

        tracker.AddSample(3000f, 900_000f); // grip spike

        Assert.Equal(300_000f, tracker.Buckets[30]);
        Assert.Equal(300_000f, tracker.MaxPowerW);
    }

    [Fact]
    public void MaxPowerRpm_IsBucketMidpoint_OfMaxBucket()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);

        tracker.AddSample(2000f, 100_000f);
        Assert.Equal(2050f, tracker.MaxPowerRpm);

        tracker.AddSample(5000f, 300_000f);
        Assert.Equal(5050f, tracker.MaxPowerRpm);

        // A later lower sample must not move the max-power RPM.
        tracker.AddSample(6000f, 200_000f);
        Assert.Equal(5050f, tracker.MaxPowerRpm);

        // Reset and reconfigure must forget the RPM again.
        tracker.Reset();
        tracker.Configure(7000f);
        Assert.Equal(0f, tracker.MaxPowerRpm);
    }

    [Fact]
    public void MaxPowerRpm_DoesNotExceedConfiguredRedline()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);

        tracker.AddSample(7000f, 300_000f);
        Assert.Equal(7000f, tracker.MaxPowerRpm);

        tracker.AddSample(7500f, 350_000f);
        Assert.Equal(7000f, tracker.MaxPowerRpm);
    }

    [Fact]
    public void MaxRpmChange_ResetsCurve()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        tracker.AddSample(3000f, 200_000f);
        Assert.Equal(200_000f, tracker.MaxPowerW);

        tracker.Configure(9000f);
        Assert.Equal(0f, tracker.MaxPowerW);
        Assert.Equal(91, tracker.BucketCount);
    }

    [Fact]
    public void Reset_ClearsCurve_EvenWhenMaxRpmUnchanged()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        tracker.AddSample(3000f, 200_000f);
        Assert.Equal(200_000f, tracker.MaxPowerW);

        tracker.Reset();
        Assert.Equal(0f, tracker.MaxPowerW);
        Assert.Equal(0, tracker.BucketCount);

        // Reconfiguring with the same max RPM must reinitialize buckets —
        // without Reset, Configure would early-return and keep old data.
        tracker.Configure(7000f);
        Assert.Equal(71, tracker.BucketCount);
        Assert.Equal(0f, tracker.MaxPowerW);
    }

    [Fact]
    public void IgnoreSamplesBeforeConfigure()
    {
        var tracker = new PowerCurveTracker();
        Assert.False(tracker.AddSample(3000f, 200_000f));
        Assert.Equal(0f, tracker.MaxPowerW);
    }

    private static Fh6Packet Sample(float rpm, float powerW, uint timestampMs, byte accel = 255, byte gear = 3) =>
        Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(7000f)
            .CurrentEngineRpm(rpm)
            .PowerWatts(powerW)
            .TimestampMs(timestampMs)
            .Accel(accel)
            .Gear(gear)
            .Build())!;

    /// <summary>Full throttle at a steady RPM and power, sampled every 16 ms from <paramref name="fromMs"/>.</summary>
    private static void Drive(PowerCurveTracker tracker, float rpm, float powerW, uint fromMs, uint toMs)
    {
        for (uint t = fromMs; t <= toMs; t += 16)
        {
            tracker.Observe(Sample(rpm, powerW, t));
        }
    }

    [Fact]
    public void Observe_UpdatesTheCurveWhileDriving_WithoutAnyRelease()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        int version = tracker.Version;

        // First second at full throttle: boost is still building, nothing recorded yet.
        Drive(tracker, 3000f, 200_000f, fromMs: 0, toMs: 500);
        Assert.Equal(0f, tracker.Buckets[30]);
        Assert.Equal(version, tracker.Version);

        Drive(tracker, 3000f, 200_000f, fromMs: 1000, toMs: 1000);
        Assert.Equal(200_000f, tracker.Buckets[30]);
        Assert.Equal(200_000f, tracker.MaxPowerW);
    }

    [Fact]
    public void BoostBuildingAfterALongRelease_IsNotRecorded()
    {
        // Good full-range run, then a long lift and throttle reapplied at
        // 5000 RPM. The first second after reapplying must not overwrite the curve.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 5000f, 400_000f, fromMs: 0, toMs: 2000);
        Assert.Equal(400_000f, tracker.Buckets[50]);

        tracker.Observe(Sample(5000f, 0f, 3000, accel: 0));  // released
        Drive(tracker, 5000f, 150_000f, fromMs: 5000, toMs: 5800);

        Assert.Equal(400_000f, tracker.Buckets[50]);
    }

    /// <summary>Long lift, then a settled full-throttle pass at a steady RPM and power.</summary>
    private static uint DrivePass(PowerCurveTracker tracker, float rpm, float powerW, uint fromMs)
    {
        tracker.Observe(Sample(rpm, 0f, fromMs, accel: 0));
        uint start = fromMs + 1000;
        Drive(tracker, rpm, powerW, fromMs: start, toMs: start + 1500);
        return start + 1500 + 16;
    }

    [Fact]
    public void ARealChange_TakesOverAfterThreePasses()
    {
        // A detune: two passes are not enough to outvote the old value, the
        // third is.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        uint t = DrivePass(tracker, 5000f, 400_000f, fromMs: 0);
        t = DrivePass(tracker, 5000f, 400_000f, t);

        t = DrivePass(tracker, 5000f, 300_000f, t);
        t = DrivePass(tracker, 5000f, 300_000f, t);
        Assert.Equal(350_000f, tracker.Buckets[50]);

        DrivePass(tracker, 5000f, 300_000f, t);
        Assert.Equal(300_000f, tracker.Buckets[50]);
        Assert.Equal(300_000f, tracker.MaxPowerW);
    }

    [Fact]
    public void AWholeOddPass_IsOutvotedByTheOtherPasses()
    {
        // A spike that lasts a whole pass (e.g. a grip glitch on one pull)
        // must not move the curve once other passes exist.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        uint t = DrivePass(tracker, 5000f, 400_000f, fromMs: 0);
        t = DrivePass(tracker, 5000f, 400_000f, t);
        DrivePass(tracker, 5000f, 900_000f, t);

        Assert.Equal(400_000f, tracker.Buckets[50]);
        Assert.Equal(400_000f, tracker.MaxPowerW);
    }

    private static Fh6Packet Clutched(float rpm, float powerW, uint timestampMs, byte accel) =>
        Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(7000f)
            .CurrentEngineRpm(rpm)
            .PowerWatts(powerW)
            .TimestampMs(timestampMs)
            .Accel(accel)
            .Clutch(255)
            .Gear(3)
            .Build())!;

    [Fact]
    public void LongLiftWithTheClutchHeld_StillWaitsForBoost()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 5000f, 400_000f, fromMs: 0, toMs: 2000);

        // Lift for a second with the clutch in, then clutch out at full throttle.
        tracker.Observe(Clutched(5000f, 0f, 2016, accel: 0));
        tracker.Observe(Clutched(5000f, 0f, 3000, accel: 0));
        Drive(tracker, 4000f, 150_000f, fromMs: 3100, toMs: 3600);

        Assert.Equal(0f, tracker.Buckets[40]);
    }

    [Fact]
    public void ShortLiftDuringTheBoostWait_KeepsWaiting()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 3000f, 100_000f, fromMs: 0, toMs: 100);
        tracker.Observe(Sample(3000f, 0f, 116, accel: 0));
        Drive(tracker, 3000f, 100_000f, fromMs: 200, toMs: 900);
        Assert.Equal(0f, tracker.Buckets[30]);

        // The original deadline (1000 ms) still applies.
        Drive(tracker, 3000f, 200_000f, fromMs: 1000, toMs: 1000);
        Assert.Equal(200_000f, tracker.Buckets[30]);
    }

    [Fact]
    public void EndRun_ForgetsAPendingGearChange()
    {
        // Telemetry stops right after a shift; the game's clock restarts lower.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 6500f, 400_000f, fromMs: 50_000, toMs: 52_000);
        tracker.Observe(Sample(4500f, 300_000f, 52_016, gear: 4));
        tracker.EndRun();

        for (uint t = 0; t <= 1100; t += 16)
        {
            tracker.Observe(Sample(4500f, 300_000f, t, gear: 4));
        }

        Assert.Equal(300_000f, tracker.Buckets[45]);
    }

    [Fact]
    public void BouncingAcrossABucketEdge_CountsAsOnePass()
    {
        // Two good passes, then one pull that hovers on the 5000 RPM edge
        // with a bad reading: it must get one vote, not one per crossing.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        uint t = DrivePass(tracker, 5000f, 400_000f, fromMs: 0);
        t = DrivePass(tracker, 5000f, 400_000f, t);

        tracker.Observe(Sample(5000f, 0f, t, accel: 0));
        t += 1000;
        for (int i = 0; i < 150; i++, t += 16)
        {
            tracker.Observe(Sample(i % 2 == 0 ? 5000f : 4999f, 900_000f, t));
        }

        Assert.Equal(400_000f, tracker.Buckets[50]);
    }

    [Fact]
    public void SteadyPower_DoesNotSignalAChange()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 3000f, 200_000f, fromMs: 0, toMs: 1100);
        int version = tracker.Version;

        Drive(tracker, 3000f, 200_000f, fromMs: 1116, toMs: 2000);

        Assert.Equal(version, tracker.Version);
    }

    [Fact]
    public void ClutchPressed_IsNotRecorded()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 5000f, 400_000f, fromMs: 0, toMs: 2000);

        var clutched = Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .EngineMaxRpm(7000f)
            .CurrentEngineRpm(6000f)
            .PowerWatts(50_000f)
            .TimestampMs(2016)
            .Accel(255)
            .Clutch(255)
            .Gear(3)
            .Build())!;
        tracker.Observe(clutched);

        Assert.Equal(0f, tracker.Buckets[60]);
    }

    [Fact]
    public void ReachedRpm_IsTheHighestFullThrottleRpm_BelowEngineMaxRpm()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 5000f, 400_000f, fromMs: 0, toMs: 1500);
        Drive(tracker, 6150f, 380_000f, fromMs: 1516, toMs: 2000); // the limiter, below 7000
        Assert.Equal(6150f, tracker.ReachedRpm);

        tracker.Reset();
        Assert.Equal(0f, tracker.ReachedRpm);
    }

    [Fact]
    public void ReachedRpm_CountsALimiterHitDuringTheBoostWait()
    {
        // A fast 1st gear reaches the limiter within the one-second boost wait.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 6150f, 380_000f, fromMs: 0, toMs: 500);

        Assert.Equal(6150f, tracker.ReachedRpm);
        Assert.Equal(0f, tracker.MaxPowerW); // power still waits for boost
    }

    [Theory]
    [InlineData((byte)0)]  // reverse
    [InlineData((byte)11)] // neutral
    public void NonDrivingGears_AreNotRecorded(byte gear)
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        for (uint t = 0; t <= 2000; t += 16)
        {
            tracker.Observe(Sample(4000f, 200_000f, t, gear: gear));
        }

        Assert.Equal(0f, tracker.Buckets[40]);
    }

    [Fact]
    public void JustAfterAGearChange_PowerIsNotRecorded()
    {
        // Full throttle through a shift (no lift, e.g. a flat-shift): the
        // first 150 ms in the new gear carry the power cut and are skipped.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 6500f, 400_000f, fromMs: 0, toMs: 2000);

        tracker.Observe(Sample(4500f, 80_000f, 2016, gear: 4));
        tracker.Observe(Sample(4500f, 80_000f, 2100, gear: 4));
        Assert.Equal(0f, tracker.Buckets[45]);

        tracker.Observe(Sample(4500f, 300_000f, 2200, gear: 4));
        Assert.Equal(300_000f, tracker.Buckets[45]);
    }

    [Fact]
    public void ShortLift_LikeAGearChange_RecordsImmediately()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 6000f, 350_000f, fromMs: 0, toMs: 2000);

        // 100 ms lift for a gear change, then power comes back at a lower RPM.
        tracker.Observe(Sample(6000f, 0f, 2100, accel: 0));
        tracker.Observe(Sample(4500f, 280_000f, 2200));

        Assert.Equal(280_000f, tracker.Buckets[45]);
    }

    [Fact]
    public void ANewRun_LeavesBucketsItDidNotReachUntouched()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 3000f, 400_000f, fromMs: 0, toMs: 2000);
        Drive(tracker, 5000f, 350_000f, fromMs: 2000, toMs: 2500);

        tracker.Observe(Sample(3000f, 0f, 3000, accel: 0));
        Drive(tracker, 3000f, 200_000f, fromMs: 5000, toMs: 7000);

        Assert.Equal(350_000f, tracker.Buckets[50]);
        Assert.Equal(350_000f, tracker.MaxPowerW);
        Assert.Equal(5050f, tracker.MaxPowerRpm);
    }

    [Fact]
    public void ADipAtAShift_DoesNotDragTheBucketDown()
    {
        // Four normal readings at 7000 RPM, then one dip during a gear change.
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 7000f, 600_000f, fromMs: 0, toMs: 1200);

        tracker.Observe(Sample(7000f, 150_000f, 1216));

        Assert.Equal(600_000f, tracker.Buckets[70]);
    }

    [Fact]
    public void ReadingsAtTheSameTimestamp_CountOnce()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 3000f, 200_000f, fromMs: 0, toMs: 1200);

        // Re-reading the same packet every UI frame must not fill the window.
        var packet = Sample(3000f, 100_000f, 1000);
        for (int i = 0; i < 10; i++)
        {
            tracker.Observe(packet);
        }

        Assert.Equal(200_000f, tracker.Buckets[30]);
    }

    [Fact]
    public void SameRunAgain_IsANoOp()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 3000f, 200_000f, fromMs: 0, toMs: 1000);

        // The UI calls Observe every frame with the same packet: the first call
        // may change the curve, repeats must not.
        var packet = Sample(3000f, 200_000f, 1000);
        tracker.Observe(packet);
        int version = tracker.Version;
        tracker.Observe(packet);
        Assert.Equal(version, tracker.Version);
    }

    [Fact]
    public void EndRun_MakesTheNextFullThrottleWaitForBoostAgain()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        Drive(tracker, 3000f, 200_000f, fromMs: 0, toMs: 2000);

        // Telemetry went stale (menu). When the game resumes, the first second is not recorded.
        tracker.EndRun();
        Drive(tracker, 3000f, 100_000f, fromMs: 9000, toMs: 9500);

        Assert.Equal(200_000f, tracker.Buckets[30]);
    }

    [Fact]
    public void Settle_WorksAcrossTheTimestampWrap()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        uint start = uint.MaxValue - 200;

        // Settling ends 1000 ms later, which wraps past zero.
        tracker.Observe(Sample(3000f, 200_000f, start));
        Assert.Equal(0f, tracker.Buckets[30]);

        tracker.Observe(Sample(3000f, 200_000f, unchecked(start + 1000)));
        Assert.Equal(200_000f, tracker.Buckets[30]);
    }

    [Fact]
    public void PowerAt_ReturnsSampledBucketValue()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        tracker.AddSample(2000f, 100_000f);

        Assert.Equal(100_000f, tracker.PowerAt(2000f));
        // Past the last sampled bucket there is no data to interpolate toward.
        Assert.Equal(0f, tracker.PowerAt(2050f));
    }

    [Fact]
    public void PowerAt_BridgesAnUnsampledBucket_InsteadOfReadingZero()
    {
        // Bucket 21 was never sampled. It must not read as 0 W (the chart dip
        // and the shift advisor's dip both came from that).
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        tracker.AddSample(2000f, 100_000f);
        tracker.AddSample(2200f, 120_000f);

        Assert.Equal(0f, tracker.Buckets[21]);
        Assert.Equal(110_000f, tracker.PowerAt(2100f), 3);
        Assert.Equal(105_000f, tracker.PowerAt(2050f), 3);
    }

    [Fact]
    public void PowerAt_IsZeroOutsideTheSampledSpan()
    {
        var tracker = new PowerCurveTracker();
        tracker.Configure(7000f);
        tracker.AddSample(2000f, 100_000f);
        tracker.AddSample(2200f, 120_000f);

        Assert.Equal(0f, tracker.PowerAt(1000f));
        Assert.Equal(0f, tracker.PowerAt(5000f));
    }

    [Fact]
    public void WattsToPs_Converts()
    {
        Assert.Equal(1f, PowerCurveTracker.WattsToPs(735.49875f), 4);
        Assert.Equal(435.08f, PowerCurveTracker.WattsToPs(320_000f), 2);
    }
}
