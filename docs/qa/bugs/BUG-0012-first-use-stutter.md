# BUG-0012: The game freezes briefly the first time effects appear

Severity: S2 major
Status: Fixed 2026-12-22 on `n1` (measured on the dev PC's integrated GPU; not yet confirmed on the handheld)
Found: 2026-12-22 · Build/version: `n1` fbf6c0b, Windows export · Frequency: always on a cold start (2/2 boss runs)

## Setup
Players: 4 bots · Devices: dev PC integrated GPU, 1280×800 (reported from an Windows handheld) · Wave/arena: Lockdown AI, W3 Survive, Escape

## Repro steps
1. Point `APPDATA` and `LOCALAPPDATA` at an empty folder, so no shader cache exists.
2. Run `Evolve.console.exe --gpu-index 1 --resolution 1280x800 -- --bench --bench-seconds 22 --bench-warmup 0 --bench-label cold --bench-out <file> --bench-run lockdown-ai`.
3. Count frames over 25 ms in the CSV after the first 5 s, then run it again without clearing the folder.

## Expected
No frame over 25 ms in the fight.

## Actual
Cold: 9 freezes of 29–146 ms; the repeat froze at the same moments (5.5, 5.6, 6.2, 9.9, 13.2, 16.6, 16.9 s). Warm: 0, and 2 in the repeat (at most 45 ms).

## Notes
- **Cause (traced with `--trace-first-use`):** each freeze follows the first draw of a new shader and mesh-kind combination: rigged models with the hostile rim, telegraphs, attack volumes, elite overlays, toon chips. Our own frame code takes 1–5 ms in those frames.
- **Fix:** `WorldView.WarmUp` loads every model and draws every overlay and effect material once at launch, behind a "Preparing…" cover, and keeps the materials so Godot doesn't drop their shaders. New models are covered by their data; a new kind of effect material needs a line there. `bench.ps1 -Cold` measures it and `-Cold -Trace` names what's missing.
- `export_presets.cfg` has `shader_baker/enabled=false`, and there is no warm-up pass during loading.
- `bench.ps1` skips the first 5 s and reuses the machine's cache, so the standing baselines miss this.
- Still there when warm: one 120 ms frame in W3 (cause unknown) and garbage collection pauses of up to 41 ms per run.
- Data: `docs/playtests/2026-12-22-debrief.md` Table B.
