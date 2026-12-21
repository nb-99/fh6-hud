namespace Fh6Hud.Telemetry;

/// <summary>
/// Tracks engine power (watts) per RPM bucket so a dyno-style power curve and
/// the max power can be displayed and used for shift advice. The curve updates
/// live while driving at full throttle.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="Observe"/> is the telemetry path. Each full-throttle sample
/// is recorded into its 100 RPM bucket. A <b>pass</b> is one visit of a bucket
/// per gear and full-throttle run (RPM bouncing across a bucket edge does not
/// start new passes); its value is the median of its samples (the
/// last <see cref="SamplesPerPass"/>). Each bucket keeps its last
/// <see cref="PassesPerBucket"/> pass values and shows their <b>median</b>.
/// A single odd frame is outvoted inside its pass, and a whole odd pass (a
/// grip spike, a bad pull) is outvoted by the other passes, while a real
/// change such as a detune takes over after three passes through that RPM.</item>
/// <item>Samples while the clutch is pressed, in reverse or neutral, and in
/// the first <see cref="GearChangeSettleMs"/> after a gear change are skipped:
/// power is cut or still recovering there, even at full throttle.</item>
/// <item>Power is ignored while boost is still building: after a long release
/// (more than <see cref="ShortLiftMs"/>), the first <see cref="SettleMs"/> of
/// renewed full throttle are not recorded. A short lift, such as a gear change,
/// counts as continuous and records immediately.</item>
/// <item><see cref="AddSample"/> records one sample without the settle rules,
/// for tests and tooling.</item>
/// </list>
/// </remarks>
public sealed class PowerCurveTracker
{
    public const float WattsPerPs = 735.49875f;
    public const float BucketRpm = 100f;

    /// <summary>Accelerator byte at or above which a sample counts as full throttle (~98%).</summary>
    public const byte FullThrottleAccel = 250;

    /// <summary>Number of recent passes kept per bucket; the shown value is the median of their values.</summary>
    public const int PassesPerBucket = 5;

    /// <summary>Most recent samples of one pass that make up its value (their median).</summary>
    public const int SamplesPerPass = 15;

    /// <summary>Time after a gear change before power is recorded again.</summary>
    public const int GearChangeSettleMs = 150;

    /// <summary>Time after a long release before renewed full throttle is recorded (boost build-up).</summary>
    public const int SettleMs = 1000;

    /// <summary>Releases shorter than this (e.g. a gear change) do not restart settling.</summary>
    public const int ShortLiftMs = 500;

    private float[] _powerByBucket = Array.Empty<float>();

    // Pass values per bucket (ring): bucket i owns [i * PassesPerBucket, +PassesPerBucket).
    // The slot before _passNext[i] is the pass in progress.
    private float[] _passValues = Array.Empty<float>();
    private int[] _passCount = Array.Empty<int>();
    private int[] _passNext = Array.Empty<int>();

    // Samples of the pass in progress per bucket (ring): bucket i owns [i * SamplesPerPass, +SamplesPerPass).
    private float[] _passSamples = Array.Empty<float>();
    private int[] _passSampleCount = Array.Empty<int>();
    private int[] _passSampleNext = Array.Empty<int>();

    // Segment = one gear within one full-throttle run. A bucket's pass in
    // progress belongs to the segment stored here; a sample from a newer
    // segment starts a new pass.
    private int[] _bucketSegment = Array.Empty<int>();
    private int _segment;

    private float _maxRpm;
    private float _maxPowerW;
    private float _maxPowerRpm;
    private bool _dirty;
    private int _version;

    // Full-throttle state (see Observe).
    private bool _hasObserved;
    private uint _lastObservedMs;
    private bool _fullThrottle;
    private bool _hasRelease;
    private uint _releasedAtMs;
    private bool _settled;
    private uint _settleAtMs;
    private byte _lastGear;
    private bool _gearSettling;
    private uint _gearChangedAtMs;

    public float MaxRpm => _maxRpm;

    /// <summary>
    /// Highest engine RPM reached at full throttle with the clutch engaged in
    /// a forward gear, 0 until then. FH6's limiter cuts in below
    /// <see cref="MaxRpm"/> (<c>EngineMaxRpm</c>), so this is the RPM a gear
    /// really tops out at once the driver has hit the limiter.
    /// </summary>
    public float ReachedRpm { get; private set; }

    public float MaxPowerW => _maxPowerW;

    public float MaxPowerPs => _maxPowerW / WattsPerPs;

    /// <summary>
    /// RPM at which the max power is shown (bucket midpoint — buckets are
    /// <see cref="BucketRpm"/> wide, so this is an estimate at bucket
    /// resolution). 0 until a sample arrived.
    /// </summary>
    public float MaxPowerRpm => _maxPowerRpm;

    public bool IsDirty
    {
        get => _dirty;
        set => _dirty = value;
    }

    /// <summary>
    /// Increments whenever the curve changes (accepted sample, configure, reset).
    /// Lets consumers like <see cref="ShiftPointAdvisor"/> cache derived results
    /// without touching <see cref="IsDirty"/>, which the UI owns.
    /// </summary>
    public int Version => _version;

    public int BucketCount => _powerByBucket.Length;

    /// <summary>Per-bucket power in watts (median of recent passes). 0 means the bucket has no sample.</summary>
    public IReadOnlyList<float> Buckets => _powerByBucket;

    /// <summary>Reconfigures buckets if max RPM changed (e.g. different car). Resets all data.</summary>
    public void Configure(float maxRpm)
    {
        if (maxRpm <= 0 || Math.Abs(maxRpm - _maxRpm) < 1f)
        {
            return;
        }

        _maxRpm = maxRpm;
        AllocateBuckets((int)(maxRpm / BucketRpm) + 1);
        ReachedRpm = 0;
        _maxPowerW = 0;
        _maxPowerRpm = 0;
        EndRun();
        _dirty = true;
        _version++;
    }

    /// <summary>
    /// Drops all sampled data and forgets the configured max RPM, so the next
    /// <see cref="Configure"/> call re-initializes from scratch. Used on car
    /// switch: two cars may share a redline, so <c>Configure</c> alone would
    /// keep the previous car's curve.
    /// </summary>
    public void Reset()
    {
        AllocateBuckets(0);
        _maxRpm = 0;
        ReachedRpm = 0;
        _maxPowerW = 0;
        _maxPowerRpm = 0;
        EndRun();
        _dirty = true;
        _version++;
    }

    /// <summary>
    /// Records one power sample into its bucket, without the settle rules.
    /// All samples between telemetry runs belong to one pass per bucket.
    /// Returns false when the curve is not configured or the power is not positive.
    /// </summary>
    public bool AddSample(float rpm, float powerW)
    {
        if (_powerByBucket.Length == 0 || rpm < 0 || !(powerW > 0f))
        {
            return false;
        }

        Record(BucketIndex(rpm), powerW);
        return true;
    }

    /// <summary>
    /// Records one telemetry packet. Call once per UI frame with the latest
    /// packet; a packet already seen (same timestamp) changes nothing.
    /// </summary>
    public void Observe(Fh6Packet packet)
    {
        if (_powerByBucket.Length == 0 || packet.CurrentEngineRpm < 0f)
        {
            return;
        }

        if (_hasObserved && packet.TimestampMs == _lastObservedMs)
        {
            return; // the UI re-reads the latest packet every frame
        }

        bool gearChanged = _hasObserved && packet.Gear != _lastGear;
        _hasObserved = true;
        _lastObservedMs = packet.TimestampMs;
        _lastGear = packet.Gear;
        if (gearChanged)
        {
            _gearSettling = true;
            _gearChangedAtMs = packet.TimestampMs;
            _segment++;
        }

        // Throttle state first, so a lift is noticed even while the samples
        // themselves are skipped below (e.g. lifting with the clutch held).
        if (packet.Accel < FullThrottleAccel)
        {
            if (_fullThrottle)
            {
                _fullThrottle = false;
                _hasRelease = true;
                _releasedAtMs = packet.TimestampMs;
            }

            return;
        }

        if (!_fullThrottle)
        {
            StartRun(packet.TimestampMs);
        }

        if (packet.Clutch != 0 || !GearRatioTracker.IsLearnableGear(packet.Gear))
        {
            return; // clutch in, neutral or reverse: no drive, power reading is meaningless
        }

        if (_gearSettling)
        {
            if (ElapsedMs(_gearChangedAtMs, packet.TimestampMs) < GearChangeSettleMs)
            {
                return; // power is cut or recovering right after the shift
            }

            _gearSettling = false;
        }

        // Before the boost wait, which only matters for power: a fast 1st
        // gear can hit the limiter within that second.
        ReachedRpm = Math.Max(ReachedRpm, packet.CurrentEngineRpm);

        if (!_settled)
        {
            if (ElapsedMs(_settleAtMs, packet.TimestampMs) < 0)
            {
                return; // boost still building
            }

            _settled = true;
        }

        if (!(packet.PowerWatts > 0f))
        {
            return;
        }

        Record(BucketIndex(packet.CurrentEngineRpm), packet.PowerWatts);
    }

    /// <summary>
    /// Forgets the current full-throttle run, so the next full throttle waits
    /// for boost to build again. Call when telemetry goes stale (menu, loading).
    /// </summary>
    public void EndRun()
    {
        _segment++;
        _hasObserved = false; // the game's clock may restart; forget the last timestamp and gear
        _gearSettling = false;
        _fullThrottle = false;
        _hasRelease = false;
        _settled = false;
    }

    /// <summary>
    /// Power at an RPM, interpolated between the nearest sampled buckets on
    /// either side. A bucket with no sample (value 0) is unknown, not zero
    /// power: it is bridged rather than read as a dip. Returns 0 below the
    /// first sampled bucket and above the last one, where there is no data.
    /// </summary>
    public float PowerAt(float rpm)
    {
        int len = _powerByBucket.Length;
        if (len == 0 || rpm < 0f)
        {
            return 0f;
        }

        float position = Math.Min(rpm / BucketRpm, len - 1);
        int lower = (int)position;
        while (lower >= 0 && _powerByBucket[lower] <= 0f)
        {
            lower--;
        }

        if (lower < 0)
        {
            return 0f;
        }

        if (position - lower <= 0f)
        {
            return _powerByBucket[lower];
        }

        int upper = lower + 1;
        while (upper < len && _powerByBucket[upper] <= 0f)
        {
            upper++;
        }

        if (upper >= len)
        {
            return 0f;
        }

        float fraction = (position - lower) / (upper - lower);
        return _powerByBucket[lower] + (_powerByBucket[upper] - _powerByBucket[lower]) * fraction;
    }

    public static float WattsToPs(float watts) => watts / WattsPerPs;

    private void AllocateBuckets(int count)
    {
        _powerByBucket = new float[count];
        _passValues = new float[count * PassesPerBucket];
        _passCount = new int[count];
        _passNext = new int[count];
        _passSamples = new float[count * SamplesPerPass];
        _passSampleCount = new int[count];
        _passSampleNext = new int[count];
        _bucketSegment = new int[count];
        Array.Fill(_bucketSegment, -1);
    }

    private void StartRun(uint nowMs)
    {
        _fullThrottle = true;
        _segment++;

        // A short lift (gear change) keeps the boost as it was: settled stays
        // settled, and a wait still in progress keeps its deadline. After a
        // long lift, wait for the boost to build again.
        bool shortLift = _hasRelease && ElapsedMs(_releasedAtMs, nowMs) < ShortLiftMs;
        if (!shortLift)
        {
            _settled = false;
            _settleAtMs = unchecked(nowMs + (uint)SettleMs);
        }
    }

    /// <summary>
    /// Adds a sample to the bucket's pass in progress (starting a new pass in a
    /// new segment), sets the pass value to the median of its samples, and the
    /// bucket to the median of its pass values. Consumers are notified
    /// (<see cref="Version"/>, <see cref="IsDirty"/>) only when the bucket's
    /// shown value changes.
    /// </summary>
    private void Record(int idx, float powerW)
    {
        if (_bucketSegment[idx] != _segment || _passCount[idx] == 0)
        {
            _bucketSegment[idx] = _segment;
            _passNext[idx] = (_passNext[idx] + 1) % PassesPerBucket;
            _passCount[idx] = Math.Min(_passCount[idx] + 1, PassesPerBucket);
            _passSampleCount[idx] = 0;
            _passSampleNext[idx] = 0;
        }

        int sampleBase = idx * SamplesPerPass;
        _passSamples[sampleBase + _passSampleNext[idx]] = powerW;
        _passSampleNext[idx] = (_passSampleNext[idx] + 1) % SamplesPerPass;
        _passSampleCount[idx] = Math.Min(_passSampleCount[idx] + 1, SamplesPerPass);

        int passBase = idx * PassesPerBucket;
        int current = (_passNext[idx] + PassesPerBucket - 1) % PassesPerBucket;
        _passValues[passBase + current] = Median(_passSamples.AsSpan(sampleBase, _passSampleCount[idx]));

        float value = Median(_passValues.AsSpan(passBase, _passCount[idx]));
        if (value == _powerByBucket[idx])
        {
            return;
        }

        _powerByBucket[idx] = value;
        RecalculateMaxPower();
        _dirty = true;
        _version++;
    }

    /// <summary>Median of a short span (at most <see cref="SamplesPerPass"/> values).</summary>
    private static float Median(ReadOnlySpan<float> values)
    {
        Span<float> sorted = stackalloc float[SamplesPerPass];
        int count = values.Length;
        for (int i = 0; i < count; i++)
        {
            float value = values[i];
            int j = i - 1;
            while (j >= 0 && sorted[j] > value)
            {
                sorted[j + 1] = sorted[j];
                j--;
            }

            sorted[j + 1] = value;
        }

        return count % 2 == 1
            ? sorted[count / 2]
            : (sorted[count / 2 - 1] + sorted[count / 2]) / 2f;
    }

    /// <summary>
    /// Milliseconds from <paramref name="startMs"/> to <paramref name="nowMs"/>,
    /// correct across the U32 timestamp wrap. Negative values mean "not yet".
    /// </summary>
    private static long ElapsedMs(uint startMs, uint nowMs)
    {
        uint delta = unchecked(nowMs - startMs);
        return delta > int.MaxValue ? -(long)(uint.MaxValue - delta) - 1 : delta;
    }

    private int BucketIndex(float rpm)
    {
        int idx = (int)(rpm / BucketRpm);
        return Math.Min(idx, _powerByBucket.Length - 1);
    }

    private void RecalculateMaxPower()
    {
        _maxPowerW = 0;
        _maxPowerRpm = 0;
        for (int idx = 0; idx < _powerByBucket.Length; idx++)
        {
            if (_powerByBucket[idx] > _maxPowerW)
            {
                _maxPowerW = _powerByBucket[idx];
                _maxPowerRpm = Math.Min(_maxRpm, idx * BucketRpm + BucketRpm / 2f);
            }
        }
    }
}
