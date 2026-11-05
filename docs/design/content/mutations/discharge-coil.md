# Mutation: Discharge Coil

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:volt` · `slot:torso` |
| Tags | `mutation:implant` `strain:volt` `slot:torso` `trigger:on-self-disable` `element:shock` |
| Exclusive | **Overclocked only** (`exclusiveTo: character/overclocked`) |
| Card text | When you vent, release a shock pulse that damages and jolts every enemy within 4 m. |

## Why
The vent is Overclocked's risk window (`overclocked.md`). Discharge Coil turns it into a defensive burst without shortening it, and pairs with the Flare start (burn + jolt → Overload stun around you).

## Rules
- `trigger:on-self-disable` (the vent **starts**, after its ≥ 30 f warning) → `verb/spawn-area` circle **4 u** around you: damage `10 + 2 × level`, `element:shock`, `statusStacks` 2 (jolt). Coefficient **0.5**. **Root event**, so its jolt can trigger reactions (Overload on burning enemies).
- Area tags `family:tech` `delivery:area` `element:shock` (tech damage applies).
- Frequency is set by the heat mechanic: ≤ 1 vent per 300 f lockout + rebuild (≈ every 8–15 s).
- The vent itself is unchanged (length, −50% move, weapons stop).

| Value | Range → balance |
|---|---|
| Damage | `8–12 + 1.5–2.5 × level` |
| Radius | 3.5–4.5 u |
| Jolt stacks | 1–2 |

**New:** `trigger:on-self-disable` (fires when any self-disable starts: today only the Overclocked vent; future characters reuse it).

## Interactions
| With | How | Guard |
|---|---|---|
| Flare Pistol burn | jolt on burning enemies → Overload (stun 45 f, shield strip) | 0.5 s per-type cd, one reaction per application |
| Overload stun | crowd stunned during your vent | elites ×0.5, bosses none |
| Attack speed stacking | more vents → more pulses | 300 f lockout floor |
| Cryo teammate | jolt on frozen → Shatter | lockout |

## Worst combo
Overclocked + Adrenal ×3 + Discharge Coil: vents as often as the lockout allows, each pulse an Overload ring. Bounded by the 300 f lockout (≤ 1 pulse per 5 s + rebuild).

## Co-op
| Players | Notes |
|---|---|
| 1 | Self-defence in the vent window |
| 2–4 | The pulse jolts enemies near you; allies' Thermal/Cryo hits on them react (credit to whoever triggers). Ring uses your owner colour |

## Review notes
