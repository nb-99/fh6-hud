# Development

You need Windows 10 or 11 and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0); `global.json`
pins the version.

## Run

```sh
dotnet run --project src/Fh6Hud
```

## Run without the game (simulator)

```sh
dotnet run --project tools/Fh6Hud.Simulator -- --scenario launch --seconds 30 --rate 60
```

Scenarios: `launch` (repeated 0→300+ km/h pulls), `cruise` (steady cruising
with tire warm-up), `grip` (cycles through understeer, oversteer,
wheelspin, and lockup), and `race` (three short laps, then free roam).

To run a test instance beside the HUD you play with, give both the same spare
port:

```sh
dotnet run --project src/Fh6Hud -- --port 45001
dotnet run --project tools/Fh6Hud.Simulator -- --port 45001 --scenario launch
```

## Tests

```sh
dotnet test Fh6Hud.slnx
```

## Local validation

The blocking validation contract checks whitespace, the explicitly configured
style rule, a Release build, and the full test scope. Analyzer findings from
the .NET SDK and Meziantou.Analyzer are reported by the build but do not block
yet.

```powershell
pwsh -NoProfile -File scripts/validate.ps1
```

Lefthook is an optional manually installed contributor tool. Install it from
your package manager or the official release page, then run `lefthook install`
in the repository. The repository intentionally does not pin or auto-install
the Lefthook binary; the hook invokes the same validation script as Windows CI.
The portable CI scope can be run locally with:

```powershell
pwsh -NoProfile -File scripts/validate.ps1 -Portable
```

## Release

Start the **Release** workflow on GitHub Actions with a version such as
`1.2.3`. It publishes one self-contained `Fh6Hud.exe` for `win-x64`, with the
.NET runtime and all DLLs inside.

## Repository layout

```
src/Fh6Hud.Telemetry/       telemetry library (plain net10.0, no WPF)
  Fh6Packet.cs              324-byte FH6 Data Out parser
  UdpTelemetryListener.cs   UDP receiver (background thread)
  TimerCatalogue.cs         timer names from the config -> timers
  SpeedIntervalTimer.cs     acceleration timers (also BrakingTimer.cs,
                            DistanceTimer.cs; base IntervalTimer.cs)
  LapTracker.cs             live delta to the best lap
  PowerCurveTracker.cs      power curve sampling
  GearRatioTracker.cs       per-gear ratio learning (rpm per wheel rad/s)
  ShiftPointAdvisor.cs      optimal upshift RPM from curve + ratios
  GripAnalyzer.cs           per-wheel grip state, under/oversteer
  GearingTable.cs           top speed per gear
  TireCompound.cs           compound presets
  HudConfig.cs              config load/save (config.json)
  PanelPlacement.cs         panel layout model (fractions of work area)
src/Fh6Hud/                 WPF overlay app
  HudState.cs               shared telemetry state (listener, trackers, timers)
  PanelWindow.cs            panel base: drag/persist, click-through, menu
  HudMenu.cs                menu shared by the panels and the tray icon
  TrayIcon.cs               notification-area icon (WinForms NotifyIcon)
  Panels/                   TirePanel, EnginePanel, ShiftCuePanel,
                            IntervalPanel, SpeedoPanel, LapPanel,
                            StatusPanel
tools/Fh6Hud.Simulator/     synthetic telemetry generator (no game needed)
tests/Fh6Hud.Tests/         unit tests (parser, timers, power curve, gear
                            ratios, shift advisor, config, compounds, UDP
                            listener)
docs/fh6-data-out.md        official FH6 Data Out spec snapshot
.opencode/skills/           opencode skills (FH6 telemetry + WPF overlay)
```

