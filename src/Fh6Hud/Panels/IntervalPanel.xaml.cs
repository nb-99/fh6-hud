using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// The configured timers (FUNC-15), one row each: name, time, braking
/// distance, best. The color of a time says whether it is waiting, running or
/// done.
/// </summary>
public partial class IntervalPanel : PanelWindow
{
    private readonly SolidColorBrush _readyBrush;
    private readonly SolidColorBrush _timingBrush;
    private readonly SolidColorBrush _doneBrush;
    private readonly List<Row> _rows = [];

    public IntervalPanel(HudState state)
        : base(state, PanelKeys.Intervals)
    {
        InitializeComponent();

        _readyBrush = (SolidColorBrush)FindResource("ReadyBrush");
        _timingBrush = (SolidColorBrush)FindResource("TimingBrush");
        _doneBrush = (SolidColorBrush)FindResource("DoneBrush");
        foreach (var timer in state.Timers)
        {
            AddRow(timer);
        }
    }

    protected override bool SupportsAutoHide => true;

    protected override float ActivityTolerance => 0.5f;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) =>
        new(packet.SpeedKmh);

    protected override bool HasDataToShow(Fh6Packet packet) => _rows.Count > 0;

    protected override void Render(Fh6Packet packet)
    {
        foreach (var row in _rows)
        {
            Update(row);
        }
    }

    private void AddRow(IntervalTimer timer)
    {
        var name = AddCell(0, 12, "AccentBrush", HorizontalAlignment.Left);
        name.Text = timer.Label;
        var time = AddCell(1, 20, "ReadyBrush", HorizontalAlignment.Right);
        time.FontFamily = (FontFamily)FindResource("DigitFont");
        var distance = AddCell(2, 11, "SecondaryBrush", HorizontalAlignment.Right);
        if (timer.ShowsDistance)
        {
            // Room for "188 m", so the panel does not resize during a run.
            distance.MinWidth = 32;
            distance.Margin = new Thickness(8, 0, 0, 0);
        }

        var best = AddCell(3, 11, "SecondaryBrush", HorizontalAlignment.Right);
        best.Margin = new Thickness(8, 0, 0, 0);
        _rows.Add(new Row(timer, time, distance, best));
        Rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    }

    private TextBlock AddCell(int column, double fontSize, string brush, HorizontalAlignment alignment)
    {
        var cell = new TextBlock
        {
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)FindResource(brush),
            HorizontalAlignment = alignment,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetRow(cell, _rows.Count);
        Grid.SetColumn(cell, column);
        Rows.Children.Add(cell);
        return cell;
    }

    private void Update(Row row)
    {
        var timer = row.Timer;
        bool waiting = timer.CurrentState == IntervalTimer.State.Waiting;
        SetText(row.Time, waiting ? "--.--" : $"{timer.Elapsed.TotalSeconds:F2}");
        row.Time.Foreground = timer.CurrentState switch
        {
            IntervalTimer.State.Running => _timingBrush,
            IntervalTimer.State.Done => _doneBrush,
            _ => _readyBrush,
        };

        string best = timer.HasBest ? $"BEST {timer.BestElapsed.TotalSeconds:F2}" : "";
        if (timer.ShowsDistance)
        {
            SetText(row.Distance, waiting ? "" : $"{timer.DistanceM:F0} m");
            best = timer.HasBest ? $"{best} / {timer.BestDistanceM:F0} m" : "";
        }

        SetText(row.Best, best);
    }

    private sealed record Row(IntervalTimer Timer, TextBlock Time, TextBlock Distance, TextBlock Best);
}
