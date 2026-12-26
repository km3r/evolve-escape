# Item: Power Cell

Status: Proposed (rework of the approved 2026-11-05 version; user, 2026-12-25: "work on all of those") · Owner: systems-designer · Last updated: 2026-12-25

## Effect (player-facing text)
Tech weapons charge up during a wave: +4% damage each second, up to +80%.

## Rules (precise)
`trigger:on-pulse` (every half second in a wave) gives a `verb/buff` of +2% `stat/damage`, only for `family:tech`, 40 stacks at most, each pulse keeping them alive for 60 frames. So it takes 20 s to fill and is gone a second after the wave ends. Summons and deployables of tech weapons read it live (§5.6).

| Field | Value |
|---|---|
| Tags | none |
| Rarity / tier | item tier 1 |
| Base price | 34 |
| Stackable | no (sold once) |
| Ownership in co-op | per player |

## Intent
The tech family's item (Attack Drone, Tesla Coil, Cryo Mine Layer, and the tech side of Coilgun, Gunship Drone, Cryoflare Beacon). The old +10% was worth nothing in the item lab. Now a tech build starts a wave slowly and ends it strong, which suits long waves and bosses.

## Interactions
Adds to other damage bonuses. A buff, so it isn't the family stat: a Coilgun with a Ballistics Chip gets both.

## Worst combo
Gunship Drone, Tesla Coil and two more tech weapons with Matched Set (+24%): about double the base damage after 20 s. **Limit:** sold once, 40 stacks, starts from zero every wave.

## Open / TBD
- Playtest: does it need a mark on the HUD that shows the charge? Today only the damage shows it.

## Review notes
- 2026-12-25: a version that charged on each dash was tried first and did nothing measurable (`docs/balance/2026-12-25-weak-items.md`).
