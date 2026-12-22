# FH6 HUD

An always-on-top telemetry overlay for **Forza Horizon 6**, built with C# / WPF
(.NET 10). It reads the game's "Data Out" UDP stream and displays tire temperatures,
interval timers, engine/power data, and shift cues over the game window.

![stack](https://img.shields.io/badge/C%23-.NET%2010%20(WPF)-512BD4)

## Features

- **Movable panels** — the HUD is split into seven independent panels
  (tires, engine, shift cue, interval timers, speedometer, laps, status). Drag any panel
  anywhere with the left mouse button; its position is saved to
  `config.json` as fractions of the screen, so the layout survives restarts
  and resolution changes. The default layout: tires bottom-left (20% in),
  engine bottom-right (right edge at 80% of screen width), interval timers on
  the right edge at 25% of screen height, speedometer below them, status
  bottom-middle.
- **Shift advisor with progressive shift lights** — the HUD learns the car's
  power curve and gear ratios from telemetry while you drive and computes the
  optimal shift points per gear (where the power you'd have after the shift
  equals the power in the current gear). The centered shift-cue panel shows
  six lights that fill left-to-right (two yellow, two orange, two red) during
  the final 20% of the RPM distance to the shift point (at ~full throttle),
  giving an early at-a-glance countdown. At the shift point all six lights
  turn red and "▲ UPSHIFT" appears inside the same component, which then
  blinks. A "▼ DOWNSHIFT" pill (blue, at ~half throttle) shows when a lower
  gear would make more power — e.g. stuck in a gear too high after a corner.
  Downshifts are only suggested when the post-shift RPM lands at least
  400 RPM below the lower gear's own shift point (and its redline), so the
  advice never bounces you off the rev limiter or into an immediate
  upshift/downshift loop — a little less power in the higher gear beats
  hitting the limiter. The engine title shows the learned point
  ("SHIFT @ 6400"), "LEARNING 3→4 · REV TO 7200" while the upshift from
  the current gear is still being learned, and "SHIFT --" in neutral or
  reverse. The part after the dot says what is still missing: "DRIVE GEAR 4"
  (next gear's ratio), "REV TO 7200" (power data near the redline, once per
  car) or "FULL THROTTLE" (more power data). Until a higher gear has been
  driven, the HUD cannot tell the current gear from the car's top gear, so
  the title reads "SHIFT LEARNING". The cue is a
  separate centered panel that can be dragged into the driver's field of view
  and shows a `SHIFT CUE` placeholder while editing. It self-calibrates per
  car after a few full-throttle pulls — no car database. If the car pulls
  flat to the limiter, shifting at redline *is* optimal and the progressive
  cue simply runs its six lights up to the redline before going all-red.
- **Tires** — live per-corner temps (FL / FR / RL / RR), colored by whether
  each tire is *cold*, *in its optimal operating range*, or *too hot* for the
  selected tire compound, with the distance to the range when outside it.
- **Grip** — in the same panel, a bar per tire shows how much of its grip is used; the tick marks
  the limit. Warnings name what a tire past the limit is doing: *SPIN*
  (wheelspin under throttle), *LOCK* (lockup under brake or handbrake), or
  *SLIDE*. The balance bar below compares front and rear slip angles: the
  marker moves toward *UNDER* when the front slides more and toward *OVER* when
  the rear does, and the title says UNDERSTEER or OVERSTEER once that axle is
  past its limit.
- **Interval timers** — 0–100, 100–200, and 200–300 km/h by default, each
  auto-starting the moment speed rises through the interval's start. The
  `Timers` setting picks others: 0–60 mph, 100–0 braking (time and distance),
  the quarter mile, or any two speeds. A time is yellow while running and
  green when done, with the best run next to it. A braking run counts only
  while the brake stays pressed; the quarter mile needs a standing start.
- **Laps** — current, last and best lap, lap number, race position, and the
  live delta to the best lap at the same lap distance (green ahead, red
  behind). The delta appears once the HUD has recorded a full lap. The panel
  shows only in races, and as a placeholder while click-through is off so you
  can position it.
- **Engine & power** — current RPM, max RPM with a rev bar (redline zone),
  a live power curve built from telemetry samples (peak power per 100-RPM
  bucket), plus current and max power in PS with the estimated RPM at peak
  power. Below it, the top speed per gear in large digits, with the current
  gear highlighted. It comes from the learned gear ratios and the highest
  RPM reached, so it fills in as you drive each gear; rev one gear into the
  limiter once. A gear you have driven at full throttle near its top shows
  the measured value in white; the other gears are estimates, in grey.
- **Speed** — large current-speed readout with the current gear.
- **Status** — connection state, and while live the car's class, PI,
  drivetrain, and cylinder count (e.g. "S1 845 · AWD · 8 CYL").
- **Overlay behavior** — transparent, frameless, always-on-top panels, each
  draggable, and one hotkey (`Ctrl+Alt+H`) away from full click-through so
  nothing blocks the game. Right-click any panel, or the tray icon, for the
  HUD menu (tire compound, reset timers, click-through, panels, quit). The
  tray icon stays reachable in click-through mode and while the HUD is
  hidden; double-click it to toggle click-through.
- **Simulator** — develop/test without the game: streams synthetic telemetry
  (launch, cruise, grip, or race scenario).

## Requirements

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (for
  running from source) — only the .NET 10 Desktop Runtime is needed to run a
  published build
- Forza Horizon 6 on PC

## In-game setup (FH6)

1. Launch Forza Horizon 6 and open **SETTINGS > HUD AND GAMEPLAY**.
2. Set **Data Out = On**.
3. Set **Data Out IP Address** to `127.0.0.1` (same PC) or the IP of the
   machine running the HUD.
4. Set **Data Out IP Port** to `45000` (must match `config.json`). Avoid
   ports 5200–5300 — the game binds its own outgoing socket in that range.
5. Set **Data Out Packet Format** to **Car Dash**. The shorter **Sled**
   format is not supported: the HUD only accepts 324-byte packets, so a
   Sled stream looks like "WAITING FOR TELEMETRY" forever.
6. Allow inbound UDP on that port in Windows Firewall if prompted.
7. Data is only streamed **while driving** — it stops in menus, replays,
   rewinds, and after finishing a race.

## Run the HUD

```sh
dotnet run --project src/Fh6Hud
```

The HUD listens on the `Port` from `config.json`. An optional `--port N`
argument overrides it for that process only (never saved back to
`config.json`). Add `"DebugLog": true` to the config or pass `--debug` to write
diagnostics to `hud.log` next to the executable. Run a test instance beside the
production app — e.g. fed by the simulator while the game keeps streaming to
the prod port — with:

The HUD also writes low-volume SHIFT-HEALTH records to hud.log without debug
logging. These record the advisor decision and the WPF/native window presentation
state, so a cue that is logically rendered can be distinguished from a cue that
never reached a visible native window.

```sh
dotnet run --project src/Fh6Hud -- --port 45001
dotnet run --project tools/Fh6Hud.Simulator --port 45001 --scenario launch
```

Seven panels appear at their configured positions. Drag each one anywhere with
the left mouse button (the position is saved). `Ctrl+Alt+H` toggles
click-through so clicks pass to the game; right-click any panel or the tray
icon opens the HUD menu. While there is no live telemetry the content panels hide and the status
panel stays as a compact indicator.

### Run without the game (simulator)

```sh
dotnet run --project tools/Fh6Hud.Simulator --scenario launch --seconds 30 --rate 60
```

Scenarios: `launch` (repeated 0→300+ km/h pulls), `cruise` (steady cruising
with tire warm-up), `grip` (cycles through understeer, oversteer,
wheelspin, and lockup), and `race` (three short laps, then free roam).

### Tests

```sh
dotnet test Fh6Hud.slnx
```

### Local validation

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

## Configuration

All settings live in `src/Fh6Hud/config.json` (copied next to the executable
on build — edit the copy in the output folder to affect a published build):

| Key | Default | Meaning |
| --- | --- | --- |
| `Port` | `45000` | UDP port the HUD listens on (must match the game) |
| `DebugLog` | `false` | Write packet, render, state, panel, and exception diagnostics to `hud.log` |
| `TireCompound` | `Rally` | Compound preset used for the optimal temp range |
| `TireOptMinC` / `TireOptMaxC` | `72` / `90` | Manual optimal range override (°C) |
| `HideWhenGameNotFocused` | `true` | Hide all panels while another app is in front of the running game (the HUD's own windows count as the game) |
| `GameProcessNames` | `["ForzaHorizon6"]` | Process names (without `.exe`) treated as the game for `HideWhenGameNotFocused` |
| `Timers` | `["0-100", "100-200", "200-300"]` | Timers in the interval panel, top to bottom: `quarter-mile`, or two speeds in km/h (`80-120`) or mph (`0-60mph`). A falling pair (`100-0`) is a braking run. Read at startup |
| `Panels` | *layout below* | Per-panel positions: `X`/`Y` are fractions of the work area (0–1), `Anchor` is the panel corner/edge those fractions refer to (`TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `TopCenter`, `BottomCenter`, `Center`) |

Default panel layout:

```json
"Panels": {
  "Tires":     { "X": 0.20, "Y": 0.80, "Anchor": "BottomLeft" },
  "Engine":    { "X": 0.80, "Y": 0.80, "Anchor": "BottomRight" },
  "Intervals": { "X": 1.00, "Y": 0.25, "Anchor": "TopRight" },
  "Speedo":    { "X": 1.00, "Y": 0.42, "Anchor": "TopRight" },
  "Status":    { "X": 0.50, "Y": 0.92, "Anchor": "BottomCenter" },
  "ShiftCue":  { "X": 0.50, "Y": 0.50, "Anchor": "Center" },
  "Laps":      { "X": 0.00, "Y": 0.30, "Anchor": "TopLeft" }
}
```

Positions are rewritten when you drag a panel; edit the file to set a layout
before first launch.

The tire compound can also be changed live via the HUD's right-click menu
(changes are saved back to `config.json`). Compound presets (Standard /
Street / Sport / Rally / Semi-Slick / Slick / Offroad / Snow / Vintage /
Vintage Race) and their optimal temperature ranges are defined in
`src/Fh6Hud.Telemetry/TireCompound.cs`.

> Note: FH6's Data Out packet does **not** include the equipped tire compound,
> so it must be selected manually. The preset ranges are editable starting
> points — calibrate them against in-game behavior.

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

## Troubleshooting

- **No data / "WAITING FOR TELEMETRY"** — Data Out is off, **Data Out Packet
  Format is set to "Sled" instead of "Car Dash"**, the port doesn't match,
  the game isn't driving (menu/pause), or a firewall blocks the port. Verify
  packets arrive with a UDP dump (e.g. Wireshark filter `udp.port == 45000`)
  or confirm the simulator flow works.
- **Tire temps look wrong** — FH6 sends tire temperature as Fahrenheit-like
  raw values; the HUD converts them to °C. The optimal range depends on the
  compound you select.
- **Power curve is empty** — it fills in live while you drive at full throttle.
  After a long lift, the first second of renewed throttle is not recorded while
  boost builds; a gear change does not wait. Readings with the clutch pressed,
  in neutral or reverse, and in the first 150 ms after a gear change (power cut)
  are skipped. Each 100 RPM bucket shows the median of its last five passes
  (a pass is one stay of the engine in that bucket, valued at the median of its
  readings), so a spike, even one lasting a whole pull, does not bend the
  curve, while a real change such as a detune takes over after three passes.
  The curve resets when you switch cars.
- **Shift indicator stays "SHIFT LEARNING" / no lights** — the advisor needs
  both the power curve and the gear ratios to be learned: do a few full-throttle
  pulls through the gears (one pull through every gear is enough; the engine
  panel learns gear ratios as engine rpm per driven-wheel speed while you
  drive with the clutch pedal released; wheelspin does not disturb it). It also needs the next gear's post-shift
  rev range to have been sampled — i.e. you must actually drive each gear.
  The engine title reads `LEARNING 3→4 · <what is missing>` (or `SHIFT LEARNING` before a
  higher gear was seen) while the current gear has not produced a shift
  point yet, and stays `SHIFT --` only where no point can ever exist: gear
  10, neutral, and reverse. Everything resets when you
  switch cars. If the power curve keeps falling after its peak, the upshift
  point sits below redline; if the car pulls flat to the limiter, shifting at
  redline *is* optimal and the six lights run up to red before the cue turns
  all-red and blinks there. That redline point needs power data from the top
  10% of the rev range (the hint says "REV TO 7200"): if you always shift
  earlier, rev one gear out once. The point sits at the highest RPM the
  engine actually reached at full throttle, since FH6's limiter cuts in
  below the reported max RPM. The downshift light additionally requires a real
  power gain (≥1.5%) and keeps 400 RPM of headroom below the lower gear's
  shift point, so it stays quiet near the boundary, on flat power curves, and
  right after an upshift at the limiter (no shift-down-into-limiter bounce).
- **Shift indicators work in the simulator/edit mode but not in game** — the
  game uses click-through mode, which makes the HUD windows layered and
  transparent. The shift-cue window must remain mounted in that mode; collapsing
  the whole WPF window caused its native HWND to become hidden or 2×2, leaving a
  blank compositor surface when the next cue appeared. The fix keeps the HWND
  mounted, collapses only the idle child content, and restores its measured
  native size without activating it. With debug logging disabled, inspect
  hud.log beside the executable for [SHIFT-HEALTH] lines: a working cue reports
  mode=UP or mode=DOWN, light=Visible, nativeVisible=True, and a non-trivial
  nativeBounds value. [PRESENTATION-REPAIR] records a native size/visibility
  repair when one is needed.
