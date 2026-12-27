# Configuration

Settings live in `%APPDATA%\Fh6Hud\config.json`; paste `%APPDATA%\Fh6Hud` into
the Explorer address bar to open the folder. The HUD reads the file at
startup and writes it when you move or resize a panel or change something in
the menu, so quit the HUD before you edit it. Without the file, the HUD uses
the defaults below.

If there is a `config.json` next to `Fh6Hud.exe`, the HUD uses that one instead
and writes `hud.log` beside it. Installs from an older zip therefore keep their
layout, and so do builds from source, which use the copy in the build output
folder.

| Key | Default | Meaning |
| --- | --- | --- |
| `Port` | `45000` | UDP port the HUD listens on (must match the game) |
| `DebugLog` | `false` | Write packet, render, state, panel, and exception diagnostics to `hud.log` |
| `TireCompound` | `Rally` | Compound preset for the optimal temperature range |
| `Theme` | `Default` | Color theme: `Default`, `Carbon`, `Violet`, `Color-blind safe` or `High contrast` |
| `BackgroundOpacity` | `0.9` | Opacity of the panel backgrounds (0.1–1); text and bars stay solid |
| `IdleHideSeconds` | `10` | Seconds without a change before a panel with `AutoHide` hides |
| `HideWhenGameNotFocused` | `true` | Hide all panels while another app is in front of the running game (the HUD's own windows count as the game) |
| `GameProcessNames` | `["ForzaHorizon6"]` | Process names (without `.exe`) treated as the game for `HideWhenGameNotFocused` |
| `Timers` | `["0-100", "100-200", "200-300"]` | Timers in the interval panel, top to bottom: `quarter-mile`, or two speeds in km/h (`80-120`) or mph (`0-60mph`). A falling pair (`100-0`) is a braking run. Read at startup |
| `Panels` | *layout below* | Per-panel settings: `X`/`Y` are fractions of the work area (0–1), `Anchor` is the panel corner/edge those fractions refer to (`TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `TopCenter`, `BottomCenter`, `Center`). `Scale` is the size (0.5–3), `Hidden` hides the panel, `AutoHide` hides it while its data does not change, for example in the tuning menu (on by default, except for `Status` and `ShiftCue`), and `IdleHideSeconds` and `BackgroundOpacity` override the global values |

Default panel layout:

```json
"Panels": {
  "Tires":     { "X": 0.20, "Y": 0.80, "Anchor": "BottomLeft", "IdleHideSeconds": 2 },
  "Engine":    { "X": 0.80, "Y": 0.80, "Anchor": "BottomRight" },
  "Intervals": { "X": 1.00, "Y": 0.25, "Anchor": "TopRight" },
  "Speedo":    { "X": 1.00, "Y": 0.42, "Anchor": "TopRight" },
  "Status":    { "X": 0.50, "Y": 0.92, "Anchor": "BottomCenter" },
  "ShiftCue":  { "X": 0.50, "Y": 0.50, "Anchor": "Center" },
  "Laps":      { "X": 0.00, "Y": 0.30, "Anchor": "TopLeft" },
  "Suspension": { "X": 0.00, "Y": 0.80, "Anchor": "BottomLeft", "Hidden": true }
}
```

## Themes and opacity

Choose both in the menu; they apply at once. *Background opacity* sets all
panels, and its submenus override single panels.

- **Color-blind safe** uses blue, white and orange instead of blue, green and
  red, and shift lights that also differ in brightness.
- **High contrast** uses a black background and brighter text.

Below about 75% opacity, the small grey labels get hard to read over snow or a
bright sky.

Compound presets: Standard, Street, Sport, Rally, Semi-Slick, Slick, Offroad,
Snow, Vintage and Vintage Race. Their ranges are defined in
[TireCompound.cs](../src/Fh6Hud.Telemetry/TireCompound.cs).

## Command line

| Argument | Meaning |
| --- | --- |
| `--port N` | Listen on port N for this run only; not saved |
| `--debug` | Write diagnostics to `hud.log` for this run |

## HUD on a second PC

Set **Data Out IP Address** in the game to the address of the PC running the
HUD, and allow inbound UDP on the port in that PC's firewall. Avoid ports
5200–5300: the game uses that range itself.
