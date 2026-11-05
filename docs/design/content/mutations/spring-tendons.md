# Mutation: Spring Tendons

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:myo` · `slot:legs` |
| Tags | `mutation:implant` `strain:myo` `slot:legs` `trigger:on-dash` |
| Exclusive | — |
| Card text | Your dash ends in a shockwave that damages and pushes back nearby enemies. |

## Rules
- `trigger:on-dash` → at the **end** of the dash: `verb/spawn-area` circle **2.2 u**, damage `8 + 2 × level`, then `verb/knockback` 1.5 u away from you. Coefficient 0.5. Root event (a dash is a root, §3).
- Area tags `family:melee` `delivery:area` (melee damage applies).
- Knockback follows §5.8 (elites ×0.5, bosses and Sentry immune). It **can't interrupt** a wind-up unless the push is ≥ 0.5 u (matrix "forced move" row): on normal enemies 1.5 u does interrupt.
- No cooldown of its own: the dash cooldown (90 f) is the limit.

| Value | Range → balance |
|---|---|
| Damage | `6–10 + 1.5–2.5 × level` |
| Radius | 2–2.5 u |
| Knockback | 1–2 u |

## Interactions
| With | How | Guard |
|---|---|---|
| Frost Treads | same slot (Legs): one or the other | slot rule |
| Dash cooldown reduction | more dashes → more waves | CDR max 75%, diminishing |
| Wind-up interrupt (§6) | 1.5 u push cancels a telegraph (30 f re-arm) | bosses never; committed fuses exempt |
| Overclocked | dash sheds heat; shockwave adds none | — |

## Worst combo
Max dash CDR (75%: one dash per ~22 f) + Spring Tendons: a shockwave every 0.4 s that keeps interrupting Lungers and Brutes. Limits: CDR is diminishing and capped; the 30 f re-arm after an interrupt; bosses immune. Balance: check interrupt-lock on Brutes at ≥ 50% CDR (TBD).

## Co-op
Per player. The push can shove enemies toward or away from allies; there is no friendly fire.

## Review notes
