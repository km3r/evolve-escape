# Mutation: Hypertrophy Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:myo` · **trade-off** |
| Tags | `mutation:serum` `strain:myo` |
| Exclusive | — |
| Card text | Melee weapons deal +20% damage. Firearms deal −8% damage. |

## Rules
- `stat/melee-damage` +0.20 (family stat, step 3).
- `stat/firearm-damage` −0.08 (family stat; min −90% in the registry).
- **Dual-family Evolved** use the **higher** of the two family stats (§2 step 3), so the malus never hurts a melee + firearm Evolved that has the melee bonus. None in the slice (Shatter Baton is `family:melee` only), but the rule holds.
- Mutation-made areas tagged `family:melee` (Myo 3 shockwave, Spring Tendons) get the bonus.

| Value | Range → balance |
|---|---|
| Melee damage | +15–25% |
| Firearm damage | −5 to −10% |

## Interactions
| With | How | Guard |
|---|---|---|
| Bone Saw, Cattle Prod, Rot Grinder, Shatter Baton | full bonus | step-3 pool |
| Coilgun / Gunship Drone / Cryoflare (firearm + tech) | firearm −8%; higher of firearm and tech applies | dual-family max rule |
| Ballistics Chip | cancels part of the malus | additive |

## Worst combo
Bulwark all-melee (Saw, Prod, Rot Grinder) with 3 copies: +60% melee, malus irrelevant. A family specialist is intended; the cost bites only mixed builds.

## Co-op
Per player.

## Review notes
