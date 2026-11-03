Runtime: .NET 8.0.33 | OS: Microsoft Windows 10.0.26200 | CPU cores: 16
Build: Release | Tiered PGO: default

## Stress levels (60 s = 3,600 ticks measured after 300 warm-up ticks, 4 bot players)

| Target enemies / projectiles | Avg alive (e / p) | Events/tick | Avg ms | p50 ms | p99 ms | Max ms | Alloc B/tick | Gen0 GCs |
|---|---|---|---|---|---|---|---|---|
| 300 / 2000 | 300 / 2000 | 9 | 0.076 | 0.069 | 0.161 | 2.363 | 0 | 0 |
| 600 / 2000 | 600 / 2000 | 13 | 0.083 | 0.077 | 0.150 | 0.375 | 0 | 0 |
| 1000 / 2000 | 1000 / 2000 | 17 | 0.127 | 0.122 | 0.186 | 0.357 | 0 | 0 |
| 1000 / 4000 | 1000 / 4000 | 25 | 0.163 | 0.159 | 0.222 | 0.446 | 0 | 0 |
| 2000 / 4000 | 2000 / 4000 | 35 | 0.318 | 0.307 | 0.474 | 0.706 | 0 | 0 |

## Worst case: players stand still, so enemies pile up around them (densest separation work)

| Target enemies / projectiles | Avg alive (e / p) | Events/tick | Avg ms | p50 ms | p99 ms | Max ms | Alloc B/tick | Gen0 GCs |
|---|---|---|---|---|---|---|---|---|
| 300 / 2000 | 300 / 2000 | 5 | 0.048 | 0.044 | 0.088 | 0.216 | 0 | 0 |
| 1000 / 4000 | 1000 / 4000 | 18 | 0.146 | 0.140 | 0.204 | 0.395 | 0 | 0 |
| 2000 / 4000 | 2000 / 4000 | 27 | 0.299 | 0.290 | 0.418 | 0.650 | 0 | 0 |

## Time per phase (ms per tick, average)

| Target | FlowField | Players | Enemies | HashBuild | Contacts | Projectiles | Spawning |
|---|---|---|---|---|---|---|---|
| 300e / 2000p | 0.006 | 0.004 | 0.020 | 0.009 | 0.000 | 0.035 | 0.001 |
| 600e / 2000p | 0.005 | 0.001 | 0.042 | 0.006 | 0.000 | 0.030 | 0.000 |
| 1000e / 2000p | 0.005 | 0.001 | 0.084 | 0.007 | 0.000 | 0.030 | 0.001 |
| 1000e / 4000p | 0.005 | 0.001 | 0.092 | 0.007 | 0.000 | 0.058 | 0.001 |
| 2000e / 4000p | 0.005 | 0.001 | 0.239 | 0.011 | 0.000 | 0.061 | 0.001 |

**P1 (300 enemies, 2,000 projectiles: avg ≤ 2 ms, p99 ≤ 3 ms): PASS** (avg 0.076 ms, p99 0.161 ms)
**P4 headroom: highest level inside the P1 budget: 2000 enemies / 4000 projectiles**

## Determinism (T4)

| Scenario | Ticks | Run A hash | Run B hash | Match |
|---|---|---|---|---|
| Wave, seed 12345 | 3600 | `AB7D8DECC379FE71` | `AB7D8DECC379FE71` | yes |
| Stress 300/2000, seed 12345 | 3600 | `CA76981C96979F0E` | `CA76981C96979F0E` | yes |

Engines must reproduce these hashes with the same scenario, seed and bot seed (1) to pass the cross-engine check.
