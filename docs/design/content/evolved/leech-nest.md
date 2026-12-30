# Evolved: Leech Nest

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Third batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/leech-nest.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Leech Swarm** (tier 2+) + **Auto-Turret** (tier 2+) |
| Fee | standard |
| Hint on Leech Swarm | an automatic tech weapon that is planted |
| Hint on Auto-Turret | an automatic bio summon |
| Elements | inherits the earliest fill (both parents have none) |
| Bans | `family:bio` or `family:tech` |

## Pitch
Plant it, feed it, don't ask.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:bio` `family:tech` `delivery:deployable` `delivery:summon` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 2/2 · element 0–1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Nest | planted beside you like the Auto-Turret, and it follows by the same rule (8 u, half a second to set up) |
| Leeches | 1.8 a second, at enemies within 8 u **of the nest**; 5 s each, they jump on up to 5 u; 7 out at most |
| Held | leeches heal you for 1% of their damage, wherever you are |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage per bite | 6.5 | 0.9× a T4 Leech Swarm bite, from more leeches that live longer |
| Rate | 1.8/s | fills up in 4 s |
| Leeches out | 7 | `delivery/turret` `hatch` |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Mutations and items it catches
Bio **and** tech bonuses (the higher only), summon, deployable. A fill serum's element goes on every bite.

## Co-op
1P: holds a side while you work the other. 2–4P: plant it by a revive marker or an objective; the healing goes to its owner.

## Feel
Soft wet pops; worms arc out of the opening in turn.

## Worst combo
**Two nests with a filled element in a small room:** 14 leeches spreading it. **Limits:** 7 per copy, low proc coefficient, the healing limit, set-up time.

## Open / TBD
- Tesla Tower and Leech Nest are both planted: is the choice clear (burst around it, or damage that travels)?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
