# Evolved: Cryoflare Beacon (working name)

Status: Approved (user, 2026-11-05) · Owner: systems-designer (recipe and tags; combat feel → combat-designer, Review notes) · Last updated: 2026-11-04

Units, frames and power target as in `coilgun.md`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Flare Pistol** (tier 2+) + **Cryo Mine Layer** (tier 2+) |
| Fee | standard |
| Hint on Flare Pistol | "fuses with a `delivery:deployable` weapon" |
| Hint on Cryo Mine Layer | "fuses with a `family:firearm` `element:thermal` `mode:aimed` weapon" |
| Elements | **`element:thermal` + `element:cryo` (explicit), split by part**: flares always Thermal, mines always Cryo (counts as the alternation rule, §4.1) |
| Bans | `family:firearm` or `family:tech` bans (none in the slice) |

## Pitch
The auto part seeds coolant mines in the enemies' path; your aimed flare lights a target, and every mine near it goes off at once: burn meets chill as Thermal shock.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:hybrid` `family:firearm` `family:tech` `delivery:projectile` `delivery:deployable` `element:thermal` `element:cryo` `effect:status` `tier:evolved` |
| Tag budget (§5.4) | **exactly at the limit**: family 2/2 · delivery 2/2 · element 2/2 · mode 1/1. `effect:status` is the lint marker for the explicit mark (outside the budget, §5.4 clarification) |
| Family stat | higher of firearm / tech |

## Behavior (parts)
| Part | Does |
|---|---|
| **Auto** (always) | Mine Layer cycle: every 90 f, toss a **Cryo mine** at the nearest enemy's lead point; arm 30 f; trigger 0.8 u; burst 2–2.5 u, `statusStacks` 2. `deployableCap` **4** (TBD combat), 8 per player, `atCap: detonate` |
| **Aimed** (by hand) | Flare cycle (30 f): **Thermal** flare + **mark** (`status/mark`, `maxActiveTargets` 1) |
| **Beacon** | when a flare marks a target, every **armed** mine of this weapon within 3 u of it **detonates at once** (a root event, like a cap detonation). Unarmed mines detonate when they finish arming if still within 3 u of the marked target |
| Idle | mines only; no flares, no mark (hybrid idle = auto part) |

## Numbers (ranges → balance)
| Stat | Range | Intent |
|---|---|---|
| Mine burst damage | 0.65–0.75× a T4 Mine Layer burst | |
| Flare damage | 0.65–0.75× a T4 Flare hit | |
| Mark | as a T4 Flare (+26–30%, pool cap 60%) | |
| Beacon radius | 2.5–3.5 u | |
| Total (by hand) | ≈ 1.3–1.5× T4 Flare per wave | |

**New:** `verb/detonate-deployables` (params: radius, `source: self-weapon`, `onlyArmed`), called from the flare's mark application.

## Elements and reactions
- Each hit carries one element. Self **Thermal shock** needs a flare hit and a mine burst on the same enemy, under the 0.5 s per-type cd. Armor break is pooled, strongest only, floored at 0 (§5.5).
- Mark only from hand-aimed flares (never mines, never fallback).

## Mutations it catches
Firearm and tech (higher only), projectile (Hydra Gland on alternate flares, Ricochet on flares), deployable, Thermal and Cryo weapon-tag mutations (Hypothermic), `mode:hybrid` half (Neural, Focus, Reflex).

## Co-op
Mark helps all players (vulnerability pool, strongest only). Mines persist and credit the owner when they're out (§5.6). 4 Beacons: 4 × 4 mines, but one mark per enemy counts (strongest).

## Worst combo
**4P boss: 4 Beacons + Cryo-line 3:** marks (strongest only) + Brittle on Frosted → pool cap 60%; mines detonate on demand every 0.5 s of flaring. Limits: deployable caps (4/weapon, 8/player), 30 f arm, Thermal shock cd 0.5 s and strongest-only break, armor floor 0, boss Frosted lockout. Tag budget at the limit is the review flag: balance-analyst signs off before M2 data lands.

## Review notes

### 2026-11-04 systems-designer → combat-designer (feel questions; please answer here)
- `deployableCap` 4 (Mine Layer's) or 2 (the default) for the Beacon?
- Beacon radius and "unarmed mines detonate when armed": readable, or should only armed mines count?
- Working name: keep "Cryoflare Beacon" or rename?
