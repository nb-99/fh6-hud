namespace Fh6Hud.Telemetry;

/// <summary>
/// Times an acceleration run between two speeds (e.g. 0-100, 100-200 km/h). The
/// clock starts the moment speed rises through the start threshold and stops at the target;
/// downward crossings never trigger a run, so braking cannot start a timer.
/// A run is re-armed only after speed drops below the start threshold (with a
/// small hysteresis band to ignore noise), and the best (minimum) elapsed time
/// across completed runs is retained.
/// </summary>
/// <remarks>
/// Elapsed time comes from the packet <c>TimestampMs</c> field. That clock keeps
/// running in menus and rewinds (seen in game), so a telemetry gap drops the run.
/// </remarks>
public sealed class SpeedIntervalTimer : IntervalTimer
{
    private readonly float _startKmh;
    private readonly float _reArmKmh;
    private readonly float _targetKmh;
    private float _previousSpeed = float.NaN;
    private uint _startTimestampMs;
    private uint _previousTimestampMs;

    public SpeedIntervalTimer(float startKmh, float targetKmh, float hysteresisKmh = 2f, string? label = null)
        : base(label ?? $"{(int)startKmh}-{(int)targetKmh}")
    {
        _startKmh = startKmh;
        _reArmKmh = startKmh - hysteresisKmh;
        _targetKmh = targetKmh;
    }

    public override void Update(Fh6Packet packet) => Update(packet.SpeedKmh, packet.TimestampMs);

    /// <summary>
    /// Advances the state machine with a speed sample from a packet.
    /// </summary>
    /// <param name="speedKmh">Current speed in km/h.</param>
    /// <param name="timestampMs">The packet's <c>TimestampMs</c> value.</param>
    public void Update(float speedKmh, uint timestampMs)
    {
        if (!float.IsNaN(_previousSpeed) && IsInterrupted(_previousTimestampMs, timestampMs))
        {
            Interrupt();
            _previousSpeed = float.NaN;
        }

        switch (CurrentState)
        {
            case State.Waiting:
                if (CrossedUpward(speedKmh, _startKmh))
                {
                    _startTimestampMs = timestampMs;
                    Elapsed = TimeSpan.Zero;
                    CurrentState = State.Running;
                }

                break;

            case State.Running:
                Elapsed = ElapsedSince(_startTimestampMs, timestampMs);
                if (speedKmh >= _targetKmh)
                {
                    Complete();
                }
                else if (speedKmh < _reArmKmh)
                {
                    Reset();
                }

                break;

            case State.Done:
                if (speedKmh < _reArmKmh)
                {
                    Reset();
                }

                break;
        }

        _previousSpeed = speedKmh;
        _previousTimestampMs = timestampMs;
    }

    private bool CrossedUpward(float current, float threshold)
    {
        if (float.IsNaN(_previousSpeed))
        {
            return false;
        }

        return _previousSpeed < threshold && current >= threshold;
    }
}
