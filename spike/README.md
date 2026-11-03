# Two-engine spike (throwaway)

Plan: `docs/tech/spike-plan.md`. **Outcome: Godot chosen (ADR-0001 accepted 2026-11-03); sim core validated (ADR-0002).**

Everything here is **throwaway**. The sim core may seed the real one; nothing else carries over.

| Folder | What | Status |
|---|---|---|
| `sim/Evolve.Sim` | Shared C# sim core (`netstandard2.1`, C# 9; no engine types) | Phase 1 done |
| `sim/Evolve.Sim.Tests` | xUnit tests (`dotnet test`) | 28 passing |
| `sim/Evolve.Sim.Bench` | Headless stress benchmark and determinism check (.NET 8 + 10) | Phase 1 done |
| `godot/` | Godot 4.7.2 .NET client (`bench.ps1`, `play.ps1`, `--selftest`) | Phase 2 done (input test and handheld run deferred) |
| `unity/` | Unity 6.3 LTS client | Not run: Godot accepted first |
| `results/` | Measurements: `sim.md`, `godot.md`, then `unity.md`, `comparison.md` | — |

## Quick commands
```
cd spike/sim
dotnet test Evolve.Spike.Sim.slnx
dotnet build Evolve.Sim.Bench -c Release
Evolve.Sim.Bench/bin/Release/net8.0/Evolve.Sim.Bench.exe suite
```

## Sim core at a glance
- `World.Step(PlayerInput[4])` advances one 60 Hz tick. Inputs in, state + `Events` out.
- Entities live in parallel arrays (`EnemyX`, `ProjX`, …), densely packed. Use `EnemyId` to follow one enemy across ticks.
- `PrevX/PrevY` arrays let renderers interpolate between ticks.
- `ComputeHash()` fingerprints the full state for replay and cross-engine checks.
- `Scenarios.Stress(...)` / `Scenarios.Wave(...)` and `Testing.BotInputs` give every client identical setups.

## Local tools
- Godot 4.7.2 .NET: `~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\` (use `..._console.exe` for command-line runs)
- .NET SDK 10.0.403
