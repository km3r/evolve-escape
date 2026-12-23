# Item: Blood Pump

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-23

## Effect (player-facing text)
Each armor lets your weapons heal you 1.5% faster (up to 40 armor).

| Field | Value |
|---|---|
| Combo themes | Armor and melee |
| Triggers | none |
| Rarity | 3 |
| Base price | 84 |
| Stackable | no (sold once) |
| Ownership in co-op | per player |

The exact numbers are in `game/content/base/items/blood-pump.json`.

## Intent
Weapon healing is limited to 1.5% of max HP per second, so extra melee damage used to be wasted. Blood Pump raises that limit with armor, so damage keeps a melee fighter alive.

## Worst combo
Scar Tissue, Spiked Harness and four melee weapons. **Limit:** 40 armor (+60%); it heals nobody who has no lifesteal.

## Open / TBD
- Playtest: is it fun, and is the card clear? The numbers come from bots only.

## Review notes
- **2026-12-23 (melee fusions):** 2% → **1.5%** per armor. The Siege Ram hunt found a build 85% over a well-chosen one; Blood Pump was its biggest single part, and the Shatter Baton was just as strong in it. Report: `docs/balance/2026-12-23-melee-fusions.md`.
