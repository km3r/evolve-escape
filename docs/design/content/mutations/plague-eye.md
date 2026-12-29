# Mutation: Plague Eye

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:toxin` · `slot:head` |
| Tags | `mutation:implant` `strain:toxin` `slot:head` `trigger:on-hit` `element:toxic` |
| Exclusive | none |
| Card text | Your first hit on each enemy adds 3 Corrode. |
| Mk II | Your first hit on each enemy adds 5 Corrode. |

## Rules
Once per enemy, player and wave. Weapons that hit many times a second (sprays, saws) roll their proc chance first, so it can take them a few ticks. Numbers: `game/content/base/mutations/plague-eye.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
4 players each with one: 12 Corrode on a boss at once. Limit: corrode caps at 5 stacks an enemy across all players.

## Co-op
Works the same at 1 to 4 players; each player has their own. Statuses it applies help the whole team.
