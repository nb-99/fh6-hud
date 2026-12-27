using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>One corner of the <see cref="SuspensionPanel"/>: travel bar and bottom-out count.</summary>
public partial class SuspensionCorner : UserControl
{
    private const double BarWidth = 108;

    // Little travel left: the next bump may use it up.
    private const float NearLimit = 0.85f;

    private int _shownCount;

    public SuspensionCorner()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => LabelText.Text;
        set => LabelText.Text = value;
    }

    public void Update(SuspensionTracker.Corner corner)
    {
        // The hit is held longer than it lasts, so the bar is held full with it.
        Bar.Width = (corner.IsBottomed ? 1f : corner.Travel) * BarWidth;
        Bar.Fill = Brush(corner.IsBottomed ? "HotBrush" : corner.Travel >= NearLimit ? "TimingBrush" : "OkBrush");
        Card.BorderBrush = Brush(corner.IsBottomed ? "HotBrush" : "CardBorderBrush");
        StateText.Text = corner.IsBottomed ? "BOTTOM" : "";
        CountText.Foreground = Brush(corner.BottomOuts > 0 ? "TextBrush" : "MutedBrush");
        if (corner.BottomOuts != _shownCount)
        {
            _shownCount = corner.BottomOuts;
            CountText.Text = _shownCount.ToString(CultureInfo.InvariantCulture);
        }
    }

    private Brush Brush(string key) => (Brush)FindResource(key);
}
