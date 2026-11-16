# Art review: character movement r1

Date: 2026-11-16 · Shown by: art-director (side session) · Verdicts by: user

Ask: **"address character movement. we want to make sure they all have it and it looks good."** All six playable characters (Baseline, Bulwark, Cryo Failure, Overclocked, Sightline, Triage). Presentation only: the sim, golden hash and tests are untouched.

## Audit (before)
All six are rigged on the shared 13-bone biped with the six `rig.py` clips (idle, run, dash, hit, down, revive). Every clip is found by name; no T-pose, no missing clip.

| Problem | Seen on | Cause |
|---|---|---|
| Feet slide at full speed | all | one run clip at a fixed pace, sped up to at most 1.5×. The models' legs are short (hip at ~26% of the height, ~0.37 u of leg), so the clip's feet cover ~4 u/s against a move speed of 6 u/s |
| Moonwalk when strafing or backpedalling | all; constant on gun holders (Sightline, Overclocked: the body faces the held weapon's aim, not the move) | the clip always runs "forward" relative to the facing |
| Facing snaps in one frame | all | facing set straight from the aim |
| Dash lunges sideways | all | the dash clip plays toward the facing (the aim), not the dash direction |
| No weight on start or stop | all | an instant clip switch (0.15 s blend); the only procedural motion on rigged characters was a fixed 6° lean (`motion` is unused when rigged) |
| No per-character flavour | all | the same clip on everyone |
| Weapon pointing out of the back | Baseline (Security SMG) | first logged as a held-weapon rule; corrected in r2: the SMG is `mode:auto`, so it **orbits**, and orbiting weapons pointed along their circle (tangent), so behind the character it stuck out of the back. Fixed in r2 (below) |

## Change (r1)
Procedural locomotion on top of the clips (`game/client/src/WorldView.Gait.cs`; values per character in `presentation/characters/*.json` `gait`, defaults in `GaitDef`):

- **Feet planted in the world**, stepped by distance travelled (two-bone IK on thigh + shin). The stride is capped by what the legs can reach, so no foot slides at any speed or direction. With these short legs, full speed is a quick bounding scurry with a flight phase.
- **Hips turn toward the move, spine back toward the aim:** strafe and backpedal step the right way and held weapons keep the aim.
- **Lean on a damped spring** from speed and acceleration: tips into a start, rocks back past upright on a stop. When still, a foot left out of place takes a catch-up step.
- **Free arms swing** against the legs; hips dip on each landing and roll toward the planted leg.
- **Turning is smoothed** at a per-character rate. **The dash faces the dash direction**, so the lunge reads, then turns back to the aim.
- Clips still play underneath (idle, hit) and alone for dash, down and revive; the legs blend out and back in (feet re-read from the clip pose).
- Reduced motion: no lean overshoot (critically damped), half the bounce, no shiver.

| Character | Flavour (role) | Key values |
|---|---|---|
| Baseline | neutral jog (balanced) | defaults: duty 0.74, lean 9°, arm swing 28° |
| Bulwark | heavy, wide, side-to-side stomp, slow to tilt and turn (tank) | stance ×1.25, sway 7°, bounce 0.07, stiffness 9, turn 10 |
| Cryo Failure | stiff shuffle, low feet, a limp and a shiver (control, failing cryo) | lift 0.05, limp 0.5, shiver 2.5°, arm swing 8° |
| Overclocked | hyper: hard forward lean, snappy, arms pumping (damage) | lean 15°, stiffness 20, damping 0.35, arm swing 40°, turn 30 |
| Sightline | smooth glide, steady upper body (precision) | bounce 0.015, damping 0.85, sway 1°, arm swing 10° |
| Triage | light and bouncy (support) | bounce 0.07, lift 0.13, damping 0.3 |

Review tooling (client flags, presentation only): `--motion-demo` (every demo player loops run, stop, backpedal, strafe, dash, idle, then a shown-only down and revive), `--screenshot-series`, `--no-gait` (the old motion, for before/after), `--camera-pitch` (side views). Scripts: `tools/review/motion_gif.py` (fixed-30 fps before/after GIF + MP4), `tools/review/motion_sheet.py` (still sheet).

## Shown
- Before/after GIFs, camera 10: Baseline, Bulwark, Cryo Failure; Overclocked, Sightline, Triage.
- 4P at max zoom 28.6, native pixels, before above after.
- Down → revive for all six (after).

## Checks
- `dotnet test game/Evolve.slnx`: 786 passed. Golden: PASS (31C35283E3D1F9AF). Self-test: PASS.
- iGPU bench (`bench.ps1 -GpuIndex 1 -Resolution 1280x800`), on par:

| Label | Avg FPS | 1% low | Main-thread CPU avg / p99 ms | GPU avg / p99 ms |
|---|---|---|---|---|
| b5r1 (last before this) | 146 | 140 | — | 6.04 |
| gait-r1 | 145 | 144 | 2.16 / 2.93 | 6.09 / 6.24 |

## Verdicts
| Character | Verdict (user's words) | Change |
|---|---|---|
| Baseline | accepted ("Accept all", after the enemy round) | none |
| Bulwark | accepted ("Accept all", after the enemy round) | none |
| Cryo Failure | accepted ("Accept all", after the enemy round) | none |
| Overclocked | accepted ("Accept all", after the enemy round) | none |
| Sightline | accepted ("Accept all", after the enemy round) | none |
| Triage | accepted ("Accept all", after the enemy round) | none |

## r2: the SMG pointing out of the back (user: "fix the smg pointing out the back")
- **Orbiting weapons** (every `mode:auto` weapon: Baseline's and Cryo Failure's Security SMG) now point where they last fired, or along the body's facing before their first shot. They turn smoothly (WorldView.cs). They still circle the body, but behind the character they aim past it, never out of its back.
- **Held weapons**, a related edge: the arm holding a held weapon turns toward that weapon's own aim (eased), within its reach: 120° out to its side and 60° across the body (`GaitDef.ArmReach` / `ArmCross`). The weapon in the hand points the same way, so a second held weapon firing elsewhere can't point backwards either.
- Shown: Baseline, the motion loop with two Guards to shoot at; before (the committed build) beside after.
- Checks: 786 tests pass, golden PASS, self-test PASS.

| Item | Verdict (user's words) |
|---|---|
| SMG / orbiting weapons r2 | accepted ("Accept"); merged with the weapon-visuals muzzle swing and kick from main |

