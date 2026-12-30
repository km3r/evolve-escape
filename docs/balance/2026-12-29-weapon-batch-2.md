# Weapon batch 2: three weapons and four fusions (2026-12-29)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-29

User: "Work on next batch" (Q-210, `docs/design/weapons.md`). Everything here is in the game. Same tools and method as `2026-12-29-weapon-batch-1.md`. Numbers with no "before" come from the final data, except the hunts (see Broken builds).

## Result
- The new weapons and fusions sit inside the range of what was there. The Frost Harpoon is the best melee choice up close by a little.
- **Runs got easier again:** solo wins 26% → 35% → 45% over the two batches, four players 45% → 53% → 64%. No single weapon explains it; a bigger pool does. **Difficulty needs a look before batch 3**, or right after it.
- No build found is stronger than the strongest one from batch 1.

## New weapons on equal terms
Four copies at tier 1, nothing else, 60 runs each (± 0.03). Place of 21.

| Weapon | Power | Place |
|---|---|---|
| Frost Harpoon | 0.64 | 3 |
| Needle Gun | 0.58 | 5–6 |
| Auto-Turret | 0.49 | 11 |
| *Best: Riot Shield, Bone Saw* | 0.67 | 1–2 |
| *Weakest: Tesla Coil* | 0.36 | 21 |

## One slot changes, the other three stay
Late builds (± 0.01–0.02). *Far*: Baseline keeping away. *Close*: Bulwark brawling. Hand-aiming 70% of the time.

| In the slot | Far | Close |
|---|---|---|
| Frost Harpoon T4 | 1.44 | 1.62 |
| Auto-Turret T4 | 1.50 | 1.45 |
| Needle Gun T4 | 1.45 | 1.48 |
| *Railgun T4* | 1.47 | 1.59 |
| *Sledge T4* | 1.30 | 1.58 |
| *Acid Sprayer T4* | 1.46 | 1.49 |

| Fusion at E3 | Far | Close | Better parent far / close | Fresh (E1) far / close |
|---|---|---|---|---|
| **Whaler** | 1.66 | 1.82 | 1.44 / 1.62 | 1.48 / 1.67 |
| **Trapline** | 1.68 | 1.85 | 1.44 / 1.62 | 1.51 / 1.73 |
| **Viper** | 1.59 | 1.55 | 1.45 / 1.48 | 1.43 / 1.48 |
| **Tesla Tower** | 1.57 | 1.53 | 1.50 / 1.45 | 1.48 / 1.49 |
| *Coilgun* | 1.68 | 1.65 | | |
| *Shatter Baton* | 1.51 | 1.87 | | |
| *Stormshot* | 1.65 | 1.69 | | |

- **Trapline is good everywhere:** level with the Coilgun at a distance and with the Shatter Baton up close. Each of those is good at one only. First candidate for a trim.
- A Tesla Tower fresh from the fusion is about as good as a T4 Auto-Turret; it pulls ahead with levels.

## What was changed after the first numbers
| | First | Now | Why |
|---|---|---|---|
| Whaler | damage 125: 1.79 / 1.92 | 88 | above every fusion there is |
| Trapline | harpoon 90, mines 48: 1.84 / 1.93 | 50 and 34 | the same |
| Trapline and Frost Harpoon | a yanked enemy slid past mines | an armed mine on the way catches it | the fusion's whole idea didn't work |
| Tesla Tower | damage 28, 5.5 u: 1.49 / 1.48 | 48, 6 u | no better than its parent |
| Auto-Turret | damage 7: 1.53 far | 5.5 | best base weapon at a distance |
| Needle Gun | damage 2.8 | 2.3 | too good at tier 1 for a gun that also weakens |
| Frost Harpoon | damage 26 | 24 | the yank is worth a lot by itself |

## Whole runs
Biome 1, same seeds.

| | 15 weapons | Batch 1 (18) | Batch 2 (21) |
|---|---|---|---|
| Won, 4 players (120 runs) | 45.0% ± 4.5 | 52.5% ± 4.6 | 64.2% ± 4.4 |
| Won, solo skilled, chasing fusions (240 runs) | 25.8% ± 2.8 | 34.6% ± 3.1 | 44.6% ± 3.2 |
| Fusions per player, 4 players / solo | 0.49 / 0.78 | 0.51 / 0.75 | 0.60 / 0.88 |
| Different fusions made, 4 players | 9 | 15 | 19 |
| Most common | Gunship 31% | Sunlance 26% | Sunlance 22%, Viper 15% |

- Every one of the 19 fusions gets made. Viper is common because its parents are common guns, like Sunlance.
- The batch 2 column includes the shop change below.
- Why a bigger pool helps: more pairs exist, so a shop more often has something that fits (assumption; the fusion counts point that way).

## Broken builds
Strongest late build found, against a well-chosen one (350 to spend, 4 more mutations). Target: about 50%; one hunt is accurate to about ± 15 points. Run just before the mine catch and Trapline's last trim (58 → 50), which roughly cancel out in the table above.

| Build around | Over well-chosen | Best strength | What makes it |
|---|---|---|---|
| Frost Harpoon, no fusion | **+89%** | 2.96 | Cryo-Lattice Implant (0.44 of it), Killer Instinct, Spiked Harness |
| Trapline | +63% | 2.94 | Rejection Meds, Cryo-Lattice Implant, Blood Pump |
| Whaler | +54% | 3.22 | three Overclock Serums, Scar Tissue |
| Viper | +48% | 2.82 | three Overclock Serums, Donor Bag |
| Tesla Tower | +42% | 2.34 | Power Cell, Donor Bag, three Adrenal Serums |
| *Batch 1's highest: Sunlance* | +72% | 3.28 | |

- The Harpoon's +89% is a Cryo melee build. Its best strength is about the Arc Saw's (2.98), so it isn't out of line.
- Nothing changed for these.

## The shop
With all slots full, 56% of weapon cards had no place at 21 weapons (the limit we test for is 55%). `shop.json` `steer/no-room` went from 0.25 to 0.2, as batch 1's report expected; the test passes again. It will need about 0.16 at 24.

## Limits
Bots only. They never yank with a plan, never choose where a turret stands and don't lead enemies over mines, so the numbers miss what these weapons are for. Whether a yank annoys the player next to you isn't measured.

## Review notes
