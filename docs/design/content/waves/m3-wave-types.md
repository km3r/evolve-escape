# M3 wave types: goals, budgets, limits, co-op scaling

Status: Approved (user, 2026-11-07) · Owner: difficulty-designer · Last updated: 2026-11-07

M3 Issue 1. Parameters for **Survive, Purge, Hunt, Hold, Lockdown, Escape**, the soft and hard limits, the quick-clear bonus, 1–4P rules and the Biome 1 pacing. Intent and ranges only; values go in `waves/*.json`, `registries/wave-types.json` and `registries/progression.json` (rule 6). Layout rules (zones, vents, the exit pad) belong to `levels-and-bosses.md`; which type goes in which slot belongs to `content/biomes/containment.md` (level-boss-designer); §7 follows it.

**Shared terms.** `N` = the run's player count (numbers). `A` = active players, i.e. not out (mechanic requirements, Q-060). `slotMult` = 1.00 / 1.12 / 1.25 / 1.40 / 1.57 / 1.76 for W1 / W2 / W3 / mini-boss / W4 / W5 (`difficulty.md`). `playerMult(N)` = 1.0 / 1.6 / 2.1 / 2.6. **Survive rate** `r(slot) = 120 × slotMult / 40` threat/s (W1 1P = 3.0/s) is the reference that every other type is given relative to.

## 1. Spawn model for untimed types
Survive spends a fixed budget over its timer (the existing curve). The untimed types can't know their length, so they spend at a **rate**:
- **Ramp, then plateau:** the rate rises linearly from 30% to 100% of `plateau = typeMult × r(slot) × playerMult(N)` over the first **15 s** (range 10–20), then holds until the objective ends.
- Past the soft limit the plateau ramps (§3). All G23 spawn rules still apply (pause at the alive cap, no banking, per-type caps, 8 u minimum distance, 30 f in-frame marker), except **vent spawns use a 4 u rule** (the vent itself is the telegraph; digest C9).
- The elite chance and elite ×3 threat cost are unchanged for every type, except where a wave sets `eliteChanceMult` (Lockdown hardened, §7).
- **Income check:** each type's expected currency at its target duration sits within **±20% of Survive at the same slot** (balance-analyst confirms in the economy sim). The 1P threat-killed estimates below assume humans kill ~75–85% of what spawns.

| Type | `typeMult` (rate vs Survive) | Pool intent | Max alive 1/2/3/4P | 1P threat killed at W2 (Survive = ~115) |
|---|---|---|---|---|
| Survive | 1.00 (its budget = `120 × slotMult × playerMult`) | full biome pool | 120 / 160 / 200 / 240 | ~115 |
| Purge | **1.25** (1.1–1.4) | horde: Crawler-heavy, plus Guard, Lunger, Bloater | 120 / 160 / 200 / 240 | ~105 (= the quota's kills) |
| Hunt | **0.75** (0.6–0.9) escorts + target reward | full pool; escort packs of Guards | 90 / 120 / 150 / 180 | ~100 + target ~22 |
| Hold | **1.10** (1.0–1.25) | full pool; vents nearest an unfilled zone weighted ×2; Sentries only where they see a zone | 100 / 135 / 170 / 200 | ~125 |
| Lockdown | **1.15** × `(0.4 + 0.6 × open/total)` vents | full pool, out of the vents | 100 / 135 / 170 / 200 | ~120 |
| Escape | **1.00** (0.85–1.1) | chasers only: Crawler, Lunger, Guard, Bloater (no Sentry, no Shield projector) | 90 / 120 / 150 / 180 × open-area share (floor 40%) | ~90 (gas kills drop nothing) |

Max alive values are readability ceilings; Biome 1 at 1P rarely passes ~40 alive. Hunt and Escape sit lower so the target or the route stays readable (art squint test sets finals).

## 2. Per type
### Survive (baseline)
| Param | Value (range) | Note |
|---|---|---|
| Timer | **45 s** at W1 (40–55) | budget spent over timer − 5 s, existing curve (peak at 70–85%) |
| Budget | `120 × slotMult × playerMult(N)` → 1P: W1 120 · W2 134 · W3 150 · W4 188 · W5 211 | M1 finding 8 (one start weapon vs 120 at W1) is watched in the M3 playtest; W1 stays Survive so a slow start can't stall an objective |
| Limits | none; the timer ends it (success). `hardLimitSeconds` stays a safety only. No quick-clear bonus | |

### Purge: kill a quota
| Param | Value (range) | Note |
|---|---|---|
| Quota (1P) | `round(60 × slotMult)` → W2 67 · W3 75 · W4 94 · W5 106 (Q0 50–70) | every kill counts 1, elites too; HUD "PURGE · 37 / 67" |
| Quota by N | × `playerMult(N)` (W2: 67 / 107 / 141 / 174) | length holds at every N |
| Starvation guard | if alive < **10 / 14 / 18 / 22**, the next purchase is due now (max 10/s) | fast teams finish faster instead of waiting for spawns |
| End crisp | stop buying once alive ≥ remaining kills + 5 | no tide of extras at the end |
| Target / soft / hard | **50 s / 70 s / 100 s** | |
| Earliest slot | W2 | needs ~42 effective DPS at W2 (67 kills × ~28 EHP in ~45 s) ≈ 2 weapons |

### Hunt: kill the marked target(s)
| Param | Value (range) | Note |
|---|---|---|
| Targets (1–2P) | W2: **1** · W3–W5: **2** (W3 was 1 until 2026-12-22); **+1 at 3P+** (Q-097) | body from the wave's `targetPool` (Biome 1: Brute, Guard, Shield projector), the extra one too (QA G11); elite package + 1 random trait, marked on screen and in the HUD |
| Target HP (1P, set by the wave, not the body) | W2 **540** · W3 **800** · W4 **900** each · W5 **1,150** each (±20%) | ≈ 12–18 s of half the median loadout's DPS (autos split onto escorts) |
| HP by N | total = `targetHp × baseTargets × playerMult(N)`, **split evenly** over the targets (Q-097) | more things, not spongier things (§4 table) |
| Spawn | first at 4 s, then every **12 s** (10–18) or when the previous dies, whichever is first; 60 f marker inside F, ≥ **10 u** from players | targets stagger, never all at once |
| Escort pack | `6 × slotMult × playerMult(N) × baseTargets / targets` threat of Guards around each target at spawn, paid from the budget | then vent escorts at the plateau |
| Target reward | `20 × slotMult` threat-equivalent XP/currency per base target; at 3P+ the same total is split over the targets (replaces the elite ×3 for targets) | ~15% of the wave's income |
| Target / soft / hard | **50 s / 70 s / 100 s**; at the hard limit the target(s) escape (their reward is lost, Q-092) | |
| Earliest slot | W2 | |

### Hold: charge the zones
| Param | Value (range) | Note |
|---|---|---|
| Charge | **40 s** total at full rate (32–45) | ~80% presence → ~50 s |
| Zones | 1 or 2 (Biome 1 W4: **2**, `checkpoint` A/B, 17.3 u apart) | ≤ 0.6 F apart, never on hazard cells. 3-zone layouts: TBD, need their own `zoneShare` |
| Meters (Q-098) | **one meter per zone; all must fill**; a full meter stays full | wave succeeds the tick the last meter fills |
| Rate per zone | `base × (0.5 + 0.5 × min(k, A) / A)` for k ≥ 1 up players inside **that** zone; 0 when empty | table below |
| Charge per zone | `chargeSeconds × zoneShare(N)`. 1 zone: 1.0. 2 zones: **0.5 at 1P**, **0.75 at 2P+** (range 0.6–0.85) | solo alternates (2 × 20 s + ~3 s walk). At 2P+ a split team (75% each) takes ~40 s like solo; stacking takes ~60 s but is safer. At 0.5, a split 2P team would finish in ~27 s and earn ~40% less than Survive |
| Empty zone | charge **holds** (no decay) | leave and it stops (Issue 6) |
| Zone radius | single `3.0 + 0.5 × (N − 1)` u; multi `2.5 + 0.25 × (N − 1)` u | room to dodge at 4P |
| A changes | out: A drops at once (rates go up for those inside). Revived: counts toward A only after **5 s** (time to walk back) | out bodies never count |
| Target / soft / hard | **55 s / 75 s / 110 s** | |

Charge rate by players inside one zone:
| A \ k inside | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| 1 | 100% | | | |
| 2 | 75% | 100% | | |
| 3 | 67% | 83% | 100% | |
| 4 | 63% | 75% | 88% | 100% |

### Lockdown: shut the vents
| Param | Value (range) | Note |
|---|---|---|
| Vents (1–2P) | W2–W3: **3** · W4–W5: **4**; **+1 at 3P+** (Q-097; max 5, never more than the layout's sockets: lint) | Biome 1: W3 on `lockdown-4`, W5 hardened on `lockdown-5` (digest C3c); ≥ 1 reachable only by aimed range or past cover |
| Vent HP (1P) | W2 **300** · W3 **400** · W4 **600** · W5 **700**, armor 0 | ≈ 6–8 s of focused fire each |
| Vent HP by N | `ventHp × playerMult(N) × baseVents / vents` (W3 4P: 4 vents × 780) | total HP × playerMult, split (Q-097) |
| Output | the plateau × `(0.4 + 0.6 × open / total)`, split across open vents, in bursts ≥ 3 threat every ~2.5 s | shutting a vent eases pressure, the last one still bites |
| Camped vent | a vent with a player within 4 u passes its share to the other open vents | the 4 u vent rule; no free farm next to it |
| Targeting | vents are low-priority auto targets; not enemies for the alive cap; no XP/currency | |
| Target / soft / hard | **55 s / 75 s / 110 s** | |

### Escape: outrun the gas to the pad
| Param | Value (range) | Note |
|---|---|---|
| Steps | **4** at 12 / 24 / 36 / 48 s (interval 10–14); 3-step arenas: 14 / 28 / 42 | same for every N |
| Warning | **90 f** striped decal before each step (floor 60 f; difficulty telegraph multipliers apply) | |
| Band depth | ≤ **5.5 u** per step (walk out in ≤ 55 f from the far edge) | so the warning is always enough; layout picks the axis |
| Pad | opens after the second-to-last step (36 s); radius **2.0 / 2.5 / 3.0 / 3.5 u** by N | exited = locked, invulnerable, still firing. A player already on the pad when it opens is exited that tick (QA G10) |
| Gas | **15% max HP/s** (10–20%), 4 ticks/s, untyped, ignores armor and dodge; same % for pursuers | gas kills credit nobody and drop nothing (digest C6; the Lockdown AI's live floor too) |
| Ends | every up player has exited (an up player going out also counts as done) | out players return at wave end |
| Solo second wind in gas | revives on the nearest cell that is neither sealed **nor warned** (QA G03) | |
| Target / soft / hard | **~42 s / 48 s (last step reaches the pad ring) / 60 s** | the soft limit is a HUD marker only (no spawn ramp: the gas is the ramp); the "pad seals" chip reads hard − soft from data (12 s) |

### Mini-boss and boss waves (pacing only; specs by level-boss-designer)
| Wave | Adds | Target | Soft | Hard (Q-094) |
|---|---|---|---|---|
| Mini-boss (Warden Unit) | `0.4 × r(mini) × playerMult(N)` | ~70 s | 100 s: the shared add ramp, **no enrage** (digest C7) | **150 s**: the Warden withdraws, wave failed, run continues; costs the mini-boss reward (what a boss clear pays: QA G04, systems) |
| Biome boss (Lockdown AI) | per boss spec | ~125 s incl. ~8 s intro | 180 s: the shared add ramp, no enrage; anti-stall per Q-095 | **TBD:** level-boss-designer proposes the limit and what a failed biome boss means |

No quick-clear bonus on boss waves.

## 3. Soft and hard limits (Q-091, Q-092)
| Rule | Value | Range |
|---|---|---|
| Rewards past the soft limit | **XP and currency never shrink** (Q-091). Built: `progression.json` softLimit `currencyStep 0`, `currencyFloor 1`, `shrinkXp false` | — |
| Spawn rate past the soft limit | plateau **+10% per full 10 s**, cap **+30%** (built: `spawnStep 0.1`, `spawnCap 0.3`) | +5 to +10%; cap 1.2–1.4 |
| Escape | no ramp; its soft limit only drives the HUD | |
| Hard limit | wave ends as **failed** (Q-063); the run continues; same-tick order unchanged | |
| What a fail costs (Q-092) | **only the branch reward** (and a Hunt target's reward, since it escapes), plus the quick-clear bonus (already 0 by then) and the "waves cleared" count on the results screen | |
| What a fail keeps | XP and currency already earned, the floor pull-in, Lockbox and other `on-wave-end` grants; the Exchange still opens (Q-093) | |

**What stops stalling now.** With no shrink and up to +30% spawns, currency per second *rises* past the soft limit. The brakes are: the quick-clear bonus fading to 0 at the soft limit (§3.1), rising pressure, run time, and the branch reward at the hard limit. Farming is allowed (Q-099); the metrics below watch that it stays a choice, not the default.

Checks: < 10% of untimed waves pass the soft limit; < 2% hit the hard limit; deaths in waves past the soft limit no higher than neighbours; **farming check:** ≤ 3% of untimed waves end between soft and hard limit with team HP > 50% (a strong team stalling, not a weak team struggling).

### 3.1 Quick-clear bonus (Q-099)
A small currency grant for finishing an untimed wave by its target time. It gives a strong team a reason not to linger, without banning farming.

| Topic | Rule (proposal) | Range |
|---|---|---|
| Which waves | untimed types with an objective: **Purge, Hunt, Hold, Lockdown**. Not Survive (timed), not Escape (the gas sets the pace: the pad opens at 36 s whatever the team does), not mini-boss or boss waves | — |
| How fast | **full** if the objective completes at or before the wave's **target time** (`targetSeconds`, on the same wave clock as the limits); then **−25% per full 5 s**; **0 at the soft limit**. Every Biome 1 window (target → soft) is 20 s | 2–5 steps |
| How much | **≈ 15% of the wave's expected per-player income**, flat per player: `amountByWave` w2 **5** · w3 **6** · w6 **8** · w9 **11** · w12 **14** · w15 **20** · w18 **25** (linear in between, rounded; ≈ ¼ of Extra money) | 10–20% of income |
| Player count | **not scaled**: each player gets the full amount at every N, out players too (a team result; skipping the out player would tax the one already behind). Same as the other fixed rewards (`difficulty.md` ×1.0) | — |
| Modifiers | none: no per-kill multipliers, no Luck. Future economy stats: systems-designer (`interactions.md`) | — |
| When paid | wave-end step **2b**, next to the branch reward, success only. Lockbox interest sees it (its cap bounds it) | — |
| Fail | a failed wave pays none. Today that follows anyway (hard > soft), so the rule only matters for future modifiers that fail a wave early | — |
| Modes | same target times on Easy / Normal / Hard and ascensions (assumption), so Easy teams earn it more often | — |

Biome 1, full bonus per player: W2 Purge 5 · W3 Hunt/Lockdown 6 · W4 Hold 7 · W5 Lockdown/Hunt 8. Run maximum ≈ 130 per player (≈ 8% of the ~1,600 run income); expected ≈ 4–5%.

**Size vs farming (1P, honest).** The bonus doesn't outbid farming; it's a visible goal. Farming the 20 s fade window instead pays about: Lockdown's last vent ~14, Hunt escorts ~22, Hold (standing outside a zone) ~40 currency, against a 6–7 bonus. Purge can't be farmed (every kill counts), but it gets the bonus so the rule is one sentence.

Checks (bots + M3 playtest, Normal):
| Metric | Target | If off |
|---|---|---|
| Eligible waves earning the full bonus | 40–60% (target time ≈ median clear) | < 25%: raise that type's target time 10%; > 75%: lower it 10% |
| Bonus share of run currency | ≤ 6% | lower `amountByWave` |
| Strong teams (HP > 50%) finishing after their target | ≤ 30% of their eligible waves | if this or the farming check trips: escalation (last vent overclocks, target calls escorts) as a new question |

**HUD note for ui-ux (§11.3 owner):**
- Q-091 retires the "◎ REWARDS DROP IN" and "◎ REWARDS ▼ 80%" chips. The bonus chip takes their row-2 spot.
- Before the target: a quiet chip "◎ +6 · 0:50" (amount, time left to the target). ui-ux decides whether it shows from the wave start or only in the last 10 s before the target (pillar 1).
- In the fade window: "◎ +4 ▼ · 0:03" (amount now, time to the next step); it steps visibly; ▼ + number, never colour alone.
- At the soft limit the chip leaves. The hard-limit chip keeps its rule.
- On clear: a sub-line on the clear banner "QUICK CLEAR ◎ +6"; the break strip lists it once.
- One value for the whole team, shown once on the shared objective line at every N. All values come from data.

## 4. Co-op scaling (1/2/3/4P)
Numbers by **N**; requirements by **min(A, needed)**. Lengths are the same at every N.

| Knob | 1P | 2P | 3P | 4P | Rule |
|---|---|---|---|---|---|
| Spawn rate / budget (all types) | ×1.0 | ×1.6 | ×2.1 | ×2.6 | `playerMult(N)` |
| Enemy HP | ×1.0 | ×1.1 | ×1.2 | ×1.3 | `difficulty.md` |
| Purge quota (W2) | 67 | ≈107 | ≈141 | ≈174 | × playerMult |
| Hunt targets (W3 / W5) | 2 / — | 2 / 2 | 3 / 3 | 3 / 3 | +1 at 3P+ (Q-097); W5 Hunt is 2P+ only (`containment.md`) |
| Hunt HP per target (× base, W3 / W5) | 1.0 / — | 1.6 / 1.6 | 1.4 / 1.4 | 1.73 / 1.73 | total = playerMult, split |
| Lockdown vents (W3 / W5 hardened) | 3 / 4 | 3 / 4 | 4 / 5 | 4 / 5 | +1 at 3P+ (Q-097) |
| Vent HP per vent (× base, W3 / W5) | 1.0 / 1.0 | 1.6 / 1.6 | 1.58 / 1.68 | 1.95 / 2.08 | total = playerMult, split |
| Hold charge per zone (2 zones) | 0.5 × 40 s | 0.75 × 40 s | 0.75 × 40 s | 0.75 × 40 s | rate by min(k, A)/A per zone (Q-098) |
| Hold zone radius (single) | 3.0 | 3.5 | 4.0 | 4.5 u | |
| Escape steps, warning, gas % | same | same | same | same | pad radius 2.0 / 2.5 / 3.0 / 3.5 u |
| Escape completion | all up players exited | | | | out players don't block |
| Quick-clear bonus | full | full | full | full | flat per player |

**Out and weak players.** Scaling never drops when someone is out (Q-053); only requirements adapt: Hold rates recompute on A, Escape stops waiting for them, Purge/Hunt/Lockdown need nobody in particular. A weak player costs DPS, never makes an objective impossible: every objective can be finished by one up player at full rate (Hold), any kills (Purge), or any damage (Hunt, Lockdown). Check: wave length at 4P with one player out for > 50% of the wave ≤ 1.3× the all-up median.

## 5. Readability guards (unfair vs hard)
- Every objective element sits inside F; Hunt targets get a 60 f marker, vent spawns a 30 f marker, Escape bands a 90 f stripe; Hold zones never on hazards.
- Escape band depth ≤ 5.5 u, so no player can be sealed in by a warning they saw.
- A Hunt target never spawns within 10 u of a player; vents never spawn within 4 u.

## 6. Data shape (proposal for Issues 3–8)
- `registries/progression.json`: the shared `softLimit` block (built) and a new **`timeBonus`** block: `amountByWave`, `fadeStepSeconds 5`, `fadeStep 0.25`, `payOutPlayers true`.
- `registries/wave-types.json`, per type: `targetSeconds`, `softLimitSeconds`, `hardLimitSeconds`, `typeMult`, `rampSeconds`, `timeBonus` (true for Purge, Hunt, Hold, Lockdown). Waves may override any of them.
- Wave `params`: Purge `quota`, `minAlive[4]`; Hunt `targets[4]`, `targetHp`, `targetPool`, `staggerSeconds`, `escortThreat`, `rewardThreat`; Hold `chargeSeconds`, `baseShare 0.5`, `zoneShare[4]`, `zoneRadius[4]`, `reviveGraceSeconds`; Lockdown `vents[4]`, `ventHp`, `outputFloor`, `quietRadius 4`, `eliteChanceMult`; Escape `stepSeconds[]`, `warningTicks`, `padOpensAfterStep`, `gasMaxHpPerSecond`, `padRadius[4]`.
- All 1–4P arrays follow the existing `playerMultiplier` convention.

## 7. Biome 1 pacing (slots from `containment.md`, digest C4)
1P, Normal, seconds. Choice slots show the average of their branches.

| Slot | Type | Target | Soft / hard | Bonus (full) | Break after (incl. ~3 s beat) |
|---|---|---|---|---|---|
| W1 | Survive | 45 | — / timer | — | 33 |
| W2 | Purge | 50 | 70 / 100 | 5 | 41 (Choice 1) |
| W3 (Choice 1) | Hunt, 2 targets (50) · Lockdown, 3 vents (55) · Survive (45) | 50 | per type | 6 (Hunt, Lockdown) | 33 |
| Mini-boss | Warden Unit | 70 | 100 / 150 | — | 33 |
| W4 | Hold, 2 zones | 55 | 75 / 110 | 7 | 41 (Choice 2) |
| W5 (Choice 2) | Escape (42) · Lockdown hardened, 4 vents, elite chance ×1.5 (55) · Hunt, 2 targets, 2P+ only (50) | 49 (solo 48.5) | per type | 8 (Lockdown, Hunt) | 33 |
| Boss | Lockdown AI | 125 | 180 / TBD (Q-094) | — | 43 (+ transition) |
| **Biome** | | **444** | | | **257** → **701 s ≈ 11.7 min** |

- Order of introduction: Survive → Purge → (Hunt or Lockdown) → Hold → (Escape, Lockdown hardened or Hunt). Kill-throughput types never at W1. Lockdown previews the Lockdown AI's terminals ("shoot the thing across the room"); W4 Hold previews its sync across sectors (split or stack).
- "Hardened" = tougher mix and `eliteChanceMult 1.5` (assumption, range 1.25–2), not extra vents (digest C3c).
- Band: fast team ~11 min, slow team (two soft limits hit) ~12.5 min. Check: median Biome 1 time 11.7 ± 1 min (bots, Issue 17), per-slot medians within ±15% of target.
- One run plays 5 of the 6 types (Q-096). The M3 QA plan steers two solo runs to see all six (Run A: Hunt + Escape; Run B: Lockdown + Lockdown hardened).

## Decided (2026-11-06; former OQ-1 to OQ-5)
| # | Decision | Where |
|---|---|---|
| Q-091 | XP and currency never shrink; the soft limit only ramps spawns | §3 |
| Q-092 | a fail costs only the branch reward (and a Hunt target's reward) | §3 |
| Q-097 | +1 Hunt target / +1 vent at 3P+, total HP split | §2, §4 |
| Q-098 | Hold `0.5 + 0.5 × k/A`, one meter per zone, all must fill | §2 Hold |
| Q-099 | farming is fine; a small quick-clear bonus discourages it | §3.1 |

Still open (not user questions): the Lockdown AI's hard limit (level-boss-designer, Q-094); Hold `zoneShare` 0.75 at 2P+ and the bonus size (balance sim); escalation if the farming checks trip.

## Review notes

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): **Revise** (light)
- OQ-1 → Q-091 (game-director recommends (b), XP shrinks too: with the +30% ramp, XP/s stays ≥ ~91% in the soft→hard window). OQ-2 → Q-092. OQ-3 → Q-097. OQ-4 + two-zone Hold → Q-098 (rec: per-zone meters as in `containment.md`). OQ-5 → Q-099.
- §7: rewrite to `containment.md`'s slots (W3 Hunt/Lockdown/Survive, W4 Hold, W5 Escape/Lockdown hardened/Hunt) (digest C4).
- Boss waves: soft limit = the shared add ramp, no enrage (C7); hard limits per Q-094.
- Gas kills drop nothing: keep; `interactions.md` §11.5 aligns (C6). Vents: the 4 u rule replaces G23's 8 u for vent spawns (C9).
- Also update `difficulty.md` "Solo second wind" to the built 50% / 2 s / 2 s, no pulse unless the playtest check trips (C1).
### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G03:** a step warning can start during the 2 s solo down, so "revives on the nearest safe cell" should mean the nearest cell that is neither sealed **nor warned** (a cell sealing in < 55 f isn't safe). TP-M3-85.
- **G10:** say whether a player standing on the pad area when it opens is exited on that tick (proposal: yes). Escape has a 48 s soft limit with currency shrink, so ui-ux §11.3 should show the reward chip for Escape too. Its "PAD SEALS IN 0:15" example doesn't match 60 − 48 = 12 s; the chip should read from data.
- **G04:** "no mini-boss reward" on a Warden withdraw, but no doc defines what a boss clear pays (systems + balance).

**Revision 2026-11-06 (user decisions Q-091 to Q-099):** soft limit = spawn ramp only, no reward shrink (Q-091); a fail costs only the branch and Hunt-target rewards (Q-092); +1 target / +1 vent at 3P+ marked decided (Q-097); Hold uses one meter per zone, all must fill, with a proposed `zoneShare` of 0.5 at 1P and 0.75 at 2P+ so split teams keep the wave length (Q-098); new §3.1 quick-clear bonus (Q-099: Purge/Hunt/Hold/Lockdown, full by target time, −25% per 5 s, 0 at soft, ≈ 15% of wave income, flat per player, HUD note for ui-ux); §7 follows `containment.md`'s slots (C4); boss soft limits = add ramp, no enrage, hard limits per Q-094 (C7); gas kills (C6), 4 u vent rule (C9), QA G03 and G10 answered. OQ table replaced by the Decided table.

### 2026-11-13 difficulty-designer (playtest C1, human-strength retune)
- The budgets, quotas, vent HP and Hunt HP here were checked only against god-mode bots. `difficulty.md` "Human-strength baseline" (Proposed) gives the first-guess moves: B0 120 → 100, W1 ×0.9 with HP ×0.8, `Q0` 60 → 50, vent HP ×0.65, Hunt HP ×0.75, objective totals by N 1.8 / 2.5 / 3.2. This spec's numbers change once a `human-normal` sweep confirms them. User OK on C1: 2026-11-13.

### 2026-12-22 Hunt W3 (playtest H5, user: "Hunt too easy", then "Start with those three")
- One target died in 14 s (`skilled`) to 23 s (`human-normal`) at 1P against the 50 s target. Now 2 targets (3 at 3P+), the next one 20 s after the last or as soon as it dies, 700 HP each, with the same total reward split between them.
- The pool is Brute, **Lunger**, Guard. With an elite Guard second, 17–20% of solo `human-normal` runs hit the 100 s limit, because it keeps backing away. The Lunger comes to you.
- Bots, god mode, greedy-dps, median (runs that hit 100 s): `human-normal` 1P 43 s (6%), 2P 46 s (0%), 4P 50 s (0%); `skilled` 30 / 31 / 30 s. 1P 80 seeds, 2P and 4P 40.
- Not changed: the W5 Hunt (Choice 2, 2P+) still has a Guard second. Check it for the same problem.
- Solo fails (6%) are above the ≤ 2% goal in `difficulty.md`. For difficulty-designer: 600 HP gives 3% and a 41 s median.
