# Mutation: Magma Grips

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:pyro` · `slot:arms` |
| Tags | `mutation:implant` `strain:pyro` `slot:arms` `trigger:on-hit` `delivery:area` `element:thermal` |
| Exclusive | none |
| Card text | Every 2 s, a hit leaves burning ground. |
| Mk II | Every 1.3 s, a hit leaves burning ground. |

## Rules
The burning ground appears where the hit lands and stays 2.5 s. Its ticks are root events, so they can trigger reactions. At most 2 patches per player. Numbers: `game/content/base/mutations/magma-grips.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
Wide Charge (bigger patches) with a Toxic teammate: Combust on every tick. Limit: 2 patches; 0.5 s cooldown per reaction type.

## Co-op
Works the same at 1 to 4 players; each player has their own. Statuses it applies help the whole team.
