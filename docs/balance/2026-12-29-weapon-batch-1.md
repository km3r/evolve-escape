# Weapon batch 1: three weapons and six fusions (2026-12-29)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-29

User: "Build batch 1" (Q-210, `docs/design/weapons.md`). Everything here is in the game. Tool: `evolve-runner lab score`, `lab weapons`, `lab hunt` and `run`.

## Result
- The three weapons sit in the middle of today's weapons. The six fusions sit among today's fusions, and all beat both parents in the situation they're made for.
- Aimed fusions still beat automatic ones at a distance, as intended.
- **Watch:** Sunlance is now the fusion bots make most, because its parents are two common guns. Its ordinary strength is normal (just under the Coilgun), but the strongest build found is built on it (Broken builds).

## New weapons on equal terms
Four copies at tier 1, nothing else, 60 runs each (± 0.03).

| Weapon | Power | Place of 18 |
|---|---|---|
| Plasma Cutter | 0.55 | 6 |
| Eel Lash | 0.46 | 9 |
| Revolver | 0.42 | 10 |
| *Best today: Riot Shield, Bone Saw* | 0.67 | 1–2 |
| *Weakest today: Tesla Coil* | 0.36 | 18 |

## One slot changes, the other three stay
Late builds, 120–200 runs each (± 0.01–0.02). Power: 0.10 more is about 10% tougher enemies. *Far*: Baseline keeping away. *Close*: Bulwark brawling. Both aim by hand 70% of the time.

| In the slot | Far | Close |
|---|---|---|
| Revolver T4 | 1.45 | 1.54 |
| Eel Lash T4 | 1.31 | 1.50 |
| Plasma Cutter T4 | 1.28 | 1.57 |
| *Railgun T4* | 1.46 | 1.58 |
| *Cattle Prod T4* | 1.29 | 1.59 |
| *Sledge T4* | 1.30 | 1.56 |

| Fusion at E3 | Far | Close | Better parent far / close |
|---|---|---|---|
| **Stormshot** | 1.67 | 1.70 | 1.45 / 1.54 |
| **Permafrost Mortar** | 1.61 | 1.60 | 1.46 / 1.47 |
| **Sunlance** | 1.58 | 1.72 | 1.46 / 1.58 |
| **Crop Duster** | 1.56 | 1.51 | 1.41 / 1.43 |
| **Dragon's Breath** | 1.50 | 1.51 | 1.28 / 1.57 |
| **Arc Saw** | 1.47 | 1.74 | 1.29 / 1.59 |
| *Coilgun* | 1.70 | 1.63 | |
| *Napalm Lance* | 1.64 | 1.59 | |
| *Gunship Drone* | 1.56 | 1.44 | |
| *Shatter Baton* | 1.50 | 1.87 | |
| *Rot Grinder* | 1.43 | 1.71 | |

- A fresh fusion (E1) is worth 1.37–1.52 at a distance, against 1.38–1.54 for five of today's.
- Dragon's Breath is the one exception up close: a Plasma Cutter alone is a little better there (1.57), because the fusion gives up the Cutter's armor and healing for reach.

## What was changed after the first numbers
| | First | Now | Why |
|---|---|---|---|
| Arc Saw | damage 54, saws only: 1.29 / 1.61 | damage 70, and it throws a bolt at 2 enemies within 6 u: 1.47 / 1.74 | it was barely better than a Cattle Prod, and did nothing until you were in the crowd (the same problem Rot Grinder had) |
| Dragon's Breath | damage 50, 5.5 u: 1.38 / 1.44 | damage 72, 6 u: 1.50 / 1.51 | barely better than the shotgun |
| Eel Lash | damage 16 | damage 18 | a little low at range |

## Whole runs
Biome 1, same seeds, before and after.

| | Before | After |
|---|---|---|
| Won, 4 players (120 runs) | 45.0% ± 4.5 | 52.5% ± 4.6 |
| Won, solo skilled, chasing fusions (240 runs) | 25.8% ± 2.8 | 34.6% ± 3.1 |
| Fusions per player, 4 players | 0.49 | 0.51 |
| Fusions per player, solo | 0.78 | 0.75 |
| Different fusions made, 4 players | 9 | **15** |
| The most common one's share | Gunship 31% | Sunlance 26% |

- Runs are a bit easier. The solo change (+9 ± 4) is probably real; the 4-player one could be chance. More weapons that fit a build is the likely cause, so difficulty needs a look once batches 2 and 3 are in, not before.
- The bigger pool did **not** make fusions rarer, because more pairs exist.

## Broken builds
The strongest late build the lab could find around each weapon, against a well-chosen one (350 to spend, 4 more mutations). Target: about 50%. One hunt is only accurate to about ± 15 points. *Italics*: the same gun build with only the weapons that were there before.

| Build around | Over well-chosen | Strength of the best build | What makes it |
|---|---|---|---|
| Dragon's Breath | **+110%** | 3.02 | five Blast Casings (0.76 of it), Donor Bag |
| Revolver, no fusion | **+95%** | 3.15 | crit items, Donor Bag |
| Sunlance | +72% | **3.28** | three Adrenal Serums, crit items, Donor Bag |
| Arc Saw | +68% | 2.98 | Synapse Relay, Blood Pump, Spiked Harness |
| Permafrost Mortar | +67% | 2.90 | Donor Bag, Rejection Meds, Blast Casing |
| Crop Duster | +43% | 2.44 | three Blast Casings |
| Stormshot | +39% | 3.18 | Donor Bag, crit items |
| *Railguns, SMG, Flare Pistol* | +62% | 2.99 | crit items, Overclock Serum |
| *Coilgun, Railgun, SMG, Flare Pistol* | +48% | 2.98 | Overclock Serum, Donor Bag |

- **The best gun builds got stronger:** 3.15–3.28 with the new guns against 2.99 without, so about 15 to 35% tougher enemies. Sunlance leads.
- **Dragon's Breath's +110% is mostly one item.** Its best build is only as strong as the old gun builds; it starts from a weaker ordinary one. Blast Casing stacks without limit on area weapons.
- Donor Bag is in eight of the nine best builds, with or without new weapons.
- None of these is changed. Blast Casing and Donor Bag are items, and one playtest will say more about Sunlance than another hunt.

**If playtests say it's too much:** Sunlance damage 175 → 160 first, then a limit on Blast Casing copies.

## The shop as the roster grows
With all four slots full, about half the weapon cards don't fit you: under 50% with 13 weapons, 52% now, and about 61% at 24 (estimate). To hold it near 50% at 24, `shop.json` `steer/no-room` would go from 0.25 to about 0.16. Not changed: it belongs with batch 2 or 3.

## Limits
Bots, mostly solo. They aim at the nearest enemy, so they undersell weapons that reward lining enemies up (Sunlance, Revolver). The 4-player value of Sunlance's marks wasn't measured on its own. How the weapons feel isn't measured at all.

## Review notes
