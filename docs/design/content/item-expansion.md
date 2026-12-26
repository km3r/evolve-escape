# Item expansion (design session)

Status: Draft · Owner: systems-designer · Last updated: 2026-12-23

How the item pool grew from 10 to 42, and why. Decision: Q-185. Numbers come from the item lab (bots).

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

## What shipped (2026-12-23)
**32 items are in the game** (user: "if the data looks good, build it"). Each has a spec in `items/` and its numbers in `game/content/base/items/`. Measurements: `docs/balance/2026-12-23-items-shipped.md`.

| Combo theme | Items |
|---|---|
| Crits | Scope Shard, Hollow Needles, Nerve Stapler, Splinter Rounds, Hot Mic |
| Explosions | Volatile Samples, Blast Casing, Wide Charge, Panic Button |
| Kills | Feedback Loop, Volatile Samples, Quick-Release Heels, Culture Medium |
| Dashing | Slipstream Coil, Phase Lining, Courier Boots, Quick-Release Heels |
| Implants | Rejection Meds (with implants from level-ups) |
| Armor and melee | **Scar Tissue, Blood Pump, Spiked Harness** (the melee loop, 2026-12-23), Lead Apron, Pain Loop, Riot Vest, Surgical Steel |
| Full health | Overflow Valve, Donor Bag, Field Drip |
| Aiming | Trigger Grip, Firing Solution, Relay Sight |
| No theme | Adrenaline Patch, Auto-Loader, Cracked Ampoule, Matched Set, Element Mixer, Black Budget, Loose Change, Shared Battery |

The shop leans gently toward items that share a theme with what you own, and cards say what they combine with (`registries/links.json`, `shop.json` `nudge`). **Crash Cart** still waits: the lab can't measure revives. **Catalyst Vial** was dropped.

## Risks to watch
- **Healing and armor** scale with each other and with long fights. Healing items are sold once, and lifesteal is capped at 1.5% of max HP per second.
- **Black Budget** can become the automatic late pick. Its rising price is the only brake.
- **A bigger pool makes each rule item rarer.** The combo nudge answers this for themes; watch it as more items arrive.

## Next steps
1. Playtest: are they fun, are the cards clear, do combos feel like something you built?
2. (Done 2026-12-25) Rework Hot Mic, Culture Medium and Power Cell: `docs/balance/2026-12-25-weak-items.md`.
3. Icons per item (N2).

## Review notes
- **2026-12-22 (balance-analyst):** 17 of the 18 were measured with bots: `docs/balance/2026-12-22-item-lab.md`. Field Drip breaks builds when stacked, survival items are underpriced, five candidates do close to nothing, and no two candidates combine. The numbers above are unchanged until the user decides.
