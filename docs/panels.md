# Panels

What each panel shows and how it works out its values. For positions and other
settings, see [Configuration](configuration.md).

## Shift cue

The HUD learns the car's power curve and gear ratios while you drive. The best
upshift point for a gear is where the power after the shift equals the power in
the current gear. There is no car database, and everything learned resets when
you switch cars.

| Cue | When | Throttle |
| --- | --- | --- |
| Six lights filling left to right (yellow, orange, red) | The last 20% of the RPM range before the shift point | About full |
| Six red lights and **UPSHIFT**, blinking | At the shift point | About full |
| **DOWNSHIFT**, blinking blue | A lower gear would make more power | About half |

If the car pulls all the way to the limiter, shifting at the limiter *is*
optimal and the lights run up to it.

A downshift is only suggested when it gains at least 1.5% power and lands at
least 400 RPM below the lower gear's own shift point and redline. That keeps the
cue from sending you into the rev limiter or straight back up a gear.

While click-through is off, the panel shows a `SHIFT CUE` placeholder so you can
position it.

The title of the engine panel shows the state of the learning:

| Title | Meaning |
| --- | --- |
| `SHIFT @ 6400` | Learned shift point for the current gear |
| `LEARNING 3→4 · DRIVE GEAR 4` | The next gear's ratio is missing |
| `LEARNING 3→4 · REV TO 7200` | Power data near the redline is missing (once per car) |
| `LEARNING 3→4 · FULL THROTTLE` | More power data is missing |
| `SHIFT LEARNING` | No higher gear has been driven yet |
| `SHIFT --` | Neutral, reverse or gear 10: there is no upshift point |

## Tires

- **Temperature** per tire in °C, colored for cold, in range or too hot for the
  selected compound, with the distance to the range when outside it.
- **Grip bar** per tire. The tick marks the limit.
- **Warnings** for a tire past the limit: `SPIN` (wheelspin under throttle),
  `LOCK` (lockup under brake or handbrake) or `SLIDE`.
- **Balance bar** comparing front and rear slip angles. The marker moves toward
  *UNDER* when the front slides more and toward *OVER* when the rear does. The
  title says UNDERSTEER or OVERSTEER once that axle is past its limit.

FH6 does not send the equipped compound, so select it in the menu. The preset
temperature ranges are approximations.

## Engine

- Current RPM, and a rev bar with the redline zone.
- The power curve, built from full-throttle driving, with the band of at least
  95% of peak power shaded.
- Current and maximum power in PS, and the RPM of the peak.
- The top speed of each gear, with the current gear highlighted. White values
  were measured at full throttle near the top of the gear; grey ones are
  estimates from the gear ratio. Rev one gear into the limiter once to fill
  them in.

## Interval timers

A timer starts by itself when your speed passes its start value. The time is
yellow while running and green when done, with the best run next to it. A braking
run counts only while the brake stays pressed, and the quarter mile needs a
standing start. The `Timers` setting chooses which timers are shown.

## Laps

Current, last and best lap, lap number, race position, and the live delta to
your best lap at the same distance (green ahead, red behind). The delta appears
once the HUD has recorded a full lap. The panel shows only in races, and as a
placeholder while click-through is off.

## Suspension

Hidden by default; switch it on under *Panels* in the menu when you tune springs
or ride height.

- **Travel bar** per corner: empty is fully extended, full is fully compressed.
  It turns yellow when little travel is left.
- **Bottom-outs** per corner: how often it used up all its travel. The corner
  shows `BOTTOM` for a moment on each hit.

The counts reset when you switch cars. After a tuning change, use *Reset
bottom-out counts* in the menu.

## Speedometer

Speed in km/h and the current gear.

## Status

The connection state, or the car's class, PI, drivetrain and cylinder count
while you drive. This panel cannot be hidden, so the menu always stays within
reach.
