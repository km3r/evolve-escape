# Strain: Hive (`strain:hive`)

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

Small drones that fight for you. Leans **control** and tech weapons. Character lean: **Swarm Host**.

## Members
| Mutation | Kind | Slot | Card text |
|---|---|---|---|
| [Drop Pods](../mutations/drop-pods.md) | implant | Legs | Dashing drops a small turret for 5 s. |
| [Hatchery Grips](../mutations/hatchery-grips.md) | implant | Arms | Every 12th hit launches a small drone for 8 s. |
| [Hive Mind](../mutations/hive-mind.md) | implant | Head | Drones: +40% damage. Small drones attack what you hit by hand. |
| [Hive Spine](../mutations/hive-spine.md) | implant | Torso | When hit, release 2 small drones for 6 s (5 s cooldown). |
| [Carapace Nest](../mutations/carapace-nest.md) | implant | Torso | 4% less damage taken per drone out (max 28%). **Only for `character/swarm-host`.** |
| [Brood Serum](../mutations/brood-serum.md) | serum | — | +1 small drone. Everything but drones: -8% damage. |
| [Pheromone Serum](../mutations/pheromone-serum.md) | serum | — | +3% attack speed per drone out. |
| [Royal Serum](../mutations/royal-serum.md) | serum | — | Drones and turrets: +25% damage. |

## Set bonuses
| Count | Card text | Rule |
|---|---|---|
| **2** | A small drone always fights beside you. | `stat/drones` +1: one more small drone that never leaves. Its gun is in `registries/deployables.json`, grows with your level and counts as a tech summon. |
| **3** | One more small drone. They take the element of your first weapon that has one. | `stat/drones` +1, and `stat/drone-element`: small drones carry the element of your first weapon that has one (a fill counts): 1 stack a shot, and it can trigger reactions. Drone weapons keep their own element. |

Numbers: `game/content/base/strains/hive.json`; measured in `docs/balance/2026-12-29-hive-cardio.md`.

## Worst combo
Six Cryo or Shock drones around one player, four players. Limits: one cap of 6 drones a player, drone weapons included (24 on screen), proc coefficient 0.25, 0.5 s cooldown per reaction type.

## Co-op
Each player has their own drones, with a band in the player's colour. When you go out, they fight on for 5 s, then rest until you are back (`coop.md`).

## Look
Chip `#B98B57`, pictogram `drone` (`docs/art/style-guide.md` §5). Kit pieces are grey boxes until their review batch (Q-164).
