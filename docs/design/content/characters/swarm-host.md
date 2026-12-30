# Character: Swarm Host

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
It does not aim; it points, and they go.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/control` |
| Playstyle push | hand-aimed: you steer the swarm with the right stick |
| Tags favored | `delivery:summon`, `family:tech`; offers lean to `strain:hive` |
| Difficulty to play | easy |
| Unlock condition | research 120 |

## Starting kit
Attack Drone and 1 small drone (2 until the drones could be pointed, 2026-12-30). Numbers: `game/content/base/characters/swarm-host.json`.

## Unique rules
1. **Starts with 1 small drone and hatches one every 2 levels (max 6, at level 10).** They never leave, and they grow with your level.
2. **Can't use firearms.** The shop never offers them, and hybrids with a firearm part are refused.

3. **Aim, and they go (Q-236).** While you aim, every drone (the Attack Drone too) flies to the enemy nearest your aim line, within **8 u** (7-9) and 25° of it, circles it and shoots only it. With nothing there they wait out along the aim. Let go and they come back and pick their own targets. It is chosen again every tick, but only changes when another is clearly nearer the line.
   - The target wears the lock brackets in your colour, and your aim arrow shows.

The Attack Drone counts toward the 6.

## Growth
One drone from the start, all six at level 10. (Two from 2026-12-29, because alone it lost 13% of its runs in wave 2; back to one with pointing, and those early losses did not return.) Exclusive implant: **Carapace Nest** (Torso).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Drones cover your back, or your front: not both at once |
| 2–4 | A second, moving front around you; with Hive 3 they set up reactions for teammates |
| Out | Drones fight on for 5 s, then rest |

Camera: none.

## Visual / audio identity
Hunched under a lump of five round honey-ochre cells, dark brown suit, big black eyes. No hexagons. Model accepted by the user (2026-12-29); brief: `art-src/character/swarm-host/brief.json`.

## Worst combo
Hive 3 with a Shock or Cryo weapon and six drones. Limits: cap 6, proc coefficient 0.25.

## Open / TBD
- Answered by the 2026-12-29 balance review: yes, so it starts with 2 drones.

## Review notes

### 2026-12-30 redesign (Q-236, approved by the user)
- The choice each moment: guard me, or kill that. Bots point at the nearest enemy, so people should get more out of it (elites, Menders, the rim).
