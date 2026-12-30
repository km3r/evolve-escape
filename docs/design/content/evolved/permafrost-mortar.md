# Evolved: Permafrost Mortar

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

First batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/permafrost-mortar.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Acid Sprayer** (tier 2+) + **Cryo Grenade** (tier 2+) |
| Fee | standard |
| Hint on Acid Sprayer | an aimed Cryo firearm |
| Hint on Cryo Grenade | an aimed Toxic bio weapon |
| Elements | **split by part:** the burst is Cryo, the pool Toxic (explicit) |
| Bans | `family:firearm` or `family:bio` |

## Pitch
One bomb, two elements: freeze the pack, then let the acid eat it.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:firearm` `family:bio` `delivery:area` `element:toxic` `element:cryo` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 1/2 · element 2/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| By hand | lobs a bomb over cover onto the aim point: a Cryo burst with 2 chill stacks (one more in the middle), and an **acid pool** where it hit, one per throw, at most 3 |
| Together | acid on a chilled enemy sets off **Frostbite** with no help |
| Fallback (stick idle) | the burst only, at a target in sight |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Burst damage | 80 | 1.15× a T4 Cryo Grenade; the pool is the rest |
| Rate | 0.9/s | as the grenade |
| Acid per tick | 14 | every 30 f for 4 s; grows with the fusion level |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Mutations and items it catches
Cryo and Toxic mutations at once, area and Explosions items (Wide Charge makes both parts bigger), aiming bonuses.

## Co-op
1P: the only way to get Frostbite from one slot. 2–4P: a Shock ally turns the frozen pack into Shatter or Conduct, a Thermal ally into Combust. The pool is a friendly zone with the owner's soft edge.

## Feel
The grenade's hollow thump, then ice, then a slow green pool.

## Worst combo
**Permafrost Mortar with a Shock ally in a pack that can't leave:** freeze, Shatter, and acid under all of it. **Limits:** the re-freeze lockout, one pool per throw, 3 pools, the 0.5 s reaction cooldown per target.

## Open / TBD
- The pool needs a hit: a bomb that lands on empty floor leaves nothing.
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
