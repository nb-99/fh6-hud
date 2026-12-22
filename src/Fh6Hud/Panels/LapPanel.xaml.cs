using System.Globalization;
using System.Windows.Media;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Panels;

/// <summary>
/// Current, last and best lap plus the live delta to the best lap (FEAT-1):
/// green when ahead, red when behind. Hidden outside races, except while
/// click-through is off, so the panel can be placed without racing.
/// </summary>
public partial class LapPanel : PanelWindow
{
    private const string NoTime = "-:--.--";

    private readonly Brush _aheadBrush;
    private readonly Brush _behindBrush;
    private readonly Brush _mutedBrush;

    public LapPanel(HudState state)
        : base(state, PanelKeys.Laps)
    {
        InitializeComponent();

        _aheadBrush = (Brush)FindResource("OkBrush");
        _behindBrush = (Brush)FindResource("HotBrush");
        _mutedBrush = (Brush)FindResource("MutedBrush");
    }

    protected override bool SupportsAutoHide => true;

    protected override PanelActivityTracker.Sample ReadActivity(Fh6Packet packet) =>
        new(packet.CurrentLap, packet.LapNumber);

    protected override bool HasDataToShow(Fh6Packet packet) => !ClickThrough || LapTracker.IsInRace(packet);

    protected override void Render(Fh6Packet packet)
    {
        bool racing = LapTracker.IsInRace(packet);
        // The game counts laps from 0.
        SetText(LapText, racing ? $"LAP {packet.LapNumber + 1}" : "LAP --");
        SetText(PositionText, packet.RacePosition > 0 ? $"P{packet.RacePosition}" : "");
        SetText(CurrentText, racing ? FormatTime(packet.CurrentLap) : NoTime);
        SetText(LastText, packet.LastLap > 0f ? FormatTime(packet.LastLap) : NoTime);
        SetText(BestText, packet.BestLap > 0f ? FormatTime(packet.BestLap) : NoTime);
        RenderDelta(State.Laps.DeltaSeconds);
    }

    private void RenderDelta(float? delta)
    {
        SetText(DeltaText, delta is { } seconds
            ? seconds.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture)
            : "--.--");
        DeltaText.Foreground = delta switch
        {
            null => _mutedBrush,
            > 0f => _behindBrush,
            _ => _aheadBrush,
        };
    }

    private static string FormatTime(float seconds)
    {
        // Whole hundredths first, so 59.999 cannot round up to "0:60.00".
        int hundredths = (int)(seconds * 100f);
        return $"{hundredths / 6000}:{hundredths % 6000 / 100m:00.00}";
    }
}
