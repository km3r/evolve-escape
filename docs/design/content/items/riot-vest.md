# Item: Riot Vest

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
+2 armor, +8 max HP.

## Rules (precise)
`stat/armor` +2 flat; `stat/max-hp` +8 flat. Buying it raises current HP by the same 8 (a purchase is not a max-HP regrowth after a drop; proposal). Armor joins §5.10.

| Field | Value |
|---|---|
| Tags | none |
| Rarity / tier | item tier 1 |
| Price range | 20–26 base |
| Stackable | yes, additive |
| Ownership in co-op | per player |

## Intent
The generic survival buy for any character.

## Interactions
Armor diminishing + `playerDrCap`; max HP flat then % (§5.1).

## Worst combo
Bulwark armor stacking: covered by the DR clamp (0.65) and min 1 per hit.

## Open / TBD
- TBD: does a max-HP gain from a purchase heal by the same amount (proposal: yes) while an implant re-gain never does (§3.4)? Proposal keeps "no free heal" for implant swaps only.

## Review notes
