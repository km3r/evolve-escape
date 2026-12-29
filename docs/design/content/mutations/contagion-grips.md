# Mutation: Contagion Grips

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:toxin` · `slot:arms` |
| Tags | `mutation:implant` `strain:toxin` `slot:arms` `trigger:on-hit` `effect:status` |
| Exclusive | none |
| Card text | Once a second, a corroded enemy you hit splashes acid on 3 nearby. |
| Mk II | Once a second, a corroded enemy you hit splashes acid on 5 nearby. |

## Rules
Damage, and a copy of the target's Corrode (as many stacks as it has), on the nearest enemies within 5 u (Mk II 6 u). The copies never react. Needs a Toxic weapon to be common. Numbers: `game/content/base/mutations/contagion-grips.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
Carrier with Toxin 3: a whole pack at full Corrode. Limit: cooldown 1 s; stack cap 5.

## Co-op
Works the same at 1 to 4 players; each player has their own. Statuses it applies help the whole team.
