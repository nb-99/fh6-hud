namespace Fh6Hud.Telemetry;

/// <summary>
/// Times a fixed distance from a standing start (e.g. the quarter mile).
/// The distance is summed up from speed, so it does not depend on how the
/// game counts <c>DistanceTraveled</c> outside races. Stopping re-arms it.
/// </summary>
public sealed class DistanceTimer : IntervalTimer
{
    /// <summary>Below this the car counts as stopped.</summary>
    private const float StoppedKmh = 1f;

    /// <summary>The clock starts here, like the 0-100 timer's.</summary>
    private const float LaunchKmh = 3f;

    private readonly float _targetM;
    private Fh6Packet? _previous;
    private bool _armed;
    private uint _startTimestampMs;

    public DistanceTimer(float targetM, string label)
        : base(label)
    {
        _targetM = targetM;
    }

    public override void Update(Fh6Packet packet)
    {
        if (_previous is { } last && IsInterrupted(last.TimestampMs, packet.TimestampMs))
        {
            Interrupt();
            _armed = false;
        }

        if (packet.SpeedKmh < StoppedKmh)
        {
            Reset();
            _armed = true;
        }
        else if (_armed && packet.SpeedKmh >= LaunchKmh)
        {
            _armed = false;
            _startTimestampMs = packet.TimestampMs;
            CurrentState = State.Running;
        }
        else if (CurrentState == State.Running && _previous is { } previous)
        {
            AddDistance(previous, packet);
            Elapsed = ElapsedSince(_startTimestampMs, packet.TimestampMs);
            if (DistanceM >= _targetM)
            {
                Complete();
            }
        }

        _previous = packet;
    }
}
