# Mutation: Adrenal Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:myo` |
| Tags | `mutation:serum` `strain:myo` |
| Exclusive | — |
| Card text | +15% attack speed, +5% move speed. |

## Rules
- `stat/attack-speed` +0.15 `increased` (additive pool, step 3 of rate; summons and auras use it live, §5.6).
- `stat/move-speed` +0.05 `increased` (player clamp +100%).
- Stacks per copy. The "plain good serum" of the pool: it keeps a mutation level from ever being all-situational.

| Value | Range → balance |
|---|---|
| Attack speed | +10–15% |
| Move speed | +3–5% |

## Interactions
| With | How | Guard |
|---|---|---|
| Overclocked heat | more rate → more heat per second → more vents | self-limiting (vent, 300 f lockout) |
| Bone Saw spin | faster spin | 2.5 rev/s cap |
| Bulwark move malus | partly cancels it | additive |

## Worst combo
4 copies on Overclocked (+60% + heat +60%): vents more often; weapon uptime target ≥ 70% at max stacking (`overclocked.md`). Balance checks it with the bot runner.

## Co-op
Per player; no ally effect.

## Review notes
