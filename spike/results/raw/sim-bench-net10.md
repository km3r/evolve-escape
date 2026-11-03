Runtime: .NET 10.0.14 | OS: Microsoft Windows 10.0.26200 | CPU cores: 16
Build: Release | Tiered PGO: default

## Stress levels (60 s = 3,600 ticks measured after 300 warm-up ticks, 4 bot players)

| Target enemies / projectiles | Avg alive (e / p) | Events/tick | Avg ms | p50 ms | p99 ms | Max ms | Alloc B/tick | Gen0 GCs |
|---|---|---|---|---|---|---|---|---|
| 300 / 2000 | 300 / 2000 | 9 | 0.078 | 0.073 | 0.183 | 3.135 | 0 | 0 |
| 600 / 2000 | 600 / 2000 | 13 | 0.091 | 0.084 | 0.178 | 0.597 | 0 | 0 |
| 1000 / 2000 | 1000 / 2000 | 17 | 0.137 | 0.132 | 0.196 | 0.430 | 0 | 0 |
| 1000 / 4000 | 1000 / 4000 | 25 | 0.177 | 0.173 | 0.245 | 0.467 | 0 | 0 |
| 2000 / 4000 | 2000 / 4000 | 35 | 0.334 | 0.327 | 0.467 | 0.760 | 0 | 0 |

## Worst case: players stand still, so enemies pile up around them (densest separation work)

| Target enemies / projectiles | Avg alive (e / p) | Events/tick | Avg ms | p50 ms | p99 ms | Max ms | Alloc B/tick | Gen0 GCs |
|---|---|---|---|---|---|---|---|---|
| 300 / 2000 | 300 / 2000 | 5 | 0.052 | 0.048 | 0.087 | 0.263 | 0 | 0 |
| 1000 / 4000 | 1000 / 4000 | 18 | 0.161 | 0.155 | 0.230 | 0.533 | 0 | 0 |
| 2000 / 4000 | 2000 / 4000 | 27 | 0.316 | 0.310 | 0.400 | 0.749 | 0 | 0 |

## Time per phase (ms per tick, average)

| Target | FlowField | Players | Enemies | HashBuild | Contacts | Projectiles | Spawning |
|---|---|---|---|---|---|---|---|
| 300e / 2000p | 0.006 | 0.004 | 0.020 | 0.008 | 0.000 | 0.038 | 0.001 |
| 600e / 2000p | 0.005 | 0.001 | 0.045 | 0.006 | 0.000 | 0.035 | 0.000 |
| 1000e / 2000p | 0.004 | 0.001 | 0.089 | 0.007 | 0.000 | 0.034 | 0.000 |
| 1000e / 4000p | 0.004 | 0.001 | 0.097 | 0.007 | 0.000 | 0.067 | 0.001 |
| 2000e / 4000p | 0.005 | 0.001 | 0.245 | 0.013 | 0.000 | 0.070 | 0.001 |

**P1 (300 enemies, 2,000 projectiles: avg ≤ 2 ms, p99 ≤ 3 ms): PASS** (avg 0.078 ms, p99 0.183 ms)
**P4 headroom: highest level inside the P1 budget: 2000 enemies / 4000 projectiles**

## Determinism (T4)

| Scenario | Ticks | Run A hash | Run B hash | Match |
|---|---|---|---|---|
| Wave, seed 12345 | 3600 | `AB7D8DECC379FE71` | `AB7D8DECC379FE71` | yes |
| Stress 300/2000, seed 12345 | 3600 | `CA76981C96979F0E` | `CA76981C96979F0E` | yes |

Engines must reproduce these hashes with the same scenario, seed and bot seed (1) to pass the cross-engine check.
