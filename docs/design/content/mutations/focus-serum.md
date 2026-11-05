# Mutation: Focus Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:neural` |
| Tags | `mutation:serum` `strain:neural` |
| Exclusive | — |
| Card text | Aimed weapons gain +8% crit chance while you aim them. |

## Rules
- `stat/crit-chance` +0.08 flat, filter `mode:aimed`, `when: { aimed: true }` (aiming, grace, focus; not fallback).
- `mode:hybrid`: +4%, on its aimed part's hits (§5.3).
- Crit chance clamps at 100% (§5.1). DoT ticks and reactions never crit (§2 step 5), so this only feeds hit damage and crit-conditioned effects (Cryo-Lattice).
- Stacks per copy.

| Value | Range → balance |
|---|---|
| Crit chance | +6–10% |

## Interactions
| With | How | Guard |
|---|---|---|
| Cryo-Lattice Implant | more hand-aimed crits → more frost bursts | 20 f cooldown per weapon |
| Railgun pierce | each pierced hit rolls crit separately | crit is ×1.5 base, step 5 |
| Cones (Incinerator, Acid) | 10 pulses/s roll crit often; small hits | — |

## Worst combo
5 copies (+40%) + base 5% on a Railgun: ≈ 45% crit by hand. Railgun's big hits make crit swingy (`railgun.md`); balance checks crit-stacked lane eDPS against the 3.6× band.

## Co-op
Per player.

## Review notes
