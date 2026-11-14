# Balance report: M4 balance pass (difficulties, research economy, Triage and Sightline)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-11-14

Date: 2026-11-14 · Analyst: balance-analyst · Data source: real sim via `evolve-runner economy` (run/biome-1, 1P, god off, Baseline unless noted) and the pack harness. Content fingerprint before `E949BE83D36B1C60`, after `D487FB7741A32B4D`. Seeds: sweeps 1–50 (direction runs 1–20); boss scenarios 1–30/1–50; pack tests 1–10; Monte Carlo seed 20261114. Fully deterministic. Scripts: `docs/balance/tools/m4-sweeps/`.

## Summary
1. **No mode is in its band, and Normal can't be fitted from `difficulties.json`.** Normal · `human-normal` (v0; v1 isn't frozen) passes **0/50** against a 55–75% band. Most runs die in W2 Purge (median W2 HP lost 109%), and every run that reaches the Warden dies there. Even `skilled` on Normal passes only 20% (band ≥ 90%). Normal is all-neutral by design, so per the spec I fitted **Easy and Hard as ratios to Normal**.
2. **Hard was fitted. Easy was held.** Hard: budget 1.3 → **1.2**, enemy HP 1.1 → **1.0**, boss HP 1.3 → **1.5**. This puts `skilled` on Hard at 0.86× Normal · `human-normal`'s progress (target ≈ 0.85, from the band midpoints 55/65) and lifts Hard's W1 income from 17 to 22. The Easy ratio fit would set budget 0.85 and damage 1.0, which drops `human-normal` on Easy from 32% to 4% pass. That breaks the ordering check, so I didn't apply it (F3).
3. **Triage's 2P wipe is a harness artefact, not the kit.** `run` uses the `perfect` bot, which stands in the crowd and dodges only beams. Under it, Baseline also wipes in W1 at 2P (8/10 seeds), and every auto starter wipes. With the anchor profile, Triage is **at or above Baseline** at 1P and 2P. The −9% isn't the cause. **No kit change.** Research pacing is on target in minutes. Spotter Lens crit multiplier 0.35 → **0.5** (top of its range).

## Assumptions
- **Bots.** `novice` / `human-normal` v0 / `skilled` as in `BotProfile.cs` (`human-normal` v1 isn't frozen). They pick in the shop with `BotBreak`. Every unlock is available, because `economy` has no `--unlocks` (runner feature R2).
- **Pass** = boss killed and run not lost (`Won` with slot 7 `Cleared`). A withdraw counts as "survived".
- **Ratio target (spec: "fit as ratios to Normal").** Normal · `human-normal` passes 0%, so pass-rate offsets saturate. I used **mean slots ended per run** as the continuous measure:
  - Easy · `novice` ≈ 1.0–1.3× Normal · `human-normal`; Hard · `skilled` ≈ 0.85× (from the band midpoints 75 / 65 / 55).
  - W1 and W2 HP lost should be within ±10 points of Normal · `human-normal`'s.
  - Boss times are compared with the absolute targets wherever the anchor kills bosses at all.
- **Time model.** Fight time is measured, plus a prep break of 30 s, plain breaks of 30 s, choice breaks of 38 s and 3 s beats (`difficulty.md` timing). Results, menu and select take **60 s** per run (assumption; QA G03).
- **Research.** `meta.json` formula, applied to the CSV slot results with the ‰ multiplier rounded half up and a flat floor (same as `ProfileRules.Research`).

## Method
1. **Baseline matrix.** 3 modes × 3 profiles, 50 seeds each.
2. **Fit.** `budgetMultiplier` was tuned first at 20 seeds: Easy 0.6–0.85, Hard 1.15–1.4, plus range-edge variants. Boss and objective HP followed, with boss times from the `playtest/warden-unit` and `playtest/lockdown-ai` scenario lines run through `economy --console`.
3. **Confirmation.** Candidates were confirmed at 50 seeds, then the final matrix was re-run from the edited data. Normal and Easy match the baseline bit for bit.
4. **Triage.** Six characters × 1P/2P at 50 seeds (anchor profile), plus isolating variants:
   - Triage with no −9%;
   - Triage with the SMG;
   - Baseline with Spore Pod;
   - Triage with no aura.
   The main session's `run` harness was also checked at 2P with 10 seeds per character.
5. **Spotter Lens.** Pack harness on Sightline + Railgun (L0 T1) and + Railgun + SMG (L10 T2). Crowd: K = 12, light mix. Single target: K = 1, Brute. Three skill levels.

## Findings (most severe first)
| # | Severity | Finding | Evidence | Number or design problem? |
|---|---|---|---|---|
| F1 | **Blocker for the bands** | Normal · `human-normal` passes **0%** (band 55–75%). 56% of runs die in W2 Purge (spike check: max 2× the average share = 29%), and 15/15 runs that reach the Warden die there. `skilled` on Normal passes 20% (band ≥ 90%). `novice` on Normal passes 0% (band 15–45%) | Table A | **Not fixable in `difficulties.json`** (Normal is neutral by spec). It's the anchor bot (v0 not calibrated: bots died more than the playtester, 2026-11-13 report) and/or Normal content (C1 second pass). Routed |
| F2 | High | Hard was harder relative to Normal than the bands allow. `skilled` on Hard made 0.64× Normal · `human-normal`'s progress and 18% died in W1. W1 HP lost was 106%, income 17 (Normal 28) and level 0.1 after W1. That is a W1 economy death spiral, against Q-113's "same income per wave" | Table B | Number: **fitted** (budget 1.2, enemy HP 1.0, boss HP 1.5) |
| F3 | High | **The Easy ratio fit conflicts with the ordering check.** `novice` on Easy makes 2.1× Normal · `human-normal`'s progress and loses 36 / 59 points less HP in W1 / W2, so the ratio fit says make Easy harder: budget **0.85** and damage **1.0**, both at range edges (2.40 slots, ratio 1.41). But that drops `human-normal` on Easy from 32% to **4%** pass, against "Easy ≥ Normal + 10" | Table C | Number, but the two checks disagree only because Normal sits at 0%. **Held**; user call (rec. 2) |
| F4 | Medium | **Boss-time bands can't be met in range on Hard.** `skilled` kills the Warden in a median 45.5 s (target 60–80) and the Lockdown AI in 69 s (target 106–144), even at `bossHpMultiplier` 1.5, the range maximum. Bots who survive kill fast, and most die (Warden HP lost 150%+) | Table B | Number at the range edge; the boss HP ranges are being re-based (level-boss-designer) |
| F5 | Medium | **Research ordering ("no farming Easy") fails for both anchors.** Normal · `human-normal` earns 13.1 per run against 31.2 on Easy. Hard · `skilled` earns 17.4 against 30.5 on Normal. At the bands' own pass rates it holds (Easy ≈ 41, Normal ≈ 51, Hard ≈ 66 per run). Easy's `researchMultiplier` at 0.6 wouldn't fix it per run | Table E | A consequence of F1. **No change** |
| F6 | Medium | **Triage's 2P W1 wipe** (main session, `run`, 3 seeds) is the `perfect` bot. With it, auto starters wipe in W1 at 2P (Baseline 8/10, Cryo Failure 8/10, Bulwark 5/10, Triage 10/10) and aimed starters win (Sightline 9/10, Overclocked 6/10). Spore Pod is the worst in-crowd weapon: Baseline with Spore Pod wipes 10/10 at 29 s with half the SMG's kills. With the **anchor profile**, Triage ≥ Baseline at 1P and 2P | Table D | Tooling: `run` needs `--profile` (R1). No data change |
| F7 | Medium | **Overclocked is the weakest starter for a human.** Its Flare-only start with 35% hand-aim gives a **52%** W1 wipe at 2P (Baseline 16%), 100% W1 HP lost at 1P, and level ≥ 1 after W1 in only 48% of runs | Table D | Design (aimed-only starter): systems-designer / combat-designer |
| F8 | Low | **Spotter Lens is still just under the implant bar.** At `human-normal` it adds +15% (crowd) / +17% (single target) on the starting Railgun and +10–13% mid-run (bar +17–41%; Focus +1–5%). At 0.5 it reaches +18% / +18% (mid-run +15% / +10%) | Table F | Number: **applied** (top of range). The hand-aim gate is the limit; next lever (b) is design |
| F9 | Low | **Q-113 isn't flat in practice.** W1 income is Easy 38 / Normal 28 / Hard 22, because the anchors kill different shares of the budget | Tables A–B | Watch (difficulty-designer) |
| F10 | Low | **Bulwark's anchor numbers are a bot artefact.** The kiting bot never reaches melee range: W1 income 7 and level ≥ 1 in 10% of runs (same as the 2026-11-13 brawler note) | Table D | Tooling (bot), not data |

## Changes made (data; validate 0 errors; golden hash unchanged, so no `golden --update`)
| File | Field | Before → after | Range | Why |
|---|---|---|---|---|
| `registries/difficulties.json` (Hard) | `budgetMultiplier` | 1.3 → **1.2** | 1.15–1.4 | ratio 0.64 → 0.86 of Normal's progress; W1 income 17 → 22 |
| | `enemyHpMultiplier` | 1.1 → **1.0** | 1.0–1.2 | "count first, sponge second": one starting weapon against ×1.2 count × 1.1 HP starved W1 |
| | `bossHpMultiplier` | 1.3 → **1.5** | 1.15–1.5 | `skilled` kills bosses 35–45% under target; +13% Warden kill time measured |
| | `xpPerKillMultiplier`, `currencyPerKillMultiplier` | 0.77 → **0.83** | = 1/budget (Q-113) | follows the budget |
| `mutations/spotter-lens.json` | `modifiers[1].value` (crit multiplier) · `description` | 0.35 → **0.5** · "+35%" → "+50% crit damage" | 0.25–0.5 | F8; raise the weak option |

**Tests updated** (they pin tuned Hard numbers; `sim/Evolve.Core.Tests/DifficultyTests.cs`):
- `Easy_And_Hard_ResolveTheSpecValues`: Hard 2P budget 2.08 → 1.92; `BudgetCount(2)` = 3 → `BudgetCount(5)` = 6; enemy HP 1.1 → 1.0; 4P boss HP 4.29 → 4.95; currency 0.77 → 0.83.
- `BossHp_ScalesWithTheDifficulty_OnTopOfThePlayerCount`: Hard 1.3 → 1.5.
- `SpawnedEnemies_GetTheEnemyHpMultiplier`: now uses an add-on mode with ×1.1, so the test still checks something with Hard at 1.0.

785/785 tests pass.

**Not changed:** Normal (neutral by spec); Easy (F3); `meta.json` and unlock costs (Table E: on target in minutes); Triage (F6).

## Recommended changes (open)
| Target | Current | Proposed range | Reason | Metric that confirms it |
|---|---|---|---|---|
| 1. Normal (content + anchor) | 0% pass | band 55–75% | F1. Order: (a) the M4 playtest (Issue 11) logs per-wave HP lost and deaths; (b) freeze `human-normal` v1 against them; (c) difficulty-designer runs a C1 second pass if v1 still misses (W2 Purge and boss survival first; H1 enemy damage is the listed lever); (d) re-run this pass | Normal · v1 pass 55–75%; no slot > 2× the average death share |
| 2. Easy `budgetMultiplier` · `enemyDamageMultiplier` | 0.70 · 0.85 | **0.85 · 1.0** provisional, apply only after rec. 1 | F3: the ratio fit, held because it breaks the ordering check while Normal is at 0% | `novice` on Easy 65–85% **and** `human-normal` on Easy ≥ 90%, once Normal is in band |
| 3. Hard boss HP | 1.5 (range max) | range re-base | F4: boss times are short at the range edge | `skilled` boss kill medians 60–80 s / 106–144 s |
| 4. Triage kit | Spore Pod, −9% | **no change** | F6: Triage ≥ Baseline with the anchor profile (1P 1.96 vs 1.70 slots; 2P 1.82 vs 1.36). The aura is worth +0.4–0.6 slots (without it, the 2P W1 wipe goes 16% → 34%) | playtest: Triage W1 HP lost (sim 94% vs Baseline 64%) and deaths vs Baseline |
| 5. Spotter Lens | 0.5 applied | lever (b) if the pick rate is low | F8 | Lens pick rate ≥ 50% when Sightline sees it; Sightline hand-aim share ≥ 50% |
| 6. Research formula and costs | unchanged | — | Table E: in minutes, every trajectory meets the targets | Lab: `runHistory` from the playtest; first five runs average 20–30 |

**Triage options for the user, only if the playtest shows Triage weak in W1** (the sim doesn't):
- (a) damage −9% → **−8%**: in range, small.
- (b) Spore Pod range 7.5 → ~9 (combat-designer): fixes the in-crowd weakness.
- (c) a second starting weapon: a design change. Not recommended: no other character starts with two, and the sim doesn't need it.

## Routed to designers
- **difficulty-designer:**
  - F1, rec. 1: Normal second pass after the v1 freeze.
  - F3: confirm the "slots ended" ratio reading.
  - F9: Q-113 income spread.
  - Easy · `novice` hits the hard limit in 4 of 17 Lockdowns and 4 of 20 Holds (band ≤ 2%).
- **level-boss-designer:**
  - F4: re-base the boss HP ranges.
  - Every profile dies at the Warden: 66–90% of scenario attempts, HP lost 150–200%.
- **systems-designer:**
  - F7 (Overclocked's start).
  - The Spotter Lens spec card text should read "+50% crit damage".
  - Steady Hand / Cold Storage success rates are not measured here.
  - QA G03: the floor-farm guard holds (floor farming 3.2/min vs an Easy clear at 3.9/min at a 60 s menu; 3.85 vs 4.07 at a 30 s menu).
- **combat-designer:** Spore Pod is the weakest in-crowd starter (F6), and Overclocked's Flare-only start (F7).
- **tech-architect / main session (runner features, no code changed here):**
  - R1: `run --profile`, and default `run`/`economy` to the difficulty's `anchorBotProfile` (the field is unused today).
  - R2: `economy --unlocks fresh`.
  - R3: economy CSV columns for alive at 40 s, threat killed vs spawned, and research per run (from `ProfileRules.Research`).
  - R4: a brawler mode for melee bots (F10).
  - Bot survival: `skilled` at 20% on Normal suggests the bots' movement, not only their aim.

## Raw tables
**A. Normal · `human-normal` and the cross-checks (50 seeds; unchanged by this pass).** Each band column gives the measured median against the band.

| Combo | Pass | Lost | Slots ended | Reach W2/W3/Mini/W4/W5/Boss % | Deaths by slot |
|---|---|---|---|---|---|
| Normal · `human-normal` | 0% (55–75) | 100% (≤ 20) | 1.70 | 98/42/30/0/0/0 | W1 1 · W2 28 · W3 6 · Mini 15 |
| Normal · `novice` | 0% (15–45) | 100% | 1.28 | 90/28/10/0/0/0 | 5 · 31 · 9 · 5 |
| Normal · `skilled` | 20% (≥ 90) | 80% | 3.76 | 98/86/74/50/28/20 | 1 · 6 · 6 · 12 · 11 · 4 |
| Easy · `human-normal` | 32% (≥ 90) | 68% | 5.06 | 100/100/94/84/56/40 | — · — · 3 · 5 · 14 · 8 · 4 |
| Easy · `skilled` | 68% | 30% | 6.16 | 100/100/94/92/84/76 | |

Normal · `human-normal` per slot:

| Slot | Clear median (target) | HP lost median (band) |
|---|---|---|
| W1 | 45 (45) | 64% (15–35) |
| W2 | 48.3 s, p90 58 (50) | 109% (20–40) |
| W3 Hunt | 37.8 (50) | 61% |
| W3 Survive c1 | 45 | 47% |
| W3 Lockdown | — (4/4 died) | — |
| Warden | — (15/15 died) | — |

W1 income 28.3, level 0.9.

**Ordering checks** (pass rate Easy / Normal / Hard):

| Profile | Easy | Normal | Hard | Easy ≥ Normal + 10 | Normal ≥ Hard + 10 |
|---|---|---|---|---|---|
| `novice` | 4% | 0% | 0% | ✗ | ✗ (floor) |
| `human-normal` | 32% | 0% | 0% | ✓ | ✗ (floor) |
| `skilled` | 68% | 20% | 2% | ✓ | ✓ |

`human-normal` on Hard: 0% (≤ 25 ✓).

**B. Hard · `skilled` before → after (50 seeds).**

| Metric | Before (1.3 / 1.1 / 1.3) | After (1.2 / 1.0 / 1.5) | Reference: Normal · `human-normal` |
|---|---|---|---|
| Pass · lost | 2% · 98% (band 45–65 · ≤ 30) | 2% · 98% | 0% · 100% |
| Slots ended (ratio) | 1.08 (0.64) | **1.46 (0.86)** | 1.70 |
| Reach W2/W3/Mini % | 82/10/8 | 84/36/12 | 98/42/30 |
| Deaths W1 · W2 | 9 · 36 | 8 · 24 | 1 · 28 |
| W1 income · level | 17.3 · 0.1 | 22.3 · 0.6 | 28.3 · 0.9 |
| W1 · W2 HP lost | 106% · 83% | 100% · 89% | 64% · 109% |
| Warden scenario (kill · median s) | 25% · 40.2 | 17% · 45.5 (target 70) | 10% · 48.2 |
| Lockdown AI scenario | 22% · 82.8 | 16% · 69.2 (target 125) | 10% · 63.2 |

Other profiles on Hard after the change: `human-normal` 0% (slots 0.82 → 0.94), `novice` 0% (0.48 → 0.74).

Hard fit search (20 seeds, slots ended), all with enemy HP 1.0 and boss HP 1.5 unless noted:

| Variant | Slots ended | Note |
|---|---|---|
| Budget 1.15 | 1.86 at 50 seeds | W1 HP 70% |
| Budget 1.2 | 1.46 at 50 seeds | chosen |
| Budget 1.15, enemy HP 1.05, boss HP 1.4 | 1.65 | |
| Budget 1.4, other knobs unchanged | 0.95 | |
| All knobs at the easy edge | 2.05 | |

**C. Easy · `novice` (unchanged) and the Easy fit (held).**

| Slot | Clear median / p90 (target) | Hard-limit fails | HP lost median (band) |
|---|---|---|---|
| W1 | 45 / 45 (45) | 0 | 28% (15–35) |
| W2 | 39.8 / 44.2 (50) | 0 | 50% (20–40) |
| Hunt | 22.9 / 39 (50) | 0 | 6% |
| Lockdown | 110 / 110 (55) | 4/17 | 177% |
| Warden | 41.7 / 76 (70) | 0 (19/39 died) | 126% (30–55) |
| Hold | 74.7 / 110 (55) | 4/20 | 100% |
| Lockdown AI | 63.5 / 205 (125) | 1/9 | 89% |

Pass 4%, lost 94% (band 65–85 · ≤ 10); slots ended 3.60 (2.1× Normal · `human-normal`). W1 income 38.3.

Budget sweep (20 seeds, `novice`):

| Budget | Slots ended |
|---|---|
| 0.6 | 3.90 |
| 0.7 | 3.40 |
| 0.8 | 3.40 |
| 0.85 | 2.80 |
| 0.85 + damage 1.0 (50 seeds) | 2.40 (W1 / W2 HP 54% / 118%); `human-normal` on Easy drops to 4% |
| All knobs at the hard edge | 2.20 |

**D. Characters, Normal, `human-normal`, 50 seeds (1P / 2P).**

| Character | Slots ended | W1 wipe | W1 income median | Level ≥ 1 after W1 | W1 HP lost |
|---|---|---|---|---|---|
| Baseline | 1.70 / 1.36 | 2% / 16% | 28 / 30 | 94% / 98% | 64% / 54% |
| Triage | **1.96 / 1.82** | 6% / **16%** | 33 / 36 | 100% / 98% | 94% / 86% |
| Triage, no −9% | 1.94 / 2.34 | 8% / 16% | 34 / 36 | | 76% / 80% |
| Triage, SMG start | 2.40 / 2.02 | 0% / 14% | 25 / 30 | | 50% / 52% |
| Triage, no aura | 1.54 / 1.20 | 14% / 34% | 33 / 32 | | 102% / 96% |
| Baseline, Spore Pod start | 1.68 / 1.36 | 2% / 28% | 34 / 35 | | 78% / 88% |
| Sightline | 1.94 / 1.56 | 6% / 10% | 25 / 32 | 72% / 98% | 70% / 66% |
| Cryo Failure | 2.08 / 2.26 | 2% / 4% | 27 / 34 | 78% / 96% | 52% / 44% |
| Overclocked | 1.16 / **0.78** | 16% / **52%** | 20 / 20 | 48% / 68% | 100% / 100% |
| Bulwark (bot artefact) | 1.88 / 1.12 | 2% / 6% | 7 / 13 | 10% / 20% | 42% / 54% |

`run` harness (`perfect` bot, 2P, 10 seeds), wins / W1 wipes:

| Starter | Wins | W1 wipes | W1 wipe median |
|---|---|---|---|
| Triage | 0 | 10 | 32.8 s, 33 kills |
| Triage, no −9% | 0 | 10 | 35.1 s |
| Triage, SMG start | 1 | 7 | |
| Baseline | 0 | 8 | 37.9 s, 51 kills |
| Baseline, Spore Pod start | 0 | 10 | 29.4 s, 27 kills |
| Bulwark | 1 | 5 | |
| Cryo Failure | 1 | 8 | |
| Overclocked | 6 | 0 | |
| Sightline | 9 | 0 | |

**E. Research per run (1P bots, formula as in data; time model above).**

| Mode · bot | Mean (p10–p90) | Run min | Per min |
|---|---|---|---|
| Easy · `novice` | 19.1 (11–32) | 7.5 | 2.52 |
| Easy · `human-normal` | 31.2 (14–49) | 9.1 | 3.41 |
| Easy · `skilled` | 40.8 (24–49) | 9.7 | 4.22 |
| Normal · `novice` | 11.0 (10–19) | 3.8 | 2.90 |
| Normal · `human-normal` | 13.1 (10–19) | 4.4 | 2.94 |
| Normal · `skilled` | 30.5 (10–65) | 7.0 | 4.37 |
| Hard · `novice` · `human-normal` · `skilled` | 11.2 · 12.6 · 17.4 | 3.0 · 3.4 · 4.1 | 3.67 · 3.72 · 4.23 |

Runs to unlock: median run and (minutes), 4,000 trials.

| Player | First unlock (25) | Triage, saved for first | Three 25s, then Triage | All 265 |
|---|---|---|---|---|
| Target | run 2–3 (25–35 min) | run 4–5 (~30 min) | ≤ run 8 (~1 h) | 8–10 runs (1.25–2 h) |
| Spec trajectory (first 5 runs 20–30, then 45–65) | 2 | 4 (24) | 6 (43) | 8 (68) |
| Learner on Normal (`novice` runs 1–3, `human-normal` 4–8, `skilled` 9+) | 3 | 7 (30) | 10 (52) | 14 (76) |
| Learner on Easy (`novice` 1–5, then `human-normal`) | 2 | 5 (36) | 7 (60) | 11 (93) |
| Normal · `human-normal`, stationary | 2 | 7 (30) | 12 (55) | 21 (92) |

In minutes every trajectory is on target (the spec prices unlocks "in minutes of play"). In runs only the spec trajectory is: the bots' runs are short (they lose early). `perSlotCleared` 6 (range top) saves about one run; not applied.

**F. Spotter Lens, % DPS over no Head implant (pack harness, 10 seeds).**

| Build | Novice | `human-normal` | Perfect |
|---|---|---|---|
| Sightline Railgun L0, crowd · single (0.35) | +6 · +4 | +15 · +17 | +18 · +26 |
| same, 0.5 | +8 · +1 | **+18 · +18** | +22 · +31 |
| Railgun + SMG L10 T2, crowd · single (0.35 → 0.5) | +5 → +6 · 0 → 0 | +13 → +15 · +10 → +10 | +9 → +12 · +12 → +15 |
| Targeting Eye (L10 build), crowd · single | +21 · +18 | +20 · +16 | +1 · +9 |
| Focus Serum (L0) | +2 | +3 | +4 |

Targeting Eye adds 0 on the Railgun-only start, so the Lens is the Head pick at the start, and the Eye is a real alternative mid-run.
