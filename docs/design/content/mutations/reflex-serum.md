# Mutation: Reflex Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:neural` · **trade-off** |
| Tags | `mutation:serum` `strain:neural` |
| Exclusive | — |
| Card text | Aimed weapons attack 12% faster. Auto weapons deal −8% damage. |

## Rules
- `stat/attack-speed` +0.12, filter `mode:aimed` (applies in fallback too: it's a rate stat, and fallback rate = by-hand rate × 0.45).
- `stat/damage` −0.08 `increased`, filter `mode:auto` (summons and deployables of auto weapons included: they filter on the source weapon's tags, §5.6).
- `mode:hybrid` matches both at half: +6% rate and −4% damage.
- Stacks per copy.

| Value | Range → balance |
|---|---|
| Aimed attack speed | +10–15% |
| Auto damage | −6 to −10% |

## Interactions
| With | How | Guard |
|---|---|---|
| Railgun charge | rate shortens charge and recovery in proportion (`railgun.md`) | — |
| Overclocked | more aimed rate → more heat | vent |
| Mutation areas (Myo 3, Spring Tendons) | no `mode:` tag → unaffected | — |

## Worst combo
An all-aimed build takes it for free (no autos to pay). That's the intent: it rewards committing to aim; balance checks all-aimed eDPS at low skill (h = 0.5) stays ≤ an all-auto build.

## Co-op
Per player.

## Review notes
