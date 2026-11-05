# Evolved: Napalm Lance

Status: Approved (user, 2026-11-05) · Owner: systems-designer (recipe and tags; combat feel → combat-designer, Review notes) · Last updated: 2026-11-04

Units, frames and power target as in `coilgun.md`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Acid Sprayer** (tier 2+) + **Incinerator** (tier 2+) |
| Fee | standard |
| Hint on Acid Sprayer | "fuses with a `family:bio` `element:thermal` weapon" |
| Hint on Incinerator | "fuses with a `family:bio` `element:toxic` `mode:aimed` weapon" |
| Elements | **`element:toxic` + `element:thermal` (explicit)**; alternating per pulse |
| Bans | `family:bio` bans (none in the slice) |

## Pitch
A long, narrow jet of burning acid: hold it on a line of enemies and they melt, then ignite.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:bio` `delivery:beam` `element:toxic` `element:thermal` `effect:pierce` `tier:evolved` |
| Tag budget (§5.4) | family 1/2 · delivery 1/2 · element 2/2 · mode 1/1 · + pierce |
| Dropped | `delivery:area`: the Lance is a stream (beam), so it loses the parents' pools and wide cone |

## Behavior
| State | Does |
|---|---|
| **Aiming / grace / focus** | pulse every 6 f: a narrow stream, 7–8 u long, half-angle 6–8°, **pierce 6**. **Element alternation per pulse** (`interactions.md` §4.1): odd pulses Toxic, even pulses Thermal; the counter is per weapon, so every enemy hit by one pulse gets that pulse's element |
| **Fallback** | thin jet at the nearest enemy, first enemy only, every 13 f, **Toxic only** (no alternation). So self-Combust needs hand aim (the recipe's "unless the recipe says otherwise" clause, §4.1) |
| Self-reaction | Toxic pulse then Thermal pulse on the same enemy → Combust, at most once per 0.5 s per target (shared cd) |

## Numbers (ranges → balance)
| Stat | Range | Intent |
|---|---|---|
| Damage per pulse | 5.0–6.5 (≈ 1.0–1.3× a T4 Incinerator pulse) | longer range → higher hit efficiency than the cone |
| Pierce | 6 (max 6 incl. mutations, like the Incinerator) | |
| Status per pulse | 1 stack of that pulse's element | burn and corrode caps 5 |
| Proc coefficient | 0.08 per pulse hit | the highest-volume weapon, lowest coefficient |

### Registration guard (lower bound, `progression.md` §4)
- **Rule:** the Lance's pack eDPS in one slot must be **≥ 1.3× the Acid Sprayer + Incinerator pair's pack eDPS per slot** (pair total ÷ 2), both parents at the same tier, full aim, after the cone fixes and snapshot burn. Proposal: measure with both parents at **T4**, the highest bar (Evolved power doesn't depend on parent tier).
- Why: the pair already self-Combusts on one player (`interactions.md` §8).
- Paper check (balance confirms): T4 pair per slot ≈ (≈ 300 + ≈ 190) ÷ 2 ≈ 245 raw pack DPS; Lance at 5.5–6.5 × 10/s × 6 targets ≈ 330–390 raw, before DoTs and Combust → ≈ 1.35–1.6×.
- TBD: "per slot" vs "pair total" wording (`progression.md` §4); proposal per slot.

### Upper bound
Dual element must not react every hit: alternation (1 element per pulse), 0.5 s per-type Combust cd per target, ≤ 1 Combust blast per victim per 0.5 s, spread burn `canReact: false`, fallback Toxic only, tag budget.

## Mutations it catches
`mode:aimed` (Neural 2 and 3, Focus, Reflex), bio (Culture Medium), beam, pierce, both elements (none in the slice's strains). Not: Hydra Gland (beam), Ricochet.

## Co-op
Burn and corrode stacks belong to the owner (cap 5, strongest-replaces-weakest, §4.7). Combust credit: the owner (the triggering hit is theirs). 4 Lances on one pack: Combust cd is shared per target, so a 4P Lance team gets ≤ 2 Combusts/s per enemy in total.

## Worst combo
**Lance + Overclocked (+40–60% rate) + Neural 2/3 in a 4P 300-enemy pack.** More rate adds hits and stacks, but Combust stays ≤ 2/s per target and ≤ 1 blast per victim per 0.5 s. Balance checks this as the upper-bound case, with sim S-1's pass criteria.

## Review notes

### 2026-11-04 systems-designer → combat-designer (feel questions; please answer here)
- Narrow stream (6–8°, 7–8 u) vs the parents' wide cones: does it still feel like a flamethrower, or more like a hose?
- Alternation per pulse: is the colour flicker (Toxic/Thermal every 6 f) readable, or should the VFX blend both and show only the reaction?
- Fallback Toxic-only: OK as the "idle" read?
