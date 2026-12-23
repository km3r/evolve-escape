# Fusions for Sledge and Riot Shield, and the Rot Grinder buff (2026-12-23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

User: "Build all three, and buff Rot Grinder too" (Q-186). **All of it is in the game now**; the first two sections are the prototype measurements it started from. Specs: `docs/design/content/evolved/slag-hammer.md`, `breacher.md`, `siege-ram.md`. Tool: `evolve-runner lab score` (new: scores set builds head to head).

One weapon slot changes, the other three stay the same. Power: 0.10 more is about 10% tougher enemies. All ± 0.01–0.02.

| In the free slot | At a distance (average bot) | Up close (Bulwark, aims often) |
|---|---|---|
| Sledge T4 | 0.90 | 1.10 |
| Riot Shield T4 | 0.92 | 1.09 |
| Incinerator T4 | 0.91 | 1.31 |
| Auto-Shotgun T4 | 0.87 | 1.01 |
| **Slag Hammer E3** | **0.93** | **1.30** |
| **Breacher E3** | **0.94** | **1.18** |
| **Siege Ram E3** | **0.94** | **1.21** |
| *In the game:* Shatter Baton E3 | 1.00 | 1.31 |
| *In the game:* Coilgun E3 | 1.03 | 1.27 |
| *In the game:* Rot Grinder E3 | 0.90 | 1.13 |

- All three beat their melee parent up close (+9 to +22%) and slightly at a distance (+2 to +4%).
- **Level E1 is already nearly as strong as E3** in this test (Slag Hammer 1.27 and 1.30; Siege Ram 1.23 and 1.21), because surviving limits these builds more than damage does. Watch whether feeding them feels worth it.
- The first, weaker prototypes gained −1 to +4% at a distance, too little for a fusion.

## With the melee loop
Late Bulwark build, fighting up close, with Scar Tissue, Spiked Harness and Blood Pump added.

| Fused slot | Without the loop | With it | The loop adds |
|---|---|---|---|
| none (Sledge T4) | 1.67 | 2.16 | +63% |
| Slag Hammer | 1.75 | 2.27 | +68% |
| Breacher | 1.83 | 2.37 | +72% |
| Siege Ram | 1.85 | 2.39 | +72% |
| Shatter Baton (in the game) | 1.89 | 2.41 | +68% |

None of them makes the loop stronger than the Shatter Baton already does (Blood Pump was still 2% here).

## Rot Grinder
It was weak for a fusion because its saws only shed spores when they touch someone. At a distance it had lost everything its Spore Pod parent did, and bigger numbers barely helped (0.90–0.91). It now also lobs a spore cloud at the nearest enemy.

| | At a distance | Up close |
|---|---|---|
| Bone Saw T4 (parent) | 0.90 | 1.08 |
| Spore Pod T4 (parent) | 0.93 | 1.03 |
| Rot Grinder E3 before | 0.90 | 1.13 |
| **Rot Grinder E1 now** | **0.94** | **1.13** |
| **Rot Grinder E3 now** | **0.99** | **1.21** |

Lobbed clouds are bio only. Tagged as melee, they healed the player from range and the fusion reached 1.18 at a distance, above every other one.

## Levels count for more
The fire, the shockwave and the shed spores ignored the fusion's level, so a fresh fusion was nearly as good as a full one. They now grow with it (`scalesWithWeapon`).

| Up close | E1 | E3 |
|---|---|---|
| Siege Ram before | 1.23 | 1.21 |
| Siege Ram, scaling (before its last change) | 1.16 | 1.21 |
| Slag Hammer, scaling | 1.27 | 1.30 |
| Rot Grinder, new | 1.13 | 1.21 |

The Slag Hammer still gains little from its levels.

## Broken builds
The strongest late build the lab could find with each fusion, against a well-chosen one. Target: about 50%. One hunt is only accurate to ± 15 points. Strength is on the same scale as above; the best gun build is 2.67.

| Fusion | Over well-chosen | Strength of the best build |
|---|---|---|
| Siege Ram, first numbers | +85% | 3.16 |
| **Siege Ram, final** | **+70%** | **2.96** |
| Breacher | +69% | 2.77 |
| Slag Hammer | +62% | 3.01 |
| Rot Grinder | +57% | 2.55 |
| *Sledge, no fusion (earlier today)* | +44% | 2.59 |

**Still above the target**, and the fusions aren't the main reason. With the Siege Ram build's items and mutations, other weapons in its slot score nearly the same:

| In the fused slot | Strength |
|---|---|
| Siege Ram (first numbers) | 3.13 |
| Shatter Baton (already in the game) | 3.09 |
| Slag Hammer | 2.95 |
| Sledge T4, no fusion | 2.81 |

The hunt found a better set: Blood Pump, Wide Charge, Rejection Meds, Cryo-Lattice, Spiked Harness and Scar Tissue. Taking out any one of the first four costs 0.15 to 0.38, so no single piece is the culprit.

**Changed:** Blood Pump 2% → **1.5%** per armor (it was the biggest part, and it affects every melee build). Siege Ram: 6 → **4** enemies per swing, wave 4 → **3** damage per armor and 2.6 → **2.3 u** (1.21 → 1.19 up close). Only the Siege Ram was hunted again; the other three were hunted before the Blood Pump change, so they should be a little weaker now.

**If playtests show it's too much:** lower Wide Charge or Rejection Meds next. Halving the Siege Ram's swing damage changed nothing in this build.

## Whole runs
Biome 1, same seeds, before and after this change.

| | Before | After |
|---|---|---|
| Won, solo skilled (400 runs) | 30.5% | 30.5% |
| Won, 4 players (150 runs) | 52.7% | 55.3% |
| Players who end with a fused weapon, 4 players | 9.3% | 9.8% |
| The same, solo skilled | 3.8% | 4.5% |

**Correction (same day):** the bot here never used the shop's FUSE IN, so these fusion shares are too low. With that fixed it is 24% with 4 players and 13% solo ([fusion odds](2026-12-23-fusion-odds.md)).

Three more recipes barely changed how often one is made in a biome 1 run; the Gunship Drone is still most of them. With 4 players, 600 players made 8 Slag Hammers, 7 Siege Rams, 1 Breacher and no Rot Grinder.

## Limits
Bots, solo, one build per column. Damage and healing are measured; how the weapons feel isn't.

## Review notes
