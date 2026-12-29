# Pyro, Toxin, Meltdown and Carrier (2026-12-29)

Status: Report · Owner: balance-analyst · Tools: `evolve-runner lab implants`, `lab hunt`, `run`, `odds` · Decision: Q-220

**Verdict:** the two characters play level with the rest of the roster, and nothing is broken. Three implants (Hot Soles, Acid Jets, Antivenom Sac) are worth little to bots, and only a person can judge them. Set odds are fine at 6 strains and will need work at 8.

## What each implant adds
Reference builds with their own implants taken out, then with one put in, same seeds, 60 runs per cell. Power = the lab's score (damage and survival). The error is about ±5 points, so smaller differences mean nothing. "-" = the build can't use it. The `fire` and `toxic` builds are new and hold a full 3-set, so a set bonus never hides in an implant's number.

| Implant (first / Mk II), % power | Fire | Toxic | Aimed guns | Late mixed |
|---|---|---|---|---|
| Flashpoint | 3 / 8 | 1 / 3 | 1 / 3 | 7 / 14 |
| Magma Grips | 10 / 13 | 5 / 5 | 7 / 8 | 8 / 12 |
| Cauterizer | 10 / 16 | - | 2 / 4 | - |
| Hot Soles | 3 / 2 | 1 / 2 | 1 / 1 | -1 / 4 |
| Core Breach (Meltdown) | 5 / 7 | - | - | - |
| Plague Eye | 6 / 6 | 2 / 0 | 7 / 12 | 4 / 15 |
| Contagion Grips | - | 8 / 15 | - | - |
| Antivenom Sac | - | 2 / 3 | - | - |
| Acid Jets | 0 / 0 | -2 / 0 | 1 / 2 | 0 / 1 |
| Incubator (Carrier) | - | 3 / 4 | - | - |

The band of the implants already in the game is about +3 to +16 (`2026-12-25-implants.md`).

- **Dashing and running:** bots dash to dodge, not to attack, so Acid Jets and Hot Soles read near 0, as Ghost Step did.
- **3-set bonuses are the big step:** the third Pyro piece was worth about 15 to 20 points on the fire build and the third Toxin piece about 10 on the toxic one (first pass, read from the implants with the smallest effect of their own). The Pyro 3 explosion was then cut by a quarter; the bonus itself was not measured alone again.

## Changed on the way
- Cauterizer: every 0.33 s → every 0.5 s (Mk II: 2 HP every 0.75 s). It read +30 / +50 on the fire build before, set bonus included.
- Contagion Grips: copying Corrode alone was worth nothing (it is already everywhere on a Toxic build), so it also deals damage.
- Hot Soles, Acid Jets, Core Breach, Flashpoint, Antivenom Sac, Incubator: raised.
- Meltdown: range −15% → −8%, hotter ring. The range loss alone cost a team of three about 1.4 waves.
- Carrier: damage −12% → −8%.

## Whole runs of Biome 1
Waves cleared (of 7), share of runs won, and runs in the sample. Solo bots are skilled; team bots are average.

| Character | Solo | Same character ×2 | ×3 | ×4 |
|---|---|---|---|---|
| Baseline | 4.6 · 28% · 72 | 4.1 · 9% · 32 | 4.5 · 9% · 32 | 5.5 · 25% · 32 |
| Bulwark | 4.2 · 21% · 72 | 3.8 · 9% · 32 | 4.3 · 22% · 32 | 5.3 · 31% · 32 |
| Cryo Failure | 4.7 · 31% · 72 | | | |
| Triage | 4.7 · 33% · 72 | | | |
| Overclocked | 5.7 · 51% · 72 | | | |
| Sightline | 6.3 · 72% · 72 | | | |
| **Meltdown** | 4.9 · 29% · 72 | 3.5 · 2% · 40 | 3.9 · 2% · 40 | 5.1 · 8% · 40 |
| **Carrier** | 5.3 · 29% · 72 | 3.3 · 2% · 40 | 3.5 · 0% · 32 (at −12% damage) | 4.2 · 3% · 32 (at −12% damage) |

Error: about ±0.4 waves solo, ±0.5 in teams.

**A whole team of the same newcomer is weaker**, because Burn and Corrode cap at 5 stacks per enemy for the whole team. A normal team is not (48 runs each, average bots, Carrier still at −12%, before the last Carrier change):

| Team | Waves | Won |
|---|---|---|
| Overclocked + Baseline / Meltdown / Carrier | 3.8 / 3.4 / 3.5 | 12% / 8% / 4% |
| Bulwark, Cryo Failure, Overclocked + Baseline / Meltdown / Carrier | 6.4 / 6.3 / 6.3 | 50% / 48% / 54% |

**The bigger pool did not move difficulty:** on the old content the same solo runs gave Baseline 4.5 (28%) and Bulwark 4.2 (19%).

## Broken combinations
`lab hunt` evolved the strongest build for a set budget (240) on the fire and toxic builds. The best ones are made of older pieces (Static Soles, Arc Gauntlets, Dynamo Heart, Blast Casing, Wide Charge). Of the new pieces only **Cauterizer** shows up, in every top fire build, worth about the same there as Arc Gauntlets. Watch it first. Worst case for load: 4 Meltdowns, longest event queue 38 (limit 20,000), nothing dropped.

## Set odds (Q-140, Q-142)
Chance of an off-lean 3-set, `odds --strains`:

| Strains | By wave 12 | By run end | Lean strain by wave 12 |
|---|---|---|---|
| 4 (before) | 88% | 98% | 100% |
| **6 (now)** | **72%** | 92% | 99% |
| 8 (after batch 2) | 57% | 81% | 97% |

The goal is about 65–70% by wave 12 (Q-142), so nothing changes now. Batch 2 must raise it: the held-strain weight (×2.5) or the pity count (3 offers). The model leaves out exclusives.

## Not measured
- Biome 2 runs and Hard. Everything above is Biome 1 on Normal.
- How any of it feels. Bots stand off; Meltdown wants the crowd.
