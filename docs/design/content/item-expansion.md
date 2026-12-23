# Item expansion (design session)

Status: Draft · Owner: systems-designer · Last updated: 2026-12-22

Working doc for choosing the next items. Nothing here is designed yet: each item the user keeps gets its own spec in `items/`, rows in `interactions.md` and a balance check (`/new-content item <name>`). Numbers are starting guesses (assumption). Direction question: Q-185.

## Why now
- The shop sells **10 items** (Targeting Chip is a test item with no price). A new profile sees 8: Minimalist Kit and Ricochet Rounds are locked.
- The 2026-12-22 playtest: "not sure what to spend money on (all bad options or already capped out)". Shop steering (Q-183) removes many dead cards, but bots that buy for damage still hold about 150 currency after wave 6.
- The roadmap adds 4 items in N2 and reaches 35 by 1.0. Items need no 3D model, only an icon, so they are the cheapest content to bring forward.

## What the 10 items don't do

| Gap | Today |
|---|---|
| **Work for any build** | 4 of 10 only help one weapon family, and Ricochet Rounds only helps projectiles |
| **The second stick** (our first differentiator) | no shop item cares whether you aim by hand |
| **Trade-offs** | none; every item is pure gain |
| **Moments** (dash, kill, getting hit) | only Ricochet Rounds reacts to anything during a wave |
| **Mutations, implants, reactions** | none |
| **Co-op** | none |
| **Late money** | the dearest item is 65 base; a tier 4 weapon is 185 |
| **Common stats** | no item gives attack speed, crit, range, dash, regen, lifesteal, dodge or luck |

## Rules for new items
1. **One sentence on the card**, about 20 words. If it needs two, cut it.
2. **An item changes a number or one moment; a mutation changes how your weapons work.** Element fills, new attacks and set bonuses stay with mutations.
3. **At most 1 in 4 items is locked to a weapon family.**
4. **Every co-op item does something solo** (rule 5 in `CLAUDE.md`).
5. **Items are permanent** (Q-079), so a downside is always printed on the card.

## Candidates
Build: **Data** = the existing item format should cover it (confirm when building). **Small** = one new plug-in or field.

| # | Item | Card text | Kind | Base price | Build | Batch 1 |
|---|---|---|---|---|---|---|
| 1 | Adrenaline Patch | +6% attack speed. | everyday | 22 | Data | ✔ |
| 2 | Scope Shard | +4% crit chance, +5% range. | everyday | 22 | Data | ✔ |
| 3 | Courier Boots | +5% move speed. Dash recharges 8% faster. | everyday | 20 | Data | ✔ |
| 4 | Field Drip | +0.3 HP per second. Heal pickups heal you 20% more. | everyday | 20 | Data | ✔ |
| 5 | Trigger Grip | Aimed weapons deal +18% damage while you aim them. | second stick | 32 | Data | ✔ |
| 6 | Auto-Loader | Auto weapons attack 15% faster. Aimed weapons attack 10% slower. | second stick, trade-off | 32 | Data | ✔ |
| 7 | Firing Solution | Each hand-aimed hit gives +2% attack speed for 3 s (up to 10 times). | second stick | 60 | Data | |
| 8 | Cracked Ampoule | +15% damage. −12 max HP. | trade-off | 30 | Data | ✔ |
| 9 | Lead Apron | +4 armor. −6% move speed. | trade-off | 24 | Data | |
| 10 | Slipstream Coil | After a dash, deal +25% damage for 2 s. | moment | 42 | Data | ✔ |
| 11 | Volatile Samples | Enemies you kill explode (once per second). | moment | 65 | Data | ✔ |
| 12 | Panic Button | When you're hit, knock nearby enemies back (once per 8 s). | moment | 38 | Data | |
| 13 | Rejection Meds | +5 max HP and +1 armor for each implant you have. | mutation link | 40 | Small: a new count | ✔ |
| 14 | Catalyst Vial | Your reactions deal +30% damage. | mutation link | 40 | Data | |
| 15 | Black Budget | +12% damage, +15 max HP. Each copy costs 50% more than the last. | late money | 110 | Small: a price rule | ✔ |
| 16 | Loose Change | +1% damage for every 15 currency you hold (up to 12%). | late money | 45 | Small: a new count | |
| 17 | Shared Battery | You and allies within 6 m attack 8% faster. | co-op | 45 | Small: auras on items | ✔ |
| 18 | Crash Cart | When you're revived, or use your second wind, return with 40% more HP. | co-op | 38 | Small: a revive hook | |

**Batch 1 is 12 items (10 → 22):** 9 need only data, 3 need a small addition. Family-locked items fall from 4 in 10 to 4 in 22.

### Stacking
- 1–6, 8, 9, 14 and 15 can be bought again. The rest are unique (offered once).
- 15 is the only one meant to absorb money without end. It isn't a weapon tier-up, which the user ruled out (Q-183).

### 1–4 players
Items are bought and owned per player, and only 17 and 18 reach other players. With 2–4 players, 17 needs the same rule as other auras so copies on several players don't add up. In solo, 17 is a plain attack speed item and 18 works on the second wind.

## Risks to check
| Item | Risk | Check |
|---|---|---|
| 5 + 7 + Spotter Lens | hand-aimed bonuses pile onto one weapon | damage against the reference build, Sightline character |
| 6 + Targeting Eye | an all-auto build loses nothing to the downside | the bonus must still trail a balanced build's total |
| 8 | stacked copies on Bulwark barely hurt | max HP floor, or a cap on copies |
| 11 + Shard Spine | chain kills in a crowd | the 1 s limit; follow-up depth cap; frame time in 240-enemy waves |
| 15 | becomes the automatic late pick (breaks pillar 3) | the price rise per copy; a bot run with and without it |
| 16 vs 15 | hoarding beats spending | keep the cap below one copy of 15 |
| All | a bigger pool makes each rule item rarer | item share of shop cards, now 1 in 3 before steering |

## Next steps
1. The user picks the direction and strikes or renames candidates (Q-185).
2. Specs and interaction rows for the kept items, then a balance check.
3. Build in data with placeholder icons, then compare shops and money left with bots, before and after.

## Review notes
- **2026-12-22 (balance-analyst):** 17 of the 18 were measured with bots: `docs/balance/2026-12-22-item-lab.md`. Field Drip breaks builds when stacked, survival items are underpriced, five candidates do close to nothing, and no two candidates combine. The numbers above are unchanged until the user decides.
