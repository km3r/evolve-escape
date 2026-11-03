# Phase 1 results: sim core (engine-independent)

Date: 2026-11-03 · Machine: desktop CPU (16 threads), Windows 11 · Runtimes: .NET 8.0.33 (what Godot 4.7 uses) and .NET 10.0.14
Raw output: `raw/sim-bench-net8.md`, `raw/sim-bench-net10.md`

## Verdict
| Check | Bar | Result |
|---|---|---|
| **P1** sim tick, 300 enemies + 2,000 projectiles | avg ≤ 2 ms, p99 ≤ 3 ms | **PASS**: avg **0.076 ms**, p99 0.161 ms (.NET 8), about 26× under budget |
| **P4** headroom | where does P1 break? | **Not reached.** 2,000 enemies + 4,000 projectiles: avg 0.32 ms, p99 0.47 ms |
| Allocations per tick | 0 (no garbage-collector stutters) | **0 bytes, 0 collections** at every level |
| **T4** determinism (same runtime) | same seed + inputs = same state | **PASS**: hashes match run to run |
| T4 across .NET 8 and .NET 10 | informational | **Identical hashes** |
| T4 across .NET and Mono (Unity) | informational | Pending (Phase 3) |
| Unit tests | all pass | **25 / 25** |

**What this means for ADR-0002:** its main risk, that writing our own collision and pathing would be too slow, is retired for spike-level features. The game rules cost almost nothing next to a 16.6 ms frame, so the engine's rendering will decide performance, not the sim.

## Stress levels (.NET 8; 3,600 ticks measured after 300 warm-up ticks, 4 moving bot players)
| Enemies / projectiles | Avg ms | p50 | p99 | Max | Alloc B/tick |
|---|---|---|---|---|---|
| 300 / 2,000 | 0.076 | 0.069 | 0.161 | 2.363 | 0 |
| 600 / 2,000 | 0.083 | 0.077 | 0.150 | 0.375 | 0 |
| 1,000 / 2,000 | 0.127 | 0.122 | 0.186 | 0.357 | 0 |
| 1,000 / 4,000 | 0.163 | 0.159 | 0.222 | 0.446 | 0 |
| 2,000 / 4,000 | 0.318 | 0.307 | 0.474 | 0.706 | 0 |

**Worst case attempt (players stand still, so enemies pile up):** cheaper, not more expensive: 2,000 / 4,000 averaged 0.30 ms. Separation caps how densely enemies can pack, so neighbor counts stay bounded.

**Where the time goes:** at 2,000 enemies, 75% is enemy steering + separation (≈0.12 ms per 1,000 enemies, roughly linear). Projectiles ≈0.015 ms per 1,000. The flow field is a flat ≈0.005 ms regardless of enemy count.

.NET 10 was within 5–10% of .NET 8 (slightly slower), so there's no reason to push for a newer runtime in Godot.

## Golden hashes for the engine clients
Engines must reproduce these exactly (scenario, seed 12345, `BotInputs` seed 1, 3,600 ticks):
| Scenario | Hash |
|---|---|
| `Scenarios.Wave(12345)` | `AB7D8DECC379FE71` |
| `Scenarios.Stress(300, 2000, 12345)` | `CA76981C96979F0E` |

## Caveats
- **The spike sim is much simpler than the real game.** It has 2 weapons per player, no status effects, mutations, procs or bosses. The real game will multiply per-hit work. The ~26× headroom is the room for that, not a promise.
- **Steam Deck CPU ≈ 3× slower** is an assumption. Even at 10× slower, 300/2,000 would be under 1 ms.
- **Single isolated ticks up to ~2.4 ms** (max column) appear occasionally; p99 stays under 0.2 ms. Likely OS scheduling or JIT tier-up. Watch for it inside the engines, where it would show as a dropped frame.
- Hit rate in stress mode is low (≈9 events per tick at 300 enemies), because the stress emitter fires in random directions. The engine benchmarks use the same scenario, so the comparison stays fair.
- Measured on one machine. Cross-machine float determinism (relevant only to lockstep netcode) is untested.

## Reproduce
```
cd spike/sim
dotnet test Evolve.Spike.Sim.slnx
dotnet build Evolve.Sim.Bench -c Release
Evolve.Sim.Bench/bin/Release/net8.0/Evolve.Sim.Bench.exe suite
```
