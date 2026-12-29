# Mutation: Antivenom Sac

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:toxin` · `slot:torso` |
| Tags | `mutation:implant` `strain:toxin` `slot:torso` `element:toxic` |
| Exclusive | none |
| Card text | 4% less damage taken per corroded enemy near you (max 40%). |
| Mk II | 6% less damage taken per corroded enemy near you (max 48%). |

## Rules
Counts enemies within 6 u with at least 1 Corrode, whoever put it there. Rechecked every tick. Numbers: `game/content/base/mutations/antivenom-sac.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
Carrier in a crowd with armor and Taunt Gland nearby. Limit: 10 enemies; `playerDrCap` 0.65 with armor and Threat.

## Co-op
Works the same at 1 to 4 players; each player has their own. Statuses it applies help the whole team.
