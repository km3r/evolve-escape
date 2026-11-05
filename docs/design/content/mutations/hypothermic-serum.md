# Mutation: Hypothermic Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:cryo` · **trade-off** |
| Tags | `mutation:serum` `strain:cryo` |
| Exclusive | — |
| Card text | Cryo weapons deal +15% damage. −4% move speed. |

## Rules
- `stat/damage` +0.15 `increased`, filter `element:cryo` (native or filled, §3.3 rule 3). Dual-element Evolved with Cryo (Shatter Baton, Cryoflare Beacon) get it on **every** hit: the filter reads weapon tags, not the hit's element (proposal; simpler to read).
- `stat/move-speed` −0.04 `increased` (player move clamp −50%). Dash is unaffected (G07).
- Stacks per copy, additively.

| Value | Range → balance |
|---|---|
| Cryo damage | +12–18% |
| Move speed | −3 to −5% |

## Interactions
| With | How | Guard |
|---|---|---|
| Cryo Failure fill | all filled weapons qualify | Cryo Failure's −damage sits in the same pool |
| Bulwark move malus | stacks toward the hasted-elite speed cap | Bulwark −5–8% + 2 copies = −13–18% → below 5.4 u/s; card warns when a pick drops you under the hasted-elite cap (TBD ui-ux) |

## Worst combo
3 copies on Cryo Failure (+45% Cryo damage, −12% move). Pure numbers; the move cost grows with every copy.

## Co-op
Per player; no ally effect.

## Open / TBD
- TBD: whether dual-element Evolved count fully or per hit (proposal: fully, as above).

## Review notes
