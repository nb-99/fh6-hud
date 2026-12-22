namespace Fh6Hud.Telemetry;

/// <summary>
/// Times braking between two speeds (e.g. 100-0 km/h) and measures the braking
/// distance. A run starts when the speed falls through the start speed with
/// the brake pressed, and is dropped when the brake is released before the
/// target. The result stays until the next run starts.
/// </summary>
public sealed class BrakingTimer : IntervalTimer
{
    private readonly float _startKmh;
    private readonly float _targetKmh;
    private Fh6Packet? _previous;
    private uint _startTimestampMs;

    public BrakingTimer(float startKmh, float targetKmh, string label)
        : base(label)
    {
        _startKmh = startKmh;
        _targetKmh = targetKmh;
    }

    public override bool ShowsDistance => true;

    public override void Update(Fh6Packet packet)
    {
        if (_previous is { } previous)
        {
            if (IsInterrupted(previous.TimestampMs, packet.TimestampMs))
            {
                Interrupt();
            }
            else if (CurrentState == State.Running)
            {
                Advance(previous, packet);
            }
            else if (packet.Brake > 0 && previous.SpeedKmh >= _startKmh && packet.SpeedKmh < _startKmh)
            {
                Reset();
                _startTimestampMs = packet.TimestampMs;
                CurrentState = State.Running;
            }
        }

        _previous = packet;
    }

    private void Advance(Fh6Packet previous, Fh6Packet packet)
    {
        AddDistance(previous, packet);
        Elapsed = ElapsedSince(_startTimestampMs, packet.TimestampMs);
        if (packet.SpeedKmh <= _targetKmh)
        {
            Complete();
        }
        else if (packet.Brake == 0)
        {
            Reset();
        }
    }
}
