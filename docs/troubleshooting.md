# Troubleshooting

## The HUD says WAITING FOR TELEMETRY

- **Data Out** is off in the game.
- **Data Out Packet Format** is **Sled**. It must be **Car Dash**; the HUD
  ignores the shorter Sled packets.
- The port in the game does not match `Port` in `config.json` (`45000`). Avoid
  ports 5200–5300, which the game uses itself.
- You are not driving. The game sends nothing in menus, replays, rewinds, or
  after a race.
- The game runs on another PC and a firewall blocks the port.

To check whether packets arrive, use Wireshark with the filter
`udp.port == 45000`.

## The HUD says PORT 45000 UNAVAILABLE

Another program is using the port, often a second copy of the HUD. Close it, or
change the port in both `config.json` and the game.

## The panels do not react to the mouse

Click-through is on. Press `Ctrl+Alt+H` or double-click the tray icon.

## The panels disappear

They hide while another app is in front of the game, and all but the status
and shift cue panels hide without live telemetry. Also check **Panels** and **Auto-hide when idle** in the
menu.

## Tire temperatures look wrong

Select the compound your car uses in the menu. The preset ranges are
approximations.

## The power curve is empty

It fills in while you drive at full throttle. These readings are skipped:

- the first second at full throttle after a long lift, while boost builds
- the first 150 ms after a gear change
- anything with the clutch pressed, in neutral or in reverse

Each 100 RPM step shows the median of its last five passes, so a single spike
does not bend the curve, and a detune takes over after three passes. The curve
resets when you switch cars.

## The shift lights never appear

The HUD needs the power curve and the gear ratios first. Take the car through
every gear at full throttle once, and rev one gear out to the limiter. The title
of the engine panel says what is still missing; see
[Shift cue](panels.md#shift-cue).

## Reporting a problem

Attach `hud.log` from `%APPDATA%\Fh6Hud`, or from the folder of `Fh6Hud.exe` if
there is a `config.json` in it. Run with `--debug`, or set
`"DebugLog": true` in `config.json`, for more detail. For a shift cue that does
not show up, the `[SHIFT-HEALTH]` lines tell whether the cue was drawn
(`mode=UP` or `mode=DOWN`, `nativeVisible=True`).
