# Weapon: Needle Gun

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

Second batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/needle-gun.json`.

## Pitch
A hose of needles: everyone in the row gets weaker.

## Identity
| Field | Value |
|---|---|
| Fire mode | **auto**. The first automatic Toxic gun |
| Role | weakens a crowd for your other weapons |
| Tags | `mode:auto` `family:firearm` `delivery:projectile` `element:toxic` `effect:pierce` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/projectile` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| Attack | eight needles a second at the nearest enemy; each passes through 2 enemies and hits a third |
| Corrode | every second hit adds a stack: the enemy loses armor and takes damage over time |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 2.3 | 1.95–2.76 | the smallest hit in the game |
| Rate | 8/s | 6.8–9.6 | a stream |
| Reach | 8.5 u | 7.65–9.77 | as the SMG |
| Proc coefficient | 0.35 | ±0.1 | very fast hits, so each one procs little |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Upgrade hooks
- Scales with damage, firearm damage, attack speed, pierce. **Flat damage** is worth a lot on a 2-damage hit; watch it, as on the SMG.
- Toxic mutations: it keeps corrode up on several enemies at once.
- **Fusions:** Security SMG → Viper. A second partner comes in batch 3.

## Co-op
1–4P: weakens whatever everyone else is shooting. A Thermal ally gets Combust, a Shock ally Conduct, a Cryo ally Frostbite. Credit goes to the owner.

## Feel
Thin green needles and a quiet tick (auto weapon: no shake, no hit-stop).

## Worst combo
**Flat-damage items on four Needle Guns:** each bonus counts 32 times a second, on three enemies. **Limits:** it needs a row; damage over time ticks never set off on-hit effects.

## Open / TBD
- Playtest: can you tell it from the SMG?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
