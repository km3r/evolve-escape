# Evolved: Dragon's Breath

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

First batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/dragons-breath.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Auto-Shotgun** (tier 2+) + **Plasma Cutter** (tier 2+) |
| Fee | standard |
| Hint on Auto-Shotgun | an automatic Thermal melee weapon |
| Hint on Plasma Cutter | an automatic firearm |
| Elements | **`element:thermal` only (explicit)**; a filled shotgun loses its fill |
| Bans | `family:firearm`. The Cutter's `family:melee` is dropped, and its armor and healing with it |
| Unlock | the Auto-Shotgun is a research unlock (30), so this recipe appears once it's unlocked |

## Pitch
A shotgun that fires bonfires.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:firearm` `delivery:area` `element:thermal` `effect:pierce` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Blast | a 56° gout of fire at the nearest enemy, 6 u deep, up to 5 enemies; each one burns |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage | 72 | 2.2× a T4 Auto-Shotgun hit, on a whole pack |
| Rate | 1.4/s | as the shotgun |
| Proc coefficient | 0.8 | slow, heavy blasts |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Mutations and items it catches
Firearm, area, pierce and Thermal bonuses: the Explosions items work on it.

## Co-op
1–4P: a wall of fire you don't have to aim, good for holding a revive. A Toxic ally gets Combust on everything it lights.

## Feel
A deep boom and a burst of real flame, not a wedge. No shake or hit-stop (auto weapon).

## Worst combo
**Dragon's Breath with a Toxic ally in a tight pack:** a Combust on five enemies per blast. **Limits:** the Combust cooldown per target, 6 u, 1.4 blasts a second.

## Open / TBD
- The Incinerator's flame is aimed and steady, this one automatic and in bursts: does that read?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
