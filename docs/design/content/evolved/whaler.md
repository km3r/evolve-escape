# Evolved: Whaler

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Second batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/whaler.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Revolver** (tier 2+) + **Frost Harpoon** (tier 2+) |
| Fee | standard |
| Hint on Revolver | an aimed Cryo melee weapon |
| Hint on Frost Harpoon | an aimed firearm |
| Elements | **`element:cryo` only (explicit)**; a filled Revolver loses its fill |
| Bans | `family:firearm` or `family:melee` |

## Pitch
One shot, four enemies, one heap.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:firearm` `family:melee` `delivery:projectile` `element:cryo` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| By hand | a harpoon round, 12 u. From the first enemy it skips to up to 3 more within 6.5 u, for 60% each, then **drags them up to 5 u onto the first one** |
| Chill | 2 stacks on the first enemy; every skip chills too |
| Fallback (stick idle) | one round, one enemy, no skips (Q-165 b) |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage | 88 | low for the slot: the heap is the rest |
| Rate | 1.1/s | as its parents |
| Drag | 5 u | elites half, bosses and anchored enemies not at all (`verb/bounce-hit` `drag`) |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Mutations and items it catches
Firearm **and** melee bonuses (the higher only), projectile, Cryo, crit and aiming. Everything that hits an area likes the heap.

## Co-op
1P: sets up your own area weapons. 2–4P: gathers a pack away from you for a friend's grenade or Sledge: the first weapon that sets up a teammate from a distance.

## Feel
A deep shot, the chain leaping from enemy to enemy, and the pack slamming together.

## Worst combo
**Whaler with a friend's Permafrost Mortar or Napalm Lance:** the pack arrives in the pool. **Limits:** 4 enemies a shot, it needs a hit, elites at half, bosses immune.

## Open / TBD
- Playtest: can everyone see who pulled what?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
