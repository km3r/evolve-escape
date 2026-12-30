# Builds: weapons, fusions, items, mutations, strains (review)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-29

## Verdict
- **Variety is good, and odd builds aren't punished.** Bots that choose at random win nearly as often as bots that buy the most damage (22% against 28%, Normal, solo, skilled), with almost never the same loadout twice.
- **Two weapon families can't carry a run: tech and bio.** Automatic-only builds are weak too. Aimed guns carry the damage-first bots.
- **One item breaks the pool: Blast Casing.** The melee armor stack is strong but in line, so I'd leave it.
- **Two fusions are a step down** from a parent of the same worth: Gunship Drone and Leech Nest.
- **The piles of unspent money are mostly the bots' fault.** They matter anyway: the baseline win rates are probably too low (see Money).

## How it was measured
- Shipped data, solo Baseline, bots. Nothing here says how a build feels, and nothing was measured for 2 to 4 players except income.
- **Lab power:** how tough enemies get before a set build falls. 0.10 more is about 10% tougher. 80 runs a cell, one standard error ± 0.02 to 0.04. Hand-aiming 70% of the time.
- **Whole runs:** three biomes, 200 to 4,000 runs a cell. One standard error: ± 3 points at 200 to 300 runs, ± 1.7 at 700, ± 0.7 at 4,000.
- **Win rate per item can't be read directly:** long runs buy more, so every item "wins". In random runs past Biome 1, with the number of items held constant, no item was worth more than about 5 points. That is too rough to rank them, so the lab decides below.
- Output: `game/build/balance/builds/` (not in git).

## Can each kind of weapon win a run?
Same bot, but the shop only sells one kind.

| Only these weapons | Normal, skilled: past Biome 1 / won | Easy, average: past Biome 1 / won |
|---|---|---|
| Aimed | 91% / **43%** (start: Railgun) | 59% / 21% (start: Flare Pistol) |
| Firearm | 92% / 21% | 89% / 24% |
| Melee | 34% / 14% | 35% / 23% |
| Bio | 32% / 12% | 20% / **3%** |
| Automatic (start: SMG) | 17% / **1%** | 28% / 10% |
| Tech (start: Auto-Turret) | 4% / **0%** | 15% / **3%** |
| *No limit* | *67% / 28%* | *60% / 24%* |

- Skilled bots aim perfectly, which flatters aimed weapons. The Easy column aims by hand only 35% of the time, and automatic is still at half of aimed there.
- A one-kind shop also has fewer useful cards, and starting weapons differ. That can't explain 3% against 23%.
- A few aimed weapons in the mix fix it: random runs win with any main family (firearm 22%, melee 21%, tech 13%, bio 11%, mixed 32% of their wins).

## Variety
| | Damage-first bots | Random bots |
|---|---|---|
| Won, Normal, solo skilled | 28% (700) | 22% (4,000) |
| Won, of the runs past Biome 1 | 41% | 55% |
| Different loadouts among the wins | 172 of 194 | 877 of 883 |
| Weapons two winners share | 18% | 6% |
| Mutations two winners share | 17% | 16% |
| Runs with a fusion: all / past Biome 1 / won | 65 / 92 / 100% | 34 / 80 / 98% |
| Runs with a 3-set: all / past Biome 1 / won | 94 / 100 / 100% | 54 / 92 / 100% |

- **Tag-focused bots win 7%**: they buy only weapons and items with matching tags, so they skip most items. Committing narrowly is what gets punished, not trying odd things.
- **Fusion isn't needed.** With fusion switched off, damage-first bots win 23% against 29% on the same 300 seeds (within the error). Locking it for new players won't wall them; it also means fusions pay less than a selling point should.
- **A 3-set is close to automatic** after Biome 1. Repeated serums count (Q-142), so it is no longer a goal. Design question, not a number.
- Strains among random wins: Cardio 51%, Myo 43%, down to Cryo 22%. No strain is dead. I didn't measure the set bonuses alone.

## Weapons
- **Bottom five, level with each other** (four copies, tier 4): Cryo Mine Layer and Incinerator 1.02, Tesla Coil and Auto-Shotgun 1.03, Fumigator 1.04. Median about 1.15, best 1.38 (Railgun, Frost Harpoon). The Tesla Coil isn't alone.
- The Incinerator is fine beside melee weapons (1.80, second best up close). It is only weak alone.
- **Sunlance** is the best fusion at E2 (1.85; median 1.69), but "most made" is the bots' taste: 34% of fusions by damage-first bots, 7% by random ones. Damage 175 → 160 changed nothing measurable (1.75 and 1.96 both times). **Leave it.**
- **Fusions against a tier 4 parent** (E2 costs the same number of copies), average of far and close: 22 of 24 are between −0.02 and +0.15. **Gunship Drone −0.03 and Leech Nest −0.06** are the only ones worse in both. The Gunship is also one of the most common.

## Items and stacks
Power added to a late build by the same item bought again.

| Added | Money | Aimed guns | Area weapons | Melee | Automatic |
|---|---|---|---|---|---|
| **Blast Casing ×1 / ×2 / ×5** | 30 / 60 / 150 | 0 | **+0.26 / +0.52 / +0.76** | +0.09 / - / +0.19 | 0 |
| Trigger Grip ×1 / ×5 | 26 / 130 | +0.08 / +0.22 | +0.06 / +0.17 | +0.08 / +0.19 | 0 |
| Riot Vest ×1 / ×6 | 38 / 228 | +0.04 / +0.32 | +0.10 / +0.50 | +0.12 / +0.48 | +0.04 / +0.26 |
| Crits (3 Scope Shard, 3 Hollow Needles, Nerve Stapler) | 228 | +0.47 | +0.33 | +0.29 | **+0.72** |
| Scar Tissue + Spiked Harness | 78 | - | - | +0.42 | - |
| … + 4 Riot Vests | 230 | - | - | +0.71 | - |
| … + Cryo-Lattice | 230 | - | - | **+1.04** | - |

**The best build I put together for about the same money** (base prices, 360 to 390):

| Build | Power |
|---|---|
| Area: 5 Blast Casings, Wide Charge, Volatile Samples, 3 Vests | **3.31** |
| Area: only 2 Blast Casings, 5 Vests instead | 3.00 |
| Melee: Scar Tissue, Spiked Harness, Blood Pump, 6 Vests, Cryo-Lattice | 2.94 |
| Aimed guns: crits, 2 Trigger Grips, Donor Bag, Splinter Rounds | 2.82 |
| Automatic: crits, 3 Auto-Loaders, Splinter Rounds, Trigger Grip | 2.63 |

- **Blast Casing at most 2: confirmed.** The area build drops from 3.31 to 3.00, next to melee, and keeps its feel. Two copies still give +0.52. A price that rises per copy needs no code, but late runs have the money, so it wouldn't hold.
- **The armor stack: rejected as a problem.** It needs three or four different items and an implant, and lands level with the others. A trim (Cryo-Lattice share 1.0 → 0.6, Harness limit 40 → 25 armor) took 0.12 to 0.19 off; keep it in reserve. Armor stops protecting at about 28 (the 65% limit), so it can't make anyone immortal.
- Nothing I tested grows without a limit. No new hunt for hidden combinations was run.
- **Auto-Loader on aimed guns** (×3: −0.18) is a trade-off working as intended, not a trap.

## Implants bots couldn't value
With bots that dash whenever they can (100 runs; differences under about 4 points mean nothing). First / Mk II, % power:

| | Aimed guns | Late mixed | Melee |
|---|---|---|---|
| Ghost Step | +5 / +10 | +2 / +2 | - |
| Acid Jets | +7 / +10 | 0 / +2 | +2 / +10 |
| Hot Soles | +2 / +2 | +4 / +6 | 0 / +3 |
| *Spring Tendons, for scale* | +4 / +4 | +8 / +8 | +11 / +18 |

Ghost Step and Acid Jets are worth taking if you dash a lot. **Hot Soles is the weak one.** Raise it only after a person has run circles with it.

## Money
- **Income is over twice the plan:** 3,700 a run solo and 4,300 with four players (`economy-m2.md`: 1,600). It starts in Biome 2, where waves got more enemies and the pay grew with them. The Hold in wave 12 alone pays about 570 solo (plan: 95).
- **Bots, not prices, leave it unspent.** Damage-first winners keep about 1,600 (median). They refuse every item without a plain damage bonus and stop rerolling while any weapon card is on show. Random winners buy 34 items and keep 330.
- **So the baseline is too pessimistic late in a run.** Past Biome 1, random spenders win 55% and damage-first bots 41%. Don't tune Biomes 2 and 3 to 1 in 3 on damage-first bots alone.
- **The fusion-seeking bot is broken:** it sold 961 of the 1,145 fusions it made, because it values a fused weapon lowest. Its 1% win rate says nothing, and earlier "solo, chasing fusions" numbers used it.
- A person who fills four slots and wants only damage may still run out of things to buy. Ask in the next playtest before changing prices.

## Tested changes
| Change | Before → after |
|---|---|
| Tesla Coil range 3.8 → 5 | four copies 0.38 → 0.46 (tier 1), 1.03 → 1.10 (tier 4); one copy among other weapons: +0.01 to 0.03. **Confirmed.** Damage 6 → 7.5 on top: 1.12 at tier 4 |
| Weak weapons together (changes 2 and 3) | tier 4, four copies: Drone 1.13 → 1.20, Spore Pod 1.08 → 1.12, Shotgun 1.03 → 1.08, Incinerator 1.02 → 1.08, Mine Layer 1.02 → 1.05, Fumigator 1.04 → 1.04 |
| … whole runs, Easy, average | tech only 3% → 8%, bio only 3% → 7.5%, automatic only 9.5% → 10.5%. Each ± 3 points: a hint, not proof |
| Gunship 17 → 22, Leech Nest 6.5 → 9 (E2, far / close) | 1.60 / 1.47 → 1.65 / 1.51 and 1.61 / 1.47 → 1.69 / 1.52: now level with or above the parent at a distance |
| Changes 2, 3 and 4 together, all weapons on sale, random bots, Normal, same 1,000 seeds | past Biome 1: 39% → 45% · won: **22% → 27%** (+5 ± 1.6 points) |

**Careful when editing:** the Fumigator's and Spore Pod's damage is stored twice. The game reads `delivery.params.damagePerTick` / `cloudDamagePerTick`; changing only `stats.damage` does nothing (I lost a test to it).

## Not covered
Teams of 2 to 4; full runs per character; a fresh hunt for the strongest build; set bonuses alone; items that need a shop or a team (Lockbox, Recipe Scanner, Shared Battery); a smarter shopping bot; a real fix for tech.

## Changes, by value to players
| # | Change | Why (evidence) | Kind | Size | Risk |
|---|---|---|---|---|---|
| 1 | `items/blast-casing.json`: at most 2 per player (new copy limit; only `unique` exists) | with 5 copies 3.31, the best of the other kinds 2.94; with 2 copies 3.00 | needs the user's choice, small build work | S | area builds lose their extreme run |
| 2 | `weapons/tesla-coil.json` `range` 3.8 → 5, `damage` 6 → 7.5 | bottom five; +0.06 to +0.09 | obvious number | S | helps The Gambler, who starts with it |
| 3 | `attack-drone` `damage` 5 → 6.5 · `spore-pod` `damage` and `cloudDamagePerTick` 4.5 → 6 · `auto-shotgun` `damage` 11 → 13, `range` 6 → 7.5 · `incinerator` `range` 3.8 → 5 · `cryo-mine-layer` `attacksPerSecond` 0.7 → 1, `triggerRadius` 0.8 → 1.2, `burstRadius` 1.6 → 2.2 | tech and bio can't carry a run | obvious number | S | with 2 and 4, runs get about 5 points easier (Normal needs that); the Incinerator is already good beside melee |
| 4 | `gunship-drone` `damage` 17 → 22 · `leech-nest` `damage` 6.5 → 9 | fusing them was a step down | obvious number | S | more leech healing: first thing to check in a team |
| 5 | Fix the bots before tuning Biomes 2 and 3: value fused weapons, buy survival items, reroll with spare money (`BotPolicies.cs`) | 961 of 1,145 fusions sold; 1,600 unspent | new build work | S–M | baselines must be re-run |
| 6 | Tech needs a design answer, not only numbers (an item or a second role; the systems review proposes a drone item and an automatic-gun item) | 8% on Easy even after change 3 | needs the user's choice | M | |
| 7 | Income from Biome 2 on: (a) leave it and ask playtesters, (b) pay less, (c) add something to buy. Recommended: **(a)** | twice the plan, but a bot that buys everything spends it | needs the user's choice | S | |
| 8 | Is a 3-set meant to be automatic? (a) yes, (b) needs 2 different mutations | 92–100% of runs past Biome 1 | needs the user's choice | S | |
| - | **Leave alone:** Sunlance, Riot Vest, Scar Tissue, Spiked Harness, Cryo-Lattice, Fumigator (rewards running, which bots don't do) | see above | | | |

**Playtests would confirm it with:** share of players with 3+ Blast Casings; wins with 3+ tech or automatic weapons; money left after waves 12 and 21; whether anyone is glad to fuse a Gunship.
