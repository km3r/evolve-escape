# 0001: Engine selection

Status: Proposed (spiking Godot and Unity) · Owner: tech-architect · Date: 2026-11-02 · Updated: 2026-11-03 · Decided: — · Supersedes: — · Superseded by: —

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
See `docs/tech/engine-evaluation.md`. Weighted totals: **Godot 93, Unity 89, Unreal 78** (out of 115).

## Facts
Checked 2026-11-02 and 2026-11-03; sources are in the evaluation doc.

## Recommendation
The scores are too close to decide on paper. **The user chose to spike both Godot and Unity** with the same tests and the same shared C# sim core (ADR-0002), then decide using the decision rule in the evaluation doc. Leaning: Godot, confidence: medium.

## Validation spike
See "Two-engine spike" in `docs/tech/engine-evaluation.md`: crowd performance, input, headless tests, sim-core integration, agent-verifiability, iteration speed.

## Consequences
- Either way the gameplay code is C#. With ADR-0002, most of it is engine-independent.
- Godot: Steam via GodotSteam; consoles via a porting company later.
- Unity: the user does more of the work in the editor; Personal license until $200k.

## Decision
(Filled in by the user after the spike.)
