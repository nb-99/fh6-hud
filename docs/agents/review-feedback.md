# Review Feedback

Applies to review comments from people and bots (Copilot and others) and to
bugs found while working.

## Fix only what we expect to hit

Fix a finding when it is valid **and** the situation can realistically happen
while driving FH6 with Data Out enabled. Decline it otherwise.

Fix:

- States the game really produces: menus and loading screens, rewinds, car
  switches, the clutch held during a lift, short lifts, single-speed cars (EVs),
  neutral and reverse.
- Bugs that change what the driver sees in normal play (a wrong shift point, a
  frozen panel, a cue that flickers).

Decline:

- Values Forza does not send: infinite or NaN power, negative RPM, malformed or
  truncated packets beyond the existing length check, reordered packets.
- Differences that cannot change the shown advice, such as being one 100 RPM
  bucket off on a heuristic threshold.
- Defensive checks for states the code already rules out earlier.
- Speculative generality ("what if a car had 20 gears").

When unsure, ask whether we have seen it in game or in a capture. If not,
decline and note it; add a fix once real data shows the problem.

## Keep fixes small

- Fix the realistic cause; don't add handling for neighbouring edge cases.
- Add one regression test per fixed bug, not a matrix of variants.
- Don't add tests for declined findings.

## Declining

Reply on the thread in one or two sentences: why it does not happen or does not
matter in practice. Don't change the code, and leave the thread for the
reviewer or the user to resolve.
