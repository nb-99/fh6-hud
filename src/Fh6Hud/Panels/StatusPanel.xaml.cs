using System.Windows;
using System.Windows.Media;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// Connection status and general car info. While live it shows the car
/// ("S1 845 · AWD · 8 CYL"); otherwise the reason there is no data. A hint
/// line appears only when it matters: click-through on, hotkey taken, an
/// invalid config, or an unknown timer name. Unlike the content panels this one stays visible when
/// there is no live data (it is the no-data chip and keeps the right-click
/// menu reachable).
/// </summary>
public partial class StatusPanel : PanelWindow
{
    private const string Separator = "  ·  ";

    private readonly Brush _okBrush;
    private readonly Brush _hotBrush;
    private readonly Brush _textBrush;
    private readonly Brush _mutedBrush;

    public StatusPanel(HudState state)
        : base(state, PanelKeys.Status)
    {
        InitializeComponent();

        _okBrush = (Brush)FindResource("OkBrush");
        _hotBrush = (Brush)FindResource("HotBrush");
        _textBrush = (Brush)FindResource("TextBrush");
        _mutedBrush = (Brush)FindResource("MutedBrush");
    }

    protected override bool HideWhenNoData => false;

    protected override bool CanHide => false;

    protected override void Render(Fh6Packet packet)
    {
        string carInfo = CarInfo.Format(
            packet.CarClass, packet.CarPerformanceIndex, packet.DrivetrainType, packet.NumCylinders);
        UpdateChrome(carInfo.Length > 0 ? carInfo : "LIVE");
    }

    protected override void RenderNoData() => UpdateChrome(liveText: null);

    private void UpdateChrome(string? liveText)
    {
        if (State.ListenerError is { } error)
        {
            SetStatus(_hotBrush, _mutedBrush, error);
        }
        else if (State.Live && liveText is not null)
        {
            SetStatus(_okBrush, _textBrush, liveText);
        }
        else
        {
            string message = State.Latest is null && State.Listener is { } listener
                ? $"{State.NoDataMessage}{Separator}UDP {listener.Port}"
                : State.NoDataMessage;
            SetStatus(_hotBrush, _mutedBrush, message);
        }

        UpdateHint();
    }

    private void SetStatus(Brush dot, Brush text, string message)
    {
        if (!ReferenceEquals(StatusDot.Fill, dot))
        {
            StatusDot.Fill = dot;
        }

        if (!ReferenceEquals(StatusText.Foreground, text))
        {
            StatusText.Foreground = text;
        }

        SetText(StatusText, message);
    }

    private void UpdateHint()
    {
        var hints = new List<string>(2);
        if (State.Config.LoadFailed)
        {
            hints.Add("CONFIG INVALID, USING DEFAULTS");
        }

        if (State.UnknownTimers.Count > 0)
        {
            hints.Add($"UNKNOWN TIMER: {string.Join(", ", State.UnknownTimers)}");
        }

        if (!HotkeyAvailable)
        {
            hints.Add("CTRL+ALT+H UNAVAILABLE");
        }
        else if (ClickThrough)
        {
            hints.Add("CTRL+ALT+H TO RESTORE");
        }

        string hint = string.Join(Separator, hints);
        SetText(HintText, hint);
        var visibility = hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (HintText.Visibility != visibility)
        {
            HintText.Visibility = visibility;
        }
    }
}
