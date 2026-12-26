# Item: Hot Mic

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-25

## Effect (player-facing text)
Each of your crits makes you and allies within 6 m attack 5% faster for 4 s (up to 4 times).

| Field | Value |
|---|---|
| Combo themes | Crits |
| Triggers | a crit by the owner |
| Rarity | 2 |
| Base price | 44 |
| Stackable | no (sold once) |
| Ownership in co-op | you, and allies within 6 m when you crit |

The exact numbers are in `game/content/base/items/hot-mic.json`.

## Intent
The team's crit item: one player who crits speeds everyone up. Before, it gave +8% crit chance, which was worth little alone and nothing to a team in the item lab.

## Rules (precise)
`verb/buff` with `radius` 6. Being in range matters at the moment of the crit; the buff then stays 4 s wherever you go. Out players get nothing.

## Worst combo
Nerve Stapler on a fast gun with three teammates standing close: +20% attack speed for all four, nearly always. **Limit:** 4 stacks, shared by everyone's Hot Mic, so two owners never pass +20%.

## Open / TBD
- Playtest: do players stay together for it?

## Review notes
