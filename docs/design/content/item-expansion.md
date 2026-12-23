# Item expansion (design session)

Status: Draft · Owner: systems-designer · Last updated: 2026-12-23

Working doc for choosing the next items. Each item the user keeps gets its own spec in `items/` and rows in `interactions.md` before it ships. Numbers come from the item lab (bots). Direction question: Q-185.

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

## Candidates (second pass, 2026-12-23)
26 items: 16 of the first 18, reworked with measurements, and 10 new ones built to combine. **Crash Cart** waits: the lab can't measure revives yet. **Catalyst Vial** is dropped: even at +75% reaction damage it did almost nothing. All of them run in the item lab; none are in the game.

| Item | Card text | Kind | Base price | Sold |
|---|---|---|---|---|
| Adrenaline Patch | +6% attack speed. | Everyday | 24 | repeat |
| Scope Shard | +4% crit chance, +5% range. | Everyday | 24 | repeat |
| Courier Boots | +8% move speed. Dash recharges 15% faster. | Everyday | 22 | repeat |
| Field Drip | +0.2 HP per second. Heal pickups heal you 25% more. | Everyday | 44 | once |
| Lead Apron | +4 armor. −6% move speed. | Everyday | 42 | repeat |
| Blast Casing | Explosions, sprays and other area attacks deal +60% damage. | Everyday | 24 | repeat |
| Hollow Needles | +60% crit damage. | Everyday | 24 | repeat |
| Trigger Grip | Aimed weapons deal +35% damage while you aim them. | Second stick | 26 | repeat |
| Auto-Loader | Auto weapons attack 18% faster. Aimed weapons attack 10% slower. | Second stick | 28 | repeat |
| Firing Solution | Each hand-aimed hit gives +2% attack speed for 3 s (up to 10 times). | Second stick | 60 | once |
| Cracked Ampoule | +20% damage. −10 max HP. | Trade-off | 30 | repeat |
| Donor Bag | Your weapons heal you for 0.25% of their damage. −6 max HP. | Trade-off | 48 | once |
| Slipstream Coil | Each dash gives +20% damage for 7 s (up to 4 times). | Moment | 32 | once |
| Phase Lining | After a dash, take 35% less damage for 2.5 s. | Moment | 32 | once |
| Volatile Samples | Enemies you kill explode. | Moment | 62 | once |
| Feedback Loop | Each kill gives +1% attack speed for 3 s (up to 20 times). | Moment | 56 | once |
| Nerve Stapler | Each crit gives +3% crit chance for 4 s (up to 8 times). | Moment | 42 | once |
| Panic Button | When you're hit, blast nearby enemies away (once per 5 s). | Moment | 26 | once |
| Pain Loop | Each hit you take gives +12% damage for 5 s (up to 4 times). | Moment | 36 | once |
| Rejection Meds | +4 max HP and +1 armor for each implant you have. | Build-around | 62 | once |
| Matched Set | +6% damage for each weapon you hold of your most common family. | Build-around | 54 | once |
| Element Mixer | +9% damage for each different element on your weapons. | Build-around | 50 | once |
| Overflow Valve | +45% damage while above 90% HP. | Build-around | 48 | once |
| Black Budget | +12% damage, +15 max HP. Each copy costs 50% more than the last. | Money | 100 | repeat |
| Loose Change | +1% damage for every 15 currency you hold (up to 12%). | Money | 40 | once |
| Shared Battery | You and allies within 6 m attack 8% faster. | Co-op | 38 | once |

### Combos
Measured as more than the sum of the parts (`docs/balance/2026-12-22-melee-and-items.md`).

| Combo | Parts |
|---|---|
| **Crits** | Scope Shard, Hollow Needles, Nerve Stapler: crit chance, crit damage, and crits that bring more crits |
| **Explosions** | Volatile Samples, Blast Casing: kills explode, and bigger explosions make more kills |
| **Implants** | Rejection Meds with 3 or 4 implants from level-ups |

Courier Boots, Slipstream Coil and Phase Lining reward a player who dashes a lot. They add up but don't multiply. Donor Bag, Field Drip and Riot Vest keep Overflow Valve switched on, also without a measured bonus.

### Stacking and 1–4 players
- "Repeat" items can be bought again; "once" items are offered until you own one.
- Black Budget costs 50% more per copy owned. It isn't a weapon tier-up (Q-183).
- Items are bought and owned per player. Only Shared Battery reaches others, and copies on several players don't add up.

## Risks to watch
- **Healing and armor** scale with each other and with long fights. Healing items are sold once, and lifesteal is capped at 1.5% of max HP per second.
- **Black Budget** can become the automatic late pick. Its rising price is the only brake.
- **A bigger pool makes each rule item rarer.** Check that combos still come together in a run once the shop shows about 36 items.

## Next steps
1. The user picks the direction and strikes or renames candidates (Q-185).
2. Specs and interaction rows for the kept items.
3. Move the kept items into the game with placeholder icons.

## Review notes
- **2026-12-22 (balance-analyst):** 17 of the 18 were measured with bots: `docs/balance/2026-12-22-item-lab.md`. Field Drip breaks builds when stacked, survival items are underpriced, five candidates do close to nothing, and no two candidates combine. The numbers above are unchanged until the user decides.
