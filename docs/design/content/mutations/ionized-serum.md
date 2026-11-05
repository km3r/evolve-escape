# Mutation: Ionized Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:volt` |
| Tags | `mutation:serum` `strain:volt` |
| Exclusive | — |
| Card text | Shock weapons deal +15% damage and attack 10% faster. |

## Rules
- `stat/damage` +0.15 `increased` and `stat/attack-speed` +0.10, both filter `element:shock` (native or filled).
- Dual-element Evolved with Shock (Shatter Baton) count fully, like Hypothermic Serum (filter reads weapon tags).
- Jolt chain damage follows the hit (`damageShare` of the hit after step 4), so chains get +15% too.

| Value | Range → balance |
|---|---|
| Damage | +12–18% |
| Attack speed | +8–12% |

## Interactions
| With | How | Guard |
|---|---|---|
| Tesla Coil | faster pulses (2/s → 2.2/s) | Overclocked heat per pulse |
| Coilgun, Shatter Baton | both have `element:shock` | — |
| Galvanic fills | Saw/Drone become eligible | — |

## Worst combo
Overclocked with a Shock-only build + 3 copies: +45% damage, +30% rate on top of heat. Plain numbers; vents limit uptime.

## Co-op
Per player.

## Review notes
