# Item: Lockbox

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
At the end of each wave, gain 10% of your unspent currency (max 15).

## Rules (precise)
- `trigger:on-wave-end` (wave-end step 5, after the pull-in split) → `verb/grant-currency` amount = **10% of your wallet**, rounded down, **max 15** per wave.
- Interest is fixed currency (not per kill), so it is **not** scaled by player count (like the "fixed currency rewards" row in `difficulty.md`).
- Your wallet only; frozen wallets ("continue without Pn") earn nothing.

| Field | Value |
|---|---|
| Tags | `effect:economy` `trigger:on-wave-end` |
| Rarity / tier | item tier 2 · **unique** |
| Price range | 35–50 base |
| Stackable | no |
| Ownership in co-op | per player |

## Intent
A saving vs spending choice (pillar 3): hold currency for a T3/T4 or a fusion fee and earn on it. Pays back in ~4–6 waves.

**New:** `verb/grant-currency` params `fractionOfWallet` and `max` (existing verb, new params).

## Interactions
| With | How | Guard |
|---|---|---|
| Exchange gifts | receiving a gift raises the wallet before wave end? No: trades happen in the break, interest at wave end | timing |
| Reroll / pick-reroll costs | saving competes with rerolls | — |
| Summon on-kill economy (`interactions.md` §8) | none in the slice | per-wave cap 15 |

## Worst combo
Buy it in W2 and end every wave holding ≥ 150: +15 × ~16 waves ≈ 240, about 15% of a run's income (≈ 1,600, `economy-m2.md` §1). Holding 150 early means buying nothing, so a realistic total is 80–140 (5–9%). Capped flat per wave; no snowball.

## Open / TBD
- TBD (balance): 8–12%, cap 10–20.

## Review notes
