using System.Globalization;
using System.Windows;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// Large current-speed readout with the gear chip. The chip also shows the
/// car's class and PI ("S1 845").
/// </summary>
public partial class SpeedoPanel : PanelWindow
{
    public SpeedoPanel(HudState state)
        : base(state, PanelKeys.Speedo)
    {
        InitializeComponent();
    }

    protected override bool SupportsAutoHide => true;

    protected override float ActivityTolerance => 0.5f;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) =>
        new(packet.SpeedKmh);

    protected override void Render(Fh6Packet packet)
    {
        SetText(SpeedText, $"{packet.SpeedKmh:F0}");
        SetText(GearText, GearLabel(packet.Gear));
        UpdateCarInfo(CarInfo.Format(packet.CarClass, packet.CarPerformanceIndex));
    }

    protected override void RenderNoData() => UpdateCarInfo(string.Empty);

    private void UpdateCarInfo(string text)
    {
        SetText(CarInfoText, text);
        var visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (CarInfoText.Visibility != visibility)
        {
            CarInfoText.Visibility = visibility;
        }
    }

    /// <summary>
    /// Maps the raw FH6 gear byte to a display label. FH6 reports reverse as
    /// 0 and neutral as 11; forward gears are reported as 1 through 10.
    /// </summary>
    private static string GearLabel(byte gear) => gear switch
    {
        0 => "R",
        11 => "N",
        _ => gear.ToString(CultureInfo.InvariantCulture),
    };
}
