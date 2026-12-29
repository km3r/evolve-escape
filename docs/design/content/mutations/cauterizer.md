# Mutation: Cauterizer

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:pyro` · `slot:torso` |
| Tags | `mutation:implant` `strain:pyro` `slot:torso` `trigger:on-kill` |
| Exclusive | none |
| Card text | Burning enemies you kill heal you 1 HP. |
| Mk II | Burning enemies you kill heal you 2 HP. |

## Rules
The enemy must be burning when it dies, whoever lit it. Never heals past max HP. An implant your weapons cannot use is rare (`needs` a Thermal weapon), though Meltdown, Flashpoint and Hot Soles also light enemies. Numbers: `game/content/base/mutations/cauterizer.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
Pyro 3 in a dense wave: one explosion, many burning kills. Limit: cooldown 0.5 s, Mk II 0.75 s: at most about 2 to 2.7 HP a second.

## Co-op
Works the same at 1 to 4 players; each player has their own. Statuses it applies help the whole team.
