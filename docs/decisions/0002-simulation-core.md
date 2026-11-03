# 0002: Engine-independent C# simulation core

Status: Accepted · Owner: tech-architect · Date: 2026-11-03 · Decided: 2026-11-03 · Supersedes: — · Superseded by: —

## Context
- Both candidate engines (ADR-0001) use C#, and we will spike both.
- Online play should be possible later (Q-010). Netcode is far easier when game rules are deterministic and driven by inputs.
- The balance analyst needs to simulate thousands of runs; QA needs replays to reproduce bugs; agents need tests they can run without an editor.
- The game is rendered in 3D, but **gameplay happens on a flat plane** (top-down). That makes simple 2D rules (circles, grids) enough for movement, collision and pathing.

## Options
1. **Sim core:** game rules in a plain C# library (`Evolve.Sim`) with no engine types. The engine only reads player input, draws the state, and plays sound and VFX.
2. **Engine-native:** game rules written with engine nodes and components, physics and navmesh.
3. **Hybrid:** the core rules (damage, upgrades, economy, waves) in a library; movement, collision and AI in the engine.

## Criteria and scores (1–5)
| Criterion | Weight | 1 Sim core | 2 Engine-native | 3 Hybrid |
|---|---|---|---|---|
| Netcode later | 3 | 5: inputs in, state out | 2: hard to bolt on | 3 |
| Testable headless (`dotnet test`) | 3 | 5 | 2 | 4 |
| Balance sims use the real rules | 3 | 5 | 1 | 3 |
| Engine lock-in | 2 | 5: engine swap possible | 1 | 3 |
| Speed to first prototype | 2 | 3: we write collision and pathing | 5 | 4 |
| Use of engine features (physics, navmesh, editor tools) | 1 | 2 | 5 | 3 |
| **Weighted total (max 70)** | | **63** | **32** | **47** |

## Proposed design
- **Fixed tick** (60 Hz, assumption). The engine renders at any frame rate and interpolates between ticks.
- **Inputs as commands:** each tick, each player submits `{move, aim, buttons}`. The sim never reads devices.
- **Seeded random numbers,** with one stream per system (spawns, drops, shop, combat), so replays match.
- **Stable entity IDs** and structure-of-arrays storage for enemies and projectiles (fast, and easy to sync over a network later).
- **Collision:** circles and simple shapes on the plane, with a spatial hash grid for broad-phase.
- **Pathing:** flow fields on a grid (cheap for hundreds of chasers heading for a few players).
- **Content as data:** weapons, mutations, enemies and waves are loaded from data files (format: ADR-0003, to be written).
- **Events out:** the sim emits events (`Hit`, `Kill`, `Fused`, `WaveEnded`, …) that the engine turns into visuals and sound.
- **Target `netstandard2.1`** so the same library runs in Unity and Godot (verify Unity 6's current .NET support during the spike).

## Recommendation
Option 1, confidence **medium-high**. Validate it in the two-engine spike (test #4).

What would change it: if the spike shows that our own collision or pathing costs much more than expected, or that syncing sim state into the engine each frame is a performance bottleneck, fall back to option 3.

## Consequences
- We write and maintain simple collision, spatial hashing and flow-field pathing (well-understood for this genre).
- There are two representations of each entity: sim state and its visual. A thin "view" layer maps one to the other.
- Floating-point results may differ between machines. That matters only for lockstep netcode; host-authoritative netcode avoids it, and fixed-point math is a later option.
- The balance analyst can run the real game rules headlessly; Python sketches are only for before the core exists.

## Decision
**Accepted by the user on 2026-11-03.** Game rules live in an engine-independent C# library. The two-engine spike (ADR-0001) is the first use and also validates it; if the spike hits the fallback conditions above, revisit with option 3.

## Amendment (2026-11-03): modern C#
With Godot chosen (ADR-0001), the user decided (Q-020) that the **real** sim core drops Unity compatibility: it targets the same .NET version as the Godot project and uses modern C#. The decision itself is unchanged: there are still no engine types in the sim core. An engine switch would now need small source changes (language features), not a rewrite.

**Check at project start:** Godot 4.7 targets `net8.0` by default, and .NET 8 support ends in November 2026. Test whether the Godot project, the sim core and the release export work on `net10.0` (current LTS); if so, use it.

### .NET target result (M0 Issue 2, 2026-11-03)
**.NET 10 (10.0.14) for everything**: sim core, tests, runner and Godot client. Verified: `dotnet test`, the Godot headless self-test, the release export (it bundles the .NET 10 runtime), and the exported build's self-test all pass.

Gotcha: Godot rewrites a client `<TargetFramework>` it can't parse (an MSBuild property) to `net8.0` on import, which then breaks the build against the net10 sim. The client `.csproj` therefore uses a literal `net10.0` kept equal to `EvolveTargetFramework` in `game/Directory.Build.props`.
