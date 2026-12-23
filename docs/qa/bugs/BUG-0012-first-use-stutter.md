# BUG-0012: The game freezes briefly the first time effects appear

Severity: S2 major
Status: Open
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
- Suspected: shader and pipeline compilation on first draw. Our frame code takes 1–5 ms in those frames. Not traced yet.
- `export_presets.cfg` has `shader_baker/enabled=false`, and there is no warm-up pass during loading.
- `bench.ps1` skips the first 5 s and reuses the machine's cache, so the standing baselines miss this.
- Still there when warm: one 120 ms frame in W3 (cause unknown) and garbage collection pauses of up to 41 ms per run.
- Data: `docs/playtests/2026-12-22-debrief.md` Table B.
