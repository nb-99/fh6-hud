namespace Fh6Hud.Telemetry;

/// <summary>
/// Learns each gear's ratio from telemetry as engine RPM per driven-wheel
/// rotation speed (rpm per rad/s). Gear ratios are not part of the Data Out
/// packet, but for shift-point calculation only their <i>relative</i> size
/// matters, and rpm-per-wheel-speed is proportional to the true overall ratio
/// (gear × final drive).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>The driven wheels' rotation speed is used rather than road speed, so
/// tire slip cannot bend the ratio: with the clutch locked, engine and driven
/// wheels turn in a fixed ratio even while the tires spin. Road speed would
/// read too slow under wheelspin and inflate the ratio, worst in first gear at
/// launch.</item>
/// <item>A sample is accepted only with the clutch pedal released and the car
/// moving. The clutch can still slip with the pedal released (the automatic
/// clutch during a launch, the anti-stall clutch near idle); those readings
/// are outvoted rather than detected: each gear keeps its last
/// <see cref="MaxSamplesPerGear"/> readings and reports their <b>median</b>.
/// A locked clutch holds one ratio for seconds, so the brief slip at a launch
/// stays a minority. An in-game gearing change (tuning) takes over once half
/// the window holds new readings, without a reset.</item>
/// </list>
/// Call <see cref="Reset"/> on a car switch.
/// </remarks>
public sealed class GearRatioTracker
{
    /// <summary>Highest forward gear represented by FH6 Data Out telemetry.</summary>
    public const byte MaxForwardGear = 10;

    /// <summary>Readings kept per gear; the ratio is their median (~3.3s at 60 Hz in one gear).</summary>
    public const int MaxSamplesPerGear = 200;

    /// <summary>Minimum samples before <see cref="GetRatio"/> trusts a gear.</summary>
    public const int MinSamplesPerGear = 10;

    private const float MinSpeedMs = 2f;

    /// <summary>
    /// Largest |slip ratio| on a driven wheel for a wheel-radius reading.
    /// FH6 normalizes slip so that 1 is the grip limit; well below it the
    /// tire rolls almost freely and road speed / wheel speed is the radius.
    /// </summary>
    private const float MaxRadiusSlipRatio = 0.1f;

    /// <summary>
    /// Lowest RPM, as a fraction of <c>EngineMaxRpm</c>, for a powered
    /// speed-per-RPM reading: the top of the gear, where the limiter is
    /// (in game ~92% of <c>EngineMaxRpm</c>).
    /// </summary>
    public const float PoweredMinRpmFraction = 0.8f;

    /// <summary>
    /// Largest driven-wheel slip (1 − road speed ÷ wheel speed × radius) for
    /// a powered reading. Normal slip at the top of a gear was 2-7% in game; a
    /// launch with wheelspin read 58% and showed 57 km/h for a 1st gear
    /// that tops out at ~134.
    /// </summary>
    public const float MaxPoweredSlip = 0.15f;

    /// <summary>
    /// Driving packets after a gear change, a launch or a car switch without
    /// powered readings (~0.5 s at 60 Hz): the clutch still slips, so the engine turns faster than the
    /// road speed implies. In a closely spaced gear the RPM stays above
    /// <see cref="PoweredMinRpmFraction"/> through that slip.
    /// </summary>
    public const int PoweredSettlePackets = 30;

    /// <summary>Minimum driven-wheel rotation speed (~2 m/s on a typical wheel).</summary>
    private const float MinWheelRadPerSec = 5f;

    private readonly Dictionary<int, GearSamples> _byGear = new();
    private readonly Dictionary<int, GearSamples> _poweredSpeedPerRpm = new();
    private readonly GearSamples _wheelRadius = new();
    private int _version;
    private int _highestGearSeen;
    private byte _lastGear;
    private int _packetsInGear;

    /// <summary>Increments whenever an accepted sample (or a reset) changes the learned ratios.</summary>
    public int Version => _version;

    /// <summary>
    /// Highest forward gear any packet reported since the last reset, whether
    /// or not the sample was accepted for learning. 0 until a forward gear was
    /// seen. Tells the shift advisor that a next gear exists: a car's top gear
    /// is otherwise indistinguishable from a gear that is still being learned.
    /// </summary>
    public int HighestGearSeen => _highestGearSeen;

    /// <summary>
    /// True for gears the HUD can reason about: forward manual gears 1-10.
    /// FH6 reports reverse as 0 and neutral as 11; values above 10 are not
    /// forward gears and must not contaminate ratio learning.
    /// </summary>
    public static bool IsLearnableGear(byte gear) => gear is >= 1 and <= MaxForwardGear;

    /// <summary>Records one telemetry packet. Returns true when the sample was accepted.</summary>
    public bool AddSample(Fh6Packet packet)
    {
        if (IsLearnableGear(packet.Gear) && packet.Gear > _highestGearSeen)
        {
            _highestGearSeen = packet.Gear;
        }

        AddRadiusSample(packet);

        // The settle window counts driving packets only: waiting in gear at a
        // standstill or with the clutch held must not use it up before the
        // clutch engages (a launch slips the automatic clutch as well).
        if (packet.Gear != _lastGear || packet.Clutch != 0 || packet.SpeedMs < MinSpeedMs)
        {
            _lastGear = packet.Gear;
            _packetsInGear = 0;
        }
        else
        {
            _packetsInGear++;
        }

        if (!IsLearnableGear(packet.Gear)
            || packet.Clutch != 0 // clutch pedal pressed (0..255, 0 = released)
            || packet.SpeedMs < MinSpeedMs
            || packet.CurrentEngineRpm <= 0f)
        {
            return false;
        }

        AddPoweredSample(packet);

        float wheel = DrivenWheelRadPerSec(packet);
        if (!(wheel >= MinWheelRadPerSec))
        {
            return false;
        }

        float ratio = packet.CurrentEngineRpm / wheel;
        if (!float.IsFinite(ratio) || ratio <= 0f)
        {
            return false;
        }

        if (!_byGear.TryGetValue(packet.Gear, out var samples))
        {
            samples = new GearSamples();
            _byGear[packet.Gear] = samples;
        }

        samples.Add(ratio);
        _version++;
        return true;
    }

    /// <summary>Learned rpm-per-(rad/s) for a gear, or null while there is too little data.</summary>
    public float? GetRatio(int gear) =>
        _byGear.TryGetValue(gear, out var samples) && samples.Count >= MinSamplesPerGear
            ? samples.Median
            : null;

    /// <summary>
    /// Road speed per engine RPM (m/s per rpm) at full throttle near the top
    /// of the gear, or null until the gear was driven there. Unlike the
    /// wheel-based ratio this includes the driven tires' slip under power
    /// (in game 3-4% in 3rd), so <c>limiter RPM × this</c> is the speed the
    /// gear really tops out at.
    /// </summary>
    public float? GetPoweredSpeedPerRpm(int gear) =>
        _poweredSpeedPerRpm.TryGetValue(gear, out var samples) && samples.Count >= MinSamplesPerGear
            ? samples.Median
            : null;

    public int GetSampleCount(int gear) =>
        _byGear.TryGetValue(gear, out var samples) ? samples.Count : 0;

    /// <summary>
    /// Learned rolling radius of the driven wheels in meters (road speed per
    /// wheel rotation speed while the tires do not slip), or null while there
    /// is too little data. Turns a ratio into road speed: <c>rpm / ratio × radius</c>
    /// is m/s. Learned in any gear, neutral included.
    /// </summary>
    public float? DrivenWheelRadiusM =>
        _wheelRadius.Count >= MinSamplesPerGear ? _wheelRadius.Median : null;

    /// <summary>Drops all learned ratios (used on car switch, like the power curve).</summary>
    public void Reset()
    {
        _byGear.Clear();
        _poweredSpeedPerRpm.Clear();
        _wheelRadius.Clear();
        _highestGearSeen = 0;
        _lastGear = 0;
        _packetsInGear = 0;
        _version++;
    }

    private void AddPoweredSample(Fh6Packet p)
    {
        if (_packetsInGear < PoweredSettlePackets
            || p.Accel < PowerCurveTracker.FullThrottleAccel
            || !(p.CurrentEngineRpm >= p.EngineMaxRpm * PoweredMinRpmFraction))
        {
            return;
        }

        float wheel = DrivenWheelRadPerSec(p);
        if (DrivenWheelRadiusM is not { } radius
            || !(wheel >= MinWheelRadPerSec)
            || p.SpeedMs < wheel * radius * (1f - MaxPoweredSlip))
        {
            return; // radius unknown, or wheelspin
        }

        if (!_poweredSpeedPerRpm.TryGetValue(p.Gear, out var samples))
        {
            samples = new GearSamples();
            _poweredSpeedPerRpm[p.Gear] = samples;
        }

        samples.Add(p.SpeedMs / p.CurrentEngineRpm);
    }

    private void AddRadiusSample(Fh6Packet p)
    {
        if (p.SpeedMs < MinSpeedMs || DrivenWheelsSlip(p))
        {
            return;
        }

        float wheel = DrivenWheelRadPerSec(p);
        if (!(wheel >= MinWheelRadPerSec))
        {
            return;
        }

        _wheelRadius.Add(p.SpeedMs / wheel);
    }

    private static bool DrivenWheelsSlip(Fh6Packet p)
    {
        bool front = Math.Abs(p.TireSlipRatioFrontLeft) > MaxRadiusSlipRatio
            || Math.Abs(p.TireSlipRatioFrontRight) > MaxRadiusSlipRatio;
        bool rear = Math.Abs(p.TireSlipRatioRearLeft) > MaxRadiusSlipRatio
            || Math.Abs(p.TireSlipRatioRearRight) > MaxRadiusSlipRatio;
        return p.DrivetrainType switch
        {
            0 => front,
            1 => rear,
            _ => front || rear,
        };
    }

    /// <summary>
    /// Mean |rotation speed| of the driven wheels. DrivetrainType: 0 = FWD,
    /// 1 = RWD, 2 = AWD. An open differential turns at the mean of its two
    /// wheels, so the mean tracks the driveshaft through corners as well.
    /// </summary>
    private static float DrivenWheelRadPerSec(Fh6Packet p)
    {
        float front = (Math.Abs(p.WheelRotationSpeedFrontLeft) + Math.Abs(p.WheelRotationSpeedFrontRight)) / 2f;
        float rear = (Math.Abs(p.WheelRotationSpeedRearLeft) + Math.Abs(p.WheelRotationSpeedRearRight)) / 2f;
        return p.DrivetrainType switch
        {
            0 => front,
            1 => rear,
            _ => (front + rear) / 2f, // AWD (2) and unknown values
        };
    }

    /// <summary>Ring of a gear's recent readings with a cached median.</summary>
    private sealed class GearSamples
    {
        private readonly float[] _ring = new float[MaxSamplesPerGear];
        private readonly float[] _sorted = new float[MaxSamplesPerGear];
        private int _next;

        public int Count { get; private set; }

        public float Median { get; private set; }

        public void Add(float ratio)
        {
            _ring[_next] = ratio;
            _next = (_next + 1) % MaxSamplesPerGear;
            if (Count < MaxSamplesPerGear)
            {
                Count++;
            }

            Array.Copy(_ring, _sorted, Count);
            Array.Sort(_sorted, 0, Count);
            int mid = Count / 2;
            Median = Count % 2 == 1 ? _sorted[mid] : (_sorted[mid - 1] + _sorted[mid]) / 2f;
        }

        public void Clear()
        {
            _next = 0;
            Count = 0;
            Median = 0f;
        }
    }
}
