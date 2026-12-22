using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class LapTrackerTests
{
    private const float LapLength = 1000f;

    private readonly LapTracker _tracker = new();
    private float _raceTime;
    private float _distance;

    [Fact]
    public void FirstLap_HasNoDelta()
    {
        DriveLap(0, speed: 50f, untilM: 500f);

        Assert.Null(_tracker.DeltaSeconds);
    }

    [Fact]
    public void SecondLap_ShowsDeltaAtTheSameLapDistance()
    {
        DriveLap(0, speed: 50f);
        DriveLap(1, speed: 40f, untilM: 500f);

        // 500 m: 12.5 s now, 10 s on the best lap.
        Assert.Equal(2.5f, _tracker.DeltaSeconds!.Value, 0.05f);
    }

    [Fact]
    public void RollingStart_LapBeginsAtTheLine()
    {
        // As in FH6: the grid is before the line at a negative distance, and
        // the lap clock restarts at the line without a new lap number.
        _distance = -100f;
        DriveLap(0, speed: 25f, untilM: 100f);
        DriveLap(0, speed: 50f);
        DriveLap(1, speed: 50f, untilM: 2f);

        Assert.Equal(0f, _tracker.DeltaSeconds!.Value, 0.05f);
        Assert.Equal(LapLength, _tracker.ReferenceLengthM, 2f);
    }

    [Fact]
    public void OnlyAFasterLapBecomesTheReference()
    {
        DriveLap(0, speed: 50f);
        DriveLap(1, speed: 40f);
        DriveLap(2, speed: 62.5f, untilM: 500f);
        Assert.Equal(-2f, _tracker.DeltaSeconds!.Value, 0.05f);

        DriveLap(2, speed: 62.5f, fromM: 500f);
        DriveLap(3, speed: 50f, untilM: 500f);
        Assert.Equal(2f, _tracker.DeltaSeconds!.Value, 0.05f);
    }

    [Fact]
    public void LapJoinedPartWay_IsNotRecorded()
    {
        DriveLap(0, speed: 50f, fromM: 400f);
        DriveLap(1, speed: 50f, untilM: 500f);

        Assert.Null(_tracker.DeltaSeconds);
    }

    [Fact]
    public void Rewind_WithinALap_KeepsTheLapUsable()
    {
        DriveLap(0, speed: 50f, untilM: 600f);
        // Rewind 200 m, then drive that part again more slowly.
        _raceTime -= 4f;
        _distance -= 200f;
        DriveLap(0, speed: 25f, fromM: 400f, startTime: 8f);
        DriveLap(1, speed: 50f, untilM: 500f);

        // Best lap: 8 s to 400 m, then 25 m/s, so 12 s at 500 m.
        Assert.Equal(-2f, _tracker.DeltaSeconds!.Value, 0.05f);
    }

    [Fact]
    public void Rewind_ToBeforeTheRecordedLapEnded_DropsIt()
    {
        DriveLap(0, speed: 50f);
        DriveLap(1, speed: 50f, untilM: 100f);
        _raceTime -= 4f;
        _distance -= 200f;
        DriveLap(0, speed: 50f, fromM: 900f, startTime: 18f);
        DriveLap(1, speed: 50f, untilM: 500f);

        Assert.Null(_tracker.DeltaSeconds);
    }

    [Fact]
    public void NewRace_DropsTheOldRacesBestLap()
    {
        DriveLap(0, speed: 50f);
        DriveLap(1, speed: 50f, untilM: 100f);

        _raceTime = 0f;
        _distance = 0f;
        DriveLap(1, speed: 50f, untilM: 100f);

        Assert.Null(_tracker.DeltaSeconds);
    }

    [Fact]
    public void FreeRoam_ClearsTheRace()
    {
        DriveLap(0, speed: 50f);
        DriveLap(1, speed: 50f, untilM: 100f);
        Assert.NotNull(_tracker.DeltaSeconds);

        _tracker.Update(Fh6Packet.Parse(new Fh6PacketBuilder().IsRaceOn(1).Build())!);

        Assert.Null(_tracker.DeltaSeconds);
        Assert.Equal(0f, _tracker.ReferenceLengthM);
    }

    /// <summary>Drives part of a lap at a constant speed, one packet per 1/60 s.</summary>
    private void DriveLap(ushort lap, float speed, float fromM = 0f, float untilM = LapLength, float? startTime = null)
    {
        const float Step = 1f / 60f;
        float lapTime = startTime ?? fromM / speed;
        for (float distance = fromM; distance < untilM; distance += speed * Step)
        {
            _tracker.Update(Fh6Packet.Parse(new Fh6PacketBuilder()
                .IsRaceOn(1)
                .Race(lap, lapTime, lastLap: 0f, bestLap: 0f, _raceTime, _distance, position: 1)
                .Build())!);
            lapTime += Step;
            _raceTime += Step;
            _distance += speed * Step;
        }
    }
}
