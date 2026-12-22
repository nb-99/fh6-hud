using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// One card per tire: its temperature, colored by whether it is cold, in the
/// optimal range or too hot for the selected compound, and a bar of its
/// combined slip against the grip limit (FEAT-2). Next to the corner label, a
/// spin / lock / slide warning, or how far the temperature is out of range.
/// Below the cards, the understeer/oversteer balance (FEAT-3).
/// </summary>
public partial class TirePanel : PanelWindow
{
    // The bars run to 1.5x the grip limit so the tick at the limit (LimitTick
    // in the XAML) leaves room to show how far past it a tire is.
    private const float BarFullScale = 1.5f;
    private const double BarWidth = 108;
    private const float NearLimit = 0.8f;

    // Marker travel to either side for a slip-angle difference of 1.0.
    private const double BalanceTravel = 127;

    private readonly SolidColorBrush _okBrush;
    private readonly SolidColorBrush _nearBrush;
    private readonly SolidColorBrush _spinBrush;
    private readonly SolidColorBrush _hotBrush;
    private readonly SolidColorBrush _coldBrush;
    private readonly SolidColorBrush _mutedBrush;
    private readonly SolidColorBrush _cardBorderBrush;

    private CarBalance _loggedBalance;

    public TirePanel(HudState state)
        : base(state, PanelKeys.Tires)
    {
        InitializeComponent();

        _okBrush = (SolidColorBrush)FindResource("OkBrush");
        _nearBrush = (SolidColorBrush)FindResource("TimingBrush");
        _spinBrush = (SolidColorBrush)FindResource("ShiftLightOrangeBrush");
        _hotBrush = (SolidColorBrush)FindResource("HotBrush");
        _coldBrush = (SolidColorBrush)FindResource("ColdBrush");
        _mutedBrush = (SolidColorBrush)FindResource("MutedBrush");
        _cardBorderBrush = (SolidColorBrush)FindResource("CardBorderBrush");
    }

    protected override bool SupportsAutoHide => true;

    protected override float ActivityTolerance => 0.05f;

    // Speed and slip, not temperature: tires keep cooling in the tuning menu,
    // where the panel should go idle, while a steady temperature on the road
    // must not hide the grip.
    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) => new(
        packet.SpeedMs,
        Math.Max(packet.TireCombinedSlipFrontLeft, packet.TireCombinedSlipFrontRight),
        Math.Max(packet.TireCombinedSlipRearLeft, packet.TireCombinedSlipRearRight));

    protected override void Render(Fh6Packet packet)
    {
        SetText(CompoundText, State.Config.TireCompound.ToUpperInvariant());

        var grip = State.Grip;
        UpdateTire(FrontLeftCard, FrontLeftTemp, FrontLeftState, FrontLeftBar, packet.TireTempFrontLeftC, packet.TireCombinedSlipFrontLeft, grip.FrontLeft);
        UpdateTire(FrontRightCard, FrontRightTemp, FrontRightState, FrontRightBar, packet.TireTempFrontRightC, packet.TireCombinedSlipFrontRight, grip.FrontRight);
        UpdateTire(RearLeftCard, RearLeftTemp, RearLeftState, RearLeftBar, packet.TireTempRearLeftC, packet.TireCombinedSlipRearLeft, grip.RearLeft);
        UpdateTire(RearRightCard, RearRightTemp, RearRightState, RearRightBar, packet.TireTempRearRightC, packet.TireCombinedSlipRearRight, grip.RearRight);
        UpdateBalance(grip);
        LogBalanceChange(grip, packet);
    }

    private void UpdateTire(
        Border card, TextBlock tempBlock, TextBlock stateBlock, Rectangle bar,
        float tempC, float combinedSlip, WheelGripState state)
    {
        float min = State.Config.TireOptMinC;
        float max = State.Config.TireOptMaxC;
        var (delta, tempBrush) = tempC < min ? ($"{tempC - min:+0;-0;0}°", _coldBrush)
            : tempC > max ? ($"{tempC - max:+0;-0;0}°", _hotBrush)
            : ("", _okBrush);
        SetText(tempBlock, $"{tempC:F0}°");
        tempBlock.Foreground = tempBrush;

        float slip = Math.Abs(combinedSlip);
        bar.Width = Math.Min(slip / BarFullScale, 1f) * BarWidth;
        bar.Fill = slip > GripAnalyzer.GripLimit ? _hotBrush : slip >= NearLimit ? _nearBrush : _okBrush;

        // A grip warning takes the place of the temperature delta.
        var (text, brush) = state switch
        {
            WheelGripState.Lock => ("LOCK", _hotBrush),
            WheelGripState.Spin => ("SPIN", _spinBrush),
            WheelGripState.Slide => ("SLIDE", _nearBrush),
            _ => (delta, tempBrush),
        };
        SetText(stateBlock, text);
        stateBlock.Foreground = brush;
        card.BorderBrush = state == WheelGripState.Grip ? _cardBorderBrush : brush;
    }

    private void UpdateBalance(GripAnalyzer grip)
    {
        var (text, brush) = grip.Balance switch
        {
            CarBalance.Understeer => ("UNDERSTEER", _coldBrush),
            CarBalance.Oversteer => ("OVERSTEER", _hotBrush),
            _ => ("", _mutedBrush),
        };
        SetText(BalanceText, text);
        BalanceText.Foreground = brush;
        BalanceMarker.Fill = brush;
        BalanceShift.X = Math.Clamp(grip.BalanceOffset, -1f, 1f) * BalanceTravel;
    }

    /// <summary>Records what each balance call was based on, to tune the thresholds from a drive.</summary>
    private void LogBalanceChange(GripAnalyzer grip, Fh6Packet packet)
    {
        if (grip.Balance == _loggedBalance)
        {
            return;
        }

        _loggedBalance = grip.Balance;
        if (HudLog.Enabled)
        {
            HudLog.Debug(string.Create(CultureInfo.InvariantCulture,
                $"grip balance={grip.Balance} front={grip.FrontSlipAngle:0.00} rear={grip.RearSlipAngle:0.00} " +
                $"steer={packet.Steer} yaw={packet.AngularVelocityY:0.00} speed={packet.SpeedKmh:0}"));
        }
    }
}
