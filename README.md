# FH6 HUD

A telemetry overlay for **Forza Horizon 6** on Windows. It shows tire grip and
temperature, shift cues, a live power curve, acceleration timers and lap times
on top of the game.

![All HUD panels in the default layout](docs/images/overview.png)

## Quick start

**1. Download.** Get `Fh6Hud.exe` from the
[latest release](https://github.com/nb-99/fh6-hud/releases/latest) and run it.
There is nothing to install and you do not need .NET. To update, replace the
file; your settings are kept.

The app is not code-signed, so Windows may say "Windows protected your PC".
Choose **More info > Run anyway**. If Windows Firewall asks, allow access.

**2. Turn on telemetry in the game.** Under **Settings > HUD and Gameplay**:

| Setting | Value |
| --- | --- |
| Data Out | On |
| Data Out IP Address | `127.0.0.1` |
| Data Out IP Port | `45000` |
| Data Out Packet Format | **Car Dash** (not Sled) |

**3. Drive.** The panels appear as soon as you are on the road. In menus only
the small status panel stays.

**4. Arrange it.** Drag panels to move them and drag their edges to resize
them. Then press `Ctrl+Alt+H` so that clicks go through to the game.

## What you get

### Shift cues

![Shift lights, upshift and downshift cues](docs/images/shift-cue.png)

Six lights count down to the best upshift point, then turn red and blink. A
blue cue tells you when a lower gear would make more power. The HUD learns each
car while you drive: take it through every gear at full throttle once.

### Tires and grip

![Tire panel during understeer and wheelspin](docs/images/tires.png)

Each bar shows how much of a tire's grip is in use, and the white tick marks the
limit. `SPIN`, `LOCK` and `SLIDE` name what a tire past the limit is doing, and
the balance bar shows understeer and oversteer. Temperatures are colored for
the tire compound you select in the menu; the game does not report it.

### Engine and gearing

<img src="docs/images/engine.png" alt="Engine panel with power curve and top speed per gear" width="368">

Revs, a power curve measured from your own driving, the band where the engine
makes at least 95% of its peak power, and the top speed of every gear.

### Timers, laps and speed

![Interval timers, lap panel and speedometer](docs/images/timers-laps-speed.png)

The timers start by themselves. Besides 0–100, 100–200 and 200–300 km/h you can
set up mph ranges, braking runs and the quarter mile. The lap panel appears in
races and shows a live delta to your best lap.

[More about each panel](docs/panels.md)

## Controls

| Action | How |
| --- | --- |
| Move or resize a panel | Drag it, or drag its edge |
| Pass clicks through to the game | `Ctrl+Alt+H`, or double-click the tray icon |
| Open the menu | Right-click a panel or the tray icon |
| Choose the tire compound, theme and opacity, hide panels, reset timers, quit | In the menu |

The HUD hides while another app is in front of the game.

## Something not working?

If the status panel keeps saying **WAITING FOR TELEMETRY**, check that the
packet format is **Car Dash**, that the port is `45000`, and that you are
driving rather than in a menu. For anything else, see
[Troubleshooting](docs/troubleshooting.md).

## More

- [Configuration](docs/configuration.md): port, timers, layout and other settings
- [Development](docs/development.md): build from source, simulator, tests
- [FH6 Data Out format](docs/fh6-data-out.md)

*Images are the HUD's own panels rendered with simulated telemetry. FH6 HUD is an
unofficial fan project and is not affiliated with Microsoft or Playground Games.*
