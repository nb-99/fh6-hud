namespace Fh6Hud.Telemetry;

/// <summary>
/// Computes the optimal upshift RPM per gear from the learned power curve and
/// gear ratios. At a given road speed, wheel torque is proportional to engine
/// power (wheel speed is fixed by road speed), so the fastest gear is simply
/// the one making more power. The optimal upshift from gear <c>n</c> is
/// therefore the RPM where the power in the current gear falls to the power
/// the engine would make after the shift:
/// <c>P(rpm) &lt;= P(rpm * ratio_{n+1} / ratio_n)</c>. If the curves never
/// cross, shifting at redline is optimal.
/// </summary>
/// <remarks>
/// Results are only produced once both gear ratios and the relevant power
/// curve regions have been sampled (a few full-throttle pulls); until then
/// <see cref="GetShiftRpm"/> returns null and the indicator stays off rather
/// than guessing. Advice is meaningless for D/R/N/P (the actual gear is
/// unknown in D) and for the top gear (no next gear to compare against).
/// </remarks>
public sealed class ShiftPointAdvisor
{
    private const float StepRpm = 25f;

    /// <summary>RPM band below the shift point that keeps the indicator latched.</summary>
    private const float HysteresisRpm = 150f;

    /// <summary>Minimum relative power gain before a downshift is suggested (keeps the near-boundary from flickering).</summary>
    private const float PowerDeadband = 0.015f;

    /// <summary>
    /// Headroom kept below the lower gear's shift point before a downshift is
    /// suggested. Without it, cars whose power keeps rising to redline put the
    /// downshift threshold exactly at the RPM you land on after an upshift at
    /// the limiter — the HUD would advise shifting straight back down and
    /// bouncing the limiter again. A little less power in the higher gear is
    /// better than that.
    /// </summary>
    private const float DownshiftSafetyMarginRpm = 400f;

    /// <summary>
    /// Share of the rev range at the top that must have power data before the
    /// redline counts as a proven shift point (no crossover found). 10% is
    /// reachable without bouncing the limiter; a crossover hidden in that band
    /// is advised at the redline, a little late, where both gears make nearly
    /// the same power.
    /// </summary>
    public const float RedlineCoverageFraction = 0.10f;

    private readonly PowerCurveTracker _curve;
    private readonly GearRatioTracker _ratios;
    private readonly Dictionary<int, float> _shiftRpmByGear = new();

    // Gears whose shift point waits only for power data near the redline.
    private readonly HashSet<int> _revHigherGears = new();

    private int _computedCurveVersion = -1;
    private int _computedRatioVersion = -1;
    private float _computedMaxRpm = -1f;
    private bool _latched;
    private int _latchedGear;
    private bool _downLatched;
    private int _downLatchedGear;

    public ShiftPointAdvisor(PowerCurveTracker curve, GearRatioTracker ratios)
    {
        _curve = curve;
        _ratios = ratios;
    }

    /// <summary>
    /// Recomputes per-gear shift points when the curve or ratios changed since
    /// the last call. Cheap no-op while inputs are unchanged.
    /// </summary>
    public void Recalculate(float maxRpm)
    {
        if (_computedCurveVersion == _curve.Version
            && _computedRatioVersion == _ratios.Version
            && Math.Abs(_computedMaxRpm - maxRpm) < 1f)
        {
            return;
        }

        _computedCurveVersion = _curve.Version;
        _computedRatioVersion = _ratios.Version;
        _computedMaxRpm = maxRpm;
        _shiftRpmByGear.Clear();
        _revHigherGears.Clear();

        if (maxRpm <= 0f || _curve.MaxPowerW <= 0f || _curve.BucketCount == 0)
        {
            return;
        }

        float peakRpm = PeakPowerRpm();
        for (int gear = 1; gear < GearRatioTracker.MaxForwardGear; gear++)
        {
            float? shift = ComputeShiftRpm(gear, peakRpm, maxRpm);
            if (shift is { } rpm)
            {
                _shiftRpmByGear[gear] = rpm;
            }
        }
    }

    /// <summary>Optimal upshift RPM for the gear, or null when there is not enough data yet.</summary>
    public float? GetShiftRpm(int gear) =>
        _shiftRpmByGear.TryGetValue(gear, out var rpm) ? rpm : null;

    /// <summary>
    /// Whether the upshift <paramref name="gear"/> → <paramref name="gear"/> + 1
    /// has a shift point and, if not, the first input still missing: the
    /// current gear's ratio, the next gear's ratio, power data near the
    /// redline (with the RPM to reach), or other full-throttle power data.
    /// Reflects the last <see cref="Recalculate"/>.
    /// </summary>
    public ShiftLearningStatus GetLearningStatus(int gear)
    {
        if (!GearRatioTracker.IsLearnableGear((byte)gear) || gear >= GearRatioTracker.MaxForwardGear)
        {
            return ShiftLearningStatus.NotApplicable;
        }

        if (GetShiftRpm(gear) is not null)
        {
            return new ShiftLearningStatus(ShiftLearningStage.Learned, NextGearSeen: true);
        }

        bool nextGearSeen = _ratios.HighestGearSeen > gear;
        if (_ratios.GetRatio(gear) is null)
        {
            return new ShiftLearningStatus(ShiftLearningStage.CurrentGearRatio, nextGearSeen);
        }

        if (_ratios.GetRatio(gear + 1) is null)
        {
            return new ShiftLearningStatus(ShiftLearningStage.NextGearRatio, nextGearSeen);
        }

        return _revHigherGears.Contains(gear)
            ? new ShiftLearningStatus(ShiftLearningStage.RevHigher, nextGearSeen, RevTargetRpm(_computedMaxRpm))
            : new ShiftLearningStatus(ShiftLearningStage.PowerCurve, nextGearSeen);
    }

    /// <summary>
    /// RPM that, reached once at full throttle, gives the power curve enough
    /// data near the redline (see <see cref="RedlineCoverageFraction"/>);
    /// rounded up to the curve's bucket size.
    /// </summary>
    public static float RevTargetRpm(float maxRpm) =>
        MathF.Ceiling(MathF.Round(maxRpm * (1f - RedlineCoverageFraction)) / PowerCurveTracker.BucketRpm) * PowerCurveTracker.BucketRpm;

    /// <summary>
    /// Whether the driver should upshift now. Latches with a hysteresis band
    /// so the indicator does not flicker when RPM hovers around the shift point.
    /// </summary>
    public bool ShouldUpshift(int gear, float currentRpm)
    {
        float? shiftRpm = GetShiftRpm(gear);
        if (shiftRpm is not { } threshold)
        {
            _latched = false;
            return false;
        }

        if (_latched && (_latchedGear != gear || currentRpm < threshold - HysteresisRpm))
        {
            _latched = false;
        }

        if (!_latched && currentRpm >= threshold)
        {
            _latched = true;
            _latchedGear = gear;
        }

        return _latched;
    }

    /// <summary>Drops the latches; learned data and cached shift points are kept.</summary>
    public void ResetLatch()
    {
        _latched = false;
        _downLatched = false;
    }

    /// <summary>
    /// Drops the latches and the cached per-gear shift points, so no advice
    /// derived from cleared learned data survives until the next
    /// <see cref="Recalculate"/> (used by a manual reset of learned data).
    /// </summary>
    public void Reset()
    {
        ResetLatch();
        _shiftRpmByGear.Clear();
        _revHigherGears.Clear();
        _computedCurveVersion = -1;
        _computedRatioVersion = -1;
        _computedMaxRpm = -1f;
    }

    /// <summary>
    /// RPM in the gear at or below which downshifting produces more power.
    /// This is the lower gear's optimal shift point seen from this gear
    /// (<c>shiftRpm(g-1) · ratio_g / ratio_{g-1}</c>), kept
    /// <see cref="DownshiftSafetyMarginRpm"/> below that shift point: a
    /// downshift within the zone can neither bump the rev limiter nor land
    /// past the lower gear's own shift point (where you would immediately
    /// need to upshift again). Null when the required data is not learned
    /// yet, for gear 1, or in non-learnable gears (D/R/N/P).
    /// </summary>
    public float? GetDownshiftRpm(int gear)
    {
        if (!GearRatioTracker.IsLearnableGear((byte)gear) || gear <= 1)
        {
            return null;
        }

        float? upshiftPoint = GetShiftRpm(gear - 1);
        float? currentRatio = _ratios.GetRatio(gear);
        float? lowerRatio = _ratios.GetRatio(gear - 1);
        if (upshiftPoint is not { } up
            || up <= DownshiftSafetyMarginRpm
            || currentRatio is not > 0f
            || lowerRatio is not > 0f)
        {
            return null;
        }

        // The road speed at which the lower gear reaches (a safety margin
        // before) its shift point, expressed as the RPM this gear would show
        // at that same speed. The margin guarantees the post-shift RPM lands
        // comfortably below the lower gear's shift point and its redline.
        return (up - DownshiftSafetyMarginRpm) * (currentRatio.Value / lowerRatio.Value);
    }

    /// <summary>
    /// Whether the driver should downshift now: the lower gear must make
    /// meaningfully more power at the post-shift RPM without immediately
    /// needing to shift back up. Latches with a hysteresis band like the
    /// upshift advice.
    /// </summary>
    public bool ShouldDownshift(int gear, float currentRpm)
    {
        float? downRpm = GetDownshiftRpm(gear);
        if (downRpm is not { } threshold)
        {
            _downLatched = false;
            return false;
        }

        if (_downLatched && _downLatchedGear == gear)
        {
            // Latched: only release well above the threshold.
            if (currentRpm <= threshold + HysteresisRpm)
            {
                return true;
            }

            _downLatched = false;
            return false;
        }

        if (currentRpm <= threshold && HasDownshiftPowerGain(gear, currentRpm))
        {
            _downLatched = true;
            _downLatchedGear = gear;
            return true;
        }

        _downLatched = false;
        return false;
    }

    /// <summary>
    /// True when the lower gear makes at least <see cref="PowerDeadband"/> more
    /// power at the post-downshift RPM than the current gear makes now. The
    /// deadband keeps the advice quiet near the boundary where the two powers
    /// are nearly equal (e.g. flat power curves).
    /// </summary>
    private bool HasDownshiftPowerGain(int gear, float rpm)
    {
        float lowerRatio = _ratios.GetRatio(gear - 1)!.Value;
        float currentRatio = _ratios.GetRatio(gear)!.Value;
        float powerNow = PowerAt(rpm);
        float powerAfter = PowerAt(rpm * (lowerRatio / currentRatio));
        return powerNow > 0f
            && powerAfter > 0f
            && powerAfter > powerNow * (1f + PowerDeadband);
    }

    private float? ComputeShiftRpm(int gear, float peakRpm, float maxRpm)
    {
        float? ratioCurrent = _ratios.GetRatio(gear);
        float? ratioNext = _ratios.GetRatio(gear + 1);
        if (ratioCurrent is not > 0f || ratioNext is not > 0f)
        {
            return null;
        }

        float stepDown = ratioNext.Value / ratioCurrent.Value;
        if (stepDown >= 1f)
        {
            return null; // inconsistent samples (e.g. mid-relearn); wait for clean data
        }

        // Before the power peak, power still rises with RPM, so a crossover is
        // impossible there — scan from the peak toward redline. Stop at the
        // last sampled bucket: past it the curve is unknown, so "no crossover"
        // there means "no data", not "redline is optimal".
        int lastSampled = LastSampledBucket();
        if (lastSampled < 0)
        {
            return null;
        }

        // Lowest sampled bucket: below it the curve is unknown. Low revs are
        // rarely sampled (launch boost settling, the skip after each shift),
        // and the 1→2 upshift lands lowest of all.
        int firstSampled = FirstSampledBucket();
        float firstSampledRpm = firstSampled * PowerCurveTracker.BucketRpm;
        float lowestSampledPower = _curve.Buckets[firstSampled];

        float scanEndRpm = Math.Min(maxRpm, lastSampled * PowerCurveTracker.BucketRpm);
        for (float rpm = Math.Max(peakRpm, PowerCurveTracker.BucketRpm); rpm <= scanEndRpm; rpm += StepRpm)
        {
            float powerNow = PowerAt(rpm);
            if (powerNow <= 0f)
            {
                continue; // current-gear region not sampled yet; keep scanning
            }

            float landingRpm = rpm * stepDown;
            float powerAfter = PowerAt(landingRpm);
            if (powerAfter <= 0f)
            {
                // The post-shift RPM is below the sampled range. Below the
                // peak, power rises with RPM, so the next gear makes at most
                // the lowest sampled power there. While the current gear
                // makes at least that much, shifting cannot pay off yet: keep
                // scanning. Otherwise it is unknown: refuse to guess.
                if (landingRpm < firstSampledRpm && firstSampledRpm < peakRpm && powerNow >= lowestSampledPower)
                {
                    continue;
                }

                return null;
            }

            // Shift only when the next gear makes strictly more power: equal
            // power means no benefit, and treating it as a crossover would
            // make flat power curves "shift at idle".
            if (powerNow < powerAfter)
            {
                return rpm;
            }
        }

        // No crossover: redline is optimal for this gear, but only if the curve
        // was actually sampled up to near the redline. Otherwise the scan
        // skipped the unknown range and "no crossover" means "no data yet".
        // "Redline" is the highest RPM the engine reached at full throttle:
        // FH6's limiter cuts in below EngineMaxRpm, so a point at
        // EngineMaxRpm could never be reached. The bottom of the top sampled
        // bucket was reached for sure.
        float reachedRpm = lastSampled * PowerCurveTracker.BucketRpm;
        if (reachedRpm >= RevTargetRpm(maxRpm))
        {
            return Math.Min(maxRpm, reachedRpm);
        }

        _revHigherGears.Add(gear);
        return null;
    }

    /// <summary>Power at an RPM across unsampled gaps; 0 where the curve has no data.</summary>
    private float PowerAt(float rpm) => _curve.PowerAt(rpm);

    /// <summary>Index of the lowest bucket with power data, or -1 when the curve is empty.</summary>
    private int FirstSampledBucket()
    {
        var buckets = _curve.Buckets;
        for (int i = 0; i < buckets.Count; i++)
        {
            if (buckets[i] > 0f)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Index of the highest bucket with power data, or -1 when the curve is empty.</summary>
    private int LastSampledBucket()
    {
        var buckets = _curve.Buckets;
        for (int i = buckets.Count - 1; i >= 0; i--)
        {
            if (buckets[i] > 0f)
            {
                return i;
            }
        }

        return -1;
    }

    private float PeakPowerRpm()
    {
        var buckets = _curve.Buckets;
        int peakIndex = 0;
        for (int i = 1; i < buckets.Count; i++)
        {
            if (buckets[i] > buckets[peakIndex])
            {
                peakIndex = i;
            }
        }

        return peakIndex * PowerCurveTracker.BucketRpm;
    }
}
