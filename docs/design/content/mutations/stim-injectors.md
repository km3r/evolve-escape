# Mutation: Stim Injectors

Status: Approved (user, 2026-11-14) · Owner: systems-designer · Last updated: 2026-11-14

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:myo` · `slot:arms` |
| Tags | `mutation:implant` `strain:myo` `slot:arms` `effect:support` `effect:proximity` |
| Exclusive | **Triage only** (`exclusiveTo: character/triage`); available when Triage is unlocked |
| Card text | You attack 25% faster. Allies within 6 m attack 10% faster. |

## Why
Triage's mist keeps allies alive; this makes standing near Triage pay off for damage players too, and gives the solo player a real self value.

## Rules
- **Aura** (existing mutation `aura` block, like Taunt Gland): `stat/attack-speed`, radius **6 u**, allies **+10%** × (1 + Support power), max **+25%**; self **+25%** (fixed; *selfScaleShare* 0).
- Joins each player's additive attack-speed pool (§2 step 3 rule for rates, §5.1).
- **Stacking (G15):** per player, the largest candidate for `stat/attack-speed`: the holder's own self value and each other holder's ally value in range; never a sum. So the holder keeps +25% even next to another Triage.
- Stops at once when the holder is out or downed. Replaced implant: gone at once.
- Watch: on the Spore Pod starter, attack speed past ~+16% is wasted by its cloud cap (F10, combat-designer); balance checks the self value in the pack harness after the fix.

| Value | Range → balance |
|---|---|
| Self | +25% (top of +15–25%; implant band ≈ 1.75–2.5× Adrenal Serum, `progression.md` §3.1a) |
| Ally | +8–15% |
| Max (with Support power) | +20–30% |
| Radius | 5–7 u |

## Interactions
| With | How | Guard |
|---|---|---|
| Overclocked ally | more rate → more heat per second → earlier vents | vent, 300 f lockout (self-limiting) |
| Adrenal / Overclock Serum, attack-speed picks | additive pool | stat max (registry) |
| Summons, auras, deployables of allies | use the owner's live attack speed (§5.6) | summon cap 6 |
| Second Triage | largest candidate per player (own self included), never a sum | aura no-stack |

## Worst combo
4 players stacked on Triage, Overclocked with Adrenal ×3: max +25% for allies on top of serums. Bounded by the aura `max`, the vent, and proximity (all in one spot).

## Co-op
| Players | Notes |
|---|---|
| 1 | +25% attack speed (self) |
| 2–4 | Allies within 6 u +10% (up to +25% with Support power) |

## Review notes

**Revision 2026-11-14 (balance + QA notes), systems-designer:** self +20% → +25% (balance); **G15 answered**: the holder's self is one of the candidates, largest wins, never a sum. "m" on cards = "u" in specs: glossary note requested from game-director.

### 2026-11-14 balance-analyst (`/new-content` step 4, desk check)
- **Solo is below the implant bar.** Self +20% rate ≈ 1.4× Adrenal (+14% DPS measured); §3.1a wants 1.75–2.5×. On Spore Pod it caps sooner: clouds alive = rate × 3.7 s, `cloudCap` 3, so attack speed past **+16%** adds nothing (likely related to F10). Suggest self **+25%** (top of range); check Spore Pod in the pack harness.
- **Co-op is in band.** Ally +10% × 1.3–1.5 = +13–15%. Team value ≈ (20 + 45 × in-range share)% of one player's DPS ≈ +38–42% at 40–50% range share. Max +25% fine. Overclocked: bounded by vent and lockout.
- Same stacking rule as Triage T3: a player gets max(own self, strongest received), never the sum (2 Triages would give +35%).
Confirm: pick rate when offered 50–85%; 4P team DPS with a Triage holding it vs without.

### 2026-11-14 qa-lead (new-content QA check; cases TP-m4-55 to 89 in `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G15** Self +20% competes in the same per-stat max as another Triage's ally value (up to +25%) as built; the "Second Triage: strongest applies" row should say the holder's self is one of the candidates.
- Card text says "6 m"; data and specs say 6 u (Taunt Gland has the same wording). Fine if m = u; say so once in the glossary.
- Testable as written: ally +10% × (1 + SP) ≤ +25%, Overclocked vent, summons use the owner's live rate (owner's position), replace removes it at once. Cases 59, 62, 66–68, R19.
