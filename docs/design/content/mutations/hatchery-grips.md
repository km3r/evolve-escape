# Mutation: Hatchery Grips

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:hive` · `slot:arms` |
| Tags | `mutation:implant` `strain:hive` `slot:arms` `trigger:on-hit` `delivery:summon` |
| Exclusive | none |
| Card text | Every 12th hit launches a small drone for 8 s. |
| Mk II | Every 8th hit launches a small drone for 8 s. |

## Rules
Counts real weapon hits (not drones, implants or burns), whatever the weapon's proc coefficient. Past 6 drones, the one that would leave first stays longer instead. Numbers: `game/content/base/mutations/hatchery-grips.json`; measured in `docs/balance/2026-12-29-hive-cardio.md`.

## Worst combo
A fast area weapon that hits a whole crowd: always 6 drones. Limit: 6 drones, counting drone weapons.

## Co-op
Works the same at 1 to 4 players; each player has their own. Statuses it applies help the whole team.
