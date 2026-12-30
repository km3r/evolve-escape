# Evolved: Storm Well

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Third batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/storm-well.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Eel Lash** (tier 2+) + **Gravity Gun** (tier 2+) |
| Fee | standard |
| Hint on Eel Lash | an aimed tech weapon |
| Hint on Gravity Gun | an aimed Shock bio weapon |
| Elements | **`element:shock` only (explicit)**; a filled Gravity Gun loses its fill |
| Bans | `family:tech` or `family:bio` |

## Pitch
Gather them up, then switch on the light.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:tech` `family:bio` `delivery:area` `element:shock` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 1/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| By hand | the Gravity Gun's orb, bigger: 5.5 u reach, up to 5 u of pull, a 2.2 u Shock burst with 2 jolt stacks |
| Storm | lightning stays in the middle for 2 s and jolts whoever is still there; 2 at most |
| Chains | every jolt arcs to enemies nearby, and they're all nearby now |
| Fallback (stick idle) | the burst only |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Burst damage | 32 | low for the slot: jolt chains in a heap are the rest |
| Rate | 0.9/s | a little faster than the Gravity Gun |
| Storm per tick | 7 | every 30 f for 2 s; grows with the fusion level |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Mutations and items it catches
Tech **and** bio bonuses (the higher only), area, Shock, Volt chain bonuses, aiming.

## Co-op
1P: the strongest crowd tool there is, weak against one big target. 2–4P: a Cryo ally turns the heap into Shatter.

## Feel
The hum with a crackle in it; yellow light in the middle of the heap.

## Worst combo
**Storm Well with Volt and a Cryo ally:** Shatter on a whole pack in one spot. **Limits:** chain hits never react, the re-freeze lockout, bosses don't move.

## Open / TBD
- Playtest: too good at stopping everything? Pull and rate are the first things to trim.
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
