# Weapon batch 3: three weapons and five fusions (2026-12-29)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-29

User: "Start batch 3" (Q-210, `docs/design/weapons.md`). Everything here is in the game: 24 base weapons and 24 fusions, the 1.0 minimum. Same tools and method as `2026-12-29-weapon-batch-1.md`.

## Result
- All eight sit inside the range of what was there, after heavy trimming: anything that heals or gathers a pack started far too strong.
- **Runs did not get easier this time.** Four players win 65% (64% after batch 2), solo 34% (45% after batch 2). Solo is back where batch 1 left it: with 24 weapons a solo player finds a pair less often.
- **Over all three batches** four players went from 45% to 65%, solo from 26% to 34%. The gap between solo and four players grew from 19 to 31 points: that is what a difficulty pass should look at.
- No build found is stronger than batch 1's strongest.

## New weapons on equal terms
Four copies at tier 1, nothing else, 60 runs each (± 0.03). Place of 24.

| Weapon | Power | Place |
|---|---|---|
| Leech Swarm | 0.49 | about 12 |
| Gravity Gun | 0.43 | about 14 |
| Fumigator | 0.40 | about 19 |
| *Best: Riot Shield, Bone Saw* | 0.67 | 1–2 |
| *Weakest: Tesla Coil* | 0.36 | 24 |

(The Gravity Gun's reach went from 4.5 to 4 u after this measurement.)

## One slot changes, the other three stay
Late builds (± 0.01–0.02). *Far*: Baseline keeping away. *Close*: Bulwark brawling. Hand-aiming 70% of the time.

| In the slot | Far | Close |
|---|---|---|
| Leech Swarm T4 | 1.47 | 1.45 |
| Gravity Gun T4 | 1.51 | 1.48 |
| Fumigator T4 | 1.30 | 1.44 |
| *Cryo Grenade T4* | 1.41 | 1.48 |
| *Spore Pod T4* | 1.37 | 1.44 |
| *Auto-Turret T4* | 1.50 | 1.45 |

| Fusion at E3 | Far | Close | Better parent far / close |
|---|---|---|---|
| **Parasite** | 1.71 | 1.60 | 1.47 / 1.48 |
| **Vacuum** | 1.70 | 1.63 | 1.51 / 1.48 |
| **Storm Well** | 1.69 | 1.53 | 1.51 / 1.50 |
| **Leech Nest** | 1.65 | 1.47 | 1.50 / 1.45 |
| **Backdraft** | 1.48 | 1.73 | 1.30 / 1.57 |
| *Coilgun* | 1.68 | 1.65 | |
| *Trapline* | 1.68 | 1.85 | |
| *Arc Saw* | 1.48 | 1.75 | |

- Parasite, Vacuum and Storm Well are at the top of the range at a distance, level with the Coilgun. First candidates for a trim.
- Leech Nest gains little up close: a brawler outruns its healing.

## What was changed after the first numbers
| | First | Now | Why |
|---|---|---|---|
| Parasite | damage 9, 8 leeches: 2.19 far | 4.8, 5 leeches | the strongest thing in the game by a wide margin |
| Leech Nest | damage 16, 9 leeches, heals 4%: 2.15 far | 6.5, 7 leeches, 1% | the same |
| Leech healing | 4% | 2% (fusions 1%) | at 4% it sat at the healing limit all the time, whatever the damage |
| Vacuum, Storm Well | burst 62 and 75: 2.01 and 1.94 far | 23 and 32 | a gathered pack multiplies everyone's area damage |
| Gravity Gun | damage 25, 4.5 u: 1.68 far | 15, 4 u, a little slower | better than every base weapon |
| All three gathering weapons | everyone to one point | packed around the middle | enemies on one point pushed each other out again at once, wider than before |
| Backdraft | charges 38, 1.9 u: 1.28 / 1.45 | 150, 3.3 u, and it keeps the Cutter's armor and healing: 1.48 / 1.73 | worse than its parent |

## Whole runs
Biome 1, same seeds.

| | 15 weapons | Batch 1 (18) | Batch 2 (21) | Batch 3 (24) |
|---|---|---|---|---|
| Won, 4 players (120 runs) | 45.0% ± 4.5 | 52.5% ± 4.6 | 64.2% ± 4.4 | 65.0% ± 4.4 |
| Won, solo skilled, chasing fusions (240 runs) | 25.8% ± 2.8 | 34.6% ± 3.1 | 44.6% ± 3.2 | 34.2% ± 3.1 |
| Fusions per player, 4 players / solo | 0.49 / 0.78 | 0.51 / 0.75 | 0.60 / 0.88 | 0.56 / 0.80 |
| Different fusions made, 4 players | 9 | 15 | 19 | 24 |

- All 24 fusions get made. The new five are rare (1 to 5 times each in 120 four-player runs): their parents are bought less than the common guns. Sunlance, Gunship Drone, Viper and Cryoflare Beacon are still 58% of all fusions.

## Broken builds
Strongest late build found, against a well-chosen one (350 to spend, 4 more mutations). Target: about 50%; one hunt is accurate to about ± 15 points.

| Build around | Over well-chosen | Best strength | What makes it |
|---|---|---|---|
| Vacuum | **+104%** | 3.02 | five Blast Casings (0.79 of it), Donor Bag |
| Storm Well | +70% | 2.88 | Donor Bag, Wide Charge, Rejection Meds |
| Backdraft | +69% | 2.89 | Wide Charge (0.63), Blood Pump |
| Leech Nest | +67% | 3.02 | Nerve Stapler, Coolant Serum, Hollow Needles |
| Parasite | +36% | 2.81 | Culture Medium, Piston Grips |
| *Batch 1's highest: Sunlance* | +72% | 3.28 | |

- **Blast Casing again:** it was also most of Dragon's Breath's +110%. Five copies on any area weapon. A limit of two or three copies would fix both; it's an item, so it's the characters session's call.

## The shop
`shop.json` `steer/no-room` 0.2 → 0.18, so that weapons that don't fit stay near half of the weapon cards at 24. At 0.16 (batch 2's guess) items took too much of the shop.

## Limits
Bots only. They throw at the nearest enemy, not into the middle of a pack, and don't run loops through their own gas, so the Gravity Gun and the Fumigator are worth more in good hands than here. How four gas trails look in a real fight, and whether gathering spoils a friend's aim, isn't measured.

## Review notes
