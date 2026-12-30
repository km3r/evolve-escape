# M2 economy and curves (proposal)

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

Prices, rerolls, fees, sell value, the XP curve and the stat-pick pool for M2. Everything is a **range + intent** for `balance-analyst`; data holds the values (rule 6). Wave index `w` = 1–18 over the run (M2's test run uses the first few). Spawn budget multipliers: `difficulty.md` (biome ×1.8, slot ×1.12).

## 1. Income model (assumptions to tune against)
| Item | Proposal | Range | Why |
|---|---|---|---|
| Currency per kill | `threatCost × 0.5` (1P), × co-op factor (`difficulty.md`: 1.0 / 1.43 / 1.72 / 1.91) | 0.4–0.6 per threat | income follows the spawn budget |
| Income per player | W1 ≈ 30 · W6 ≈ 53 · W12 ≈ 95 · W18 ≈ 170 | ±20% | W1 buys ~1 weapon + a reroll; late waves fund T3/T4 or a fusion |
| Run total | ≈ 1,600 per player (incl. ~10% from branches and bosses) | 1,300–2,000 | the scale every price below is set against |

## 2. Prices
`price(base, w) = round(base × (1 + 0.07 × (w − 1)))` → ×1.0 at W1, ×1.42 at W7, ×2.19 at W18. Inflation range 0.05–0.09 per wave.

| Thing | Base price | Range | Note |
|---|---|---|---|
| Weapon T1 | 20 | 18–25 | |
| Weapon T2 | 44 | 40–50 | ≈ 2.2× T1: buying a T2 costs a bit more than combining two T1 (combine costs a slot-turn instead) |
| Weapon T3 | 90 | 80–100 | ≈ 2× T2 |
| Weapon T4 | 185 | 160–200 | ≈ 2× T3 |
| Item tier 1 (plain stat) | 14–26 per item spec | | |
| Item tier 2 (rule) | 30–55 | | Minimalist Kit, Recipe Scanner, Lockbox |
| Item tier 3 (rule) | 55–75 | | Ricochet Rounds |

**Shop stock:** 4 offers per player per break, ≈ 1 in 3 an item (Q-016 "moderate"). Unique items already owned are never rolled. Weapons the character can't hold: not rolled (Issue 15 proposal: absent beats greyed-out for a 4-card shop).

**Tier odds by wave** (before Luck):
| Waves | T1 | T2 | T3 | T4 |
|---|---|---|---|---|
| 1–3 | 100% | — | — | — |
| 4–6 | 70% | 30% | — | — |
| 7–12 | 40% | 45% | 15% | — |
| 13–18 | 15% | 40% | 35% | 10% |

**Luck** (built 2026-12-23, BUG-0015): each point moves 3% of weapon cards from the lowest tier the wave rolls to the higher ones, split by their own odds. It never adds a tier the wave can't roll, so waves 1–3 stay T1. Rarity 2 and 3 items get 5% and 10% likelier per point. Numbers: `shop.json` `luck`.

## 3. Sell, combine, lock
| Action | Rule | Range |
|---|---|---|
| **Sell** a weapon | **40%** of its current price at its tier (inflation included) | 30–50% |
| Sell an item | not possible: items are permanent (Issue 9) | — |
| **Combine** (two copies, same tier < 4) | free; result one tier higher (Issue 10) | — |
| **Lock** an offer | free; survives rerolls and the next break; **keeps the price it had when locked** (same rule as The Gambler) | — |

## 4. Fusion
| Rule | Proposal | Range |
|---|---|---|
| Fee | `price(40, w)`: about one T2 weapon | base 30–50 |
| Special shop | −40% (`stat/fusion-fee` pool) | −30 to −50% |
| Recipe Scanner | −40% | −30 to −50% |
| Floor | fee ≥ 25% of the undiscounted fee | — |
| High-tier refund | per parent above T2: **50%** of (its sell value − a T2's sell value) (`progression.md` §4 proposal) | 40–60% |
| Evolved power | per-wave eDPS ≈ **1.3–1.5× the stronger parent at T4**, in one slot; independent of parent tier | — |

## 5. Rerolls
| Reroll | Cost of the k-th reroll in one break (k = 0, 1, 2 …) | Range |
|---|---|---|
| **Shop** | `R(w) × (1 + 0.5k)`, `R(w) = 3 + 0.5 × (w − 1)` → W1: 3, 5, 6, 8 · W18: 12, 17, 23 | R₀ 2–4; +0.4–0.6/wave; step +40–60% |
| **Stat pick** | `0.5 × R(w) × (1 + 0.5k)`, min 1 | ×0.4–0.6 |
| **Mutation pick** | `1.5 × R(w) × (1 + 0.5k)` | ×1.25–2 |

- Counters reset every break; shop, stat-pick and mutation-pick counters are **separate**, so rerolling a pick never makes the shop dearer (and vice versa).
- **Free reroll token** (shared reroll pickup, `coop.md`): one per player per pickup, usable on any reroll, **doesn't advance** the counter. Hold max 3.

## 6. Mutation offers
| Rule | Proposal |
|---|---|
| Cards | 3 per mutation level: **2 serums + 1 implant** (if a pool runs dry, fill from the other kind) |
| Lean | strains in the character's lean ×2 (Bulwark: Myo · Cryo Failure: Cryo · Overclocked: Volt, Neural · Baseline: none) |
| Exclusives | own exclusive ×1.5; other characters' exclusives never roll |
| Rare | `effect:bridge` (Targeting Eye) ×0.35 |
| **Dead-offer filter** | a mutation whose every effect would change nothing for this player isn't rolled (e.g. Coolant/Galvanic Serum for Cryo Failure, whose rank-1 fill already covers every element-less weapon) |
| Duplicates | no duplicate cards in one roll; serums can be offered again later (they stack) |
| Full slot | implants for a full slot can roll; the card shows "replaces X" and picking opens the confirm (§3.4) |
| Sets | no extra weight toward held strains (proposal); target ≈ 2–3 set bonuses per run (`progression.md` §3.2), balance checks the completion rate |

## 7. XP curve
- **XP per kill** = `threatCost` × `1 / playerMult(n)` (`difficulty.md` co-op row). Every player gets it.
- **XP to next level:** `xpToNext(L) = k × (L + 4)`, with **k ≈ 0.18 × B0** (B0 = the W1 spawn budget at 1P). Linear growth fits a budget that grows ~5.7× over the run: about L2 after W1, **L7 after biome 1, L13–14 after biome 2, L20 after the final boss**.
- Ranges: offset 3–5, k 0.15–0.22 × B0. Check: run-end level 20 ± 1 at every player count (`difficulty.md`).
- Several levels in one wave queue in order (stat, mutation, stat …).

## 8. Stat-pick pool (odd levels)
3 cards from this pool, one stat per card, no duplicate stats in a roll. Tier odds by level: **L1–6** I 80 / II 20 / III 0 · **L7–13** 50 / 40 / 10 · **L14+** 25 / 50 / 25 (each point of Luck moves 4% of cards from the lowest tier to the higher ones; `stat-picks.json` `luckPerPoint`).

| Stat | I | II | III | Lean ×2 for |
|---|---|---|---|---|
| Max HP | +5 | +8 | +12 | Bulwark |
| HP regen (per s) | +0.2 | +0.35 | +0.5 | |
| Lifesteal | +1% | +2% | +3% | |
| Armor | +1 | +2 | +3 | Bulwark |
| Dodge | +3% | +5% | +8% | |
| Damage | +5% | +8% | +12% | |
| Firearm / Melee / Bio / Tech damage (4 cards) | +8% | +12% | +18% | |
| Attack speed | +5% | +8% | +12% | Overclocked |
| Crit chance | +3% | +5% | +8% | |
| Range | +8% | +12% | +18% | |
| Move speed | +3% | +5% | +8% | |
| Dash cooldown reduction | +5% | +8% | +12% | |
| Freeze duration | +8% | +12% | +18% | Cryo Failure |
| Luck | +5 | +10 | +15 | |
| Pickup range | +15% | +25% | +40% | |
| Support power | +8% | +12% | +18% | |
| Threat | +15% | +25% | +40% (over base) | Bulwark |

Team stats (Support power, Threat) stay in solo: both have solo values (`characters.md`).

## 9. Break speed (4 players at once)
- One panel per player; one pick card set at a time (oldest queued level first), shop beside it; fuse and combine are shop actions on owned weapons.
- Target: a 4P break in ~30–45 s (Q-050). Levers if slow: pending picks carry over, the 2P+ nudge, the optional hard cap (`core-loop.md`).

## 10. Co-op
| Thing | Rule |
|---|---|
| Wallets, rerolls, counters, locks, shop stock | per player |
| Prices and fees | the same for everyone; no player-count scaling (income is already flat per player) |
| Free reroll tokens | per player (each gets one per shared pickup) |
| Out at wave end | buys normally in the break (out players return at wave end) |
| "Continue without Pn" | wallet frozen; no Lockbox interest |

## Open / TBD (balance-analyst)
- All values above; especially the T2 price ratio (2.0 vs 2.2× T1), the mutation-pick reroll multiplier, and whether XP per kill should be `threatCost` or a separate `xp` field per enemy.
- Shop offer count 4 vs 5 at 1P.

## Review notes
- **2026-12-23 (user: "slightly more likely to reach fusions"; main session):** `steer/fuses-now` **2** (range 1.5–3): a card that would fuse with a held weapon right now (both tier 2+) is twice as likely. No price changed. Players who fuse in Biome 1: 4P 24% → 30%, solo skilled 13% → 16%. Report: `docs/balance/2026-12-23-fusion-odds.md`.
- **2026-12-23 (user, Q-185; main session):** the shop sells 42 items (was 10), and leans toward cards that share a combo theme with what the player owns (`shop.json` `nudge`, 0.8 per piece, range 0.4–1.5). Item cards rise from 30–39% to 36–46% of shop cards. Report: `docs/balance/2026-12-23-items-shipped.md`.
- **2026-12-22 (user, Q-183; main session):** no paid tier-ups. Instead, "a system to steer probabilities without fully just stopping. Weapons that don't fit should be less likely to show up." Built as `shop.json` `steer.rules`: a plug-in condition and a weight that multiplies the card's chance (0.01–10, never 0).
  - `steer/no-room` **0.18** (range 0.1–0.5; 0.25 with 13–18 weapons, 0.2 at 21; 24 since 2026-12-29): slots full, and the card doesn't combine, feed or fuse at its tier. `steer/helps-nothing` **0.4** (0.2–0.7): an item that only helps weapons you don't hold.
  - Tiers are steered too, so a copy at the tier you hold beats one you can't use. The new-family card (`explore`) and the item share follow the same weights. With a free slot, weapon odds don't change.
  - 1P bots, W4–W6, off → on: cards with no place 1.9–2.6 → 0.8–1.4 per shop, usable cards 1.3–2.1 → 2.5–3.4, shops with at most one useful, affordable card 44–64% → 8–22% (50 seeds, two buying styles). Weight 0.12 gives 0–14%, 0.5 gives 20–36%.
  - Biome 1 wins, `skilled` bots, 60 seeds: 1P 19 → 17, 4P 52 → 56, within noise.
  - For balance-analyst: money left after W6 stays high for the damage-first buyer (157 → 147), so late money still lacks a use. `ShopOddsModel` (the runner's `odds`) doesn't model steering yet.
- **2026-11-16 (user, Q-140 (a); build-legibility session):** shop offers lean toward on-build weapons as the pool grows: `shop.json` `affinity` (copies and recipe partners of held weapons weighted to ~33% of weapon draws, ×1–×4; plug-ins `affinity/held-copy`, `affinity/recipe-partner` in `OfferAffinity`), `explore` (1 card per break from a family the player holds none of), `pity` (3 break-start shops with nothing on-build → the next has one; a Special shop resets it); `progression.json` `mutationOffers.ownedStrainMultiplier` 2 and `pityOffers` 3. **This reverses §6 "no extra weight toward held strains"**; the body is left for the owner to update. Model: `docs/balance/2026-11-16-shop-odds.md`; check: `economy` prints a "Shops (Q-140)" line per player count.
- **2026-11-05 (user, on approval):** keep this economy as the starting point, and build an **economy simulator** for balancing it, as part of an expanded balance simulator: drop rate (currency and XP per kill, pickups) vs growth rate (prices, inflation, reroll curves, XP curve), run over whole simulated runs once all the M2 pieces are in, with tooling that analyzes the data (income per wave, levels per wave, what a player can afford and when). Tracked as M2 Issue 18 (`docs/plan/issues/m2-build-craft.md`); balance-analyst owns the analysis.
- **2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`):** G06: a shop reroll with all 4 cards locked charges the price and changes nothing. Proposal: reject with "all cards locked", no charge. Also G02 (twin buy with a full loadout, in `progression.md` notes) changes what a full loadout can buy.
- **2026-11-13 (user, M3 playtest; main session):** `levelXpBase` 86 → **60** in `registries/progression.json` (step stays 22). At 86 a solo player ended W1 at level 0 (bots: 10/10 seeds; W1 1P XP is 70–86), so the first shop had no pick; the user wants every run to reach level 1 in W1. Effect (bots, 10 seeds): 1P ends biome 1 at L7.9 (was 7.4), 4P at L6.2. The `k ≈ 0.18 × B0` formula above no longer matches the first level; balance-analyst to reconcile. See `docs/playtests/2026-11-13-m3-raw.md`.
- **2026-11-13 systems-designer (Q-109, Q-110, Q-108; Proposed, waiting for user review):** §4's "Evolved power" and "High-tier refund" rows are superseded by `progression.md` §4.1 (Evolved levels E1–E3 by feed points; the 1.3–1.5× T4 target becomes the E3 target; no refund). Fusing from a shop card: §4.2. §5 gains a starting free reroll token (`progression.md` §2.1). Heal pickups (`coop.md`) are a new drop next to currency. This approved body is left as it was until the user approves the new sections.
