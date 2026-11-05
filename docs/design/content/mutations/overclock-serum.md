# Mutation: Overclock Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:volt` · **trade-off** |
| Tags | `mutation:serum` `strain:volt` |
| Exclusive | — |
| Card text | +25% attack speed while above 50% HP. −15% attack speed while below. |

## Rules
- Two `stat/attack-speed` modifiers with `when` conditions on the owner's HP fraction, read live: **> 50%** → +0.25; **≤ 50%** → −0.15. Exactly one applies at any time.
- Additive attack-speed pool (summons and auras use it live, §5.6). Overclocked's heat bonus sits in the same pool.
- Stacks per copy (2 copies: +50% / −30%). Player attack speed min −80% (registry).

| Value | Range → balance |
|---|---|
| High-HP bonus | +20–25% |
| Low-HP malus | −10 to −15% |
| Threshold | 50% (fixed) |

**New:** modifier `when` condition `ownerHpAbove` (shared conditional-modifier feature).

## Interactions
| With | How | Guard |
|---|---|---|
| Overclocked (−10–15% max HP) | a lower max HP makes the threshold easier to fall under | — (that's the trade) |
| Max HP drops (implant replace) | current HP clamps → the fraction may drop under 50% | rule §5.1 |
| Wave-end partial heal 25% | usually back over 50% for the next wave | — |
| Cardio-style sustain | none in the slice | — |

## Worst combo
Bulwark + 3 copies (+75% while healthy, and Bulwark rarely drops under 50%). Comparable to 5 Adrenal Serums; balance checks the rate cap for summons/auras.

## Co-op
Per player. Revived players return at 50% HP → the malus applies until healed (readable risk).

## Review notes
