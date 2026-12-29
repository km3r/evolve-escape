# Evolved: Crop Duster

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

First batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/crop-duster.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Attack Drone** (tier 2+) + **Spore Pod** (tier 2+) |
| Fee | standard |
| Hint on Attack Drone | an automatic Toxic bio weapon |
| Hint on Spore Pod | an automatic tech drone |
| Elements | **`element:toxic` only (explicit)**; a filled drone loses its fill |
| Bans | `family:tech` or `family:bio` |

## Pitch
Your drone goes gardening. The crowd is the garden.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:tech` `family:bio` `delivery:summon` `delivery:area` `element:toxic` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 2/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Drone | circles you and fires spore shots at the enemy nearest to it; each hit corrodes |
| Clouds | a hit drops a spore cloud on that spot, at most once a second and 3 at a time |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Shot damage | 22 | about a T4 drone's damage per second, in fewer shots |
| Rate | 2.5/s | slow enough to follow each shot |
| Cloud per tick | 13 | about a T4 Spore Pod's; grows with the fusion level |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Mutations and items it catches
Tech **and** bio bonuses (the higher only), summons, area and Toxic.

## Co-op
1P: weakens whatever your other weapons shoot. 2–4P: the clouds weaken enemies for everyone and set up Combust and Conduct for allies. Clouds are friendly zones; credit goes to the owner.

## Feel
Soft pops and green puffs. No shake or hit-stop (auto weapon).

## Worst combo
**Two Crop Dusters with a Thermal ally:** clouds that keep setting off Combust. **Limits:** 3 clouds per owner across all copies, the 0.5 s Combust cooldown per target, both statuses are used up.

## Open / TBD
- The Gunship Drone (Drone + SMG) is the direct-damage choice; this one is the crowd choice.
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
