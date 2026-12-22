namespace Fh6Hud.Telemetry;

/// <summary>
/// Compares the current lap with the best lap of the race at the same lap
/// distance (FEAT-1). Lap times come from the game; this class only records
/// time over distance, because Data Out has no split times.
/// </summary>
public sealed class LapTracker
{
    /// <summary>Distance between two recorded points of a lap.</summary>
    private const float PointSpacingM = 5f;

    /// <summary>
    /// A lap first seen later than this was joined part-way (HUD started
    /// mid-lap), so its start distance is unknown.
    /// </summary>
    private const float MaxLapStartSeconds = 1f;

    private readonly List<LapPoint> _points = [];
    private LapPoint[] _reference = [];
    private int _referenceLap;
    private bool _complete;
    private float _startDistance;
    private Fh6Packet? _previous;

    /// <summary>True during a race; the game sends no lap data in free roam.</summary>
    public static bool IsInRace(Fh6Packet packet) => packet.CurrentLap > 0f || packet.RacePosition > 0;

    /// <summary>
    /// Seconds behind (positive) or ahead of (negative) the best recorded lap;
    /// null until a full lap was recorded and while the current one is partial.
    /// </summary>
    public float? DeltaSeconds { get; private set; }

    /// <summary>Distance driven in the current lap, in meters.</summary>
    public float LapDistanceM { get; private set; }

    /// <summary>Length of the recorded best lap in meters; 0 when there is none.</summary>
    public float ReferenceLengthM => _reference.Length == 0 ? 0f : _reference[^1].DistanceM;

    /// <summary>Time of the recorded best lap in seconds; 0 when there is none.</summary>
    public float ReferenceSeconds => _reference.Length == 0 ? 0f : _reference[^1].Seconds;

    /// <summary>Advances the tracker with a new packet.</summary>
    public void Update(Fh6Packet packet)
    {
        if (!IsInRace(packet))
        {
            Reset();
            return;
        }

        // The race clock is back at the start: a new or restarted race. The lap
        // number may be the same as before, so it cannot tell.
        if (packet.CurrentRaceTime <= MaxLapStartSeconds && _previous?.CurrentRaceTime > MaxLapStartSeconds)
        {
            Reset();
        }

        // After a rolling start the lap clock restarts at the line, with the
        // same lap number. The clock also falls in a rewind, but then the car
        // moves back too.
        if (_previous is not { } previous
            || packet.LapNumber != previous.LapNumber
            || (packet.CurrentLap <= MaxLapStartSeconds
                && packet.CurrentLap < previous.CurrentLap
                && packet.DistanceTraveled >= previous.DistanceTraveled))
        {
            StartLap(packet);
        }

        LapDistanceM = packet.DistanceTraveled - _startDistance;

        // A rewind moves the car back: forget what was recorded beyond this
        // point.
        int keep = _points.Count;
        while (keep > 0 && _points[keep - 1].DistanceM > LapDistanceM)
        {
            keep--;
        }

        _points.RemoveRange(keep, _points.Count - keep);
        if (_points.Count == 0 || LapDistanceM - _points[^1].DistanceM >= PointSpacingM)
        {
            _points.Add(new LapPoint(LapDistanceM, packet.CurrentLap));
        }

        DeltaSeconds = _complete && _reference.Length > 0
            ? packet.CurrentLap - ReferenceSecondsAt(LapDistanceM)
            : null;
        _previous = packet;
    }

    /// <summary>Forgets the race, including the recorded best lap.</summary>
    public void Reset()
    {
        _points.Clear();
        _reference = [];
        _previous = null;
        LapDistanceM = 0f;
        DeltaSeconds = null;
    }

    private void StartLap(Fh6Packet packet)
    {
        if (_previous is { } last)
        {
            if (packet.LapNumber == last.LapNumber + 1)
            {
                FinishLap(last);
            }
            else if (packet.LapNumber <= _referenceLap)
            {
                // A rewind to before the recorded lap ended.
                _reference = [];
            }
        }

        _points.Clear();
        _startDistance = packet.DistanceTraveled;
        _complete = packet.CurrentLap <= MaxLapStartSeconds;
    }

    private void FinishLap(Fh6Packet last)
    {
        if (!_complete || (_reference.Length > 0 && last.CurrentLap >= ReferenceSeconds))
        {
            return;
        }

        _points.Add(new LapPoint(last.DistanceTraveled - _startDistance, last.CurrentLap));
        _reference = [.. _points];
        _referenceLap = last.LapNumber;
    }

    /// <summary>
    /// The best lap's time at a lap distance. Past its end (a slightly wider
    /// line makes a longer lap) the final time counts.
    /// </summary>
    private float ReferenceSecondsAt(float distanceM)
    {
        int low = 0;
        int high = _reference.Length - 1;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_reference[middle].DistanceM < distanceM)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        LapPoint after = _reference[low];
        if (low == 0 || after.DistanceM <= distanceM)
        {
            return after.Seconds;
        }

        LapPoint before = _reference[low - 1];
        float share = (distanceM - before.DistanceM) / (after.DistanceM - before.DistanceM);
        return before.Seconds + share * (after.Seconds - before.Seconds);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    private readonly record struct LapPoint(float DistanceM, float Seconds);
}
