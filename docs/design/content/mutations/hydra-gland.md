# Mutation: Hydra Gland

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:neural` · `slot:arms` |
| Tags | `mutation:implant` `strain:neural` `slot:arms` `trigger:on-fire` |
| Exclusive | — |
| Card text | Aimed projectile weapons fire 2 extra weaker shots in a cone while you aim them. |

## Rules
- `trigger:on-fire` (a weapon fires a shot), if the weapon is `mode:aimed` **and** `delivery:projectile`, **aimed by hand** → 2 extra copies of the shot at **±15°**, each **35%** damage.
- Filter excludes beams and cones: Railgun (beam), Incinerator / Acid Sprayer (area), Napalm Lance (beam) don't qualify. Slice: Flare Pistol, Cryo Grenade; Cryoflare Beacon's flares (hybrid: every other shot).
- Extra shots are **root hits** with the weapon's coefficient × 0.5, carry the weapon's element (statuses apply, §4.3) and **no unique effects**: no mark (Flare), no flash-freeze core (Grenade). Grenade extras land ±15° at the same distance.
- They are **not attack cycles**: no Overclocked heat.

| Value | Range → balance |
|---|---|
| Extra shots | 2 |
| Damage each | 25–40% |
| Spread | ±10–20° |

**New:** `trigger:on-fire` (tag) and `behaviour/hydra-gland` (ADR-0003 worked example), or `verb/spawn-projectile` with a `copySource` param if tech prefers a verb.

## Interactions
| With | How | Guard |
|---|---|---|
| Ricochet Rounds | extra shots can bounce | follow-up, depth 3, no self-trigger |
| Cryo Grenade | 3 chill bursts per throw (extras without core) | lockout, freeze cap |
| Flare burn | extras burn more targets | burn cap 5; no mark |
| Overclocked | extras add no heat | — |

## Worst combo
Cryo Grenade + Hydra Gland + Cryo Failure (+1 chill): 3 bursts × 2 stacks per throw over a pack ≈ freezing a clump every 2 throws. Lockout keeps uptime ≤ 50%; the extras' coefficient ×0.5 keeps procs down.

## Co-op
Per player. Readability: extra projectiles use the same element shape with a thinner owner trail (art).

## Review notes
