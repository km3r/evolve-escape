# Mutation: Stim Injectors

Status: Proposed · Owner: systems-designer · Last updated: 2026-11-14

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:myo` · `slot:arms` |
| Tags | `mutation:implant` `strain:myo` `slot:arms` `effect:support` `effect:proximity` |
| Exclusive | **Triage only** (`exclusiveTo: character/triage`); available when Triage is unlocked |
| Card text | You attack 20% faster. Allies within 6 m attack 10% faster. |

## Why
Triage's mist keeps allies alive; this makes standing near Triage pay off for damage players too, and gives the solo player a real self value.

## Rules
- **Aura** (existing mutation `aura` block, like Taunt Gland): `stat/attack-speed`, radius **6 u**, allies **+10%** × (1 + Support power), max **+25%**; self **+20%** (fixed).
- Joins each player's additive attack-speed pool (§2 step 3 rule for rates, §5.1). Strongest same-stat aura applies per player.
- Stops at once when the holder is out or downed. Replaced implant: gone at once.

| Value | Range → balance |
|---|---|
| Self | +15–25% (implant band: ≈ 2× Adrenal Serum's value, `progression.md` §3.1a) |
| Ally | +8–15% |
| Max (with Support power) | +20–30% |
| Radius | 5–7 u |

## Interactions
| With | How | Guard |
|---|---|---|
| Overclocked ally | more rate → more heat per second → earlier vents | vent, 300 f lockout (self-limiting) |
| Adrenal / Overclock Serum, attack-speed picks | additive pool | stat max (registry) |
| Summons, auras, deployables of allies | use the owner's live attack speed (§5.6) | summon cap 6 |
| Second Triage | strongest applies | aura no-stack |

## Worst combo
4 players stacked on Triage, Overclocked with Adrenal ×3: max +25% for allies on top of serums. Bounded by the aura `max`, the vent, and proximity (all in one spot).

## Co-op
| Players | Notes |
|---|---|
| 1 | +20% attack speed (self) |
| 2–4 | Allies within 6 u +10% (up to +25% with Support power) |

## Review notes
