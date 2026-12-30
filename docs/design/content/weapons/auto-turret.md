# Weapon: Auto-Turret

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

Second batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/auto-turret.json`.

## Pitch
Plant a gun, hold the spot, move on when it's time.

## Identity
| Field | Value |
|---|---|
| Fire mode | **auto**. The first weapon with a place of its own |
| Role | holds ground: a revive, a doorway, an objective |
| Tags | `mode:auto` `family:tech` `delivery:deployable` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/turret` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| Planting | stands 0.8 u beside you at the start of the wave, one per weapon copy, each copy on its own side; needs half a second to set up |
| Fire | five rounds a second at the enemy nearest **to the turret**, 8.5 u, line of sight |
| Moving | when you are more than 8 u away it packs up and is planted next to you again |
| When you're out | it stops until you're back; it leaves at the end of the wave |
| Enemies | ignore it: it can't be hurt and doesn't block anyone |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 5.5 | 4.67–6.6 | small rounds, many of them |
| Rate | 5/s | 4.25–6 | steady |
| Reach | 8.5 u | 7.65–9.77 | measured from the turret, so it covers behind you |
| Proc coefficient | 0.5 | ±0.1 | fast hits, so each one procs less |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Upgrade hooks
- Scales with damage, tech damage, attack speed, range.
- No element of its own, so a fill serum gives it one.
- **Fusions:** Tesla Coil → Tesla Tower. A second partner comes in batch 3.

## Co-op
1P: covers the way you came. 2–4P: a turret by the revive marker covers whoever is reviving; its ring shows whose it is. Up to 16 can stand at once.

## Feel
It rises out of the floor, turns to its target and rattles quietly (auto weapon: no shake, no hit-stop).

## Worst combo
**Four turrets on one spot in a corner:** a safe place to stand. **Limits:** ordinary damage, waves and objectives that make you move, half a second to set up each time.

## Open / TBD
- Playtest: do players ever choose where it stands, or does it just follow them?
- It counts as a deployable, not a summon: the drone limit and Hive don't touch it.
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
