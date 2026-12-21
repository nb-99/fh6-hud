using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// Engine RPM with redline bar, the learned power curve, current/max power,
/// and the learned shift point. The title slot keeps a steady "SHIFT @ n" hint
/// with the learned upshift point; the live upshift/downshift cue is rendered
/// by <see cref="ShiftCuePanel"/>.
/// </summary>
public partial class EnginePanel : PanelWindow
{
    private readonly SolidColorBrush _accentBrush;
    private readonly SolidColorBrush _mutedBrush;
    private readonly SolidColorBrush _textBrush;
    private int _renderedPowerCurveVersion = -1;

    // Canvas size the curve points were last built for. A resize changes the
    // x/y scale, so the curve must be rebuilt even when the data is unchanged.
    private double _curveWidth = -1;

    // Inputs the axis grid was last built for; the grid is rebuilt only when
    // one of them changes (this runs on every render tick).
    private double _gridWidth = -1;
    private double _gridHeight = -1;
    private float _gridMaxRpm = -1;
    private float _gridMaxPowerW = -1;

    // Inputs the power band was last drawn for. The band follows the curve,
    // so it is checked on every curve change, but redrawn only when its RPM
    // range or the canvas size actually moved.
    private int _bandCurveVersion = -1;
    private PowerCurveAxis.PowerBand? _band;
    private double _bandWidth = -1;
    private double _bandHeight = -1;
    private float _bandMaxRpm = -1;

    // Top-speed cells, one entry per gear column; rebuilt when the number
    // of gears seen changes, otherwise only their texts are updated.
    private readonly List<(TextBlock Gear, TextBlock Speed)> _gearingCells = new();
    private string _loggedGearing = "";
    private byte _pullGear;
    private float _pullMaxKmh;
    private float _pullMaxRpm;

    public EnginePanel(HudState state)
        : base(state, PanelKeys.Engine)
    {
        InitializeComponent();

        _accentBrush = (SolidColorBrush)FindResource("AccentBrush");
        _mutedBrush = (SolidColorBrush)FindResource("MutedBrush");
        _textBrush = (SolidColorBrush)FindResource("TextBrush");
    }

    protected override bool SupportsAutoHide => true;

    // Idle RPM wobbles by a few revs; 25 RPM is a deliberate rev, not jitter.
    protected override float ActivityTolerance => 25f;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) =>
        new(packet.CurrentEngineRpm);

    protected override void Render(Fh6Packet packet)
    {
        float maxRpm = packet.EngineMaxRpm;
        SetText(RpmText, $"{packet.CurrentEngineRpm:F0}");
        SetText(RpmMaxText, maxRpm > 0 ? $"/ {maxRpm:F0} RPM" : "/ ---- RPM");
        RpmBarFill.Width = RpmBarTrack.ActualWidth * RpmBarGeometry.FillWidthFraction(packet.CurrentEngineRpm, maxRpm);

        if (State.PowerCurve.IsDirty || PowerCurveCanvas.ActualWidth != _curveWidth)
        {
            RebuildPowerCurve();
        }

        RebuildAxis();
        UpdatePowerBand();

        if (_renderedPowerCurveVersion != State.PowerCurve.Version)
        {
            SetText(MaxPsText, State.PowerCurve.MaxPowerPs > 0 ? $"{State.PowerCurve.MaxPowerPs:F0} PS" : "--- PS");
            SetText(MaxPowerRpmText, State.PowerCurve.MaxPowerRpm > 0 ? $"@ {State.PowerCurve.MaxPowerRpm:F0} RPM" : "@ ---- RPM");
            _renderedPowerCurveVersion = State.PowerCurve.Version;
        }
        SetText(CurPsText, $"{PowerCurveTracker.WattsToPs(packet.PowerWatts):F0} PS");
        UpdatePowerCurveDot(packet.CurrentEngineRpm, packet.PowerWatts);
        UpdateShiftHint(packet);
        UpdateGearing(packet);
        LogPull(packet);
    }

    /// <summary>
    /// Debug log of what a gear really reached: the highest speed and RPM at
    /// full throttle with the clutch engaged, written when the gear changes.
    /// The ground truth to compare the shown top speed against.
    /// </summary>
    private void LogPull(Fh6Packet packet)
    {
        if (!HudLog.Enabled)
        {
            return;
        }

        if (packet.Gear != _pullGear)
        {
            if (_pullMaxKmh > 0f && GearRatioTracker.IsLearnableGear(_pullGear))
            {
                HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
                    $"pull gear={_pullGear} maxSpeed={_pullMaxKmh:F1}km/h maxRpm={_pullMaxRpm:F0} " +
                    $"engineMaxRpm={packet.EngineMaxRpm:F0}"));
            }

            _pullGear = packet.Gear;
            _pullMaxKmh = 0f;
            _pullMaxRpm = 0f;
        }

        if (packet.Accel >= PowerCurveTracker.FullThrottleAccel && packet.Clutch == 0)
        {
            _pullMaxKmh = Math.Max(_pullMaxKmh, packet.SpeedKmh);
            _pullMaxRpm = Math.Max(_pullMaxRpm, packet.CurrentEngineRpm);
        }
    }

    /// <summary>
    /// Fills the top-speed row (FEAT-6): one column per gear with the gear
    /// number above its top speed, large enough to read at a glance. Hidden
    /// until a speed is known; the current gear is highlighted.
    /// </summary>
    private void UpdateGearing(Fh6Packet packet)
    {
        var rows = GearingTable.Compute(State.GearRatios, packet.EngineMaxRpm, State.PowerCurve.ReachedRpm);
        bool any = rows.Any(r => r.TopSpeedKmh is not null);
        var visibility = any ? Visibility.Visible : Visibility.Collapsed;
        if (GearingPanel.Visibility != visibility)
        {
            GearingPanel.Visibility = visibility;
        }

        if (!any)
        {
            return;
        }

        if (_gearingCells.Count != rows.Count)
        {
            BuildGearingGrid(rows.Count);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var cells = _gearingCells[i];
            SetText(cells.Speed, TopSpeedText(row.TopSpeedKmh));
            bool current = row.Gear == packet.Gear;
            cells.Gear.Foreground = current ? _accentBrush : _mutedBrush;
            // Estimated gears (not yet driven at full throttle near their top) are grey.
            cells.Speed.Foreground = current ? _accentBrush : row.Measured ? _textBrush : _mutedBrush;
        }

        LogGearingIfChanged(rows, packet.EngineMaxRpm);
    }

    /// <summary>Debug log of the top speeds and their inputs whenever a shown value changes.</summary>
    private void LogGearingIfChanged(IReadOnlyList<GearingTable.Row> rows, float maxRpm)
    {
        if (!HudLog.Enabled)
        {
            return;
        }

        string shown = string.Join(" ", rows.Select(r =>
            string.Create(CultureInfo.InvariantCulture, $"{r.Gear}:{TopSpeedText(r.TopSpeedKmh)}{(r.Measured ? "" : "~")}")));
        if (string.Equals(shown, _loggedGearing, StringComparison.Ordinal))
        {
            return;
        }

        _loggedGearing = shown;
        var ratios = State.GearRatios;
        string inputs = string.Join(" ", rows.Select(r => string.Create(CultureInfo.InvariantCulture,
            $"{r.Gear}:ratio={ratios.GetRatio(r.Gear):F3},v/rpm={ratios.GetPoweredSpeedPerRpm(r.Gear):F6}")));
        HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
            $"top speed {shown} | reachedRpm={State.PowerCurve.ReachedRpm:F0} maxRpm={maxRpm:F0} " +
            $"radius={ratios.DrivenWheelRadiusM:F4} | {inputs}"));
    }

    internal static string TopSpeedText(float? kmh) =>
        kmh is { } v ? string.Create(CultureInfo.InvariantCulture, $"{v:F0}") : "--";

    private void BuildGearingGrid(int gears)
    {
        GearingGrid.Children.Clear();
        GearingGrid.ColumnDefinitions.Clear();
        _gearingCells.Clear();

        var digitFont = (FontFamily)FindResource("DigitFont");
        for (int gear = 1; gear <= gears; gear++)
        {
            GearingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var gearText = new TextBlock
            {
                Text = gear.ToString(CultureInfo.InvariantCulture),
                FontFamily = digitFont,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = _mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var speedText = new TextBlock
            {
                Text = "--",
                FontFamily = digitFont,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = _textBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(3, 0, 3, 0),
            };
            var cell = new StackPanel();
            cell.Children.Add(gearText);
            cell.Children.Add(speedText);
            Grid.SetColumn(cell, gear - 1);
            GearingGrid.Children.Add(cell);
            _gearingCells.Add((gearText, speedText));
        }
    }

    private void UpdateShiftHint(Fh6Packet packet)
    {
        float? shiftRpm = GearRatioTracker.IsLearnableGear(packet.Gear)
            ? State.ShiftAdvisor.GetShiftRpm(packet.Gear)
            : null;

        // The highest gear FH6 reports, reverse and neutral are
        // non-applicable — those keep the neutral "SHIFT --". A learnable
        // forward gear without a point is learning: once a higher gear has
        // been seen, the title names the upshift and what it still needs; before
        // that the gear may be the car's top gear, so it stays generic.
        ShiftLearningStatus learning = GearRatioTracker.IsLearnableGear(packet.Gear)
            ? State.ShiftAdvisor.GetLearningStatus(packet.Gear)
            : ShiftLearningStatus.NotApplicable;

        // Title: steady hint with the learned upshift point for this gear.
        SetText(ShiftText, ShiftHintText(packet.Gear, shiftRpm, learning));
        ShiftText.Foreground = shiftRpm is null ? _mutedBrush : _accentBrush;
    }

    internal static string ShiftHintText(int gear, float? shiftRpm, ShiftLearningStatus learning)
    {
        if (shiftRpm is { } rpm)
        {
            return string.Create(CultureInfo.InvariantCulture, $"SHIFT @ {rpm:F0}");
        }

        if (!learning.IsLearning)
        {
            return "SHIFT --";
        }

        return learning.NextGearSeen
            ? string.Create(CultureInfo.InvariantCulture, $"LEARNING {gear}→{gear + 1} · {learning.Hint(gear)}")
            : "SHIFT LEARNING";
    }

    private void RebuildPowerCurve()
    {
        double w = PowerCurveCanvas.ActualWidth;
        double h = PowerCurveCanvas.ActualHeight;
        var buckets = State.PowerCurve.Buckets;
        float maxPower = State.PowerCurve.MaxPowerW;

        _curveWidth = w;

        if (w <= 0 || h <= 0 || buckets.Count == 0 || maxPower <= 0)
        {
            // Nothing to draw yet (e.g. right after a car switch): clear the
            // previous car's curve instead of leaving it on screen.
            PowerCurveLine.Points = null;
            PowerCurveDot.Visibility = Visibility.Collapsed;
            State.PowerCurve.IsDirty = false;
            return;
        }

        // Only draw up to the last sampled bucket: while the curve is still
        // learning, the unsampled high-RPM tail would otherwise plunge to the
        // bottom of the canvas like a vertical cliff.
        int n = buckets.Count;
        int lastSampled = n - 1;
        while (lastSampled > 0 && buckets[lastSampled] <= 0)
        {
            lastSampled--;
        }

        // Same RPM->x transform as the axis grid and the power dot, so a
        // point at, say, 6000 RPM sits exactly on the 6k grid line.
        // Unsampled buckets (0) are skipped, so the line bridges the gap
        // instead of dropping to the baseline.
        var points = new PointCollection();
        float maxRpm = State.PowerCurve.MaxRpm;
        for (int i = 0; i <= lastSampled; i++)
        {
            if (buckets[i] <= 0)
            {
                continue;
            }

            double x = PowerCurveAxis.XForRpm(i * PowerCurveTracker.BucketRpm, maxRpm, w);
            double y = PowerCurveAxis.YForPower(buckets[i], maxPower, h);
            points.Add(new Point(x, y));
        }

        PowerCurveLine.Points = points;
        State.PowerCurve.IsDirty = false;
    }

    /// <summary>
    /// Redraws the faint RPM/PS grid and its labels when the curve's scale or
    /// the canvas size changes. Does nothing while the inputs are unchanged.
    /// </summary>
    private void RebuildAxis()
    {
        double w = PowerCurveCanvas.ActualWidth;
        double h = PowerCurveCanvas.ActualHeight;
        float maxRpm = State.PowerCurve.MaxRpm;
        float maxPower = State.PowerCurve.MaxPowerW;

        if (w == _gridWidth && h == _gridHeight && maxRpm == _gridMaxRpm && maxPower == _gridMaxPowerW)
        {
            return;
        }

        _gridWidth = w;
        _gridHeight = h;
        _gridMaxRpm = maxRpm;
        _gridMaxPowerW = maxPower;

        PowerCurveGrid.Children.Clear();
        PowerCurveAxisLabels.Children.Clear();
        if (w <= 0 || h <= 0)
        {
            return;
        }

        AddRpmGrid(maxRpm, w, h);
        AddPowerGrid(maxPower, w, h);
    }

    /// <summary>
    /// Shades the RPM range where power is within 5% of peak and labels it
    /// (e.g. "95%+ 5700–6300"), so "where is my max power" reads at a glance.
    /// Runs every render tick; redraws only when the band or the canvas changed.
    /// </summary>
    private void UpdatePowerBand()
    {
        double w = PowerCurveCanvas.ActualWidth;
        double h = PowerCurveCanvas.ActualHeight;
        float maxRpm = State.PowerCurve.MaxRpm;
        int version = State.PowerCurve.Version;
        bool sizeChanged = w != _bandWidth || h != _bandHeight || maxRpm != _bandMaxRpm;
        if (!sizeChanged && version == _bandCurveVersion)
        {
            return;
        }

        _bandCurveVersion = version;
        var band = PowerCurveAxis.FindPowerBand(
            State.PowerCurve.Buckets, PowerCurveTracker.BucketRpm, maxRpm);
        if (!sizeChanged && band == _band)
        {
            return;
        }

        _band = band;
        _bandWidth = w;
        _bandHeight = h;
        _bandMaxRpm = maxRpm;
        PowerBandLayer.Children.Clear();
        if (band is not { } b || w <= 0 || h <= 0)
        {
            return;
        }

        double x1 = PowerCurveAxis.XForRpm(b.LowRpm, maxRpm, w);
        double x2 = PowerCurveAxis.XForRpm(b.HighRpm, maxRpm, w);
        var shade = new Rectangle
        {
            Width = Math.Max(0, x2 - x1),
            Height = h,
            Fill = _accentBrush,
            Opacity = 0.14,
        };
        Canvas.SetLeft(shade, x1);
        PowerBandLayer.Children.Add(shade);

        // Label at the bottom of the band: the high-power area is at the top,
        // so the bottom is usually free of curve.
        var text = CreateAxisLabel(PowerCurveAxis.PowerBandLabel(b));
        text.Foreground = _accentBrush;
        text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(text, Math.Clamp(x1 + 3, 0, Math.Max(0, w - text.DesiredSize.Width)));
        Canvas.SetTop(text, Math.Max(0, h - text.DesiredSize.Height - 1));
        PowerBandLayer.Children.Add(text);
    }

    private void AddRpmGrid(float maxRpm, double w, double h)
    {
        foreach (var tick in PowerCurveAxis.RpmTicks(maxRpm, w))
        {
            // Major lines are a little stronger than the minor ones so the
            // 1k/2k/… reference points stand out without a busy grid.
            PowerCurveGrid.Children.Add(new Line
            {
                X1 = tick.X,
                X2 = tick.X,
                Y1 = 0,
                Y2 = h,
                Stroke = _mutedBrush,
                StrokeThickness = 1,
                Opacity = tick.Major ? 0.35 : 0.15,
            });

            if (tick.Label is { } label)
            {
                var text = CreateAxisLabel(label);
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                // Centre the label on its line, but keep it inside the panel
                // at the left and right edges.
                double left = Math.Clamp(tick.X - text.DesiredSize.Width / 2, 0, Math.Max(0, w - text.DesiredSize.Width));
                Canvas.SetLeft(text, left);
                PowerCurveAxisLabels.Children.Add(text);
            }
        }
    }

    private void AddPowerGrid(float maxPower, double w, double h)
    {
        foreach (var tick in PowerCurveAxis.PowerTicks(maxPower, h))
        {
            PowerCurveGrid.Children.Add(new Line
            {
                X1 = 0,
                X2 = w,
                Y1 = tick.Y,
                Y2 = tick.Y,
                Stroke = _mutedBrush,
                StrokeThickness = 1,
                Opacity = 0.15,
            });

            // Label sits just above its line, or just below it when the line
            // is at the very top of the canvas.
            var text = CreateAxisLabel(tick.Label);
            double top = tick.Y - 12;
            Canvas.SetLeft(text, 2);
            Canvas.SetTop(text, top < 0 ? tick.Y + 1 : top);
            PowerCurveGrid.Children.Add(text);
        }
    }

    private TextBlock CreateAxisLabel(string text) => new()
    {
        Text = text,
        FontFamily = (FontFamily)FindResource("DigitFont"),
        FontSize = 9,
        Foreground = _mutedBrush,
    };

    private void UpdatePowerCurveDot(float rpm, float powerW)
    {
        double w = PowerCurveCanvas.ActualWidth;
        double h = PowerCurveCanvas.ActualHeight;
        float maxRpm = State.PowerCurve.MaxRpm;
        float maxPower = State.PowerCurve.MaxPowerW;

        if (w <= 0 || h <= 0 || maxRpm <= 0 || maxPower <= 0)
        {
            PowerCurveDot.Visibility = Visibility.Collapsed;
            return;
        }

        double x = PowerCurveAxis.XForRpm(rpm, maxRpm, w);
        double y = PowerCurveAxis.YForPower(powerW, maxPower, h);
        Canvas.SetLeft(PowerCurveDot, x - 3);
        Canvas.SetTop(PowerCurveDot, y - 3);
        PowerCurveDot.Visibility = Visibility.Visible;
    }
}
