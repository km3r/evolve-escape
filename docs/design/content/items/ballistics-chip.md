# Item: Ballistics Chip

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
Firearms deal +10% damage.

## Rules (precise)
`stat/firearm-damage` +0.10 (family stat, step 3 additive pool). Dual-family Evolved (Coilgun, Gunship Drone, Cryoflare Beacon) use the higher of their two family stats.

| Field | Value |
|---|---|
| Tags | none (plain stat item) |
| Rarity / tier | item tier 1 |
| Price range | 18–24 base (`economy-m2.md` §2) |
| Stackable | yes, additive per copy |
| Ownership in co-op | per player |

## Intent
The plain family item. Every family gets one (this, Surgical Steel, Culture Medium, Power Cell) so a family build always has a shop answer.

## Interactions
Family stat row (§5.1). Replaces the M0 placeholder `item/ballistics-chip` values (+20% damage and +10% rate on firearms): the code session aligns the data.

## Worst combo
5 copies (+50% firearm) on an all-firearm build. Plain linear scaling, priced per copy.

## Open / TBD

## Review notes
