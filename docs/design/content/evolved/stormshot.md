# Evolved: Stormshot

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

First batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/stormshot.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Revolver** (tier 2+) + **Eel Lash** (tier 2+) |
| Fee | standard |
| Hint on Revolver | an aimed Shock bio weapon |
| Hint on Eel Lash | an aimed firearm |
| Elements | **`element:shock` only (explicit)**; a filled Revolver loses its fill |
| Bans | `family:firearm`. The Lash's `family:bio` is dropped |

## Pitch
One bullet, four enemies, and lightning between all of them.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:firearm` `delivery:projectile` `element:shock` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| By hand | a heavy round that jumps up to 3 times, each time from the last enemy hit to the nearest new one within 5.5 u, for 60% of the shot |
| Lightning | the round and every jump add jolt, which arcs to enemies nearby |
| Fallback (stick idle) | the round alone, no jumps (Q-165 b) |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage | 145 | 1.35× a T4 Revolver shot |
| Rate | 1.2/s | as the Revolver |
| Jumps | 3, at 60% each | the Revolver has 1 (`verb/bounce-hit` `jumps`) |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Mutations and items it catches
Firearm, projectile, Shock, crit and aiming bonuses. Ricochet Rounds adds one more jump from the first enemy.

## Co-op
1P: turns single shots into crowd damage. 2–4P: jolts a spread-out pack for allies. Jumps never react, so only the first hit sets off reactions.

## Feel
The Revolver's bang with a crackle; the path from enemy to enemy is drawn as lightning.

## Worst combo
**Stormshot with crit damage and Volt on Sightline:** one crit carried to four enemies. **Limits:** jumps never react or bounce again, one shot every 0.8 s, it needs a hit.

## Open / TBD
- Playtest: can you follow the path it took?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
