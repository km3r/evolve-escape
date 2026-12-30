# Evolved: Viper

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Second batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/viper.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Security SMG** (tier 2+) + **Needle Gun** (tier 2+) |
| Fee | standard |
| Hint on Security SMG | an automatic Toxic firearm |
| Hint on Needle Gun | an automatic firearm |
| Elements | **`element:toxic` only (explicit)**; a filled SMG loses its fill |
| Bans | `family:firearm` |

## Pitch
Three needles at a time, five times a second.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:firearm` `delivery:projectile` `element:toxic` `effect:pierce` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Fans | 3 needles, 7° apart, at the nearest enemy within 10 u; each passes through 2 enemies |
| Corrode | every third hit adds a stack |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage per needle | 8 | 15 needles a second |
| Rate | 5 fans/s | slower than both parents, so you can see the fans |
| Reach | 10 u | a little further than its parents |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Mutations and items it catches
Firearm, projectile, pierce and Toxic. Flat damage counts for every needle.

## Co-op
1–4P: keeps corrode on a whole crowd for the team. Thermal, Shock and Cryo allies all have something to react with.

## Feel
A hissing burst and three green streaks. No shake or hit-stop (auto weapon).

## Worst combo
**Viper with flat-damage items and pierce:** each bonus counts 15 times a second, on three or more enemies. **Limits:** low proc coefficient, corrode's own cap.

## Open / TBD
- Bots make it often, because both parents are common guns (like Sunlance): see the report.
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
