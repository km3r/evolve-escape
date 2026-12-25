# Melee pass and items, second round (2026-12-22/23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

User: "Both" (fix the first 18 items, and design combo items), and "Melee weapons need a balance fix too, they are way underpowered compared to the risk of getting close."

Method: [2026-12-22-item-lab.md](2026-12-22-item-lab.md). **In the game now:** the melee changes, lifesteal, and Riot Vest's price. **Not in the game:** every new item.

## Melee

### Why it was weak
- At tier 1, four Bone Saws dealt 29 damage per second in a fight and four Cattle Prods 36. Every other weapon dealt 43–109, from further away.
- More damage alone didn't help: the bots died before it paid off. What melee lacked was a way to live through being close.
- **Lifesteal did nothing in the game** (BUG-0014), so the usual answer to "how do I survive up close" was a dead level-up card.

### What changed
| Weapon | Damage | Reach | Other |
|---|---|---|---|
| Bone Saw | 8 → 14 | orbit 1.2 → 1.6 m | 2 → 3 saws, each a little bigger |
| Cattle Prod | 11 → 15 | 2.8 → 3.2 m | hits 1 → 2 enemies |
| Rot Grinder (evolved) | 18 → 46 | orbit 1.3 → 1.8 m | saws a little bigger |
| Shatter Baton (evolved) | jab 24 → 33 | jab 3 → 3.4 m | jab hits 1 → 2 enemies |

**All four, while you hold them:** +2 armor, and melee hits heal you for 1% of their damage. Each melee weapon counts.

**Lifesteal** now works, for everyone. It heals at most 1.5% of max HP per second. The level-up cards went from +1/2/3% to **+0.2/0.4/0.6%**: at the old size, the first working version let a late build handle 61% tougher enemies.

### Result
Four of the same weapon on a neutral character, no items. Score = how tough enemies get before the build falls (0.10 more is about 10% tougher).

| | Bone Saw | Cattle Prod | Railgun | SMG | The rest |
|---|---|---|---|---|---|
| Tier 1, before | 0.41 | 0.39 | 0.63 | 0.52 | 0.37–0.53 |
| Tier 1, now | **0.68** | **0.60** | 0.63 | 0.52 | 0.37–0.53 |
| Tier 3, before | 0.95 | 0.91 | 1.21 | 1.11 | 0.91–1.08 |
| Tier 3, now | **1.11** | **1.09** | 1.21 | 1.10 | 0.92–1.09 |

- Extra damage seems to help the melee build now: +20% damage measured +6 to +7% in two rounds, against about zero before. The error is about as big as the effect, so this isn't proven.
- **Bulwark** starts with a Bone Saw, so it starts with 8 armor instead of 6.
- **Watch:** the best result still comes from a bot that keeps moving and lets enemies run into the saws. A bot that stands at arm's length does worse (0.48 with four saws). People brawl better than that bot, but this is the thing to feel in a playtest.

## Items
26 candidates, listed in `docs/design/content/item-expansion.md`: 16 of the first 18 reworked, 10 new. Catalyst Vial is dropped and Crash Cart waits.

### Fair prices
Now most candidates cost what they're worth. Survival items are still priced under their measured worth on purpose, because bots dodge worse than people and so overrate them.

| | Price → measured fair price |
|---|---|
| Close to fair | Black Budget 100 → 99 · Volatile Samples 62 → 71 · Firing Solution 60 → 65 · Element Mixer 50 → 46 · Overflow Valve 48 → 53 · Nerve Stapler 42 → 47 · Loose Change 40 → 39 · Shared Battery 38 → 40 · Pain Loop 36 → 40 · Cracked Ampoule 30 → 29 · Auto-Loader 28 → 22 · Panic Button 26 → 28 · Hollow Needles 24 → 26 · Adrenaline Patch 24 → 27 |
| Good value | Feedback Loop 56 → 93 · Matched Set 54 → 75 · Donor Bag 48 → 67 · Trigger Grip 26 → 37 · Blast Casing 24 → 41 · Scope Shard 24 → 36 · Courier Boots 22 → 32 |
| Survival, cheap on purpose | Rejection Meds 62 → 85 · Field Drip 44 → 57 · Lead Apron 42 → 73 · Riot Vest 38 → 71 |
| Weak for the price | Slipstream Coil 32 → 14 · Phase Lining 32 → 16 (both are worth 5–6% to someone who dashes a lot, 1–2% to the average bot) |

### Combos
"More than the sum" is what the combination adds beyond each part's own worth.

| Combo | Build | Together | More than the sum |
|---|---|---|---|
| **Crits:** Scope Shard ×2, Hollow Needles, Nerve Stapler | fast guns, late | +25.9% | **+14.2 ± 3.2** |
| same | slow aimed guns | +18.0% | +1.1 ± 5.2 |
| **Implants:** Rejection Meds with 3 implants | auto and tech | +26.3% | **+6.0 ± 1.6** |
| same | elements | +30.4% | **+8.1 ± 1.9** |
| **Explosions:** Volatile Samples, Blast Casing ×2 | aimed guns | +18.1% | **+8.9 ± 3.5** |
| same | auto and tech | +12.0% | **+4.8 ± 1.6** |
| same | elements | +18.8% | +4.2 ± 2.1 |
| Full health: Donor Bag, Overflow Valve, Riot Vest | late mixed / melee | +24.1 / +8.5% | none |
| Dashing: Courier Boots, Slipstream Coil, Phase Lining | auto and tech / melee | +10.6 / +37.9% | none (−3.6 ± 2.5 / +5.6 ± 7.0) |

### Strongest builds found
How far the best build beats a well-chosen one for the same money.

| Build | First round | Now | What carries it now |
|---|---|---|---|
| Aimed guns | +41% | **+26%** | Adrenal Serum ×2, Matched Set, Shared Battery |
| Auto and tech | +43% | **+18%** | Riot Vest ×3, Galvanic Serum, Reactive Plating |
| Elements | +66% | **+29%** | Reactive Plating, Trigger Grip ×3, Hydra Gland |
| Melee | +28% | **+15%** | Riot Vest ×3, Courier Boots |
| Late mixed | +55% | **+36%** | Overclock Serum ×3, Donor Bag, Rejection Meds |

No item is in every one of them any more. What stands out now is stacked serums (Adrenal, Overclock), which are already in the game.

### Whole runs: today's items → with the candidates
| | Solo, average | Solo, skilled | 4 players, average |
|---|---|---|---|
| Shops from W4 with at most one good card | 24 → 15% | 25 → 23% | 24 → 15% |
| Shops from W4 with a real choice | 42 → 50% | 41 → 47% | 40 → 53% |
| Share of items two runs have in common | 30 → 8% | 35 → 9% | 42 → 11% |
| Runs that complete part of a combo | 0 → 4% | 0 → 8% | 0 → 14% |
| Runs won | 1 → 1% | 45 → 43% | 63 → 60% |

**Combos rarely come together:** in 4–14% of Biome 1 runs. With 36 items and about one item card per shop, the second part seldom shows up. Leaning the shop toward cards that combine with what you own would fix that, the way it already leans toward fusion partners.

## Also found
- **Luck does nothing** (BUG-0015): the second dead level-up card. Not fixed.
- Lockbox, Recipe Scanner, Magnet Glove and Minimalist Kit can't be judged in the gauntlet (no shop, full weapon slots).

## Limits
Same as the first round: bots, Biome 1, worth measured solo. Item worth in a team is still not measured. The melee and late builds have wider error bars (± 5–7% on some combos).

## Review notes
