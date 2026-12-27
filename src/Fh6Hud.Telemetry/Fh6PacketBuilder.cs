using System.Buffers.Binary;

namespace Fh6Hud.Telemetry;

/// <summary>Builds valid FH6 "Data Out" datagrams (324 bytes, little-endian).</summary>
public sealed class Fh6PacketBuilder
{
    private readonly byte[] _data = new byte[Fh6Packet.PacketSize];

    public Fh6PacketBuilder IsRaceOn(int value)
    {
        WriteI32(0, value);
        return this;
    }

    public Fh6PacketBuilder TimestampMs(uint value)
    {
        WriteU32(4, value);
        return this;
    }

    public Fh6PacketBuilder EngineMaxRpm(float value)
    {
        WriteF32(8, value);
        return this;
    }

    public Fh6PacketBuilder CurrentEngineRpm(float value)
    {
        WriteF32(16, value);
        return this;
    }

    public Fh6PacketBuilder SpeedMs(float value)
    {
        WriteF32(256, value);
        return this;
    }

    public Fh6PacketBuilder PowerWatts(float value)
    {
        WriteF32(260, value);
        return this;
    }

    public Fh6PacketBuilder TorqueNm(float value)
    {
        WriteF32(264, value);
        return this;
    }

    public Fh6PacketBuilder TireTemp(float frontLeft, float frontRight, float rearLeft, float rearRight)
    {
        WriteF32(268, frontLeft);
        WriteF32(272, frontRight);
        WriteF32(276, rearLeft);
        WriteF32(280, rearRight);
        return this;
    }

    public Fh6PacketBuilder TireTempC(float frontLeft, float frontRight, float rearLeft, float rearRight) =>
        TireTemp(
            Fh6Packet.CelsiusToFahrenheit(frontLeft),
            Fh6Packet.CelsiusToFahrenheit(frontRight),
            Fh6Packet.CelsiusToFahrenheit(rearLeft),
            Fh6Packet.CelsiusToFahrenheit(rearRight));

    public Fh6PacketBuilder Gear(byte value)
    {
        _data[319] = value;
        return this;
    }

    public Fh6PacketBuilder DrivetrainType(int value)
    {
        WriteI32(224, value);
        return this;
    }

    public Fh6PacketBuilder TireSlipRatio(float frontLeft, float frontRight, float rearLeft, float rearRight)
    {
        WriteF32(84, frontLeft);
        WriteF32(88, frontRight);
        WriteF32(92, rearLeft);
        WriteF32(96, rearRight);
        return this;
    }

    /// <summary>Normalized slip angles; a magnitude above 1 is loss of grip.</summary>
    public Fh6PacketBuilder TireSlipAngle(float frontLeft, float frontRight, float rearLeft, float rearRight)
    {
        WriteF32(164, frontLeft);
        WriteF32(168, frontRight);
        WriteF32(172, rearLeft);
        WriteF32(176, rearRight);
        return this;
    }

    /// <summary>Normalized combined slip; above 1 is loss of grip.</summary>
    public Fh6PacketBuilder TireCombinedSlip(float frontLeft, float frontRight, float rearLeft, float rearRight)
    {
        WriteF32(180, frontLeft);
        WriteF32(184, frontRight);
        WriteF32(188, rearLeft);
        WriteF32(192, rearRight);
        return this;
    }

    /// <summary>Normalized suspension travel; 0 = fully extended, 1 = fully compressed.</summary>
    public Fh6PacketBuilder SuspensionTravel(float frontLeft, float frontRight, float rearLeft, float rearRight)
    {
        WriteF32(68, frontLeft);
        WriteF32(72, frontRight);
        WriteF32(76, rearLeft);
        WriteF32(80, rearRight);
        return this;
    }

    /// <summary>Yaw rate (AngularVelocityY) in rad/s, positive = turning right.</summary>
    public Fh6PacketBuilder YawRate(float value)
    {
        WriteF32(48, value);
        return this;
    }

    /// <summary>Steering input, -127 = full left, 127 = full right.</summary>
    public Fh6PacketBuilder Steer(sbyte value)
    {
        _data[320] = unchecked((byte)value);
        return this;
    }

    /// <summary>Brake pedal, 0-255.</summary>
    public Fh6PacketBuilder Brake(byte value)
    {
        _data[316] = value;
        return this;
    }

    /// <summary>Handbrake, 0-255.</summary>
    public Fh6PacketBuilder HandBrake(byte value)
    {
        _data[318] = value;
        return this;
    }

    /// <summary>Wheel rotation speeds in rad/s.</summary>
    public Fh6PacketBuilder WheelRotationSpeed(float frontLeft, float frontRight, float rearLeft, float rearRight)
    {
        WriteF32(100, frontLeft);
        WriteF32(104, frontRight);
        WriteF32(108, rearLeft);
        WriteF32(112, rearRight);
        return this;
    }

    /// <summary>
    /// Road speed plus matching rotation speed on all four wheels (no slip),
    /// for a wheel of <paramref name="wheelRadiusM"/>.
    /// </summary>
    public Fh6PacketBuilder RollingAt(float speedMs, float wheelRadiusM = 0.33f)
    {
        float wheel = speedMs / wheelRadiusM;
        return SpeedMs(speedMs).WheelRotationSpeed(wheel, wheel, wheel, wheel);
    }

    public Fh6PacketBuilder Accel(byte value)
    {
        _data[315] = value;
        return this;
    }

    public Fh6PacketBuilder Clutch(byte value)
    {
        _data[317] = value;
        return this;
    }

    /// <summary>Lap and race fields; the game sends 0 for all of them in free roam.</summary>
    public Fh6PacketBuilder Race(
        ushort lapNumber,
        float currentLap,
        float lastLap,
        float bestLap,
        float raceTime,
        float distance,
        byte position)
    {
        WriteF32(292, distance);
        WriteF32(296, bestLap);
        WriteF32(300, lastLap);
        WriteF32(304, currentLap);
        WriteF32(308, raceTime);
        BinaryPrimitives.WriteUInt16LittleEndian(_data.AsSpan(312), lapNumber);
        _data[314] = position;
        return this;
    }

    /// <summary>Returns a copy of the packet so later builder mutations (or
    /// caller-side edits of the returned buffer) cannot corrupt it.</summary>
    public byte[] Build() => (byte[])_data.Clone();

    private void WriteI32(int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(_data.AsSpan(offset), value);

    private void WriteU32(int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(_data.AsSpan(offset), value);

    private void WriteF32(int offset, float value) =>
        BinaryPrimitives.WriteInt32LittleEndian(_data.AsSpan(offset), BitConverter.SingleToInt32Bits(value));
}
