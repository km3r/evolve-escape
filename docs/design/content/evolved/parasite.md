# Evolved: Parasite

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Third batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/parasite.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Leech Swarm** (tier 2+) + **Needle Gun** (tier 2+) |
| Fee | standard |
| Hint on Leech Swarm | an automatic Toxic firearm |
| Hint on Needle Gun | an automatic bio summon |
| Elements | **`element:toxic` only (explicit)**; a filled Leech Swarm loses its fill |
| Bans | `family:firearm` or `family:bio` |

## Pitch
Every kill has children.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:firearm` `family:bio` `delivery:projectile` `delivery:summon` `element:toxic` `effect:pierce` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 2/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| Needles | eight a second, each through 2 enemies; every second hit corrodes |
| Hatching | an enemy this weapon kills (needle, leech or its corrode) hatches 2 leeches that jump on enemies within 5 u, bite for double damage for 3 s, and can hatch more; 5 at most |
| Held | needles and leeches heal you for 1% of their damage |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Damage per needle | 4.8 | below a T4 Needle Gun: the leeches are the rest |
| Rate | 8/s | as the Needle Gun |
| Leeches | 2 per kill, 5 out | `verb/hatch-leeches` |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Mutations and items it catches
Firearm **and** bio bonuses (the higher only), projectile, summon, pierce, Toxic, on-kill items.

## Co-op
1–4P: only kills credited to you hatch, so it wants the last hit; with more players it hatches less often each, but there is more to kill.

## Feel
The Needle Gun's tick; green worms burst out of what falls.

## Worst combo
**Parasite in a crowd of Crawlers:** leeches that kill and hatch leeches. **Limits:** 5 out, 3 s each, nothing hatches from a boss that isn't dead.

## Open / TBD
- Weak in a boss fight without adds. Right, or does it need one leech on a timer?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
