# Evolved: Arc Saw

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

First batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/arc-saw.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Bone Saw** (tier 2+) + **Cattle Prod** (tier 2+) |
| Fee | standard |
| Hint on Bone Saw | an automatic Shock melee weapon |
| Hint on Cattle Prod | an automatic melee weapon |
| Elements | **`element:shock` only (explicit)**; a filled Bone Saw loses its fill |
| Bans | `family:melee` |

## Pitch
Your saws are live: touch one enemy and the whole pack jumps.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:melee` `delivery:strike` `element:shock` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Saws | 3 saws circle you at 1.9 u and hit what they touch, once per saw per turn |
| Lightning | each hit adds jolt, which arcs to 2 enemies nearby |
| Thrown bolts | on its own it also zaps the 2 nearest enemies within 6 u, 1.4 times a second (`weapon/arc-saw-bolt`), so it does something before you're in the crowd |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Saw damage | 70 | 1.7× a T4 Bone Saw |
| Bolt damage | 24 | about half a T4 Cattle Prod |
| Spin | 1 turn/s, at most 2.5 | as the Bone Saw |
| Proc coefficient | 0.45 | a little above the Bone Saw |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Mutations and items it catches
Melee, strike and Shock: Volt chain bonuses and the melee loop on one weapon.

## Co-op
1–4P: fully automatic, so it suits whoever is reviving or holding a doorway. A Cryo ally turns the ring into Shatter.

## Feel
The Bone Saw's whine with a crackle in it; yellow arcs jump off the blades.

## Worst combo
**Arc Saw on Bulwark with Volt and the melee loop, next to a Cryo ally:** a ring of Shatters that heals. **Limits:** chain hits never react, the re-freeze lockout, the healing limit.

## Open / TBD
- Next to Rot Grinder (same saws, Toxic and clouds): is the choice clear?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
