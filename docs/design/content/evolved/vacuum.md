# Evolved: Vacuum

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Third batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/vacuum.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Gravity Gun** (tier 2+) + **Fumigator** (tier 2+) |
| Fee | standard |
| Hint on Gravity Gun | an automatic Toxic tech weapon |
| Hint on Fumigator | an aimed tech weapon |
| Elements | **`element:toxic` only (explicit)**; a filled Gravity Gun loses its fill |
| Bans | `family:tech` |

## Pitch
Your gas behind you, their gas in front of you.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:hybrid` `family:tech` `delivery:area` `element:toxic` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Always | the Fumigator's trail (`weapon/vacuum-trail`) |
| By hand | the orb: 5.5 u reach, up to 5 u of pull, a Toxic burst with 2 corrode stacks, and a gas cloud where the heap is (3.5 s, 2 at most) |
| Fallback (stick idle) | the trail only |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Burst damage | 23 | low: gas and pull are the rest |
| Trail per tick | 7 | about a T1 Fumigator's, with a wider trail |
| Cloud per tick | 6 | grows with the fusion level |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Mutations and items it catches
Tech, area and Toxic; movement speed for the trail, aiming for the orb.

## Co-op
1P: clear the way you want to run. 2–4P: corrodes a whole pack for the team in one throw; any other element then reacts.

## Feel
The hum, then a hiss. Green strokes close in.

## Worst combo
**Vacuum with a Thermal ally:** Combust on a heap that is standing in gas. **Limits:** the Combust cooldown per target, both statuses are used up, bosses don't move.

## Open / TBD
- Next to Storm Well: gas and running against lightning and standing. Clear enough?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
