namespace Fh6Hud.Telemetry;

/// <summary>What a single tire is doing, in rising order of priority.</summary>
public enum WheelGripState
{
    Grip,

    /// <summary>Past the grip limit, but neither spinning up nor locked (mostly sideways).</summary>
    Slide,

    /// <summary>Wheelspin: turning faster than the road under throttle.</summary>
    Spin,

    /// <summary>Lockup: turning slower than the road under brake or handbrake.</summary>
    Lock,
}
