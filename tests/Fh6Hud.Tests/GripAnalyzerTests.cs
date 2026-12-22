using Fh6Hud.Telemetry;

namespace Fh6Hud.Tests;

public class GripAnalyzerTests
{
    private readonly GripAnalyzer _grip = new();

    [Fact]
    public void Wheelspin_NeedsThrottle()
    {
        Update(Driving(0).Accel(200).TireSlipRatio(0f, 0f, 1.5f, 0.9f).TireCombinedSlip(0f, 0f, 1.5f, 0.9f));

        Assert.Equal(WheelGripState.Spin, _grip.RearLeft);
        Assert.Equal(WheelGripState.Grip, _grip.RearRight);
        Assert.Equal(WheelGripState.Grip, _grip.FrontLeft);

        Update(Driving(1000).TireSlipRatio(0f, 0f, 1.5f, 0f).TireCombinedSlip(0f, 0f, 1.5f, 0f));
        Assert.Equal(WheelGripState.Slide, _grip.RearLeft);
    }

    [Fact]
    public void Lockup_CountsBrakeAndHandbrake()
    {
        Update(Driving(0).Brake(255).TireSlipRatio(-1.2f, 0f, 0f, 0f));
        Assert.Equal(WheelGripState.Lock, _grip.FrontLeft);

        Update(Driving(1000).HandBrake(255).TireSlipRatio(0f, 0f, 0f, -1.2f));
        Assert.Equal(WheelGripState.Grip, _grip.FrontLeft);
        Assert.Equal(WheelGripState.Lock, _grip.RearRight);
    }

    [Fact]
    public void Warning_HoldsThroughShortGaps()
    {
        Update(Driving(1000).Brake(255).TireSlipRatio(-1.2f, 0f, 0f, 0f));
        Update(Driving(1000 + GripAnalyzer.WarningHoldMs).Brake(255));
        Assert.Equal(WheelGripState.Lock, _grip.FrontLeft);

        Update(Driving(1001 + GripAnalyzer.WarningHoldMs).Brake(255));
        Assert.Equal(WheelGripState.Grip, _grip.FrontLeft);
    }

    [Fact]
    public void Understeer_WhenFrontSlidesWhileSteeringIntoTheTurn()
    {
        Update(Driving(0).Steer(80).YawRate(0.3f).TireSlipAngle(1.4f, 1.2f, 0.6f, 0.6f));

        Assert.Equal(CarBalance.Understeer, _grip.Balance);
        Assert.Equal(0.7f, _grip.BalanceOffset, 0.001f);
    }

    [Fact]
    public void Understeer_InLeftTurnWithNegativeSlipAngles()
    {
        Update(Driving(0).Steer(-80).YawRate(-0.3f).TireSlipAngle(-1.4f, -1.2f, -0.6f, -0.6f));

        Assert.Equal(CarBalance.Understeer, _grip.Balance);
    }

    [Fact]
    public void Oversteer_WhenRearSlidesWithCountersteer()
    {
        Update(Driving(0).Steer(-60).YawRate(0.8f).TireSlipAngle(0.7f, 0.7f, 1.6f, 1.6f));

        Assert.Equal(CarBalance.Oversteer, _grip.Balance);
        Assert.True(_grip.BalanceOffset < 0f);
    }

    [Fact]
    public void FrontSlipWhileCountersteering_IsNotUndersteer()
    {
        Update(Driving(0).Steer(-90).YawRate(0.8f).TireSlipAngle(1.8f, 1.8f, 1.2f, 1.2f));

        Assert.Equal(CarBalance.Neutral, _grip.Balance);
        Assert.Equal(0f, _grip.BalanceOffset);
    }

    [Fact]
    public void Understeer_ClearsAsSoonAsTheDriverCountersteers()
    {
        Update(Driving(1000).Steer(80).YawRate(0.8f).TireSlipAngle(1.8f, 1.8f, 1.2f, 1.2f));
        Assert.Equal(CarBalance.Understeer, _grip.Balance);

        Update(Driving(1016).Steer(-40).YawRate(0.8f).TireSlipAngle(1.8f, 1.8f, 1.2f, 1.2f));
        Assert.Equal(CarBalance.Neutral, _grip.Balance);
    }

    [Fact]
    public void Balance_StaysNeutralBelowTheGripLimit()
    {
        Update(Driving(0).Steer(80).YawRate(0.5f).TireSlipAngle(0.9f, 0.9f, 0.4f, 0.4f));

        Assert.Equal(CarBalance.Neutral, _grip.Balance);
        Assert.Equal(0.5f, _grip.BalanceOffset, 0.001f); // the marker already moves
    }

    [Fact]
    public void Balance_IgnoresReverseAndWalkingPace()
    {
        Update(Driving(0).Gear(0).Steer(80).TireSlipAngle(2f, 2f, 0f, 0f));
        Assert.Equal(CarBalance.Neutral, _grip.Balance);

        Update(Driving(1000).SpeedMs(2f).Steer(80).TireSlipAngle(2f, 2f, 0f, 0f));
        Assert.Equal(CarBalance.Neutral, _grip.Balance);
    }

    [Fact]
    public void Balance_SmoothsSinglePacketSpikes()
    {
        Update(Driving(1000).Steer(80).YawRate(0.5f).TireSlipAngle(0.6f, 0.6f, 0.6f, 0.6f));
        Update(Driving(1016).Steer(80).YawRate(0.5f).TireSlipAngle(2f, 2f, 0.6f, 0.6f));
        Assert.Equal(CarBalance.Neutral, _grip.Balance);

        for (uint t = 1032; t < 1300; t += 16)
        {
            Update(Driving(t).Steer(80).YawRate(0.5f).TireSlipAngle(2f, 2f, 0.6f, 0.6f));
        }

        Assert.Equal(CarBalance.Understeer, _grip.Balance);
    }

    [Fact]
    public void Balance_DropsOldValuesAfterARewind()
    {
        Update(Driving(5000).Steer(80).YawRate(0.3f).TireSlipAngle(2f, 2f, 0.5f, 0.5f));
        Update(Driving(3000).Brake(0));

        Assert.Equal(CarBalance.Neutral, _grip.Balance);
        Assert.Equal(0f, _grip.BalanceOffset, 0.001f);
    }

    private static Fh6PacketBuilder Driving(uint timestampMs) =>
        new Fh6PacketBuilder().IsRaceOn(1).TimestampMs(timestampMs).SpeedMs(30f).Gear(3);

    private void Update(Fh6PacketBuilder builder) => _grip.Update(Fh6Packet.Parse(builder.Build())!);
}
