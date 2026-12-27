namespace Fh6Hud.Telemetry;

/// <summary>
/// Suspension travel per corner and how often each corner bottomed out
/// (FEAT-4). FH6 normalizes travel so that 0 is fully extended and 1 is fully
/// compressed.
/// </summary>
/// <remarks>Feed each telemetry packet once.</remarks>
public sealed class SuspensionTracker
{
    /// <summary>Travel from which a corner counts as bottomed out.</summary>
    public const float BottomTravel = 0.98f;

    /// <summary>
    /// Travel a corner must drop below before it can count again, so one long
    /// compression that jitters around the limit stays one hit.
    /// </summary>
    public const float RearmTravel = 0.93f;

    /// <summary>A hit stays marked this long; the real one often lasts a single packet.</summary>
    public const uint HitHoldMs = 400;

    public Corner FrontLeft { get; } = new();

    public Corner FrontRight { get; } = new();

    public Corner RearLeft { get; } = new();

    public Corner RearRight { get; } = new();

    /// <summary>Returns true when at least one corner newly bottomed out.</summary>
    public bool Update(Fh6Packet packet)
    {
        uint now = packet.TimestampMs;
        bool hit = FrontLeft.Update(packet.NormalizedSuspensionTravelFrontLeft, now);
        hit |= FrontRight.Update(packet.NormalizedSuspensionTravelFrontRight, now);
        hit |= RearLeft.Update(packet.NormalizedSuspensionTravelRearLeft, now);
        hit |= RearRight.Update(packet.NormalizedSuspensionTravelRearRight, now);
        return hit;
    }

    /// <summary>Clears the counts, e.g. after a tuning change or a car switch.</summary>
    public void Reset()
    {
        FrontLeft.Reset();
        FrontRight.Reset();
        RearLeft.Reset();
        RearRight.Reset();
    }

    public sealed class Corner
    {
        private bool _compressed;
        private uint _lastBottomMs;

        /// <summary>0 = fully extended, 1 = fully compressed.</summary>
        public float Travel { get; private set; }

        /// <summary>Times this corner bottomed out since the last reset.</summary>
        public int BottomOuts { get; private set; }

        /// <summary>True while bottomed out and for <see cref="HitHoldMs"/> after.</summary>
        public bool IsBottomed { get; private set; }

        internal bool Update(float travel, uint nowMs)
        {
            Travel = Math.Clamp(travel, 0f, 1f);
            if (Travel >= BottomTravel)
            {
                bool hit = !_compressed;
                if (hit)
                {
                    BottomOuts++;
                }

                _compressed = true;
                IsBottomed = true;
                _lastBottomMs = nowMs;
                return hit;
            }

            if (Travel < RearmTravel)
            {
                _compressed = false;
            }

            if (unchecked(nowMs - _lastBottomMs) > HitHoldMs)
            {
                IsBottomed = false;
            }

            return false;
        }

        internal void Reset()
        {
            // _compressed stays: a corner that sits on its stop during the
            // reset has not hit it again.
            BottomOuts = 0;
            IsBottomed = false;
        }
    }
}
