# Hive, Cardio, Medic Specimen and Swarm Host (2026-12-29)

Status: Report · Owner: balance-analyst · Tools: `evolve-runner lab implants`, `lab hunt`, `run`, `odds` · Decision: Q-220

**Verdict:** both characters play level with the roster and no build is broken. Two things to know: **teams of four win more often with this batch in the pool** (about 50% → 69%), and set odds needed a change, made here.

## What each implant adds
Same method as batch 1 (`2026-12-29-pyro-toxin.md`): % power added to a reference build, same seeds, 40 runs a cell, error about ±5. `hive` and `cardio` are new builds that already hold a full 3-set. "-" = not measured. Second Heart and Transfusion Grips were measured before drones were trimmed from 5 to 4 damage, which does not touch them.

| Implant (first / Mk II), % power | Hive | Cardio | Aimed guns |
|---|---|---|---|
| Hive Mind | 4 / 9 | - | - |
| Hatchery Grips | 6 / 5 | - | 8 / 12 |
| Hive Spine | 4 / 3 | - | 1 / 6 |
| Drop Pods | 1 / 0 | - | - |
| Carapace Nest (Swarm Host) | 7 / 7 | - | - |
| Vital Scanner | 3 / 4 | -1 / 1 | 1 / 3 |
| Transfusion Grips | 4 / 5 | 3 / 16 | 6 / 9 |
| Second Heart | 5 / 7 | 3 / 12 | 7 / 8 |
| Pulse Boots | -1 / 1 | 6 / 8 | 0 / 1 |
| Stim Drip (Medic Specimen) | - | 5 / 5 | - |

The band of the implants already in the game is about +3 to +16. Drop Pods and Pulse Boots need a dash, and bots only dash to dodge; Vital Scanner is held back by the cap on heal drops per wave. The lab has one player, so **healing an ally is worth nothing in this table**.

## Changed on the way
- "Every 12th hit" counts real hits. At first a fast gun needed about 21 of them, because each hit counted only by its proc coefficient. The card has to be true.
- Small drones: 5 → 4 damage.
- Hive 3 also gives one more drone: the element alone is worth nothing to a build without one.
- Vital Scanner: +50% drops → twice as often, and heals give 50% more. It measured 0 before.
- Pulse Boots 3 → 4 HP, Stim Drip 12% → 15%.

## Whole runs of Biome 1
Waves cleared (of 7), share of runs won, runs. Solo bots are skilled; team bots average. All on today's pool, one newcomer among other characters.

| P1 plays | Solo | 2 players | 3 players | 4 players |
|---|---|---|---|---|
| Baseline | 4.2 · 19% · 64 | 3.2 · 10% · 40 | 5.4 · 45% · 40 | 6.5 · 69% · 48 |
| **Medic Specimen** | 4.6 · 38% · 64 | 3.3 · 18% · 40 | 6.0 · 60% · 40 | 6.6 · 78% · 40 |
| **Swarm Host** | 4.1 · 22% · 64 | 2.9 · 10% · 40 | 5.6 · 55% · 40 | 6.4 · 68% · 40 |
| Triage (for comparison, drones at 5) | 4.6 · 36% · 64 | | | 6.6 · 82% · 40 |

Teammates: Overclocked at 2; Bulwark and Overclocked at 3; Bulwark, Cryo Failure and Overclocked at 4. Error: about ±0.55 waves solo, ±0.6 at 2 and 3, ±0.3 at 4; ±12 to 16 points on a win rate. Baseline solo was run before the drone trim. Four Swarm Hosts together: 5.9 waves, 22% (32 runs).

**The Medic plays like Triage**, the support already in the game. Neither is out of line.

## Why teams of four win more
Same characters, same 48 seeds, average bots:

| Pool | Waves | Won | Downs a run |
|---|---|---|---|
| Before this batch | 6.4 | 50% | 4.9 |
| With it, drones at 5 damage | 6.7 | 73% | 3.4 |
| … small drones and turrets do no damage | 6.4 | 62% | 4.3 |
| … Cardio's self-healing off | 6.6 | 65% | 4.0 |
| … Cardio 3 at half strength | 6.7 | 75% | 3.4 |
| **As built** (drones at 4, new set odds) | 6.5 | 69% | 3.4 |

So drones and healing each carry about half of it. The differences between single rows are within the error; the step from the old pool is not (2.4 standard errors at 73%, 1.9 as built). Solo did not get easier (Baseline 28% → 19%, within the error). **Left alone on purpose:** co-op was called overwhelming in playtests (2026-12-04). If four people find it easy, raise the 4-player budget before touching these pieces.

## Broken combinations
`lab hunt` (budget 240) on both builds: the best are led by older pieces (Volatile Samples, Wide Charge, Frost Halo, Power Cell). New ones that recur: **Hatchery Grips** and **Second Heart**, worth 0.03 to 0.27 power. The best builds reach 1.73 and 1.57, below the 1.85 to 1.87 of the fire and acid builds. Load: four Swarm Hosts, longest event queue 58 (limit 20,000), nothing dropped, slowest 1% of ticks 1.9 ms with other jobs running.

## Set odds (Q-140, Q-142)
Chance of an off-lean 3-set at 8 strains, `odds --strains 8x3+4`:

| Held-strain weight, pity | By wave 12 | By run end | Offers of one strain only |
|---|---|---|---|
| ×2.5, 3 (before) | 57% | 81% | 2.3% |
| ×3, 3 | 59% | 82% | 2.8% |
| ×3, 2 | 61% | 83% | 2.9% |
| **×4, 3 (set now)** | **63%** | 83% | 3.8% |
| ×4, 2 | 63% | 82% | 3.7% |

`mutationOffers.ownedStrainMultiplier` 2.5 → 4. The earlier advice to stay at 3 or below was there to keep offers mixed; with eight strains ×4 is still more mixed than ×2.5 was with four (6.3%). It lands just under the 65–70% goal. A lean strain stays at 97%. The model leaves out exclusives.

## Not measured
- Biome 2 and Hard.
- How it feels: whether 24 drones hide the enemies, and whether healing is noticed.
