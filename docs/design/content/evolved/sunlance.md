# Evolved: Sunlance

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

First batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/sunlance.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Railgun** (tier 2+) + **Flare Pistol** (tier 2+) |
| Fee | standard |
| Hint on Railgun | a Thermal firearm |
| Hint on Flare Pistol | an aimed firearm with a beam |
| Elements | **`element:thermal` only (explicit)**; a filled Railgun loses its fill |
| Bans | `family:firearm` |

## Pitch
Line them up and draw a line of fire through all of them.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:firearm` `delivery:beam` `element:thermal` `effect:pierce` `effect:status` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| By hand | an instant beam, 16 u, through up to 6 enemies. Each one burns and is **marked** (everyone deals more damage to it) |
| Fallback (stick idle) | a thin beam that stops at the first enemy: burn, no mark |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage | 175 | 1.3× a T4 Railgun shot, before the mark |
| Rate | 1/s | as the Railgun |
| Mark | `status/mark`, 4 s, strongest only | as the Flare Pistol, but on a whole line |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Mutations and items it catches
Firearm, beam, pierce, Thermal and aiming bonuses at full value.

## Co-op
1P: marks help your own autos. 2–4P: it lights up a line for the whole team, which is worth more the more players shoot at it. Marks don't stack (`interactions.md` §4.5).

## Feel
The Railgun's crack with a roar behind it. The beam is wide and orange-white; the marks show as halos.

## Worst combo
**A Sunlance in a four-player team against a boss with adds:** everything on the line takes +20% from everyone. **Limits:** marks never stack, the vulnerability pool caps at +60%, one line a second.

## Open / TBD
- Watch in 4-player tests: is marking six enemies at once too good?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
