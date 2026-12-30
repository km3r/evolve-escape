# Evolved: Backdraft

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Third batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/backdraft.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Plasma Cutter** (tier 2+) + **Fumigator** (tier 2+) |
| Fee | standard |
| Hint on Plasma Cutter | an automatic Toxic tech weapon |
| Hint on Fumigator | an automatic Thermal melee weapon |
| Elements | **split by part:** the gas is Toxic, the blasts Thermal (explicit) |
| Bans | `family:melee` or `family:tech` |

## Pitch
Don't look back.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:melee` `family:tech` `delivery:area` `element:toxic` `element:thermal` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 1/2 · element 2/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Gas | a wide Toxic trail (2.2 u, 4.5 s, 8 clouds) |
| Fire | an ember goes down with it and blows up after 1.3 s, 3.3 u, for a burn stack (`weapon/backdraft-fire`) |
| Together | fire on corroded enemies is **Combust**, with no help |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Blast damage | 150 | high: it lands where you were, not where they are |
| Gas per tick | 20 | 2.9× a T1 Fumigator's |
| Rate | 2.5/s | one ember per cloud |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Mutations and items it catches
Tech **and** melee bonuses (the higher only), area, explosion size, Toxic and Thermal, armor and healing from the melee loop.

## Co-op
1P: the only way to get Combust from one slot without aiming. 2–4P: enemies chasing a friend run through it as well.

## Feel
The hiss of the gas, a rising tick, then fire along the trail.

## Worst combo
**Backdraft on Bulwark standing in a doorway:** blasts at your feet all day. **Limits:** the Combust cooldown per target, both statuses are used up, one ember per cloud.

## Open / TBD
- The blast doesn't hurt players. Do they trust that?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
