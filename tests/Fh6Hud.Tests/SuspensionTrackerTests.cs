using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class SuspensionTrackerTests
{
    private readonly SuspensionTracker _suspension = new();

    [Fact]
    public void BottomOut_CountsPerCorner()
    {
        Assert.False(Update(0, 0.5f, 0.5f, 0.5f, 0.5f));
        Assert.True(Update(16, 1f, 0.6f, 0.99f, 0.6f));

        Assert.Equal(1, _suspension.FrontLeft.BottomOuts);
        Assert.Equal(0, _suspension.FrontRight.BottomOuts);
        Assert.Equal(1, _suspension.RearLeft.BottomOuts);
        Assert.Equal(0, _suspension.RearRight.BottomOuts);
        Assert.Equal(0.6f, _suspension.RearRight.Travel);
    }

    [Fact]
    public void LongCompression_CountsOnce_UntilTheCornerExtends()
    {
        Assert.True(UpdateFrontLeft(0, 1f));
        Assert.False(UpdateFrontLeft(16, 0.95f));
        Assert.False(UpdateFrontLeft(32, 1f));
        Assert.Equal(1, _suspension.FrontLeft.BottomOuts);

        Assert.False(UpdateFrontLeft(48, 0.7f));
        Assert.True(UpdateFrontLeft(64, 1f));
        Assert.Equal(2, _suspension.FrontLeft.BottomOuts);
    }

    [Fact]
    public void Hit_StaysMarkedLongEnoughToSee()
    {
        UpdateFrontLeft(1000, 1f);
        UpdateFrontLeft(1000 + SuspensionTracker.HitHoldMs, 0.4f);
        Assert.True(_suspension.FrontLeft.IsBottomed);

        UpdateFrontLeft(1001 + SuspensionTracker.HitHoldMs, 0.4f);
        Assert.False(_suspension.FrontLeft.IsBottomed);
    }

    [Fact]
    public void Reset_ClearsCounts()
    {
        Update(0, 1f, 1f, 1f, 1f);

        _suspension.Reset();

        Assert.Equal(0, _suspension.FrontLeft.BottomOuts);
        Assert.Equal(0, _suspension.RearRight.BottomOuts);
        Assert.False(_suspension.FrontLeft.IsBottomed);
    }

    private bool UpdateFrontLeft(uint timestampMs, float travel) => Update(timestampMs, travel, 0.5f, 0.5f, 0.5f);

    private bool Update(uint timestampMs, float frontLeft, float frontRight, float rearLeft, float rearRight) =>
        _suspension.Update(Fh6Packet.Parse(new Fh6PacketBuilder()
            .IsRaceOn(1)
            .TimestampMs(timestampMs)
            .SuspensionTravel(frontLeft, frontRight, rearLeft, rearRight)
            .Build())!);
}
