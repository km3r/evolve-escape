# Two-engine spike plan

Status: **Done.** Godot chosen (ADR-0001 accepted 2026-11-03). Phases 1–2 done; the input test and handheld run were deferred; Phase 3 (Unity) was not run. Results in `spike/results/`. · Owner: tech-architect · Last updated: 2026-11-03 · Decides: ADR-0001 (Godot vs. Unity) · Validates: ADR-0002 (sim core)

## Goal
Build the **same throwaway prototype** in Godot and in Unity, driven by **one shared C# sim core**, and measure what matters for this game: crowd performance with Steam Deck as the floor, 4-player input, headless testing, and how much of the work agents can do and verify on their own.

Everything under `spike/` is throwaway. The sim core may later seed the real one, but nothing else carries over.

Side benefit: the prototype has one auto weapon and one aimed weapon with the idle fallback, so it gives a first rough feel of the aiming model (Q-005).

## Versions (checked 2026-11-03)
| Tool | Version | Notes |
|---|---|---|
| .NET SDK | **10** (LTS) | Builds `netstandard2.1` and `net8.0`. .NET 8 support ends Nov 2026, so we skip it. |
| Godot | **4.7.2 .NET build** | The 4.6.1 in Downloads is the non-C# build and won't work. GodotSharp targets `net8.0`. |
| Unity | **6.3 LTS** (6000.3.x) | Supported to Dec 2027. Scripts use .NET Standard 2.1 / C# 9. A newer non-LTS release may be marked "recommended" in Hub; pick 6.3 LTS explicitly. |

**Language rule for the sim core:** `netstandard2.1`, `LangVersion 9`. No C# 10+ features (file-scoped namespaces, global usings, record structs), so the same code compiles in Unity.

## Layout
```
spike/
  sim/
    Evolve.Sim/          netstandard2.1 class library: the shared sim core
    Evolve.Sim.Tests/    xUnit tests (net10.0)
    Evolve.Sim.Bench/    console app: headless stress run, prints tick timings
  godot/                 Godot 4.7.2 .NET project, references Evolve.Sim via ProjectReference
  unity/                 Unity 6.3 LTS project; uses Evolve.Sim.dll copied to Assets/Plugins by a script
  results/               measurements: godot.md, unity.md, comparison.md, raw CSVs
```

## What the sim core contains (minimal)
| Part | Spike version |
|---|---|
| Tick | Fixed 60 Hz; `World.Step(inputs[4])` |
| Inputs | Per player per tick: move (vec2), aim (vec2), buttons |
| Storage | Structure-of-arrays pools: 4 players, up to 2,000 enemies, up to 8,000 projectiles |
| Collision | Circles on the plane + uniform spatial hash grid |
| Pathing | Flow field on a grid toward the nearest player (rebuilt every N ticks) + simple separation between enemies |
| Weapons | One `auto` weapon (nearest target) and one `aimed` weapon (stick direction; when idle, auto-fires at −40% rate) |
| Spawner | "Stress mode" holds a target enemy count; "wave mode" spends a simple spawn budget |
| RNG | Seeded PCG or xorshift, one stream per system |
| Output | Read-only state views for rendering, plus an event list (`Hit`, `Kill`, `PlayerOut`) |
| Determinism | `World.Hash()` over the full state, for replay and cross-engine checks |

Engine layer (each engine): reads devices and turns them into input commands; draws enemies and projectiles with **GPU instancing** and a vertex-shader walk cycle (per-instance phase); a top-down camera that fits all players; a debug overlay (fps, frame ms, sim ms, entity counts); a `--bench` mode that runs a scripted stress scene with bot inputs, writes a CSV and quits.

## Performance bars
Your dev PC (desktop CPU and GPU) is much faster than a Steam Deck, so "60 fps on the dev PC" proves nothing. Instead:

| # | Measure | Stress scene | Pass bar | Why |
|---|---|---|---|---|
| P1 | Sim tick time (dev PC) | 300 enemies, 2,000 projectiles, 4 players | **≤ 2 ms** average, ≤ 3 ms 99th percentile | The Deck's CPU is roughly 3× slower (assumption), so this keeps the sim under ~6–9 ms there |
| P2 | Main-thread CPU per frame, sim + engine (dev PC) | same | **≤ 4 ms** average | Leaves Deck headroom at 16.6 ms |
| P3 | GPU proxy: run on the **integrated GPU** at 1280×800 (Windows Graphics settings → app → "Power saving") | same | **≥ 60 fps** average, 1% low ≥ 50 | The iGPU is far *weaker* than the Deck's GPU, so a pass is a strong signal; a fail is inconclusive, not disqualifying |
| P4 | Headroom ceiling (dev PC) | raise enemies 300 → 600 → 1,000 | Report where P1/P2 break | Shows how much room is left for real content |
| P5 | **Windows handheld** (Windows handheld) in its lowest power mode (~13 W), 1280×800, low settings | same | 60 fps, 1% low ≥ 50 | Closer to a Deck than the dev PC, but still stronger, so it's an *optimistic* proxy. With P3 as the *pessimistic* one, the two bracket the Deck. No Steam Deck available (Q-018). |

The sim-only numbers (P1, P4) come first from `Evolve.Sim.Bench`, without any engine. These are the same for both engines except for runtime differences (Godot runs CoreCLR; Unity runs Mono or IL2CPP), so we measure both runtimes.

## Other tests
| # | Test | Pass bar |
|---|---|---|
| T1 | **Input:** the user's Xbox controllers (wireless adapter) + keyboard/mouse as separate players; unplug/power-off and reconnect mid-play; two pads swapped | Correct player mapping, no crash, rejoin works |
| T2 | **Headless:** `dotnet test` for the sim core; engine-level smoke test from the command line (Godot `--headless`; Unity `-batchmode -runTests`) | Runs with no editor open, and the exit code reports pass/fail |
| T3 | **Sim-core integration:** the same library is used unchanged in both engines | No engine-specific code in `Evolve.Sim` |
| T4 | **Determinism:** same seed + same inputs for 3,600 ticks → same `World.Hash()` in Bench, Godot and Unity | Must match within one runtime. Across runtimes is informational: it shows whether lockstep netcode would be possible. |
| T5 | **Agent-verifiability:** log every manual step you had to do in the editor, with minutes; % of project files that are text | Recorded; compared between engines |
| T6 | **Iteration:** seconds from saving a code change to seeing it running | Recorded |

## Phases
| Phase | Work | Who | Estimate (agent time) | Timebox |
|---|---|---|---|---|
| 0. Setup | Install tools (see checklist), `git init` | **You** + agent | ~30–60 min of your time | — |
| 1. Sim core | `Evolve.Sim`, tests, Bench; P1, P4, T4 (Bench only) | Agent | ~0.5–1 day | 1.5 days |
| 2. Godot client | Instanced rendering, input, overlay, bench mode; P2, P3, T1–T6 | Agent | ~1 day | 2 days |
| 3. Unity client | Same features in URP; same tests | Agent + **you** (editor steps) | ~1–1.5 days | 3 days |
| 4. Results | `results/comparison.md`, a recommendation, ADR-0001 updated to "Proposed: <engine>" | Agent | ~0.5 day | — |

Phase 1 needs only the .NET SDK, so it can start right after setup step 1. Overrunning a timebox is itself a result: note it and move on rather than polishing.

## Decision rule (from the evaluation doc, refined)
1. If one engine fails P2 or P3 and the other passes, pick the one that passes.
2. If both pass: **Godot**, unless Unity has clearly more headroom (P4 ceiling more than 30% higher) **or** Unity's T5 manual-work log is comparable to Godot's.
3. If both fail P1, the sim core design is the problem, not the engine: revisit ADR-0002 (option 3) before choosing.
4. The user makes the final call. This rule is a recommendation.

## Your setup checklist (status 2026-11-03)
1. ✅ **.NET 10 SDK** 10.0.403 installed.
2. ✅ **Godot 4.7.2 .NET** at `~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\`.
3. ⏳ **Unity Hub**, sign in with a Unity account, activate a **Personal** license, and install **Unity 6.3 LTS (6000.3.x)** with "Windows Build Support (IL2CPP)". This is the step that needs you.
4. ✅ **Controllers:** Xbox controllers with the Xbox Wireless Adapter. Test device: Windows handheld (Windows).
5. ✅ **Git** initialized on `main`.

## Not in scope
Real art, sound, UI beyond the debug overlay, the shop, mutations, fusion, bosses, Steam integration, and builds for anything but Windows.

## Risks
| Risk | Mitigation |
|---|---|
| Custom vertex-shader walk cycle is harder in one engine | Allowed to fall back to a simple bob/scale animation; record it as a finding |
| Unity editor steps block agents | Batch them into one or two sessions for you; log the minutes (that's T5) |
| Spike grows into a game | Hard "not in scope" list; timeboxes |
| Godot or Unity MCP bridges could help agents, but they are third-party tools | Not installed by default; propose separately if T5 looks bad, and only with your OK |

## Sources
- Godot 4.7.2 and .NET builds: [godotengine.org 4.7.2 archive](https://godotengine.org/download/archive/4.7.2-stable/), [GodotSharp on NuGet](https://packages.nuget.org/packages/GodotSharp/)
- Unity 6.3 LTS: [unity.com Unity 6 releases](https://unity.com/cn/releases/unity-6), [support window and patch notes (third-party)](https://www.issoh.co.jp/md/tech/10417)
- Unity .NET profiles: [Unity 6 manual: .NET profile support](https://docs-alpha.unity3d.com/Manual/dotnetProfileSupport.html), [Unity and .NET, what's next](https://unity.com/blog/engine-platform/unity-and-net-whats-next)
