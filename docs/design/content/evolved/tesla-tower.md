# Evolved: Tesla Tower

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Second batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/tesla-tower.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Tesla Coil** (tier 2+) + **Auto-Turret** (tier 2+) |
| Fee | standard |
| Hint on Tesla Coil | an automatic tech weapon that is planted |
| Hint on Auto-Turret | an automatic Shock tech weapon |
| Elements | **`element:shock` only (explicit)**; a filled turret loses its fill |
| Bans | `family:tech` |

## Pitch
Your spot now has its own weather.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:tech` `delivery:deployable` `delivery:area` `element:shock` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 2/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Tower | planted beside you like the Auto-Turret, and it follows by the same rule (8 u, half a second to set up) |
| Zaps | 2.2 times a second it hits the 5 enemies nearest **to the tower** within 6 u; walls block it |
| Lightning | each zap adds jolt, which arcs to enemies nearby |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage per zap | 48 | 2.7× a T4 Tesla Coil arc, on 5 instead of 3 |
| Rate | 2.2/s | as the Coil |
| Reach | 6 u | the Coil has 3.8, but around you |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Mutations and items it catches
Tech, area and Shock: Volt chain bonuses work on every zap.

## Co-op
1P: a place to fall back to. 2–4P: covers a revive or an objective on its own. A Cryo ally turns it into Shatter.

## Feel
A low buzz and yellow arcs off the ball on top.

## Worst combo
**Two towers with Volt next to a Cryo ally:** Shatter around a fixed point. **Limits:** chain hits never react, the re-freeze lockout, 5 enemies, it has to be planted again when you move.

## Open / TBD
- The Coilgun moves with you, this one holds a place: is the choice clear?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
