using System.Windows.Controls;
using System.Windows.Media;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// 0-100 / 100-200 / 200-300 km/h interval timers with best times. The color
/// of a time says whether it is waiting, running or done.
/// </summary>
public partial class IntervalPanel : PanelWindow
{
    private readonly SolidColorBrush _readyBrush;
    private readonly SolidColorBrush _timingBrush;
    private readonly SolidColorBrush _doneBrush;

    public IntervalPanel(HudState state)
        : base(state, PanelKeys.Intervals)
    {
        InitializeComponent();

        _readyBrush = (SolidColorBrush)FindResource("ReadyBrush");
        _timingBrush = (SolidColorBrush)FindResource("TimingBrush");
        _doneBrush = (SolidColorBrush)FindResource("DoneBrush");
    }

    protected override bool SupportsAutoHide => true;

    protected override float ActivityTolerance => 0.5f;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) =>
        new(packet.SpeedKmh);

    protected override void Render(Fh6Packet packet)
    {
        UpdateIntervalRow(State.Timer0To100, T0_100_Time, T0_100_Best);
        UpdateIntervalRow(State.Timer100To200, T100_200_Time, T100_200_Best);
        UpdateIntervalRow(State.Timer200To300, T200_300_Time, T200_300_Best);
    }

    private void UpdateIntervalRow(SpeedIntervalTimer timer, TextBlock timeBlock, TextBlock bestBlock)
    {
        SetText(bestBlock, timer.HasBest ? $"BEST {timer.BestElapsed.TotalSeconds:F2}" : "");
        switch (timer.CurrentState)
        {
            case SpeedIntervalTimer.State.Waiting:
                SetText(timeBlock, "--.--");
                timeBlock.Foreground = _readyBrush;
                break;

            case SpeedIntervalTimer.State.Running:
                SetText(timeBlock, $"{timer.Elapsed.TotalSeconds:F2}");
                timeBlock.Foreground = _timingBrush;
                break;

            case SpeedIntervalTimer.State.Done:
                SetText(timeBlock, $"{timer.Elapsed.TotalSeconds:F2}");
                timeBlock.Foreground = _doneBrush;
                break;
        }
    }
}
