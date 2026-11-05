# Mutation: Frost Treads

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:cryo` · `slot:legs` |
| Tags | `mutation:implant` `strain:cryo` `slot:legs` `trigger:on-dash` `element:cryo` |
| Exclusive | — |
| Card text | Dashing leaves a patch of frost that chills enemies inside. |

## Rules
- `trigger:on-dash` → `verb/spawn-area` circle **1.8 u** where the dash **starts**, friendly zone, **180 f**. Ticks on entry then every 30 f (zone rule): damage `2 + 0.5 × level`, `element:cryo` (1 chill, implicit). Coefficient **0.1** per tick.
- Zone ticks are **root events** (§3), so its chill can trigger reactions (like a Spore cloud).
- **Cap 2 patches per player** (the oldest ends). Dash cooldown (90 f) already limits it to ≈ 1 per 1.5 s.
- Area tags: `delivery:area` `element:cryo`, no family (no family stat).

| Value | Range → balance |
|---|---|
| Radius | 1.5–2.0 u |
| Duration | 150–240 f |
| Tick damage | `1–3 + 0.4–0.6 × level` |

**New:** damage param `perCount` with `count/player-level` (shared with other mutations).

## Interactions
| With | How | Guard |
|---|---|---|
| Spring Tendons | can't both be held (both `slot:legs`) | slot rule |
| Thermal / Shock weapons | patch chill + burn or jolt reacts on ticks | per-type cd; lockout |
| Cryo Failure | +1 chill per tick (2) | stack cap, lockout |
| Overclocked | dashes shed heat; a patch adds no heat (ticks aren't cycles) | — |

## Worst combo
Cryo Failure kiting with Frost Treads + Tesla Coil: 2 patches at 2 chill per tick freeze anything that lingers, the coil Shatters. Lockout keeps uptime ≤ 50%; patches are small and cap at 2.

## Co-op
Per player. Patches are friendly zones with an owner-color dashed edge (art); allies' hits on chilled enemies trigger reactions.

## Review notes
