# Item: Recipe Scanner

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
Fusion fees −40%. Shows the exact fusion partner of every weapon you own.

## Rules (precise)
- `stat/fusion-fee` −0.40 (additive with special-shop discounts; final fee = base × max(0.25, 1 + Σ), `economy-m2.md` §4).
- **Reveal:** for weapons you own, recipe hints show the exact partner and result **for this run** (presentation; your panel only).
- **Discovery** (profile meta, Issue 13) still happens only when you fuse. The scanner never writes to the profile.

| Field | Value |
|---|---|
| Tags | `effect:economy` |
| Rarity / tier | item tier 2 · **unique** |
| Price range | 30–45 base |
| Stackable | no |
| Ownership in co-op | per player (reveal shows in your panel only) |

## Intent
A fusion-planning item for new players and a discount for fusion-heavy builds. Cheap enough to buy in biome 1, when the first tier-2 pairs appear.

**New:** stat `stat/fusion-fee` (percent, default 0, min −0.75).

## Interactions
| With | How | Guard |
|---|---|---|
| Special shop discount | adds to it | fee floor 25% of base |
| Recipe hints / discovery | reveal is run-only | discovery only on fuse |
| Minimalist Kit | cheaper fusions → more empty slots | Kit is unique |

## Worst combo
Scanner + special shop (−40% + −40%) → fee at the 25% floor. Fusion still needs two tier-2+ parents, so it's never free power.

## Open / TBD

## Review notes
