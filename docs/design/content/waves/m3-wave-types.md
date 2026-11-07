# M3 wave types: goals, budgets, limits, co-op scaling

Status: Proposed · Owner: difficulty-designer · Last updated: 2026-11-06

M3 Issue 1. Parameters for **Survive, Purge, Hunt, Hold, Lockdown, Escape**, the soft and hard limits, 1–4P rules and the Biome 1 pacing. Intent and ranges only; values go in `waves/*.json` and `registries/wave-types.json` (rule 6). Layout rules (zones, vents, the exit pad) belong to `levels-and-bosses.md`; which type goes in which slot belongs to `content/biomes/containment.md` (level-boss-designer, not written yet; §7 below is my pacing proposal for it to align with).

**Shared terms.** `N` = the run's player count (numbers). `A` = active players, i.e. not out (mechanic requirements, Q-060). `slotMult` = 1.00 / 1.12 / 1.25 / 1.40 / 1.57 / 1.76 for W1 / W2 / W3 / mini-boss / W4 / W5 (`difficulty.md`). `playerMult(N)` = 1.0 / 1.6 / 2.1 / 2.6. **Survive rate** `r(slot) = 120 × slotMult / 40` threat/s (W1 1P = 3.0/s) is the reference that every other type is given relative to.

## 1. Spawn model for untimed types
Survive spends a fixed budget over its timer (the existing curve). The untimed types can't know their length, so they spend at a **rate**:
- **Ramp, then plateau:** the rate rises linearly from 30% to 100% of `plateau = typeMult × r(slot) × playerMult(N)` over the first **15 s** (range 10–20), then holds until the objective ends.
- Past the soft limit the plateau ramps (§3). All G23 spawn rules still apply (pause at the alive cap, no banking, per-type caps, 8 u minimum distance, 30 f in-frame marker).
- The elite chance and elite ×3 threat cost are unchanged for every type.
- **Income check:** each type's expected currency at its target duration sits within **±20% of Survive at the same slot** (balance-analyst confirms in the economy sim). The 1P threat-killed estimates below assume humans kill ~75–85% of what spawns.

| Type | `typeMult` (rate vs Survive) | Pool intent | Max alive 1/2/3/4P | 1P threat killed at W2 (Survive = ~115) |
|---|---|---|---|---|
| Survive | 1.00 (its budget = `120 × slotMult × playerMult`) | full biome pool | 120 / 160 / 200 / 240 | ~115 |
| Purge | **1.25** (1.1–1.4) | horde: Crawler-heavy, plus Guard, Lunger, Bloater | 120 / 160 / 200 / 240 | ~105 (= the quota's kills) |
| Hunt | **0.75** (0.6–0.9) escorts + target reward | full pool; escort packs of Guards | 90 / 120 / 150 / 180 | ~100 + target ~22 |
| Hold | **1.10** (1.0–1.25) | full pool; vents nearest the zone weighted ×2; Sentries only where they see the zone | 100 / 135 / 170 / 200 | ~125 |
| Lockdown | **1.15** × `(0.4 + 0.6 × open/total)` vents | full pool, out of the vents | 100 / 135 / 170 / 200 | ~120 |
| Escape | **1.00** (0.85–1.1) | chasers only: Crawler, Lunger, Guard, Bloater (no Sentry, no Shield projector) | 90 / 120 / 150 / 180 × open-area share (floor 40%) | ~90 (gas kills drop nothing) |

Max alive values are readability ceilings; Biome 1 at 1P rarely passes ~40 alive. Hunt and Escape sit lower so the target or the route stays readable (art squint test sets finals).

## 2. Per type
### Survive (baseline)
| Param | Value (range) | Note |
|---|---|---|
| Timer | **45 s** at W1 (40–55) | budget spent over timer − 5 s, existing curve (peak at 70–85%) |
| Budget | `120 × slotMult × playerMult(N)` → 1P: W1 120 · W2 134 · W3 150 · W4 188 · W5 211 | M1 finding 8 (one start weapon vs 120 at W1) is watched in the M3 playtest; W1 stays Survive so a slow start can't stall an objective |
| Limits | none; the timer ends it (success). `hardLimitSeconds` stays a safety only | |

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
| Targets (1P) | W2–W3: **1** · W4–W5: **2** | body from the wave's `targetPool` (Biome 1: Brute, Guard, Shield projector), elite package + 1 random trait, marked on screen and in the HUD |
| Target HP (1P, set by the wave, not the body) | W2 **540** · W3 **800** · W4 **900** each · W5 **1,150** each (±20%) | ≈ 12–18 s of half the median loadout's DPS (autos split onto escorts) |
| Spawn | first at 4 s, then every **12 s** (10–18) or when the previous dies, whichever is first; 60 f marker inside F, ≥ 10 u from players | |
| Escort pack | `6 × slotMult × playerMult(N)` threat of Guards around each target at spawn, paid from the budget | then vent escorts at the plateau |
| Target reward | `20 × slotMult` threat-equivalent XP/currency (replaces the elite ×3 for targets) | ~15% of the wave's income |
| Target / soft / hard | **50 s / 70 s / 100 s**; at the hard limit the target(s) escape | |
| Earliest slot | W2 | |

### Hold: charge the zone
| Param | Value (range) | Note |
|---|---|---|
| Charge | **40 s** at full rate (32–45), same for every N | ~80% presence → ~50 s |
| Zones | 1 (W2–W3); 1 or 2–3 from W4 (layout) | ≤ 0.6 F apart, never on hazard cells |
| Single-zone rate | `base × (0.5 + 0.5 × min(k, A) / A)` for k ≥ 1 up players inside; 0 when empty | |
| Multi-zone rate (one shared meter) | `base × (0.25 + 0.75 × occupied / min(A, zones))`, capped at 1 | splitting matters; one player alone still progresses |
| Empty zone | charge **holds** (no decay) | leave and it stops (Issue 6) |
| Zone radius | single `3.0 + 0.5 × (N − 1)` u; multi `2.5 + 0.25 × (N − 1)` u | room to dodge at 4P |
| A changes | out: A drops at once (rates go up for those inside). Revived: counts toward A only after **5 s** (time to walk back) | out bodies never count |
| Target / soft / hard | **55 s / 75 s / 110 s** | |

Charge rate by players inside (single zone):
| A \ k inside | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| 1 | 100% | | | |
| 2 | 75% | 100% | | |
| 3 | 67% | 83% | 100% | |
| 4 | 63% | 75% | 88% | 100% |

### Lockdown: shut the vents
| Param | Value (range) | Note |
|---|---|---|
| Vents (1–2P) | W2–W3: **3** · W4–W5: **4**; **+1 at 3–4P** (max 5) | arena has 5 vent sockets; ≥ 1 reachable only by aimed range or past cover |
| Vent HP (1P) | W2 **300** · W3 **400** · W4 **600** · W5 **700**, armor 0 | ≈ 6–8 s of focused fire each |
| Vent HP by N | `ventHp × playerMult(N) × baseVents / vents` (W2 4P: 4 vents × 585) | total HP × playerMult |
| Output | the plateau × `(0.4 + 0.6 × open / total)`, split across open vents, in bursts ≥ 3 threat every ~2.5 s | shutting a vent eases pressure, the last one still bites |
| Camped vent | a vent with a player within 4 u passes its share to the other open vents | keeps the 4 u spawn rule; no free farm next to it |
| Targeting | vents are low-priority auto targets; not enemies for the alive cap; no XP/currency | |
| Target / soft / hard | **55 s / 75 s / 110 s** | |

### Escape: outrun the gas to the pad
| Param | Value (range) | Note |
|---|---|---|
| Steps | **4** at 12 / 24 / 36 / 48 s (interval 10–14); 3-step arenas: 14 / 28 / 42 | same for every N |
| Warning | **90 f** striped decal before each step (floor 60 f; difficulty telegraph multipliers apply) | |
| Band depth | ≤ **5.5 u** per step (walk out in ≤ 55 f from the far edge) | so the warning is always enough; layout picks the axis |
| Pad | opens after the second-to-last step (36 s); radius **2.0 / 2.5 / 3.0 / 3.5 u** by N | exited = locked, invulnerable, still firing |
| Gas | **15% max HP/s** (10–20%), 4 ticks/s, untyped, ignores armor and dodge; same % for pursuers | gas kills credit nobody and drop nothing |
| Ends | every up player has exited (an up player going out also counts as done) | out players return at wave end |
| Solo second wind in gas | revives on the nearest safe cell | |
| Target / soft / hard | **~42 s / 48 s (last step reaches the pad ring) / 60 s** | no spawn ramp past the soft limit (the gas is the ramp) |

### Mini-boss and boss waves (pacing only; specs by level-boss-designer)
| Wave | Adds | Target | Soft | Hard |
|---|---|---|---|---|
| Mini-boss (Warden Unit) | `0.4 × r(mini) × playerMult(N)` | ~70 s | 100 s (enrage per boss spec) | 150 s: the Warden withdraws, wave failed, no mini-boss reward (proposal) |
| Biome boss (Lockdown AI) | per boss spec | ~125 s incl. ~8 s intro | 180 s (enrage per spec) | **none**: a biome boss can't be skipped |

## 3. Soft and hard limits
**Confirming `core-loop.md`'s proposal**, with two changes to my old `difficulty.md` formula (it had floor 30% and +5% steps on XP and currency):

| Rule | Proposal | Range |
|---|---|---|
| Currency per kill past the soft limit | **−10% per full 10 s**, floor **50%** (steps, shown on the HUD) | −10 to −15%; floor 40–60% |
| XP per kill | **not shrunk** | levels are the catch-up valve; shrinking them feeds death spirals |
| Spawn rate | plateau **+10% per full 10 s**, cap **+30%** | +5 to +10%; cap 1.2–1.4 |
| Escape | currency shrink only; no spawn ramp | |
| Hard limit | wave ends as **failed** (Q-063); the run continues; same-tick order unchanged | |

Windows: Purge/Hunt 30 s past soft (currency ends at 70%), Hold/Lockdown 35 s (70%). The floor is a safety, not the common case.

**What a hard-limit fail costs (proposal, OQ-2):** the **branch reward** (and a Hunt target's reward, since it escapes) and the "waves cleared" count on the results screen. **Kept:** XP and currency already earned, and floor currency is still pulled in (wave-end order unchanged). Rationale: the slow team is already behind; one clear, readable loss is enough.

Checks: < 10% of untimed waves pass the soft limit; < 2% hit the hard limit; deaths in waves past the soft limit no higher than neighbours; **farming check:** ≤ 3% of untimed waves end between soft and hard limit with team HP > 50% (a strong team stalling, not a weak team struggling).

## 4. Co-op scaling (1/2/3/4P)
Numbers by **N**; requirements by **min(A, needed)**. Lengths are the same at every N.

| Knob | 1P | 2P | 3P | 4P | Rule |
|---|---|---|---|---|---|
| Spawn rate / budget (all types) | ×1.0 | ×1.6 | ×2.1 | ×2.6 | `playerMult(N)` |
| Enemy HP | ×1.0 | ×1.1 | ×1.2 | ×1.3 | `difficulty.md` |
| Purge quota (W2) | 67 | ≈107 | ≈141 | ≈174 | × playerMult |
| Hunt targets (W2 / W4) | 1 / 2 | 1 / 2 | 2 / 3 | 2 / 3 | +1 at 3P+ (OQ-3) |
| Hunt HP per target (× base, W2) | 1.0 | 1.6 | 1.05 | 1.3 | total = playerMult, split across targets |
| Lockdown vents (W2 / W4) | 3 / 4 | 3 / 4 | 4 / 5 | 4 / 5 | +1 at 3P+ |
| Vent HP per vent (× base, W2) | 1.0 | 1.6 | 1.58 | 1.95 | total = playerMult, split |
| Hold charge needed | 40 s | 40 s | 40 s | 40 s | same; rate by min(k, A)/A (table above) |
| Hold zone radius (single) | 3.0 | 3.5 | 4.0 | 4.5 u | |
| Escape steps, warning, gas % | same | same | same | same | pad radius 2.0 / 2.5 / 3.0 / 3.5 u |
| Escape completion | all up players exited | | | | out players don't block |

**Out and weak players.** Scaling never drops when someone is out (Q-053); only requirements adapt: Hold rates recompute on A, Escape stops waiting for them, Purge/Hunt/Lockdown need nobody in particular. A weak player costs DPS, never makes an objective impossible: every objective can be finished by one up player at full rate (Hold), any kills (Purge), or any damage (Hunt, Lockdown). Check: wave length at 4P with one player out for > 50% of the wave ≤ 1.3× the all-up median.

## 5. Readability guards (unfair vs hard)
- Every objective element sits inside F; Hunt targets get a 60 f marker, vent spawns a 30 f marker, Escape bands a 90 f stripe; Hold zones never on hazards.
- Escape band depth ≤ 5.5 u, so no player can be sealed in by a warning they saw.
- A Hunt target never spawns within 10 u of a player; vents never spawn within 4 u.

## 6. Data shape (proposal for Issues 3–8)
Per-type defaults in `registries/wave-types.json` (`softLimitSeconds`, `hardLimitSeconds`, `typeMult`, `rampSeconds`, and one shared `softLimit` block: `currencyStepPer10s −0.1`, `currencyFloor 0.5`, `spawnStepPer10s 0.1`, `spawnCap 1.3`); waves override in `params`: Purge `quota`, `minAlive[4]`; Hunt `targets`, `targetHp`, `targetPool`, `staggerSeconds`, `escortThreat`, `rewardThreat`; Hold `chargeSeconds`, `baseShare`, `zoneRadius[4]`, `reviveGraceSeconds`; Lockdown `vents[4]`, `ventHp`, `outputFloor`, `quietRadius`; Escape `stepSeconds[]`, `warningTicks`, `padOpensAfterStep`, `gasMaxHpPerSecond`, `padRadius[4]`. All 1–4P arrays follow the existing `playerMultiplier` convention.

## 7. Biome 1 pacing (proposal; containment.md decides the types)
1P, Normal, seconds. Choice slots show the average of their likely branches.

| Slot | Type (proposal) | Target | Soft / hard | Break after (incl. ~3 s beat) |
|---|---|---|---|---|
| W1 | Survive | 45 | — / timer | 33 |
| W2 | Purge | 50 | 70 / 100 | 41 (choice) |
| W3 (choice) | Hunt · Survive · Purge | 50 | 70 / 100 | 33 |
| Mini-boss | Warden Unit | 70 | 100 / 150 | 33 |
| W4 | Lockdown | 55 | 75 / 110 | 41 (choice) |
| W5 (choice) | Hold (55) · Escape (42) · Survive (45) | 50 | per type | 33 |
| Boss | Lockdown AI | 125 | 180 / — | 43 (+ transition) |
| **Biome** | | **445** | | **257** → **702 s ≈ 11.7 min** |

- Order of introduction: Survive → Purge → (Hunt) → Lockdown → (Hold / Escape). Kill-throughput types never at W1. Lockdown sits at W4 so it previews the Lockdown AI's "shoot the thing across the room" with lower stakes.
- Band: fast team ~11 min, slow team (two soft limits hit) ~12.5 min. Check: median Biome 1 time 11.7 ± 1 min (bots, Issue 17), per-slot medians within ±15% of target.
- A solo playtest sees 4–5 of the 6 types depending on votes; the M3 playtest guide should steer the votes so it sees all six across two runs (qa-lead).

## Open questions (major choices; user decides)
| # | Question | Options | Recommendation |
|---|---|---|---|
| OQ-1 | Soft-limit curve | (a) `core-loop.md` as is: currency −10%/10 s floor 50%, spawns +10%/10 s cap +30%, **XP untouched** · (b) same, but XP shrinks too · (c) the old `difficulty.md` curve (floor 30%, +5% steps, XP and currency) | **(a)**: readable steps, punishes stalling without starving a weak team's levels |
| OQ-2 | Hard-limit fail cost | (a) lose the branch reward (+ Hunt target reward) only; keep earned XP/currency and the floor pull-in · (b) also no floor pull-in · (c) also a currency penalty | **(a)**: one clear loss, no death spiral |
| OQ-3 | More players in Hunt / Lockdown | (a) **+1 target / +1 vent at 3P+**, total HP = playerMult split across them · (b) one target / same vents, HP × playerMult | **(a)**: "more things, not spongier things", and it gives a split team two jobs |
| OQ-4 | Hold with part of the team inside | (a) single zone `0.5 + 0.5 × k/A` (everyone in = 100%, one = 63% at 4P) · (b) two players inside = full rate, others roam · (c) all-or-nothing | **(a)**: stacking pays, nobody is useless outside, solo is unchanged |
| OQ-5 | Farming before the soft limit (leave the last vent, the target or the zone to farm spawns) | (a) accept for M3; watch the farming metric (§3) · (b) start the currency shrink at the target duration · (c) the objective escalates (last vent overclocks, target calls more escorts) | **(a)** now, **(c)** if the metric trips: escalation reads as the game fighting back, not as a tax |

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
