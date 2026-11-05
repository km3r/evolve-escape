# Mutation: Adaptive Cortex Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:neural` |
| Tags | `mutation:serum` `strain:neural` |
| Exclusive | **Baseline only** (`exclusiveTo: character/baseline`) |
| Card text | +3% damage for each strain you have a mutation from. |

## Why
Baseline has no lean: its offers come from the unweighted pool (`baseline.md`). Adaptive Cortex rewards that breadth instead of pushing it toward one strain, so Baseline stays the reference with one small identity hook.

## Rules
- `stat/damage` +0.03 `increased` **per** distinct strain with ≥ 1 held mutation (this one counts: Neural is always ≥ 1). Slice max 4 strains → +12% per copy.
- Re-evaluated whenever the mutation set changes (pick, implant replace).
- Stacks per copy (2 copies at 4 strains = +24%).

| Value | Range → balance |
|---|---|
| Per strain | +2–4% |

**New:** modifier `perCount` with count source `count/strains-held` (count-source plug-in registry; also used by Minimalist Kit and level-scaled mutation damage).

## Interactions
| With | How | Guard |
|---|---|---|
| Strain sets | breadth vs depth: a 4-strain spread gets +12%, but fewer 3-sets | the trade is the build choice |
| Implant replace | can drop a strain count to 0 → bonus drops | confirm lists it |
| Future strains (8 at launch) | scales to +24% per copy at 8 strains | TBD: cap at 6 strains (balance) |

## Worst combo
4 copies at 4 strains = +48% damage. Each copy costs a mutation pick (~10 per run) and gives no other effect; compare to Adrenal Serum (+15% rate). Balance confirms it's a fair, not a dominant, pick.

## Co-op
Per player. Several Baselines each get their own.

## Review notes
