# Mutation: Cryo-Lattice Implant

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:cryo` · `slot:arms` |
| Tags | `mutation:implant` `strain:cryo` `slot:arms` `trigger:on-hit` `element:cryo` |
| Exclusive | — |
| Card text | Hand-aimed crits burst into frost, chilling nearby enemies. |

## Rules
- `trigger:on-hit`, if the hit is from a `mode:aimed` weapon, **aimed by hand**, and **crit** → `verb/spawn-area` circle 1.5 u at the target: damage **30%** of the hit after step 4 to every *other* enemy inside, `element:cryo` (1 chill each, implicit, §4.3).
- The burst is a **follow-up** (depth +1, coefficient ×0.5 of the parent), `canReact: false` (follow-up status application). Its chill stays and can react on the next root application.
- **Cooldown 20 f per weapon** (`cooldownFrames`). Hybrid: aimed-part hits only, every other eligible event (§5.3).

| Value | Range → balance |
|---|---|
| Damage share | 25–40% |
| Radius | 1.2–1.8 u |
| Cooldown | 15–30 f per weapon |

**New:** condition `crit` in effect `if` (the hit crit). Uses existing `verb/spawn-area`.

## Interactions
| With | How | Guard |
|---|---|---|
| Focus Serum, crit stats | more crits → more bursts | 20 f cooldown per weapon |
| Railgun (pierce 5–6) | each pierced enemy is its own hit and can crit | cooldown per weapon, not per target |
| Flare Pistol (Thermal) | Cryo chill near a burning target: second element in disguise | burst `canReact: false`; reaction only on a later root hit |
| Cryo Failure | burst chill +1 (Deep chill) | stack cap 5, lockout |

## Worst combo
Railgun with high crit through a 6-enemy line: up to 1 burst per 20 f, chilling a 1.5 u ring around one target. Bounded by the weapon cooldown; with Cryo Failure (+1 chill) + a Shock ally it's another freeze source under the lockout.

## Co-op
Per player; the chill feeds allies' reactions (cross-player Shatter/Thermal shock).

## Review notes
