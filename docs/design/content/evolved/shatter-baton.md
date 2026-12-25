# Evolved: Shatter Baton

Status: Approved (user, 2026-11-05) · Owner: systems-designer (recipe and tags; combat feel → combat-designer, Review notes) · Last updated: 2026-11-04

Units, frames and power target as in `coilgun.md`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Cattle Prod** (tier 2+) + **Cryo Grenade** (tier 2+) |
| Fee | standard |
| Hint on Cattle Prod | "fuses with a `element:cryo` `mode:aimed` weapon" |
| Hint on Cryo Grenade | "fuses with a `family:melee` `element:shock` weapon" |
| Elements | **`element:shock` + `element:cryo` (explicit), split by part**: jabs are always Shock, slams always Cryo (counts as the alternation rule, §4.1) |
| Bans | `family:melee` bans (none in the slice). The Grenade's `family:firearm` is dropped |

## Pitch
A shock baton that jabs on its own; aim and it slams a freezing shockwave, and anything you've jolted shatters as it freezes.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:hybrid` `family:melee` `delivery:strike` `delivery:area` `element:shock` `element:cryo` `tier:evolved` |
| Tag budget (§5.4) | family 1/2 · delivery 2/2 · element 2/2 · mode 1/1 |

## Behavior (parts)
| Part | Does |
|---|---|
| **Auto** (always) | Cattle Prod jabs: nearest enemy in 2.5–3 u reach, 1 per 24–30 f, **Shock** (jolt + jolt chain) |
| **Aimed** (by hand) | every 60–75 f: a **slam** at the aim point within 2–5 u: area radius 2 u, **Cryo**, `statusStacks` 2, **+1 in the 0.8 u core** |
| Idle | jabs only |
| The combo | a slam that pushes a **jolted** enemy to `freezeAt` starts a freeze on an enemy holding jolt → **Shatter** (§4.4 Shatter condition). So: jab and chain jolt through a clump, slam twice, the clump shatters |

## Numbers (ranges → balance)
| Stat | Range | Intent |
|---|---|---|
| Jab damage | 0.6–0.7× a T4 Cattle Prod hit | |
| Slam damage | 0.7–0.8× a T4 Cryo Grenade burst | |
| Proc coefficient | jab 0.8–1.0; slam 0.5 | as parents |
| Total (by hand, incl. Shatter) | ≈ 1.3–1.5× T4 Cattle Prod per wave | Shatter is part of the payoff, not on top |

## Mutations it catches
Melee only (the firearm side is gone), strike, area, **both** Shock and Cryo weapon-tag mutations at full value (Ionized, Hypothermic: they read weapon tags), `mode:hybrid` half (Neural, Focus, Reflex, Cryo-Lattice on alternate slams). Volt and Cryo-line sets both feed it.

## Co-op
Jolt from a teammate's Tesla Coil or Cattle Prod counts: your slam Shatters enemies an ally jolted (credit and `on-reaction` to you). Chill from a Cryo ally plus your jab → Shatter credited to you.

## Worst combo
**Baton + Cryo Failure (+1 chill: 3–4 per slam) + Volt 3 + Cryo-line 3:** two slams freeze anything, chains Shatter neighbours, Brittle +20%. Limits: re-freeze lockout (uptime ≤ 50%, no Shatter during lockout), Shatter cd 0.5 s per target, chain coeff ×0.5, depth 3, per-victim blast cap; bosses Frosted, Shatter ×0.5 + 2 s cd. Catching both element strains is the watch item: balance reviews it with every Shock/Cryo serum stacked.

## Open / TBD
- TBD (balance): slam `statusStacks` 2 vs 1 + core. 2 + core makes two slams a guaranteed freeze from 0.

## Review notes
- **2026-12-22 (user: melee is "way underpowered compared to the risk of getting close"; main session):** jab damage 24 → **33**, jab targets 1 → **2**, jab reach 3 → **3.4 u**, and the same while-held bonus. The slam is unchanged. Report: `docs/balance/2026-12-22-melee-and-items.md`.

### 2026-11-04 systems-designer → combat-designer (feel questions; please answer here)
- Slam range 2–5 u at an aim **point** (Grenade-style, pad deflection → distance) or fixed in front of you (Sledge-style cone)?
- Slam wind-up and hit-stop: does it need a telegraph-like 6–10 f raise to read as the big hit?
- Model: a prod with a nitrogen canister head?
