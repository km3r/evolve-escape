# Item: Surgical Steel

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
Melee weapons deal +10% damage. +1 armor.

## Rules (precise)
`stat/melee-damage` +0.10 (family stat, step 3) and `stat/armor` +1 flat (§5.10). Mutation areas tagged `family:melee` (Myo 3, Spring Tendons) benefit.

| Field | Value |
|---|---|
| Tags | none |
| Rarity / tier | item tier 1 |
| Price range | 20–26 base |
| Stackable | yes, additive |
| Ownership in co-op | per player |

## Intent
Melee family item with a small survival tilt: melee means standing close.

## Interactions
Family stat; armor `a/(a+15)` with the `playerDrCap` clamp.

## Worst combo
Bulwark stacking it with Myo: armor feeds the Myo 3 shockwave (`10 + 2 × armor`). +1 per copy is small; the shockwave cooldown holds.

## Open / TBD

## Review notes
