# 0001: Engine selection

Status: **Accepted** · Owner: tech-architect · Date: 2026-11-02 · Updated: 2026-11-03 · Decided: 2026-11-03 · Supersedes: — · Superseded by: —

## Context
We need an engine before writing game code. The user's answers on 2026-11-03 shape it:
- **Low-poly 3D, top-down camera** (Q-004)
- **PC/Steam + Steam Deck**; consoles maybe later (Q-002)
- **4 local players** (Q-003)
- **C#** (Q-012)
- **Online later**, so the code must allow netcode (Q-010)

The game has hundreds of enemies and projectiles. It is built mostly by AI agents directed by one person, so text-based, testable tooling that runs without the editor counts heavily.

## Options
1. **Godot 4.x (.NET / C#)**: MIT, text scenes, fast iteration; crowds in 3D need custom work.
2. **Unity 6**: C#, mature 3D and crowd tooling, best console path; editor-heavy.
3. **Unreal 5**: already installed. Best rendering and networking, but binary assets, C++, and slow iteration make it a poor fit for agent-driven work.
4. Bevy, MonoGame and GameMaker were dropped (see the evaluation doc).

## Criteria and scores
See `docs/tech/engine-evaluation.md`. Weighted totals on paper: **Godot 93, Unity 89, Unreal 78** (out of 115).

## Facts
Checked 2026-11-02 and 2026-11-03; sources are in the evaluation doc.

## Validation spike
Plan: `docs/tech/spike-plan.md`. Results: `docs/tech/2026-11-spike-sim.md`, `docs/tech/2026-11-spike-godot.md`. The prototype itself was deleted once `game/` replaced it.

| Bar | Target | Godot 4.7.2 .NET |
|---|---|---|
| Main-thread CPU per frame, 300 enemies + 2,000 projectiles | ≤ 4 ms | **0.11 ms** |
| Integrated GPU at 1280×800 (≈3× weaker than a Steam Deck) | ≥ 60 fps, 1% low ≥ 50 | **185 fps**, 1% low 180 |
| Headroom | find the limit | Not reached (2,000 enemies + 4,000 projectiles still far above 60 fps) |
| Headless tests and determinism | exit code; golden hashes | Pass, in both editor and exported builds |
| Manual editor work | as little as possible | **0 minutes**: everything was done as text and from the command line |
| Edit → running | fast | 2.4 s |
| Release export | from the command line | 6.5 s, 181 MB including its own .NET runtime |

Deferred by the user: the Windows handheld run (P5) and the hands-on controller test (T1).

**The Unity half of the spike was not run.** Godot cleared every bar by a wide margin, and under the decision rule Unity could only have won with more than 30% extra headroom (which doesn't matter at these margins) or by matching Godot's zero manual editor work (unlikely for an editor-centric engine).

## Decision
**Godot 4.7.x .NET, with gameplay code in C#.** Accepted by the user on 2026-11-03. Confidence: high for PC and Steam Deck.

Game rules stay in the engine-independent C# sim core (ADR-0002). Godot is the presentation layer: rendering, input devices, audio, UI, and platform integration.

## Consequences
- **Godot gotchas found in the spike** (keep in mind):
  - A `.sln` file is needed next to the project to export C#.
  - Godot runs C# on the newest installed .NET runtime in editor runs. Exported builds bundle their own runtime.
  - Referenced projects must be forced to build optimized (`AdditionalProperties="Configuration=Release"`).
- Steam via GodotSteam (to be evaluated when Steam integration starts).
- Consoles, if ever, go through a third-party porting company.
- **Fallback stays cheap:** because the rules live in the sim core, switching engines means rewriting the rendering and input layer, not the game. Revisit only for a real blocker (e.g. consoles becoming a launch requirement).
