# Item: Scar Tissue

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-23

## Effect (player-facing text)
Melee hits give +1 armor for 3 s (up to 12 times).

| Field | Value |
|---|---|
| Combo themes | Armor and melee |
| Triggers | `trigger:on-hit`, melee weapons only |
| Rarity | 2 |
| Base price | 40 |
| Stackable | no (sold once) |
| Ownership in co-op | per player |

The exact numbers are in `game/content/base/items/scar-tissue.json`.

## Intent
Rewards staying in the fight: the armor is there while you hit and gone 3 s after you stop. Feeds Spiked Harness and Blood Pump.

## Worst combo
Spiked Harness, Blood Pump and Bone Saws on Bulwark. **Limit:** 12 stacks, 3 s; total damage reduction caps at 65%.

## Open / TBD
- Playtest: is it fun, and is the card clear? The numbers come from bots only.

## Review notes
