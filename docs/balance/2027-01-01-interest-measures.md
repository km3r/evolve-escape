# Is it interesting? Choices, piece values, winning builds (2027-01-01)

Status: Report, tool built · Owner: balance-analyst · Last updated: 2027-01-01 · Issue 5 of `docs/plan/issues/0.2-rounded-set.md` · For: the verdicts of Issues 12 and 13

## Result
1. **Just over half the shops are a real choice** (53 to 59% have two good cards). The first two are good (70 to 79%); the ones **before the Lockdown AI are the poorest**: 19 to 33% after wave 6.
2. **Winning isn't about one weapon.** Winners' main weapons are spread as if 9 to 16 were equally common.
3. **Winning builds differ in what deals the damage, much less in how you play:** aiming by hand differs by only 10 to 24% between two winners. That touches a pillar.
4. **Ascension makes items matter less:** about 20 of 48 are worth wanting on A5, against 33 of 46 on Hard.
5. **No item pair clearly beats its parts.** The synergies the game hints at don't show up in strength.

Bots compare well but predict people badly. "Good card" is about strength; what people enjoy is for the recorded runs and verdicts.

## Shops with a real choice
Share of shops, in %, with at least two good cards, by the wave just finished. *Good*: affordable, and worth at least 60% of the shop's best card for its price. 1,300 shopping runs a step, every character in turn.

| Step | All | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19 | 20 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Easy | **57** | 79 | 72 | 56 | 52 | 52 | 31 |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
| Normal | **53** | 79 | 72 | 55 | 50 | 53 | 29 | 47 | 55 | 51 | 52 | 43 | 54 | 56 |  |  |  |  |  |  |  |
| Hard | **55** | 79 | 73 | 56 | 47 | 51 | 31 | 45 | 56 | 51 | 51 | 44 | 53 | 62 | 49 | 57 | 57 | 59 | 55 | 59 | 64 |
| A1 | **59** | 79 | 71 | 45 | 31 | 38 | 19 | 31 | 71 | 67 | 66 | 57 | 68 | 71 | 59 | 68 | 67 | 68 | 64 | 70 | 73 |
| A2 | **58** | 76 | 70 | 42 | 26 | 38 | 26 | 26 | 67 | 67 | 69 | 55 | 64 | 73 | 49 | 69 | 70 | 66 | 62 | 66 | 72 |
| A3 | **59** | 76 | 73 | 39 | 27 | 38 | 33 | 34 | 73 | 69 | 68 | 52 | 72 | 68 | 60 | 68 | 65 | 68 | 66 | 65 | 72 |
| A4 | **59** | 76 | 73 | 38 | 23 | 37 | 31 | 32 | 71 | 71 | 72 | 58 | 69 | 70 | 56 | 71 | 65 | 68 | 64 | 64 | 71 |
| A5 | **58** | 76 | 73 | 38 | 28 | 38 | 33 | 33 | 72 | 70 | 69 | 54 | 72 | 67 | 47 | 67 | 66 | 65 | 63 | 65 | 70 |

- **The dip after waves 4 to 6** comes right before the boss that ends most lost runs. Weapon slots are full by then, so weapon cards stop fitting (Q-183).
- **Part of the jump after wave 7 is the method:** up to there cards are valued for early builds, after it for late ones. Compare within waves 1 to 7, or within 8 to 20.
- Piece values are measured on Hard (used for Easy and Normal too) and A5 (for A1 to A4).

## Winning builds
390 runs a step for Easy to Hard and A5, 156 for A1 to A4.

| Step (bots) | Items worth wanting | Main weapons that win | Winners play differently | Score |
|---|---|---|---|---|
| Easy (new) | 33 of 46 | 10 (310 wins) | 43% (distance 38, aiming 10, sources 81) | 0.57 |
| Normal (average) | 33 of 46 | 9 (276 wins) | 40% (distance 28, aiming 16, sources 75) | 0.55 |
| Hard (average) | 33 of 46 | 9 (103 wins) | 34% (distance 30, aiming 13, sources 60) | 0.54 |
| A1 (good) | 20 of 48 | 9 (118 wins) | 39% (distance 26, aiming 24, sources 66) | 0.47 |
| A2 (good) | 20 of 48 | 10 (123 wins) | 34% (distance 23, aiming 19, sources 60) | 0.44 |
| A3 (good) | 20 of 48 | 15 (125 wins) | 36% (distance 22, aiming 21, sources 65) | 0.46 |
| A4 (good) | 20 of 48 | 13 (121 wins) | 35% (distance 23, aiming 21, sources 62) | 0.45 |
| A5 (good) | 20 of 48 | 16 (274 wins) | 34% (distance 24, aiming 18, sources 61) | 0.45 |

- *Score* is the average of choice, items worth wanting and play difference. Use it to compare two versions of the game, not to judge one. A test pack with one dominant item scores clearly lower (`InterestTests`).
- **Characters, average player, Hard** (30 runs each, ±10 to 17): Breaker 40%, Cryo Failure, Swarm Host and The Gambler 37; **Baseline 13, Medic Specimen and Overclocked 10, Carrier 7**.
- **Good player, A5:** Bulwark 93, Breaker and Meltdown 90; Medic Specimen 47, **Baseline 37**.

- **These runs predate the fix for hurt bots**, which lifts new and average players. Win rates by character with fixed bots (24 runs each, ±17 to 20): average player on Hard: Breaker, Meltdown and Swarm Host 67%, Carrier 25, **Overclocked 17**; good player on A5: Breaker and Meltdown 96, Medic Specimen 62, **Baseline 42**.

## Piece values
How much tougher the enemies are that an ordinary build handles with one more copy of the piece, in %, ± 95%. Early = after wave 3, late = the last biome. An item is measured only in builds that can use it. A weapon replaces the build's last weapon, so its value is next to other weapons.

| | Strong | Weak |
|---|---|---|
| Items, early | **Scar Tissue, Riot Vest, Lead Apron, Black Budget**: staying alive wins | **Cracked Ampoule** hurts on both steps |
| Items, late | Scar Tissue, Patient Zero; Volatile Samples on Hard, Wide Charge and Crash Cart on A5 | many within a few % of nothing |
| Weapons | **Frost Harpoon**, Cryo Grenade, Cryo Mine Layer, Gravity Gun | Bone Saw, Riot Shield, Sledge, Eel Lash (see limits) |
| Fusions (A5) | **Backdraft +50**, Storm Well, Tesla Tower, Coilgun | Siege Ram, Rot Grinder |
| Serums and implants | Backup Cortex, Reactive Plating, Transfusion Grips, Cryo-Lattice, Flashpoint | **Accelerant Serum** |

The full table is at the end.

## Pairs
67 item pairs share a theme. On Hard, 1 is above its parts beyond the margin and 4 are below: about what chance gives, with a lean to *less* than the parts when both pieces keep you alive. On A5, 10 are above, but 7 of the top ones share Quick-Release Heels, whose own reading came out low. **Nothing to act on.**

## Possible duplicates
Same job, and values that can't be told apart. For the verdicts to weigh; looks and feel aren't measured.

| Pair | Same job | On |
|---|---|---|
| **Bone Saw / Riot Shield** | 100% | Hard, A5 |
| Arc Saw / Cattle Prod | 100% | A5 |
| Cryo Grenade / Whaler | 91% | A5 |
| **Cattle Prod / Riot Shield**, **Plasma Cutter / Riot Shield**, **Flare Pistol / Revolver** | 89% | Hard, A5 |
| Auto-Turret / Cryo Mine Layer, Bone Saw / Cattle Prod, Bone Saw / Plasma Cutter, Cryo Grenade / Revolver, Arc Saw / Bone Saw, Arc Saw / Riot Shield | 89% | A5 |
| Parasite / Viper | 87% | A5 |

No two items, serums or implants qualify. "Same job" compares stats, tags, triggers and reach; the Riot Shield's blocking is not part of it.

## Recommendation
1. **Look at the shop after waves 4 to 6** (Issue 13 and Q-183): it offers the least choice just when it matters most.
2. **Have the verdicts ask of each weapon whether it changes how you play**, not only what it does. Aiming is where builds are most alike.
3. **Settle Bone Saw against Riot Shield and Flare Pistol against Revolver** in Issue 12.

## Limits
- **Melee is undersold here:** one melee weapon swapped into a ranged build is not played up close. Don't cut a melee weapon on these numbers.
- Most values are within ±6, so order the top and bottom, not the middle.
- Solo only. Support and healing for others is worth nothing to these bots (Medic Specimen, Donor Bag, Shared Battery).
- Early values have no check of their own against plain runs; they use the late scale (assumption).

## Run it again
```
dotnet run --project game/tools/Evolve.Runner -c Release -- interest --step hard --profile human-normal --per-piece 120 --out game/build/interest
dotnet run --project game/tools/Evolve.Runner -c Release -- interest --step a3 --profile skilled --values-from a5 --out game/build/interest
```
The content review page reads these values from `docs/balance/piece-measures.json`, written by `tools/bots-v2/piece_measures.py`.

New piece values take about 15 to 40 minutes a step; after that a step takes one or two.

## Every piece
<details><summary>Items</summary>

| Piece | Hard, early | Hard, late | A5, early | A5, late |
|---|---|---|---|---|
| Scar Tissue | +20 ± 4 | +8 ± 8 | +15 ± 6 | +14 ± 7 |
| Riot Vest | +13 ± 4 | +5 ± 3 | +10 ± 6 | +6 ± 3 |
| Black Budget | +10 ± 4 | +8 ± 2 | +7 ± 6 | +4 ± 3 |
| Volatile Samples | +4 ± 4 | +27 ± 11 | -5 ± 6 | +4 ± 7 |
| Patient Zero | +6 ± 4 | +10 ± 12 | +2 ± 6 | +9 ± 7 |
| Lead Apron | +9 ± 4 | +3 ± 3 | +11 ± 7 | +4 ± 3 |
| Feedback Loop | +2 ± 4 | +14 ± 14 | +3 ± 6 | +4 ± 6 |
| Phase Lining | +5 ± 4 | +3 ± 5 | +9 ± 6 | +4 ± 7 |
| Pain Loop | +7 ± 4 | +1 ± 7 | +7 ± 7 | +5 ± 5 |
| Panic Button | +4 ± 4 | +6 ± 5 | +4 ± 6 | +5 ± 7 |
| Wide Charge | +2 ± 4 | +4 ± 9 | +1 ± 6 | +12 ± 6 |
| Surgical Steel | +9 ± 4 | +1 ± 2 | +4 ± 6 | +1 ± 2 |
| Docking Bay | +5 ± 9 | +1 ± 4 | +10 ± 16 | 0 ± 6 |
| Auto-Loader | +1 ± 4 | +2 ± 2 | +8 ± 6 | +3 ± 3 |
| Rejection Meds | - | - | +5 ± 5 | +2 ± 6 |
| Nerve Stapler | +1 ± 4 | +8 ± 7 | 0 ± 5 | +5 ± 5 |
| Ricochet Rounds | +4 ± 4 | +6 ± 8 | -1 ± 8 | +4 ± 9 |
| Field Drip | +7 ± 4 | +1 ± 5 | +4 ± 5 | +1 ± 6 |
| Blood Pump | +2 ± 4 | +10 ± 11 | -1 ± 5 | +2 ± 5 |
| Scope Shard | +5 ± 4 | +2 ± 2 | +1 ± 7 | +2 ± 3 |
| Crash Cart | +3 ± 4 | -1 ± 10 | -1 ± 6 | +9 ± 6 |
| Hot Mic | +2 ± 3 | +1 ± 6 | 0 ± 7 | +5 ± 5 |
| Adrenaline Patch | +3 ± 4 | +2 ± 3 | +1 ± 6 | +2 ± 3 |
| Blast Casing | +4 ± 6 | +4 ± 6 | -1 ± 13 | +1 ± 3 |
| Magnet Glove | +4 ± 4 | +1 ± 3 | +4 ± 5 | -2 ± 3 |
| Relay Sight | +2 ± 4 | 0 ± 5 | +1 ± 7 | +5 ± 5 |
| Autopilot | +2 ± 4 | 0 ± 2 | +3 ± 6 | +2 ± 2 |
| Culture Medium | +4 ± 9 | +2 ± 30 | -8 ± 15 | +9 ± 12 |
| Ballistics Chip | 0 ± 4 | +1 ± 2 | +3 ± 5 | +3 ± 3 |
| Courier Boots | 0 ± 4 | +3 ± 2 | +1 ± 6 | +3 ± 3 |
| Hollow Needles | +2 ± 4 | +2 ± 2 | 0 ± 6 | +2 ± 2 |
| Shared Battery | +3 ± 4 | +4 ± 5 | +2 ± 7 | -3 ± 6 |
| Slipstream Coil | 0 ± 4 | 0 ± 4 | +1 ± 6 | +5 ± 5 |
| Element Mixer | +4 ± 3 | 0 ± 7 | +1 ± 6 | 0 ± 6 |
| Power Cell | +1 ± 8 | -1 ± 10 | +4 ± 15 | +1 ± 10 |
| Loose Change | +1 ± 4 | +4 ± 5 | -3 ± 6 | +2 ± 6 |
| Firing Solution | +2 ± 3 | 0 ± 6 | -1 ± 6 | +1 ± 6 |
| Minimalist Kit | +2 ± 4 | +1 ± 4 | -3 ± 5 | +2 ± 6 |
| Overflow Valve | -1 ± 4 | -3 ± 6 | +4 ± 6 | +2 ± 6 |
| Matched Set | +1 ± 4 | +4 ± 5 | -1 ± 7 | -1 ± 6 |
| Donor Bag | +3 ± 4 | +4 ± 7 | -5 ± 6 | -1 ± 6 |
| Quick-Release Heels | +1 ± 4 | +1 ± 5 | -5 ± 6 | +4 ± 5 |
| Recipe Scanner | - | - | -3 ± 6 | +4 ± 6 |
| Lockbox | +2 ± 4 | 0 ± 5 | -5 ± 6 | +3 ± 6 |
| Trigger Grip | -2 ± 3 | +1 ± 2 | -7 ± 7 | +2 ± 3 |
| Splinter Rounds | +2 ± 4 | 0 ± 5 | -5 ± 6 | -3 ± 7 |
| Spiked Harness | 0 ± 4 | -5 ± 7 | -5 ± 6 | +1 ± 7 |
| Cracked Ampoule | -6 ± 4 | -2 ± 3 | -9 ± 7 | -2 ± 3 |

</details>
<details><summary>Weapons and fusions</summary>

| Piece | Hard, early | Hard, late | A5, early | A5, late |
|---|---|---|---|---|
| Backdraft | - | - | - | +50 ± 12 |
| Storm Well | - | - | - | +35 ± 18 |
| Tesla Tower | - | - | - | +30 ± 13 |
| Coilgun | - | - | - | +27 ± 13 |
| Trapline | - | - | - | +18 ± 9 |
| Stormshot | - | - | - | +14 ± 11 |
| Frost Harpoon | +12 ± 4 | +27 ± 6 | +11 ± 7 | +5 ± 8 |
| Whaler | - | - | - | +12 ± 9 |
| Leech Nest | - | - | - | +8 ± 10 |
| Viper | - | - | - | +8 ± 8 |
| Napalm Lance | - | - | - | +7 ± 7 |
| Permafrost Mortar | - | - | - | +6 ± 8 |
| Gunship Drone | - | - | - | +6 ± 11 |
| Dragon's Breath | - | - | - | +6 ± 7 |
| Gravity Gun | +1 ± 4 | +13 ± 8 | +8 ± 8 | +2 ± 10 |
| Cryo Grenade | +6 ± 4 | +10 ± 6 | -1 ± 6 | +7 ± 7 |
| Cryoflare Beacon | - | - | - | +5 ± 8 |
| Sunlance | - | - | - | +5 ± 7 |
| Shatter Baton | - | - | - | +5 ± 10 |
| Parasite | - | - | - | +5 ± 8 |
| Slag Hammer | - | - | - | +4 ± 12 |
| Incinerator | -1 ± 4 | +8 ± 7 | -2 ± 8 | +12 ± 7 |
| Railgun | +6 ± 4 | +1 ± 5 | +6 ± 6 | +1 ± 8 |
| Tesla Coil | -5 ± 4 | +7 ± 8 | -11 ± 8 | +19 ± 13 |
| Security SMG | +1 ± 4 | +4 ± 6 | 0 ± 7 | +3 ± 10 |
| Arc Saw | - | - | - | +2 ± 11 |
| Vacuum | - | - | - | +2 ± 7 |
| Flare Pistol | 0 ± 4 | +7 ± 8 | -6 ± 6 | +6 ± 7 |
| Breacher | - | - | - | +2 ± 10 |
| Cryo Mine Layer | -1 ± 4 | +17 ± 6 | -7 ± 7 | -1 ± 11 |
| Spore Pod | -4 ± 4 | +6 ± 8 | +3 ± 8 | +1 ± 7 |
| Revolver | +3 ± 4 | +1 ± 5 | +2 ± 6 | -2 ± 8 |
| Acid Sprayer | -2 ± 4 | +1 ± 7 | +2 ± 8 | +2 ± 8 |
| Needle Gun | +1 ± 4 | +5 ± 6 | -4 ± 7 | 0 ± 7 |
| Leech Swarm | -1 ± 5 | +4 ± 6 | -3 ± 8 | 0 ± 6 |
| Crop Duster | - | - | - | 0 ± 8 |
| Auto-Turret | 0 ± 4 | -1 ± 7 | -1 ± 8 | -3 ± 9 |
| Attack Drone | 0 ± 4 | 0 ± 7 | -4 ± 8 | -6 ± 11 |
| Cattle Prod | -3 ± 4 | 0 ± 7 | -3 ± 7 | -4 ± 12 |
| Auto-Shotgun | -5 ± 4 | -1 ± 5 | -2 ± 8 | -5 ± 9 |
| Plasma Cutter | -2 ± 4 | -5 ± 7 | -4 ± 8 | -8 ± 9 |
| Fumigator | -8 ± 4 | +5 ± 6 | -13 ± 8 | -2 ± 7 |
| Rot Grinder | - | - | - | -6 ± 9 |
| Siege Ram | - | - | - | -6 ± 11 |
| Eel Lash | -10 ± 4 | -5 ± 6 | -9 ± 7 | -2 ± 11 |
| Bone Saw | -11 ± 4 | -3 ± 6 | -1 ± 8 | -12 ± 10 |
| Riot Shield | -7 ± 4 | -8 ± 6 | -3 ± 8 | -12 ± 9 |
| Sledge | -4 ± 5 | -11 ± 5 | -4 ± 7 | -14 ± 8 |

</details>
<details><summary>Serums and implants (from A1)</summary>

| Piece | Hard, early | Hard, late | A5, early | A5, late |
|---|---|---|---|---|
| Reactive Plating | - | - | +15 ± 6 | +12 ± 7 |
| Backup Cortex | - | - | +16 ± 6 | +10 ± 6 |
| Taunt Gland | - | - | +15 ± 11 | +11 ± 16 |
| Stim Injectors | - | - | +17 ± 20 | +8 ± 10 |
| Transfusion Grips | - | - | +14 ± 7 | +7 ± 6 |
| Wrecking Knuckles | - | - | +9 ± 13 | +12 ± 11 |
| Cryo-Lattice | - | - | +5 ± 7 | +14 ± 6 |
| Flashpoint | - | - | +2 ± 5 | +15 ± 7 |
| Second Heart | - | - | +12 ± 6 | +5 ± 6 |
| Plasma Serum | - | - | +8 ± 6 | +6 ± 6 |
| Discharge Coil | - | - | +7 ± 10 | +6 ± 9 |
| Galvanic Serum | - | - | -1 ± 6 | +13 ± 7 |
| Cauterizer | - | - | +3 ± 6 | +6 ± 6 |
| Hot Soles | - | - | -1 ± 6 | +10 ± 7 |
| Arc Gauntlets | - | - | +5 ± 7 | +3 ± 6 |
| Carapace Nest | - | - | +1 ± 7 | +6 ± 9 |
| Kindling Serum | - | - | +3 ± 6 | +3 ± 6 |
| Brood Serum | - | - | +2 ± 7 | +3 ± 5 |
| Static Soles | - | - | 0 ± 7 | +6 ± 6 |
| Targeting Eye | - | - | +4 ± 6 | +2 ± 6 |
| Magma Grips | - | - | 0 ± 6 | +5 ± 9 |
| Core Breach | - | - | +6 ± 16 | -1 ± 36 |
| Vital Scanner | - | - | +2 ± 6 | +2 ± 6 |
| Pulse Boots | - | - | +3 ± 7 | +1 ± 6 |
| Adaptive Cortex Serum | - | - | +3 ± 14 | 0 ± 6 |
| Hydra Gland | - | - | 0 ± 6 | +3 ± 6 |
| Adrenal Serum | - | - | +2 ± 6 | +1 ± 5 |
| Coolant Serum | - | - | -2 ± 5 | +4 ± 5 |
| Hive Spine | - | - | -1 ± 6 | +4 ± 5 |
| Antivenom Sac | - | - | -7 ± 7 | +9 ± 7 |
| Acid Jets | - | - | -4 ± 6 | +6 ± 6 |
| Neurotoxin Serum | - | - | -4 ± 6 | +5 ± 6 |
| Spring Tendons | - | - | +1 ± 6 | 0 ± 6 |
| Focus Serum | - | - | -2 ± 6 | +3 ± 5 |
| Pheromone Serum | - | - | +1 ± 6 | 0 ± 5 |
| Plague Eye | - | - | +2 ± 7 | -1 ± 6 |
| Dynamo Heart | - | - | -2 ± 6 | +3 ± 5 |
| Synapse Relay | - | - | +2 ± 6 | -1 ± 6 |
| Killer Instinct | - | - | -2 ± 6 | +2 ± 5 |
| Contagion Grips | - | - | -2 ± 6 | +3 ± 6 |
| Hatchery Grips | - | - | 0 ± 6 | -1 ± 5 |
| Stim Drip | - | - | -10 ± 11 | +10 ± 10 |
| Hypertrophy Serum | - | - | -2 ± 6 | +1 ± 8 |
| Frost Halo | - | - | -1 ± 6 | 0 ± 6 |
| Volatile Serum | - | - | -3 ± 6 | +2 ± 7 |
| Royal Serum | - | - | -1 ± 6 | -1 ± 6 |
| Cold Core | - | - | -7 ± 6 | +6 ± 7 |
| Drop Pods | - | - | -3 ± 7 | +2 ± 6 |
| Donor Serum | - | - | -2 ± 6 | 0 ± 6 |
| Frost Treads | - | - | -5 ± 6 | +3 ± 6 |
| Shard Spine | - | - | +6 ± 15 | -8 ± 8 |
| Jackpot Gland | - | - | -2 ± 15 | -1 ± 33 |
| Overclock Serum | - | - | -2 ± 7 | -1 ± 6 |
| Vigor Serum | - | - | 0 ± 6 | -3 ± 6 |
| Mutagen Serum | - | - | -7 ± 7 | +3 ± 6 |
| Caustic Serum | - | - | -5 ± 6 | +2 ± 7 |
| Ionized Serum | - | - | -6 ± 7 | +2 ± 7 |
| Hypothermic Serum | - | - | -6 ± 7 | +2 ± 6 |
| Ghost Step | - | - | -4 ± 6 | -1 ± 6 |
| Reflex Serum | - | - | -3 ± 6 | -1 ± 7 |
| Piston Grips | - | - | -2 ± 7 | -3 ± 7 |
| Incubator | - | - | -3 ± 13 | -3 ± 9 |
| Hive Mind | - | - | -3 ± 7 | -3 ± 6 |
| Spotter Lens | - | - | -10 ± 11 | -2 ± 20 |
| Accelerant Serum | - | - | -10 ± 6 | -5 ± 6 |
| Synced Cortex | - | - | -1 ± 19 | -15 ± 17 |

</details>
