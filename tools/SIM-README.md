# Play-simulation + screenshot harness

Runs the real game on Muse's Linux VM (Linux player, Xvfb, Mesa
software GL), drives the player through a scripted tour, screenshots
each stop, and asserts the state changes. Built 2026-12-11 at the
user's request ("ابنِ محاكاة اللعب والتصوير") because the Android APK
cannot run on the VM (ARM, no KVM/emulator).

## Run

```bash
~/workspace/billion-cans-factory/tools/run-sim.sh          # tour only
~/workspace/billion-cans-factory/tools/run-sim.sh --build  # rebuild first
```

Output: `~/workspace/bcf-sim/shots/*.png`, `sim-results.txt` beside
them, player log at `~/workspace/bcf-sim/player.log`. The script
verifies every shot is non-blank and not magenta (PIL pixel check)
and exits non-zero on any tour assertion failure.

Prerequisite: a valid Unity licence. If it lapsed:
`~/.local/bin/unity license activate --personal --accept-eula`
(if that says "Sign in with unity auth login", the stored token has
expired and the account owner must complete
`unity auth login --insecure-storage` in a browser first).
First run 2026-12-11: after re-login, activation still failed until
the stale auth broker (started before the login) was killed and
restarted (`unity auth broker ensure`); then activation succeeded.

The driver sets `Application.runInBackground = true`: under Xvfb the
player window never gains focus and Unity otherwise suspends after
frame 1. It also uncaps frame rate / vsync (0 Hz virtual display)
and queues interact presses at end-of-frame (the input reader clears
queued presses in LateUpdate).

## How it works

- `Assets/Editor/SimBuild.cs` builds a StandaloneLinux64 player
  (Mono, OpenGLCore) with the `BCF_SIM` define set for the
  **Standalone group only** — Android builds never contain the driver.
- `Assets/_Project/Scripts/Sim/SimDriver.cs` is wrapped in
  `#if BCF_SIM` and inert without `-bcf-sim`. It starts a new game
  (fresh temp HOME, never a real save), freezes the day/night cycle
  in morning daylight, then walks: spawn/tutorial → main heap
  collect → kiosk sell → (earn trips if needed) → collect → sorter
  feed → shop buy bag upgrade → washer machine panel → factory line
  view → monument → North Yard locked gate → stats panel.
- Movement is injected through the real `TouchJoystick` value,
  interactions through `PlayerInputReader.OnInteractButton()`, so the
  tour exercises the same paths as touch. Private fields are set by
  reflection; no game code changed for the harness. A leg that gets
  stuck teleports and records a NOTE in the results.

## Limits

Software rendering ≠ phone performance, and injected input ≠ touch
feel. This catches visual/layout/logic defects; the phone test still
owns performance, touch, and audio judgement. The 163-check logic
self-test (`BillionCansFactory.Editor.SelfTest.Run`) remains the
pre-build gate; run this harness when a change is visual.
