namespace Fh6Hud.Telemetry;

/// <summary>
/// Turns the per-tire slip values into driver-facing grip information: a state
/// per wheel (FEAT-2) and the car's understeer/oversteer balance (FEAT-3).
/// FH6 normalizes all slip values so that 0 is full grip and a magnitude above
/// 1 is loss of grip.
/// </summary>
/// <remarks>
/// Feed each telemetry packet once. All timing uses the packet timestamp, so
/// the result does not depend on the UI frame rate.
/// </remarks>
public sealed class GripAnalyzer
{
    /// <summary>Normalized slip above which a tire has lost grip (Data Out spec).</summary>
    public const float GripLimit = 1f;

    /// <summary>
    /// A warning stays this long after its last packet over the limit, so a
    /// short lockup is readable and ABS pulses do not flicker.
    /// </summary>
    public const uint WarningHoldMs = 250;

    /// <summary>Front/rear slip-angle difference that names a balance, once one axle slides.</summary>
    public const float BalanceEnterLead = 0.2f;

    private const float BalanceExitLead = 0.1f;
    private const float BalanceExitSlip = 0.8f;

    // Bumps and kerbs make slip angles jump from packet to packet.
    private const float SmoothingMs = 100f;

    // Slip angles are meaningless while the car barely moves.
    private const float MinBalanceSpeedMs = 5f;

    // Steer is -127..127, yaw rate is rad/s; below these there is no direction.
    private const int MinSteer = 10;
    private const float MinYawRate = 0.05f;

    private readonly Wheel _frontLeft = new();
    private readonly Wheel _frontRight = new();
    private readonly Wheel _rearLeft = new();
    private readonly Wheel _rearRight = new();
    private bool _hasSample;
    private uint _lastTimestampMs;

    public WheelGripState FrontLeft => _frontLeft.State;

    public WheelGripState FrontRight => _frontRight.State;

    public WheelGripState RearLeft => _rearLeft.State;

    public WheelGripState RearRight => _rearRight.State;

    /// <summary>Smoothed mean slip angle of the front tires (magnitude).</summary>
    public float FrontSlipAngle { get; private set; }

    /// <summary>Smoothed mean slip angle of the rear tires (magnitude).</summary>
    public float RearSlipAngle { get; private set; }

    /// <summary>
    /// Smoothed front minus rear slip angle: positive = the front slides more
    /// (understeer), negative = the rear slides more (oversteer).
    /// </summary>
    public float BalanceOffset { get; private set; }

    /// <summary>Named only while the leading axle is past its grip limit.</summary>
    public CarBalance Balance { get; private set; }

    public void Update(Fh6Packet packet)
    {
        uint now = packet.TimestampMs;
        bool throttle = packet.Accel > 0;
        bool braking = packet.Brake > 0 || packet.HandBrake > 0;
        _frontLeft.Update(packet.TireSlipRatioFrontLeft, packet.TireCombinedSlipFrontLeft, throttle, braking, now);
        _frontRight.Update(packet.TireSlipRatioFrontRight, packet.TireCombinedSlipFrontRight, throttle, braking, now);
        _rearLeft.Update(packet.TireSlipRatioRearLeft, packet.TireCombinedSlipRearLeft, throttle, braking, now);
        _rearRight.Update(packet.TireSlipRatioRearRight, packet.TireCombinedSlipRearRight, throttle, braking, now);

        UpdateBalance(packet);
        _lastTimestampMs = now;
        _hasSample = true;
    }

    private void UpdateBalance(Fh6Packet packet)
    {
        float front = 0f;
        float rear = 0f;
        if (packet.SpeedMs >= MinBalanceSpeedMs && packet.Gear != 0) // 0 = reverse
        {
            front = (Math.Abs(packet.TireSlipAngleFrontLeft) + Math.Abs(packet.TireSlipAngleFrontRight)) / 2f;
            rear = (Math.Abs(packet.TireSlipAngleRearLeft) + Math.Abs(packet.TireSlipAngleRearRight)) / 2f;
        }

        float offset = front - rear;
        if (!SteersIntoTurn(packet))
        {
            // Front slip while countersteering or not steering is the driver
            // catching a slide, not a front axle that refuses to turn in. The
            // smoothed value goes too, or understeer would linger into the catch.
            offset = Math.Min(offset, 0f);
            BalanceOffset = Math.Min(BalanceOffset, 0f);
        }

        // The unsigned difference turns a rewind into a huge gap, and a menu
        // is one already: both drop the old values instead of blending them.
        float blend = _hasSample
            ? 1f - MathF.Exp(-unchecked(packet.TimestampMs - _lastTimestampMs) / SmoothingMs)
            : 1f;
        FrontSlipAngle += (front - FrontSlipAngle) * blend;
        RearSlipAngle += (rear - RearSlipAngle) * blend;
        BalanceOffset += (offset - BalanceOffset) * blend;

        if (Leads(CarBalance.Understeer, BalanceOffset, FrontSlipAngle))
        {
            Balance = CarBalance.Understeer;
        }
        else if (Leads(CarBalance.Oversteer, -BalanceOffset, RearSlipAngle))
        {
            Balance = CarBalance.Oversteer;
        }
        else
        {
            Balance = CarBalance.Neutral;
        }
    }

    /// <summary>Lower thresholds for the balance already shown, so it does not flicker.</summary>
    private bool Leads(CarBalance balance, float lead, float axleSlip) =>
        Balance == balance
            ? lead >= BalanceExitLead && axleSlip >= BalanceExitSlip
            : lead >= BalanceEnterLead && axleSlip > GripLimit;

    /// <summary>
    /// True when the driver steers and the car is not rotating the other way.
    /// Steer is positive to the right; so is the yaw rate, because the car's
    /// X = right, Y = up, Z = forward axes are left-handed.
    /// </summary>
    private static bool SteersIntoTurn(Fh6Packet packet)
    {
        if (Math.Abs((int)packet.Steer) < MinSteer)
        {
            return false;
        }

        return Math.Abs(packet.AngularVelocityY) < MinYawRate
            || packet.Steer > 0 == packet.AngularVelocityY > 0f;
    }

    private sealed class Wheel
    {
        private uint _stateTimestampMs;

        public WheelGripState State { get; private set; }

        public void Update(float slipRatio, float combinedSlip, bool throttle, bool braking, uint nowMs)
        {
            var current = Classify(slipRatio, combinedSlip, throttle, braking);
            if (current >= State || unchecked(nowMs - _stateTimestampMs) > WarningHoldMs)
            {
                State = current;
                _stateTimestampMs = nowMs;
            }
        }

        private static WheelGripState Classify(float slipRatio, float combinedSlip, bool throttle, bool braking)
        {
            if (slipRatio < -GripLimit && braking)
            {
                return WheelGripState.Lock;
            }

            if (slipRatio > GripLimit && throttle)
            {
                return WheelGripState.Spin;
            }

            return Math.Abs(combinedSlip) > GripLimit ? WheelGripState.Slide : WheelGripState.Grip;
        }
    }
}
