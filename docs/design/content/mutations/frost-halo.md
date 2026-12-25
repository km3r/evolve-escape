# Mutation: Frost Halo

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-25

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:cryo` · `slot:head` |
| Tags | `mutation:implant` `strain:cryo` `slot:head` `trigger:on-pulse` `element:cryo` |
| Exclusive | none |
| Card text | Every 2 seconds, chill the 6 enemies nearest you. You deal +30% damage to chilled enemies. |
| Mk II | Every 2 seconds, chill the 10 enemies nearest you. You deal +45% damage to chilled enemies. |

## Rules
`trigger:on-pulse` with a cooldown; the nearest enemies within 6 u; the bonus is `when.targetStatus`, read when a weapon hit lands. Numbers: `game/content/base/mutations/frost-halo.json`; measured in `docs/balance/2026-12-25-implants.md`.

## Worst combo
With the Cryo 3-set and Frost Treads: a crowd that is always chilled. Limit: chill cap 5; +60% vulnerability cap is separate.

## Co-op
Works the same at 1 to 4 players; each player has their own.
