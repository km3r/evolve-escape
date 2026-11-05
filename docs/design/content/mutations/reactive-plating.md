# Mutation: Reactive Plating

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:myo` · `slot:torso` |
| Tags | `mutation:implant` `strain:myo` `slot:torso` `trigger:on-hurt` |
| Exclusive | — |
| Card text | Each hit you take gives +3 armor for 3 s (up to 3 times). |

## Rules
- `trigger:on-hurt` → `verb/buff` self: `stat/armor` +3 flat, **180 f**, stacks up to **3** (+9); a new stack refreshes all.
- Armor follows §5.10: `a/(a+15)`, combined DR clamp `playerDrCap` 0.65, min 1 per non-dodged hit.
- When the implant is replaced, the buff ends at once.

| Value | Range → balance |
|---|---|
| Armor per stack | +2 to +4 |
| Duration | 120–240 f |
| Max stacks | 3 |

**New:** `trigger:on-hurt` (shared with Myo 3).

## Interactions
| With | How | Guard |
|---|---|---|
| Myo 3 shockwave | more armor → bigger shockwave (`perStat` armor) | 3 stacks; shockwave cooldown 90 f |
| Bulwark | permanent +9 in a crowd | DR clamp 0.65 |
| Dodge | dodged hits don't fire `on-hurt` | — |

## Worst combo
Bulwark (6) + Myo 2 (4) + plating (9) + picks ≈ 25–30 armor → raw 63–67% before Threat DR; the clamp holds total at 65%. So plating mostly pays through Myo 3's shockwave, not DR. Accepted.

## Co-op
Per player; self-buff only.

## Review notes
