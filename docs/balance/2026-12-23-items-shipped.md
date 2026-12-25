# Items in the game: final numbers (2026-12-23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

User: "Let's add a few more, expand how we can slightly nudge the combos, allow for slightly more broken builds then 36% (say aim for 50%), and re run balancing experiments. Then if the data looks good, build it." The data looked good, so **32 new items are in the game** (42 in the shop, up from 10). Method: [2026-12-22-item-lab.md](2026-12-22-item-lab.md).

## New since the last round
- **Six items:** Splinter Rounds, Wide Charge, Quick-Release Heels, Spiked Harness, Relay Sight, Hot Mic.
- **Bigger payoffs** for Hollow Needles, Nerve Stapler, Blast Casing, Volatile Samples and Rejection Meds.
- **The combo nudge** (below), and cards that say what they combine with.

## The combo nudge
Every item can name a **combo theme**: crits, explosions, kills, dashing, implants, armor and melee, full health, aiming (`registries/links.json`). For each piece of the theme you already own, an item card gets 80% likelier, up to three pieces (`shop.json` `nudge`). Matching weapons count a little. Weapons and level-up mutations get a share of the nudge from your items. Nothing is guaranteed, and nothing gets rarer for not matching.

Runs that got past wave 4, with 3 or more pieces of one theme (items and mutations):

| Nudge per piece | Solo, average | Solo, skilled | 4 players |
|---|---|---|---|
| Old 10 items only, 0.8 | 17% | 22% | 19% |
| 0 (off) | 23% | 32% | 43% |
| 0.4 | 38% | 44% | 56% |
| **0.8 (chosen)** | **35%** | **48%** | **71%** |
| 1.5 | 65% | 68% | 83% |

Solo average has only about 30 such runs per row, so read it loosely. Win rates don't move with the nudge (4P 57%, 57%, 60%, 52%; skilled 40%, 40%, 38%, 38%). 1.5 makes three pieces close to automatic, which isn't a slight nudge.

## Combos
| Combo | Build | Together | More than the sum of its parts |
|---|---|---|---|
| **Crits:** Scope Shard, Hollow Needles, Nerve Stapler, Splinter Rounds | fast guns, late | +38.2% | **+19.9 ± 3.8** |
| same | slow aimed guns | +28.0% | **+12.5 ± 5.1** |
| **Implants:** Rejection Meds and 3 implants | auto and tech | +28.5% | **+7.5 ± 1.6** |
| same | elements | +29.5% | **+8.8 ± 1.9** |
| **Explosions:** Volatile Samples, Blast Casing, Wide Charge | elements | +20.9% | **+8.7 ± 2.6** |
| same | auto and tech | +15.2% | **+5.1 ± 2.2** |
| same | slow aimed guns | +19.5% | +5.0 ± 3.9 |
| **Aiming:** Relay Sight, Firing Solution (aims by hand most of the time) | late mixed | +24.2% | **+4.9 ± 2.2** |
| Dashing: Slipstream Coil, Quick-Release Heels, Courier Boots | melee / auto | +52.2 / +6.7% | not proven (+1.2 ± 6.8 / +2.6 ± 2.4) |
| Armor and melee: Spiked Harness, Lead Apron, Riot Vest | melee | +17.4% | not proven (+1.0 ± 6.0) |
| Full health: Donor Bag, Overflow Valve, Field Drip | late mixed | +18.5% | none |

## Broken builds (aim: about 50%)
How far the strongest build the hunter finds beats a well-chosen one for the same money. The hunter now starts from the designed combos and has a full biome's money.

| Build | Over well-chosen | What carries it |
|---|---|---|
| Late mixed | **+57%** | the full Crits set, Overclock Serum ×3, Donor Bag |
| Aimed guns | **+45%** | Adrenal Serum ×2, Trigger Grip ×2, Donor Bag, Wide Charge |
| Elements | +25% | the full Explosions set, Riot Vest ×2 |
| Auto and tech | +18% | Riot Vest ×3, Reactive Plating, Galvanic Serum |
| Melee | +6% | nothing stands out |

The late build was hunted before the hunter learned to start from combos; it found the Crits set by itself.

## Whole runs: the 10 old items → all 42, with the nudge
| | Solo, average | Solo, skilled | 4 players |
|---|---|---|---|
| Shops from W4 with at most one good card | 24 → 16% | 26 → 20% | 22 → 12% |
| Shops from W4 with a real choice | 39 → 50% | 42 → 52% | 43 → 50% |
| Item cards among shop cards | 30 → 36% | 34 → 42% | 39 → 46% |
| Runs won | 1 → 0% | 33 → 38% | 62 → 60% |

## Worth and price
Worth in % tougher enemies, average over five builds (± 0.5). Survival items stay cheap on purpose: bots overrate them.

| Item | Price | Fair price | Average | Best build |
|---|---|---|---|---|
| Black Budget (new) | 100 | 84 | +9.1 | melee +13.3 |
| Rejection Meds (new) | 62 | 80 | +7.9 | late mixed +13.4 |
| Riot Vest | 38 | 67 | +7.8 | elements +9.5 |
| Volatile Samples (new) | 66 | 74 | +6.9 | auto and tech +12.7 |
| Lead Apron (new) | 42 | 55 | +5.9 | elements +8.4 |
| Feedback Loop (new) | 60 | 66 | +5.5 | aimed guns +11.6 |
| Matched Set (new) | 58 | 50 | +5.1 | late mixed +7.8 |
| Nerve Stapler (new) | 54 | 63 | +5.1 | late mixed +11.3 |
| Wide Charge (new) | 46 | 53 | +4.9 | aimed guns +8.9 |
| Field Drip (new) | 44 | 42 | +4.8 | late mixed +6.0 |
| Element Mixer (new) | 50 | 44 | +4.5 | elements +6.9 |
| Donor Bag (new) | 48 | 61 | +4.3 | late mixed +11.9 |
| Blast Casing (new) | 30 | 45 | +4.2 | elements +7.3 |
| Overflow Valve (new) | 48 | 42 | +3.8 | late mixed +7.1 |
| Panic Button (new) | 26 | 32 | +3.7 | melee +4.7 |
| Pain Loop (new) | 36 | 35 | +3.6 | late mixed +5.3 |
| Scope Shard (new) | 28 | 33 | +3.6 | late mixed +5.0 |
| Firing Solution (new) | 60 | 51 | +3.5 | aimed guns +10.0 |
| Ricochet Rounds | 65 | 39 | +2.6 | aimed guns +7.6 |
| Trigger Grip (new) | 26 | 36 | +2.5 | elements +6.7 |
| Shared Battery (new) | 38 | 34 | +2.2 | aimed guns +6.5 |
| Hollow Needles (new) | 30 | 23 | +2.0 | late mixed +4.0 |
| Phase Lining (new) | 28 | 24 | +1.9 | melee +4.1 |
| Relay Sight (new) | 44 | 37 | +1.9 | late mixed +7.7 |
| Splinter Rounds (new) | 44 | 28 | +1.9 | aimed guns +5.1 |
| Slipstream Coil (new) | 30 | 22 | +1.9 | melee +3.8 |
| Quick-Release Heels (new) | 26 | 35 | +1.9 | melee +7.3 |
| Loose Change (new) | 40 | 28 | +1.8 | late mixed +5.3 |
| Surgical Steel | 23 | 20 | +1.7 | auto and tech +3.4 |
| Ballistics Chip | 21 | 25 | +1.7 | aimed guns +4.6 |
| Hot Mic (new) | 30 | 20 | +1.5 | aimed guns +3.5 |
| Courier Boots (new) | 24 | 27 | +1.0 | melee +6.0 |
| Adrenaline Patch (new) | 24 | 15 | +1.0 | late mixed +2.7 |
| Cracked Ampoule (new) | 30 | 19 | +0.7 | late mixed +4.2 |
| Culture Medium | 21 | 10 | +0.6 | melee +2.0 |
| Spiked Harness (new) | 44 | 19 | +0.4 | melee +4.4 |
| Auto-Loader (new) | 28 | 12 | +0.2 | auto and tech +3.0 |
| Power Cell | 21 | 7 | +0.0 | elements +1.6 |

Lockbox, Recipe Scanner, Magnet Glove and Minimalist Kit can't be judged this way.

## Weak spots
- **Spiked Harness, Hot Mic and Splinter Rounds** are weak alone. Splinter Rounds pays off in the Crits set. Spiked Harness hasn't earned its place yet.
- **Melee has no broken build.** Extra damage helps it little, because its healing is capped and staying alive is what limits it.
- **Culture Medium and Power Cell** (old items) are worth much less than they cost.
- **Not tested:** real players, prices after Biome 1, item worth in a team.

## Review notes
