# Phase 2 results: Godot 4.7.2 (.NET)

Date: 2026-11-03 · Machine: desktop CPU, desktop GPU + integrated graphics, Windows 11
Godot: 4.7.2 .NET editor binary running the project directly (no export yet). C# runs on .NET 10.0.14 (Godot picked the newest installed runtime).
Renderer: Forward+, Vulkan, MSAA 2×, one directional light with shadows. Raw output: `raw/godot-bench.md` + per-run CSVs.

## Verdict so far
| # | Test | Bar | Result |
|---|---|---|---|
| **P2** | Main-thread CPU per frame, 300 enemies / 2,000 proj | ≤ 4 ms avg | **PASS: 0.11 ms** avg, 0.26 ms p99. Whole frame p50 is 0.64 ms, an upper bound on all CPU work. |
| **P3** | Integrated GPU at 1280×800 (pessimistic Deck proxy) | ≥ 60 fps, 1% low ≥ 50 | **PASS: 185 fps**, 1% low 180 (shadows on) |
| **P4** | Headroom | find the limit | **Not reached.** 2,000 enemies + 4,000 proj: 1,182 fps on the desktop GPU; 1,000 enemies on the integrated GPU: 144 fps |
| P5 | Windows handheld, low-power mode (optimistic proxy) | 60 fps, 1% low ≥ 50 | **Deferred** by the user (2026-11-03). The pessimistic proxy (P3) passes with ~3× headroom, which is enough for the decision. The kit is ready for later (see below). |
| T1 | Input: Xbox pads + keyboard/mouse, hotplug | works | **Deferred** by the user (2026-11-03): multi-controller input is a well-solved problem in both engines. Join/leave/hotplug code and a test script are in place for later (steps below). |
| **T2** | Headless tests from the command line | exit code reports pass/fail | **PASS:** `--headless -- --selftest` exits 0/1. Also `dotnet test` for the sim core. |
| **T3** | Sim core used unchanged | no engine code in `Evolve.Sim` | **PASS:** referenced as a normal project; Godot loads it fine |
| **T4** | Determinism inside the engine | matches golden hashes | **PASS:** both golden hashes reproduced exactly |
| **T5** | Manual editor work | record minutes | **0 minutes.** The editor was never opened. Every project file is hand-written text (`project.godot`, `main.tscn`, `.cs`, `.gdshader`). |
| **T6** | Edit → running | record seconds | **2.4 s** (C# build ≈1.0 s + launch ≈1.4 s) |

## Benchmarks
Bench mode: stress scenario with 4 bot players, vsync off, uncapped fps, 8 s warm-up, 20 s measured.

| Run | GPU | Res | Shadows | Enemies / proj | Avg FPS | 1% low | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | GPU ms avg | Sim ms/tick |
|---|---|---|---|---|---|---|---|---|---|---|
| dgpu-300 | desktop GPU | 1080p | on | 300 / 2,000 | 1,429 | 720 | 0.64 / 1.39 | 0.11 / 0.26 | 0.26 | 0.072 |
| dgpu-300-noshd | desktop GPU | 1080p | off | 300 / 2,000 | 1,538 | 720 | 0.59 / 1.39 | 0.09 / 0.24 | 0.21 | 0.075 |
| dgpu-600 | desktop GPU | 1080p | on | 600 / 2,000 | 1,383 | 720 | 0.68 / 1.39 | 0.12 / 0.28 | 0.30 | 0.113 |
| dgpu-1000 | desktop GPU | 1080p | on | 1,000 / 2,000 | 1,313 | 720 | 0.72 / 1.39 | 0.13 / 0.31 | 0.34 | 0.165 |
| dgpu-1000-4k | desktop GPU | 1080p | on | 1,000 / 4,000 | 1,269 | 720 | 0.76 / 1.39 | 0.16 / 0.38 | 0.36 | 0.204 |
| dgpu-2000-4k | desktop GPU | 1080p | on | 2,000 / 4,000 | 1,182 | 753 | 0.83 / 1.33 | 0.18 / 0.56 | 0.45 | 0.379 |
| **igpu-300** | integrated GPU | 800p | on | 300 / 2,000 | **185** | **180** | 5.41 / 5.56 | 0.17 / 0.41 | 4.66 | 0.078 |
| igpu-300-noshd | integrated GPU | 800p | off | 300 / 2,000 | 218 | 210 | 4.59 / 4.76 | 0.14 / 0.35 | 3.83 | 0.077 |
| igpu-600 | integrated GPU | 800p | on | 600 / 2,000 | 164 | 160 | 6.06 / 6.25 | 0.20 / 0.48 | 5.34 | 0.115 |
| igpu-1000 | integrated GPU | 800p | on | 1,000 / 2,000 | 144 | 140 | 6.94 / 7.14 | 0.24 / 0.58 | 6.20 | 0.169 |

**Readings:**
- **The GPU is the limit, and there's lots of room.** On the integrated GPU, which is about 3× weaker than a Steam Deck's, the frame takes ~5.4 ms of a 16.6 ms budget at 300 enemies.
- Shadows cost ~15% on the integrated GPU.
- Each extra 1,000 enemies costs ~1.5 ms of GPU time on the integrated GPU, because the walk-cycle shader runs per vertex. That's cheap.
- Instancing works as intended: the whole scene is about 40 draw calls regardless of enemy count. Uploading instance data costs 0.03–0.08 ms per frame.
- The dedicated GPU's 1% low is stuck near 720 fps (1.39 ms) in every run, which points to OS or compositor frame pacing rather than the game. It's irrelevant at these frame rates.

## Exported release build (2026-11-03)
Export templates 4.7.2 .NET were downloaded from Godot's GitHub release (1.2 GB, SHA-512 verified against the published `SHA512-SUMS.txt`) and installed to `%APPDATA%\Godot\export_templates\4.7.2.stable.mono\`.

- **Export:** `godot --headless --path spike/godot --export-release "Windows Desktop" <out>.exe`. Takes 6.5 s, fully from the command line. The game is 181 MB on disk (72 MB zipped) and bundles its own .NET 8 runtime.
- **One gotcha:** the export needs a `.sln` file next to the project. The agent added it with `dotnet new sln`, still without the editor.
- **The exported build passes the self-test** (golden hashes match on its bundled .NET 8 runtime).

| Run | GPU | Res | Enemies / proj | Avg FPS | 1% low | Main-thread CPU avg / p99 ms | GPU ms | Sim ms/tick |
|---|---|---|---|---|---|---|---|---|
| export-dgpu-300 | desktop GPU | 1080p | 300 / 2,000 | 1,425 | 720 | 0.11 / 0.27 | 0.26 | 0.070 |
| export-dgpu-2000-4k | desktop GPU | 1080p | 2,000 / 4,000 | 1,185 | 781 | 0.17 / 0.52 | 0.45 | 0.347 |
| export-igpu-300 | integrated GPU | 800p | 300 / 2,000 | 185 | 180 | 0.17 / 0.44 | 4.66 | 0.074 |
| export-igpu-1000 | integrated GPU | 800p | 1,000 / 2,000 | 144 | 140 | 0.22 / 0.51 | 6.20 | 0.159 |

**Same as the editor-binary runs**, because the scene is GPU-bound, so the editor numbers above stand.

### Windows handheld test kit (P5)
`spike/build/evolve-godot-allyx-kit.zip` (72 MB; build output, not in git). Unzip it on the handheld, set Armoury Crate SE to **Silent (~13 W)**, run `run-allyx-bench.bat` (about 4 minutes, hands off), and send back `allyx-results.md`. `README.txt` in the kit has the details.

## Caveats
- Editor-binary and exported-build numbers match (see above).
- **The scene is much simpler than the real game:** no particles, VFX, post-processing, UI or extra lights. The headroom is the budget for those.
- **Godot picked the newest installed .NET (10)**, not .NET 8. Exported games bundle their own runtime, so this only affects editor runs.
- The integrated GPU is a *pessimistic* Deck proxy (much weaker GPU), and the dev CPU is far faster than the Deck's. The CPU side has a ~15× margin (0.11 ms vs. a 4 ms bar, with the Deck ≈3× slower).

## What the agent could do alone (input for T5 and the decision)
Everything except plugging in controllers:
- Wrote the project, scene and shader as text.
- Built with `dotnet build`, imported with `--headless --import`, and ran tests with `--headless -- --selftest`.
- Benchmarked with `--resolution` and `--gpu-index`, and quit with `--quit-after`.
- Took screenshots from inside the game and looked at them to check the visuals.
- Godot passes the game's exit code through, so pass/fail is scriptable.

## Input test (T1), deferred; about 5 minutes when picked up
1. Turn on two Xbox controllers (three if you have them). Keep the keyboard and mouse handy.
2. From the project folder run: `pwsh spike/godot/play.ps1`. A window opens; the top-left lists P1–P4 and an input log.
3. Press **A** on controller 1, then controller 2. They join as P1 and P2. Press **Enter** on the keyboard to join as P3; the mouse aims.
4. Move and aim with each. The aim arrow should be **bright while the right stick is held** and dim when it's released (the aimed weapon keeps firing, slower).
5. **Turn controller 2 off** (hold the Xbox button ~6 s, then *Turn off controller*). The game should pause and say P2 is disconnected.
6. **Turn it back on.** It should resume with P2 still in.
7. Turn controller 2 off again. Then press **A on controller 3** (it takes over P2), or **Start on controller 1** (P2 is dropped).
8. Press **Back/View** on a controller. That player leaves.
9. Close the window and tell me. The log is saved to `spike/results/raw/godot-input-log.txt`, and I'll check it.

## Reproduce
```
pwsh spike/godot/bench.ps1                 # full benchmark suite (~6 min; windows open)
& "<godot>_console.exe" --headless --path spike/godot -- --selftest
pwsh spike/godot/play.ps1                  # play mode for the input test
```
