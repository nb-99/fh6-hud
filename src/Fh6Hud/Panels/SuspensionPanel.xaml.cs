using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// Suspension travel per corner and how often each one bottomed out (FEAT-4),
/// for spring and ride-height tuning. Hidden by default.
/// </summary>
public partial class SuspensionPanel : PanelWindow
{
    public SuspensionPanel(HudState state)
        : base(state, PanelKeys.Suspension)
    {
        InitializeComponent();
    }

    protected override bool SupportsAutoHide => true;

    protected override float ActivityTolerance => 0.01f;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) => new(
        packet.NormalizedSuspensionTravelFrontLeft,
        packet.NormalizedSuspensionTravelFrontRight,
        packet.NormalizedSuspensionTravelRearLeft,
        packet.NormalizedSuspensionTravelRearRight);

    protected override void Render(Fh6Packet packet)
    {
        FrontLeft.Update(State.Suspension.FrontLeft);
        FrontRight.Update(State.Suspension.FrontRight);
        RearLeft.Update(State.Suspension.RearLeft);
        RearRight.Update(State.Suspension.RearRight);
    }
}
