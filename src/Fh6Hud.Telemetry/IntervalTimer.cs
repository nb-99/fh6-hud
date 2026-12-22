namespace Fh6Hud.Telemetry;

/// <summary>
/// One row of the timer panel: a run that starts and stops by itself from
/// telemetry, plus the best run so far. Subclasses decide what a run is.
/// </summary>
public abstract class IntervalTimer
{
    public enum State
    {
        Waiting,
        Running,
        Done,
    }

    /// <summary>
    /// A larger step between two packets means packets are missing (a menu, a
    /// rewind), so distance can no longer be summed up from speed.
    /// </summary>
    private const uint MaxPacketGapMs = 1000;

    protected IntervalTimer(string label)
    {
        Label = label;
    }

    /// <summary>Name shown in the panel, e.g. "0-100".</summary>
    public string Label { get; }

    public State CurrentState { get; protected set; } = State.Waiting;

    /// <summary>Live elapsed time while running; the frozen result when done.</summary>
    public TimeSpan Elapsed { get; protected set; }

    /// <summary>Best (minimum) completed-run time; zero if no run has completed.</summary>
    public TimeSpan BestElapsed { get; private set; }

    public bool HasBest => BestElapsed > TimeSpan.Zero;

    /// <summary>True for timers whose distance is part of the result (braking).</summary>
    public virtual bool ShowsDistance => false;

    /// <summary>Distance covered in the current run, in meters; 0 when not measured.</summary>
    public float DistanceM { get; protected set; }

    /// <summary>Distance of the best run, in meters; 0 when not measured.</summary>
    public float BestDistanceM { get; private set; }

    /// <summary>Advances the timer with a new packet.</summary>
    public abstract void Update(Fh6Packet packet);

    /// <summary>Drops the current run; the best stays.</summary>
    public virtual void Reset()
    {
        Elapsed = default;
        DistanceM = 0f;
        CurrentState = State.Waiting;
    }

    /// <summary>Clears the best run as well as the current one (used by the reset menu).</summary>
    public void ResetAll()
    {
        Reset();
        BestElapsed = default;
        BestDistanceM = 0f;
    }

    /// <summary>Ends the run with the current time and distance as its result.</summary>
    protected void Complete()
    {
        if (!HasBest || Elapsed < BestElapsed)
        {
            BestElapsed = Elapsed;
            BestDistanceM = DistanceM;
        }

        CurrentState = State.Done;
    }

    /// <summary>
    /// Elapsed time between two packet timestamps. Modular arithmetic keeps the
    /// delta correct across the U32 wrap (TimestampMs overflows to 0 eventually).
    /// </summary>
    protected static TimeSpan ElapsedSince(uint startMs, uint nowMs) =>
        TimeSpan.FromMilliseconds(unchecked(nowMs - startMs));

    /// <summary>
    /// Adds the distance between two packets to the run. Returns false when
    /// packets are missing in between, in which case the run is not valid.
    /// </summary>
    protected bool TryAddDistance(Fh6Packet previous, Fh6Packet packet)
    {
        uint stepMs = unchecked(packet.TimestampMs - previous.TimestampMs);
        if (stepMs > MaxPacketGapMs)
        {
            return false;
        }

        DistanceM += (previous.SpeedMs + packet.SpeedMs) / 2f * (stepMs / 1000f);
        return true;
    }
}
