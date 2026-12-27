# FH6 HUD — Improvement Backlog

The single place for all planned, open, and finished work on the HUD (the
former `TODO.md` is merged into this file). Proposals come from repo reviews
(UI, functionality, architecture, testing, telemetry data) and from driving
feedback.

**Legend.** `- [x]` done; `- [ ]` open (agreed, not done yet); a plain
bullet without a box is a declined or deferred proposal, with the decision
noted inline. The table below lists every open item.

Items are tagged with effort: **S** = small (< half a day), **M** = medium
(1–2 days), **L** = large (multi-day refactor). "Depends on" lists items that
must land first.

> Basis: review of commit `53d7020` (initial commit). Claims are grounded in
> the repo source and the official FH6 Data Out spec (`docs/fh6-data-out.md`);
> community-sourced facts are marked `[SRC]`. Tire ranges are approximations —
> FH6 does not expose the equipped compound over Data Out.
>
> Selection walkthrough completed 2026-08-05: every item reviewed against the
> current source; decisions recorded below. Second review wave (2026-12-20)
> added the items marked *wave 2* and merged `TODO.md`.

## Open work at a glance

| ID | Item |
| --- | --- |
| DATA-6 | Verify tire temperature ranges |
| UI-14, UI-15 | Settings window, layout mode |
| DIST-1 | Update check, first-run connection check |

---

## Tires & telemetry data

- [x] **DATA-1 — Car-switch detection via `CarOrdinal`** *(S, rescoped)*
  - Decision: switch detection only — **no car-name database** (community CSVs
    are unlicensed, high-maintenance, and the car name adds no HUD value).
  - `CarOrdinal` (S32 @ 212, parsed but unused): on change, reset
    `PowerCurveTracker` (fixes FUNC-3) and any per-car cached state. Power
    curve accumulates per car; a new ordinal starts a fresh curve.

- [x] **DATA-2 — Complete tire compound set** *(S, rescoped)*
  - Presets (**default = Rally**): Rally, Semi-Slick, Slick, Offroad, Snow,
    Street, Sport, Standard, Vintage, Vintage Race.
  - Supply community-observed optimal ranges, marked as approximations `[SRC]`
    — FH6 does not expose the equipped compound over Data Out, so selection
    stays manual.
  - Update `Telemetry/TireCompound.cs` + context menu (`MainWindow.xaml`).

- **DATA-3 — °F / °C display toggle** *(S)*
  - **Declined:** HUD stays °C-only.

- [x] **DATA-4 — Document the Data Out "Format" setting** *(S)*
  - Sled is a strict prefix subset of Car Dash (ends at `NumCylinders`,
    ~232 bytes): RPM, motion, suspension, slip, car identity. It has **no**
    speed, tire temps, power, fuel, or gear — nothing this HUD uses.
  - Selection is in-game: SETTINGS > HUD AND GAMEPLAY > Data Out Packet
    Format = **Car Dash** `[SRC]` (the official FH6 article omits the
    selector).
  - Add "Format = Car Dash" to the README in-game setup + troubleshooting
    tables and to the fh6-data-out skill; symptom of Sled: permanent
    "WAITING FOR TELEMETRY" (the listener silently drops datagrams != 324
    bytes).

- **DATA-5 — Verify FH5 vs FH6 layout claim in docs** *(S)*
  - **Declined:** FH6-only scope.

- [ ] **DATA-6 — Verify tire operating temperature ranges** *(M, from TODO.md)*
  - The `TireCompound` presets are community approximations `[SRC]`.
    Calibrate them against in-game behavior per compound.
  - The visibility part (larger state and signed delta above the current
    temperature) was resolved in issue #4.

- **DATA-7 — Detect the equipped compound or its effective range** *(L, wave 2)*
  - **Deferred (research):** FH6 Data Out has no compound, tire wear, or
    grip-coefficient field, so neither the compound nor whether a tire is
    really "in its window" can be read. The in-range state is only the
    selected preset compared against the temperature.
  - Possible research direction: learn an empirical grip-vs-temperature
    relation per car (peak lateral g reached at a given combined slip,
    bucketed by tire temperature) and show where grip peaks. Noisy (surface,
    load, and setup all affect grip) and needs many corners of data, so only
    worth trying once DATA-6 shows the presets are far off.

---

## UI

- **UI-1 — Live packet rate + error count in footer** *(S)*
  - **Declined:** a permanent Hz readout spends screen space on a rare
    diagnostic. The existing status ("NO DATA", "WAITING FOR TELEMETRY ·
    UDP n") already covers broken input. Counters stay available in `UdpTelemetryListener`
    if ever needed.

- [x] **UI-2 — Gear readout** *(S, rescoped)*
  - Gear chip next to the speed readout. FH6 observed mapping is 0=R,
    1-10=forward gears, and 11=N; values outside that range are not learned.
  - Boost/fuel/torque **declined for now** (panel space); revisit if panels
    become customizable.

- [x] **UI-3 — Per-tire delta vs optimal window** *(S)*
  - Tire card is only 3-state color (cold / in range / hot). Show how far a
    tire is off target (e.g. "HOT +8°") in the existing state slot — that is
    what tuning actually reacts to.

- **UI-4 — Auto-scaling speed bar** *(S)*
  - **Dropped:** the bar was deleted in PR #31 with the compact timer panel;
    it repeated the speed readout and did not earn its space.

- [x] **UI-8 — Independent, movable panels** *(L, done 2026-08-06)*
  - Replaces the single MainWindow with five panel windows (tires, engine,
    interval timers, speedo, status), each draggable and persisted as
    work-area fractions in `config.json` (`Panels` + `PanelPlacement`,
    anchored corners/edges). Default layout: tires bottom-left 20%, engine
    bottom-right ~80%, timers right edge 25% height, speedo below, status
    bottom-middle.
  - Architecture: `HudState` (shared listener/trackers/timers) + `PanelWindow`
    base (drag, persistence, shared context menu, global Ctrl+Alt+H) +
    `App`-driven single `CompositionTarget.Rendering` loop. Panels hide while
    there is no live data; the status panel stays as the chip.
  - Enabled the ARCH-2 deferral check ("customizable panels" was the trigger).

- [x] **UI-9 — Configurable panels** *(M, from TODO.md, done in `2ca5fbf`)*
  - Panels can be hidden, auto-hidden when their data goes idle (per-panel
    `IdleHideSeconds` with a global fallback), resized by dragging an edge,
    and moved by dragging; position, scale, and visibility persist in
    `config.json`.
  - Auto-hide is on by default (it was off, so panels stayed up in the tuning
    menu until switched on one by one); *All panels* in the menu switches it
    for every panel.

- [x] **UI-10 — Power curve axis markers** *(S, from TODO.md, done in PR #23)*
  - RPM and PS grid lines with labels behind the power curve, so a
    statement like "max power between 5750 and 6250 RPM" can be read off
    the panel. PR #23 also shades the 95% power band.

- [x] **UI-11 — Show the selected tire compound** *(S, from TODO.md)*
  - **Status:** Done. The tire panel header shows the compound name on the
    right and follows context-menu changes on the next frame.
  - Show the compound name in the tire panel header. It is the only hint
    that the in-range colors depend on a manual selection, and it reminds
    the driver to change it after a car switch (see DATA-7).

- [x] **UI-12 — Tray icon** *(S, wave 2, done in PR #30)*
  - In click-through mode, right-click passes to the game, so the hotkey
    is the only way back to the menu. A tray icon with the same menu (plus
    settings and quit) is always reachable.
  - The panel menu is now a technology-neutral model (`HudMenu` /
    `HudMenuItem`); the panels render it as a WPF `ContextMenu`, the tray
    icon (`TrayIcon`, a WinForms `NotifyIcon`) as a `ContextMenuStrip`, so
    both always list the same items. Click-through is now a checkable item.
    Double-click on the icon toggles click-through; the tooltip shows it.
    Also reachable while UI-13 hides every panel. The settings entry waits
    for the settings window (UI-14).

- [x] **UI-13 — Hide the HUD while FH6 is not focused** *(S, wave 2)*
  - **Status:** Done.
  - Check the foreground window's process; hide all panels while another
    app is in front, so the overlay does not sit on the desktop or other
    apps. Configurable (on by default).
  - The frame loop samples `GetForegroundWindow` 4×/s; `GameFocusGate`
    decides (pure, tested) and `PanelWindow.IsHiddenByPolicy` applies it with
    the manual and idle hides. The HUD's own windows count as the game; with
    no game seen running the HUD stays visible so the status panel and its
    menu stay reachable. Config: `HideWhenGameNotFocused` (default `true`),
    `GameProcessNames` (default `ForzaHorizon6`). Panels no longer take
    focus when they re-show (`ShowActivated = false`).

- [ ] **UI-14 — Settings window** *(M, wave 2)*
  - Port, tire compound and range, per-panel visibility and auto-hide,
    timers (FUNC-15), theme (UI-16), hotkeys. Today most of these need a
    `config.json` edit. Reachable from the context menu and the tray icon.
  - Already in the menu: compound, panel visibility, auto-hide. Still
    `config.json` only: port, custom tire range, idle seconds, and the timer
    list, which is also read only at startup.

- [ ] **UI-15 — Layout mode** *(M, wave 2)*
  - Explicit edit mode with snap-to-grid, alignment guides, "reset layout",
    and named layout presets (e.g. minimal, full, tuning).
  - Possible first step: a hotkey that switches between a Drive and a Tune
    set of panels. The power curve stays visible while driving, so the
    engine panel is not split.

- [x] **UI-16 — Themes** *(M, wave 2)*
  - **Status:** Done. Five themes (Default, Carbon, Violet, Color-blind safe,
    High contrast) and a background opacity, global with per-panel overrides,
    in the menu and applied at once. `HudTheme` holds the colors,
    `ThemeBrushes` gives each panel its own brushes and recolors them.
  - Tests simulate protanopia and deuteranopia to check that the
    color-blind-safe states stay apart, and check text contrast per theme.
  - Rendered over snow white: fine at 75%, grey labels are gone at 45%.
  - Brushes set by a `Style` are frozen by WPF and throw on a theme change;
    set them on the element (the tire panel's limit tick did this).
  - A few preset themes plus accessibility themes: a color-blind-safe
    palette (tire states and shift lights rely on red/green/yellow today),
    high contrast, and global and per-panel opacity. Move all brushes in
    `App.xaml` behind the theme so panels never hardcode colors.
  - Background opacity can land first, on its own *(S)*: one setting for the
    panel and card backgrounds (panels are 90% opaque today), with text and
    bars kept solid. Check readability over snow and bright sky.

- [x] **UI-17 — Progressive shift lights** *(M, from TODO.md, done in issues #11–#14)*
  - Six lights (two yellow, two orange, two red) fill during the final 20%
    of the RPM distance to the learned shift point; at the point all six
    turn red, "▲ UPSHIFT" appears in the same component, and it blinks.

- [x] **UI-18 — Readability and cue placement** *(M, from TODO.md, done in issue #4)*
  - Larger in-race text, and the shift cue moved into its own centered
    panel that can sit in the driver's field of view.

- [x] **UI-5 — Click-through affordance** *(S)*
  - When click-through is active, right-click passes to the game — the footer
    hint is the only way back. Toggle the footer text to
    "CTRL+ALT+H TO RESTORE" while click-through is on.

- [x] **UI-6 — Hotkey registration failure handling** *(S)*
  - `RegisterHotKey` return value is ignored (`MainWindow.xaml.cs`). If
    Ctrl+Alt+H is taken by another app the toggle silently dies. Surface the
    failure in the footer/status line.

- [x] **UI-7 — Window position re-anchor** *(S)*
  - Position is set once in `OnLoaded` from `ActualHeight`; with
    `SizeToContent=Height` layout may not be final. Re-anchor on
    `SizeChanged` to avoid the window drifting from the corner.

---

## Functionality

- [x] **FUNC-1 — Hold interval timers during telemetry gaps** *(M)*
  - *Bug.* `SpeedIntervalTimer` runs a wall-clock `Stopwatch`; `Update()` is
    only called while packets arrive, so a pause/menu mid-run inflates the
    time when data resumes.
  - **Fix approach:** drive elapsed from packet `TimestampMs` (U32 @ 4,
    parsed but unused) instead of a wall clock — gaps then cannot advance
    the timer by construction. (Wrong: that clock keeps running in menus. A
    gap now drops the run, see FUNC-15.)
  - Add timer tests feeding synthetic timestamps (supersedes TEST-2).

- [x] **FUNC-2 — Gate rendering on `IsRaceOn`** *(S, rescoped)*
  - When `IsRaceOn == 0` (menu/garage/stopped): hide the HUD panel but keep
    a minimal status chip visible — hiding everything would remove the
    right-click target and strand the context menu.
  - Treat as one "no live data" state together with the stale path; timers
    hold via FUNC-1. (In menus the game usually stops sending entirely, so
    staleness covers most cases; `IsRaceOn` adds finish/replay/paused states
    where packets keep flowing.)

- [x] **FUNC-3 — Reset power curve on car change** *(S)*
  - `PowerCurveTracker` resets only when `EngineMaxRpm` changes; two cars with
    the same redline keep the old curve. Reset on `CarOrdinal` change
    (see DATA-1).

- [x] **FUNC-4 — Persist config changes** *(S)*
  - `ApplyCompound` mutates the in-memory config but `HudConfig` has no
    `Save()` — menu changes are lost on restart. Add save-on-change writing
    `config.json`.
  - Scope: persist all fields (compound, range, port) **except** window
    position (the corner anchor is by design, not user state). Note:
    `HudConfig.Load` already honors a hand-edited `config.json` today;
    this closes the loop for in-app changes.

- [x] **FUNC-5 — Surface invalid config** *(S)*
  - `HudConfig.Load` silently falls back to defaults on malformed JSON. Show a
    status-line warning ("CONFIG INVALID, USING DEFAULTS").

- **FUNC-6 — Simulator cold-start temps** *(S)*
  - **Declined:** premise was wrong — cruise starts at ~60 °C, which is below
    every preset's minimum, so the COLD state already appears and the sim
    warms through the full spectrum.

- [x] **FUNC-7 — `Fh6PacketBuilder.Build()` defensive copy** *(S)*
  - `Build()` returns the internal buffer; mutation after build corrupts
    subsequent packets. Return a copy.

- [x] **FUNC-8 — Optimal upshift advisor** *(M, done 2026-08-06)*
  - Shift where the power in the current gear meets the power after the
    shift: `P(rpm) <= P(rpm * ratio_{n+1}/ratio_n)`; no crossover → redline.
  - `GearRatioTracker` learns per-gear rpm-per-(m/s) from telemetry (gated on
    clutch engaged, speed, driven-wheel slip via `DrivetrainType`), saturated
    mean re-converges on gearing changes (BUG-5 replaced this with rpm per
    driven-wheel rad/s and a median). `ShiftPointAdvisor` caches per-gear
    points on curve/ratio versions, latches with hysteresis. Display: shift
    RPM in the engine panel title + flashing shift lights (see FUNC-9).
  - Declined: pre-shift margin for shift time (redline fallback only),
    gear-ratio UI readouts. No advice in D/top gear by design.
  - Later revision (`[BUG]`): the red shift-point marker line on the power
    curve was removed — it sat on top of the blue curve, jumped with each
    gear's (different) shift point and while learning, and rendered only
    partially/intermittently, which read as a stray "moving red bar
    overlapping the blue". The curve now also truncates at the last sampled
    bucket instead of plunging to the canvas bottom while its high-RPM tail
    is still being learned.

- [x] **FUNC-9 — Downshift advice + prominent shift lights** *(S, done 2026-08-06)*
  - Downshift when the lower gear makes more power without hitting the
    limiter or landing past its own shift point: threshold
    `downshiftRpm(g) = (shiftRpm(g-1) − 400) · ratio_g / ratio_{g-1}` (the
    lower gear's optimal upshift point seen from this gear, minus a safety
    margin), engagement gated on a ≥1.5% power gain (deadband), same 150 RPM
    hysteresis latch as upshift.
  - Safety margin rationale (`[BUG]`): with power rising to redline,
    `shiftRpm(g-1)` falls back to redline and the un-margined threshold sat
    exactly at the RPM you land on after a limiter-bounce upshift — the HUD
    advised shifting straight back down into the limiter. The 400 RPM margin
    guarantees the post-shift RPM stays clear of the lower gear's shift
    point/redline. Also tightened the upshift crossover from `<=` to `<`
    (equal power = no benefit; flat curves previously "shifted at idle").
  - UI: a big flashing pill, first in the engine panel and now in the
    shift-cue panel (UI-18) — red "▲ UPSHIFT" (≥80%
    throttle) / blue "▼ DOWNSHIFT" (≥50% throttle); the title keeps the
    steady "SHIFT @ n" hint. Flicker-free: Hidden (not Collapsed) while
    blinking.

- [x] **FUNC-10 — CLI port override for test instances** *(S, done 2026-08-06)*
  - `--port N` on the HUD app overrides the configured port for that process
    only — a simulator-fed test instance can run beside the production app
    without mixing in the game's stream on the shared port. `Config.Port` is
    deliberately not mutated, so a menu-driven `Save()` can never persist the
    test port into `config.json`. Parser lives on
    `HudConfig.ParsePortOverride` (unit-tested: both `--port N` and
    `--port=N`, invalid/out-of-range values ignored); the simulator already
    supported `--port`.

- [x] **FUNC-11 — Continually adjust power curve and shift advice** *(M, from TODO.md, done in PR #23, issue #22)*
  - The curve was max-hold per bucket: a grip spike or a detune stayed in
    the curve and the shift points forever. PR #23 records full-throttle
    samples only, skips boost build-up after long lifts, and bridges
    unsampled buckets.
  - Each bucket shows the median of its last five **passes** (a pass is one
    visit of the bucket per gear and full-throttle run, valued at the median
    of its samples; bouncing across a bucket edge stays one pass).
    The first version took the median of the last five samples, a fraction
    of a second at 60 Hz, so a spike lasting a whole pass still took over;
    now it is outvoted, and a real change takes over after three passes.
  - Samples with the clutch pressed, in reverse or neutral, and for 150 ms
    after a gear change (power cut at full throttle) are skipped.
    A short lift keeps the boost wait in progress; a long lift, even with
    the clutch held, starts a new one.
  - The power band is drawn on its own layer and redrawn only when its range
    changes; the axis grid rebuilds only when the axes change (it used to
    rebuild on every full-throttle frame).

- [x] **FUNC-12 — Make shift-point learning visible** *(S, from TODO.md, wave 2)*
  - **Status:** Done, as the engine title only. A pill on the shift-cue
    panel was tried twice and dropped twice: first with a progress
    percentage (PR #27), which stalled at 91% on 1→2 and could not say what
    was missing; then with the hint below. The second one only showed where
    a higher gear had been seen, which after BUG-5 is almost never while a
    gear still learns (a fresh car learns each gear in its first pull), so
    in testing it appeared in first gear only.
  - `ShiftPointAdvisor.GetLearningStatus(gear)` reports the first input the
    upshift `n → n+1` still needs: current gear's ratio, next gear's ratio,
    power data near the redline (`RevHigher`, with the RPM to reach), or
    other full-throttle power data (e.g. the post-shift range).
  - The engine title shows "LEARNING 3→4 · REV TO 7200" (or "DRIVE GEAR 4",
    "FULL THROTTLE").
  - Top gear cannot be told apart from a gear that is still learning, so
    the title names the upshift only after a higher gear was seen
    (`GearRatioTracker.HighestGearSeen`). Before that it stays
    "SHIFT LEARNING".

- [x] **FUNC-13 — Manually reset the current car's learned data** *(S, wave 2)*
  - Done: two panel context-menu items, "Reset power curve (this car)" and
    "Reset learned shift data". `LearnedCarData` (telemetry library) owns the
    power curve, gear ratios and shift advisor and is the one reset path, also
    used on a `CarOrdinal` change. The commands are `HudMenuItem`s on
    `HudState`, so the tray menu (UI-12) lists them as well.
  - Context-menu (and later tray) item "Reset power curve (this car)" that
    clears the power curve, and "Reset learned shift data" that also clears
    the gear ratios and the advisor latch. Wanted regardless of FUNC-14:
    after a tune the old curve keeps feeding the shift advice until enough
    new pulls replace it.

- **FUNC-14 — Persist learned data per car** *(M, wave 2)*
  - **Deferred:** save the power curve and gear ratios per `CarOrdinal`, so
    a restart or a car swap does not require new pulls.
  - Only valid while the car's tune is unchanged, which cannot be fully
    detected. A fingerprint of `CarPerformanceIndex`, `CarClass`,
    `EngineMaxRpm`, `NumCylinders`, and `DrivetrainType` catches most
    performance upgrades (they change PI), but gearing changes leave PI
    unchanged. The gear-ratio tracker re-converges on its own within a few
    seconds per gear; a changed power curve does not.
  - *Depends on:* FUNC-13 (a manual reset is the escape hatch for tunes
    the fingerprint misses).

- [x] **FUNC-15 — Configurable timer catalogue** *(M, wave 2, done in PR #33)*
  - Done. `TimerCatalogue` turns the `Timers` names from `config.json` into
    timers: `quarter-mile`, or two speeds in km/h or mph; a falling pair is a
    braking run. Unknown names show in the status panel. The quarter mile and
    the braking distance sum up speed instead of using `DistanceTraveled`.
  - `[BUG]` First in-game test: a race that ended at speed, followed by a
    loading screen, counted as 100-0 in 0.05 s and became the best. The log
    also showed that `TimestampMs` keeps running in menus and rewinds, so the
    FUNC-1 assumption was wrong and a pause did inflate the speed timers. A
    gap of more than a second now drops the run in every timer.
  - Original proposal: more timer types without cluttering the panel: 0–100, 100–200,
    200–300 km/h (current), 0–60 mph, 100–0 km/h braking (time and
    distance), quarter mile (402 m from `DistanceTraveled`), and
    user-defined speed intervals. The driver picks which timers the panel
    shows (config first, settings window later, UI-14); default stays the
    current three.

- **FUNC-16 — Torque curve overlay** *(S, wave 2)*
  - **Declined:** torque is power divided by engine speed
    (`T = P / ω`), so it adds no information the power curve lacks. Shift
    points depend on power only: at a given road speed, wheel torque is
    proportional to engine power. The only extra insight is where a gear
    pulls hardest (the torque peak, often the wheelspin zone); the grip
    panel (FEAT-2) answers that more directly.

---

## New panels and features (wave 2)

- [x] **FEAT-1 — Laps panel** *(M, done in PR #33)*
  - Done. `LapTracker` records time over lap distance every 5 m and compares
    with the best lap recorded in this race. In the first in-game test
    (4 laps, 2 rewinds) the delta near each finish matched the real lap time
    difference within about 0.05 s.
  - Seen in `hud.log`: laps count from 0; `RacePosition` and the lap times are
    0 in free roam, but `CurrentRaceTime` and `DistanceTraveled` are not; all
    lap fields change in the same packet; the grid has a negative distance
    and 0 is the line; a rewind moves the clocks and the distance back.
  - `[BUG]` After a rolling start the lap clock restarts at the line with the
    same lap number, which gave a wrong delta in the first meters of lap 2.
    That restart now begins the lap.
  - Original proposal: current, last, and best lap from `CurrentLap`, `LastLap`, `BestLap`,
    plus `LapNumber` and `RacePosition`. Live delta to the best lap:
    `DistanceTraveled` is total distance, so save its value when
    `LapNumber` changes and use the lap distance (`DistanceTraveled` minus
    that value). Store the best lap's time per meter of lap distance and
    compare at the same lap distance. Hidden outside races, where the lap
    fields are 0.

- [x] **FEAT-2 — Grip panel** *(M, done in PR #31)*
  - Done in `GripAnalyzer` and the tire panel. It started as its own panel,
    but the two took too much of the screen, so each tire card now shows
    temperature and grip together. The panel is not hidden or faded while
    the tires are in range, since that would hide the grip too. A third
    warning, SLIDE, covers a tire past the limit that neither spins nor
    locks; the handbrake counts as braking. Warnings hold for 250 ms so
    short lockups are readable.
  - Per corner: wheelspin (slip ratio > 1 under throttle) and lockup
    (slip ratio < −1 under brake) warnings, plus a traction-limit bar from
    `TireCombinedSlip*` (0 = full grip, > 1 = sliding).

- [x] **FEAT-3 — Understeer/oversteer indicator** *(M, done in PR #31)*
  - Done, in the tire panel: a marker for the front/rear slip-angle
    difference, named only once the leading axle is past its grip limit.
    Front slip while countersteering (steering against the yaw rate) or not
    steering does not count as understeer. The first in-game test felt
    right, quick snaps from under- to oversteer included, so the thresholds
    stay; `--debug` logs `grip balance=…` with the values behind each change.
  - Compare front vs rear `TireSlipAngle*` (front sliding more = understeer,
    rear more = oversteer), cross-checked with yaw rate
    (`AngularVelocityY`) against steering input. Could live in the grip
    panel.

- [x] **FEAT-4 — Suspension panel** *(M)*
  - **Status:** Done, not yet driven in the game. Hidden by default, since it
    is a tuning aid and the screen is full enough. A corner counts at 98%
    travel and again only after dropping below 93%; `--debug` logs every hit
    (`suspension bottomed travel=…`) to check those limits from a drive.
  - The HUD draws about 40 frames per second but receives 60 packets, so the
    counter reads every packet from a queue; the other trackers still see only
    the latest packet per frame.
  - Per-corner travel bars from `NormalizedSuspensionTravel*` and a
    bottoming-out counter (travel at ~1.0) per corner, resettable. A key
    tuning aid for spring and ride-height changes.

- [x] **FEAT-5 — Car info** *(S)*
  - **Status:** Done, then moved. The first version put class and PI next to
    the gear, which read as noise there. The car info now lives in the status
    panel ("S1 845 · AWD · 8 CYL" while live), which was cleaned up at the
    same time: the static "FH6 // TELEMETRY" title and "DATA OUT | 60 HZ"
    footer are gone, the dot plus the car info replace "UDP n | LIVE", the
    port shows only while waiting for the first packet, and the hint line
    appears only for click-through, a taken hotkey, or an invalid config.
  - Mapping in `CarInfo` (D, C, B, A, S1, S2, R, X; the letters between
    D = 0 and X = 7 are `[SRC]`; drivetrain 0/1/2 = FWD/RWD/AWD per spec).

- [x] **FEAT-6 — Gearing info (top speed per gear)** *(S, done in PR #30)*
  - A top-speed row under the engine panel's power
    stats: one column per gear, the gear number above its top speed in
    large digits, the current gear highlighted, hidden until a value is
    known. The driven wheels' rolling radius is learned in
    `GearRatioTracker` (median of road speed ÷ wheel rotation speed while
    the driven tires' |slip ratio| is below 0.1); `GearingTable` computes
    the speeds.
  - The RPM drop per upshift was built and then dropped after the first
    in-game test: rarely useful while driving, and it cost the speeds their
    space. The speeds were enlarged to read at a glance.
  - `[BUG]` First in-game test (RWD): every gear read ~12% too fast (3rd
    168 vs 148 km/h driven, 4th 214 vs 191), a constant factor across
    gears. The top speed used `EngineMaxRpm`, but FH6's limiter cuts in
    below it (as in BUG-5). It now uses `PowerCurveTracker.ReachedRpm`, the
    highest RPM reached at full throttle with the clutch engaged; revving
    any gear into the limiter once makes every gear right.
  - `[BUG]` Second test: 154 vs 148 km/h in 3rd (+4.1%), 196 vs 191 in 4th
    (+2.6%). The wheel-based estimate assumes the driven tires do not slip,
    but under full power they do, more in lower gears. A gear driven at full
    throttle above 80% of `EngineMaxRpm` now uses the road speed per RPM
    measured there (`GearRatioTracker.GetPoweredSpeedPerRpm`), which includes
    the slip. Other gears keep the estimate, scaled by the nearest measured
    gear's slip and shown in grey. With `--debug`, `hud.log` records the
    shown speeds and their inputs whenever they change.
  - `[BUG]` Third test, from `hud.log` with two cars. Car 1 matched within
    1% once settled (62/104/150/191 shown vs 62.7/104.9/150.1/191.9
    driven), but each grey estimate started ~5% low right after the
    upshift and climbed for a quarter second (clutch slip in the first
    ratio readings); estimates now need 60 ratio readings (~1 s) in the
    gear. Car 2 (very high power) launched with heavy wheelspin: 1st was
    measured at 57 km/h for a gear that tops out at ~134, 2nd at 80 for
    ~195, and the grey 3rd inherited that slip (109 for ~272). Full-throttle
    readings with more than 15% driven-wheel slip are now ignored. Each
    pull's real maximum is logged as `pull gear=… maxSpeed=… maxRpm=…`.
  - PR #30 review: powered readings also skip the first 30 driving packets
    after a gear change, a launch, or a car switch (clutch slip with the RPM
    still above 80% in a close gear or at a launch; waiting at a standstill
    or with the clutch held does not count), and `ReachedRpm` no longer waits for the one-second boost wait,
    so a fast 1st-gear pull into the limiter counts.
  - Original proposal: speed at redline per gear and the RPM drop per
    upshift, from the learned ratios, in the engine or speed panel.

- **FEAT-13 — Real top speed for drag-limited gears** *(S–M, from driving feedback)*
  - **Deferred:** a bit odd, but not annoying in play. FEAT-6 shows the speed
    at the highest RPM reached, even in a gear the car has no power to rev
    out. Seen on 2026-12-22: 6th showed 333 km/h (grey estimate at 9239 RPM)
    while the tuning menu said 323.8, about 8980 RPM in 6th. Drag is the
    likely cause; part of the 3% gap may be tire slip.
  - Preferred: measure it. When the speed levels off at full throttle below
    the limiter, show that speed for the gear. Ignore climbs and collisions,
    so they cannot set a value that is too low. The estimate stays until the
    car was driven flat out once.
  - Alternative: learn the drag from full-throttle pulls and predict where
    power runs out. Data Out has no car weight, and hills, slipstream, and
    slip add error, so it could be off by more than the 3% it should fix.
  - The tuning menu's value is not in Data Out, so it cannot be copied.

- **FEAT-7 — Live route map** *(M)*
  - **Deferred (needs a use case):** a trace of `PositionX/Z` with the
    car's position. In races it could show the circuit with the best lap's
    line or braking points; in free roam it duplicates the game's minimap.

- **FEAT-8 — Drift meter** *(M)* — **Deferred:** drift angle
  (`atan2(VelocityX, VelocityZ)`), duration, and a simple score.

- **FEAT-9 — Jumps and speed traps** *(S–M)* — **Deferred:** airtime
  and distance while all four wheels are at full extension; peak speed held
  for a few seconds.

- **FEAT-10 — Input telemetry** *(S–M)* — **Deferred:** throttle,
  brake, clutch, and handbrake bars with a rolling trace, plus steering.

- **FEAT-11 — G-force meter** *(S)* — **Deferred:** friction circle
  from `AccelerationX/Z` with peak lateral and longitudinal g.

- **FEAT-12 — Platform features** — **Declined for now** (no current
  use): UDP forwarding to other apps, session record and replay, a
  second-screen web dashboard, and hardware shift lights.

---

## Distribution and docs

- [ ] **DIST-1 — Better packaging** *(M, wave 2)*
  - Done: `release.yml` publishes one self-contained `Fh6Hud.exe` to GitHub
    Releases; release-please sets the version and changelog. Settings and log live in
    `%APPDATA%\Fh6Hud`.
  - Open: an update check against the latest release, and an optional
    first-run check of the connection (port, firewall, Data Out settings).

- [x] **DOC-1 — Rewrite the README** *(S, from TODO.md)*
  - Short quick start with panel screenshots; panel details, configuration,
    troubleshooting and development moved to `docs/`.

- [x] **TOOL-1 — Makefile** *(S, from TODO.md, done in `2ca5fbf`)*
  - `make build`, `make run`, `make dev` (debug build with `--debug`), and
    `make test`.

---

## Architecture

- [x] **ARCH-1 — Extract `Fh6Hud.Telemetry` class library** *(M)*
  - The simulator and the test project both reference the WPF `WinExe`,
    dragging WPF into the test host and tying the tool to Windows.
  - Move `Telemetry/` (and `HudConfig`) into a plain `net10.0` library.
    Effects:
    - parser/timer/config tests run on **any OS** → enables the Linux CI
      follow-up (CI-1),
    - clean `MainWindow` ↔ `Telemetry` boundary.
  - *Depends on:* nothing. *Enables:* CI-1 (ubuntu job), TEST-1/3/4 on Linux.

- **ARCH-2 — Extract `HudPresenter` from `MainWindow`** *(L)*
  - **Deferred:** the stateful logic (`PowerCurveTracker`,
    `SpeedIntervalTimer`) is already extracted and tested; what remains in
    `MainWindow` is mostly formatting. Refactor only if the UI keeps growing
    (e.g. customizable panels) — record this decision in a short architecture
    note (README or docs) for future work.

---

## Testing & CI

- [x] **TEST-1 — `UdpTelemetryListener` loopback tests** *(M)*
  - Zero coverage today. Real loopback UDP: bind port 0, send crafted
    324-byte packets, assert `PacketReceived` + counters, and that non-324
    datagrams are ignored (pins the Sled-format failure mode). Tests real
    socket behavior, not mocks.

- **TEST-2 — `TimeProvider` injection for timer tests** *(M)*
  - **Declined:** superseded by FUNC-1's `TimestampMs` approach — timer tests
    feed synthetic packet timestamps, so they are instant and deterministic
    without a fake clock.

- [x] **TEST-3 — `HudConfig` tests** *(S)*
  - Missing file → defaults, malformed JSON → defaults + invalid flag
    (FUNC-5), valid round-trip including `Save()` (FUNC-4), `SourcePath` set.

- [x] **TEST-4 — `TireCompound` tests** *(S)*
  - `Find` case-insensitivity, unknown → null, preset sanity (min < max),
    the complete 10-compound set present, default = Rally (pins DATA-2).

- **TEST-5 — Presenter/render-pipeline tests** *(M)*
  - **Declined for now:** depends on ARCH-2, which is deferred.

- [x] **CI-1 — GitHub Actions workflow** *(S, done)*
  - `.github/workflows/ci.yml` runs on every push to `main` and every PR:
    the full validation on `windows-latest`, and the library tests on
    `ubuntu-latest` (the follow-up enabled by ARCH-1).

- [x] **CI-2 — Hooks and validation** *(S, from TODO.md, done in issue #4)*
  - `scripts/validate.ps1` (whitespace, IDE0055, Release build, tests) runs
    in CI and from the optional Lefthook pre-commit hook.

---

## Agreed implementation order

1. **Quick wins (bugs + hygiene):** FUNC-1 (TimestampMs timers), FUNC-3 +
   DATA-1 (ordinal reset), FUNC-2 (IsRaceOn gating), FUNC-4, FUNC-5, FUNC-7,
   DATA-4 (docs)
2. **Visible:** UI-2 (gear), UI-3 (tire delta), UI-5, UI-6, UI-7, DATA-2
   (compound set)
3. **Structural + tests:** ARCH-1 → CI-1 ubuntu follow-up, TEST-1, TEST-3,
   TEST-4
4. **Deferred/declined:** ARCH-2 + TEST-5 (revisit if the UI grows), UI-4
   (bar deleted), DATA-3, DATA-5, UI-1, FUNC-6, TEST-2

Wave 2 (2026-12-20), proposed order:

1. **Finish in-flight work:** FUNC-11 + UI-10 (PR #23) and BUG-4
   (PR #27) are merged; BUG-3, BUG-5 and FUNC-12 are done.
2. **Quick wins:** FUNC-13, UI-11, UI-13, FEAT-5 are done; UI-12 and
   FEAT-6 are done in PR #30.
3. **New panels:** FEAT-2 + FEAT-3 (grip, under/oversteer) are done in
   PR #31, FEAT-1 (laps) in PR #33; FEAT-4 (suspension) is done.
4. **Configuration:** FUNC-15 is done in PR #33, UI-16 is done; UI-14 and
   UI-15 are open (UI-14 first: layout mode needs a settings home). Revisit ARCH-2 here,
   since the UI grows.
5. **Release polish:** DOC-1 is done; DIST-1 and DATA-6 are open.
6. **Deferred:** FUNC-14, DATA-7, FEAT-7 – FEAT-11, FEAT-13.
   **Declined:** FUNC-16,
   FEAT-12.

## Resolved decisions (was: open questions)

- **Car-name database:** dropped. Only ordinal-change detection ships; the
  power curve is cached per `CarOrdinal` and reset on change.
- **Config persistence:** persist all fields except window position.
  `HudConfig.Load` already supports a user-supplied `config.json`; FUNC-4
  adds `Save()` so in-app changes persist to the same file.

---

## Bugs and post-mortems

- [x] **BUG-3 — HUD freezes after menus or loading screens** *(from TODO.md, fixed in `2ca5fbf`)*
  - **Symptom:** parts of the overlay stay visible but stuck, do not react
    to clicks, and stop showing new data. Seems to happen mostly after a
    menu or loading screen.
  - **Cause and fix:** WPF stopped raising `CompositionTarget.Rendering`
    when nothing on screen was dirty, so telemetry processing froze and
    hidden panels never came back. `2ca5fbf` drives the frame loop from a
    `DispatcherTimer` instead. Earlier steps: crash and render-stall
    diagnostics (`cdc3210`) and a reentrancy guard for presentation repairs
    (`954a8cf`).
  - Closed 2026-12-21: no freeze seen in play for a while. The watchdog
    stays; if it comes back, look for `RENDER STALLED` in `hud.log`.

- [x] **BUG-4 — Redline shift point from a partly learned power curve** *(wave 2)*
  - Done in PR #27.
  - **Symptom:** before the curve covers the upper rev range (e.g. only
    sampled up to 4000 RPM), the advisor reports a shift point at the
    redline for gears whose ratios are known, instead of "still learning".
  - **Cause:** `ShiftPointAdvisor.ComputeShiftRpm` scans from the power peak
    to the redline and skips RPMs where the current gear has no power data
    (`continue`). If no crossover is found it returns the redline ("no
    crossover: redline is optimal"), even when most of the scanned range
    was never sampled. The peak itself is only the highest sampled bucket,
    so with a partial curve it sits at the edge of the data.
  - A second effect of the same cause: the old bucket interpolation reads the
    RPMs just past the last sampled bucket as power falling toward zero, so
    the scan found a fake crossover at the edge of the data (e.g. a shift
    point of 4025 RPM on a curve sampled to 4000).
  - **Fix:** the scan stops at the last sampled bucket, and the redline
    fallback (no crossover) counts only when the curve has data in the top
    5% of the rev range (10% since BUG-5). Until then the gear stays
    "learning", and the engine title says what is missing (FUNC-12). A driver who always shifts early needs to rev one gear
    out once. Found while writing the FUNC-12 tests; reported again in the
    PR #27 review.

- [x] **BUG-5 — First-gear ratio learned too high; no 1→2 shift advice** *(2026-12-20)*
  - **Symptom:** the 1→2 upshift stayed "SHIFT LEARNING" (the dropped FUNC-12
    pill stalled at 91% there), or the 1→2 point sat at the redline; the
    2→1 downshift came too late.
  - **Cause:** `GearRatioTracker` learned rpm per *road* speed and averaged
    every sample. First gear is where the clutch still slips with the pedal
    released (automatic clutch at launch, anti-stall near idle) and where
    the tires spin; a slip ratio up to 1.0 was accepted. Both read as a
    bigger ratio. A synthetic launch put gear 1 about 33% high (clutch slip
    ~25%, wheelspin ~12%). The 1→2 step then looked bigger than it is, the
    predicted post-shift RPM fell below the sampled power curve and the
    advisor refused to guess.
  - **Fix:** ratios are rpm per *driven-wheel rotation speed*, which tire
    slip cannot bend, and each gear reports the median of its last 200
    readings, so the brief clutch slip at a launch is outvoted. `HudState`
    also stops feeding the same packet again on every UI frame.
  - **Second cause (same symptom, also 2→3 needing extra pulls):** the
    advisor scans from the power peak and gave up as soon as the post-shift
    RPM had no power data. For 1→2 that landing point (peak × ratio step)
    lies below anything a normal drive samples: the launch is skipped while
    boost settles and every real landing is higher, because you shift above
    the peak. The low-rev rule from `98a521e` is back: below the peak, power
    rises with RPM, so an unsampled landing point makes at most the lowest
    sampled power, and the scan carries on while the current gear makes at
    least that.
  - **By design:** a shift point still needs power data in the top 10% of
    the rev range once per car (any gear, one pull). Without it, a crossover
    above the highest RPM you reached cannot be told from "shift at
    redline" (BUG-4). Lowered from 5%, which meant bouncing the limiter.
  - **Redline fallback past the limiter:** with no crossover, first gear
    was advised at `EngineMaxRpm`, above where FH6's limiter cuts in, so
    the cue never fired. The fallback is now the highest RPM bucket
    actually reached at full throttle.

- [x] **BUG — "Moving" redline zone in the rev bar** *(2026-08-07)*
  - **Symptom:** the red revlimiter band "moves left into the blue current
    RPM bar" and is not at the car's actual redline.
  - **Root cause:** pre-`3fb635c` geometry — blue fill drawn on top of the
    zone, unclamped width. Above 90 % max RPM the fill covered the zone's
    left part, so the visible red band's left edge tracked the fill (up to
    18.5 px of travel per gear pull on a 260 px bar; the band vanished at
    the limiter). `3fb635c` clamped the fill and drew the zone on top; a
    pixel-level composite of the fixed build (exact palette, 114-frame
    profile) measures the perceived red edge at exactly the same pixel in
    every frame.
  - **Fix (2026-08-07):** `RedlineBrush` is an opaque yellow→orange→red
    `LinearGradientBrush` (the intermediate solid `#FFFF5C5C` fix replaced
    the former translucent `#59FF5C5C` brush), keeping the band anchored at
    the redline (top 10 % of `EngineMaxRpm`); regression lock added
    (`RevBarLayoutModelTests`: zone edge constant + fill never enters the
    zone under a driving profile; goes red on the legacy rules).
    A follow-up layout bug was found in the gradient build: the blue fill
    spanned both `Grid` star columns, so `SizeToContent` redistributed them
    from the fill's current width and made the gradient grow left at high
    RPM. Keeping the fill in column 0 preserves the fixed 10 % right zone.
  - **What would have prevented it:** a z-order/geometry regression test
    at the rev bar (none existed; `RpmBarGeometry` was pure math only).
    Now covered by `RevBarLayoutModelTests`.

- [x] **BUG — Test suite hangs on macOS (listener dispose deadlock)** *(2026-08-07)*
  - **Symptom:** `dotnet test` hangs forever; the host never finishes.
    Any `UdpTelemetryListener` test (and the whole suite) deadlocked.
  - **Root cause:** the listener's receive loop used an unbounded blocking
    `Socket.ReceiveFrom`, and `Dispose` relied on `socket.Dispose()` waking
    it. That is Windows behavior — on macOS/Unix disposing a socket does
    **not** unblock an in-flight receive, so `Dispose` blocked forever.
    CI was green only because it runs on `windows-latest`.
  - **Fix:** bound the receive (`ReceiveTimeout = 250 ms`, idle timeouts
    re-check the token), cancel → bounded `_loop.Wait` → dispose socket,
    and make `Dispose` idempotent (a double dispose surfaced by the new
    regression test). New test `Dispose_ReturnsPromptlyWhileReceiveIsBlocked`
    pins it. Full suite now runs on macOS: 95/95 green.
