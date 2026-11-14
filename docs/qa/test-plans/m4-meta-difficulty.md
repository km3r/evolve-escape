# Test plan: M4 Meta + difficulty

Status: Proposed · Owner: qa-lead · Last updated: 2026-11-14 · Verdict: Not run

Spec: `docs/plan/issues/m4-meta-difficulty.md` (Issues 1–11; Issue 2 Done, Issue 3 in build), `content/meta/meta-unlocks.md`, `difficulty.md` § Base modes, `ui-ux.md` §20, `interactions.md` §13, characters `triage.md` / `sightline.md`, mutations `stim-injectors.md` / `spotter-lens.md` (all Proposed). User questions: Q-112 to Q-119.

**Scope:** profile v2, `RunResult` + `ProfileRules.Apply`, research data, locked content + `WorldSetup.Available`, the Lab, challenges (Cold Storage, Steady Hand), the M4 characters Triage and Sightline with Stim Injectors and Spotter Lens (`interactions.md` §13), Easy / Normal / Hard + `RunScaling`, accessibility subset, Issue 10 sweeps. **Out of scope:** ascension, pause/abandon UI (A4), 2P+ marker revives (M5), colour-blind modes, 150% text.
**Verify codes:** U = xUnit · H = headless runner · V = data lint · S = engine self-test · M = manual (exported build, console, F3). ✓ = already automated.
**Expected values follow the recommendations** of Q-112 (a), Q-113 (a), Q-114 **as decided** (4 starters; Triage research 100; Sightline by Steady Hand; Cold Storage unlocks Hypothermic Serum), Q-115 (a), Q-116 (a), Q-117 (a), Q-118 (a). If the user picks otherwise, change only the rows tagged with that Q.
**Exit (Ready):** U/H/V/S green; golden + 50-seed hashes unchanged at Normal; A8 sweep (3 modes × 1P/4P × 50 seeds, fresh unlocks) with 0 crashes, 0 stalls and 0 locked offers; no open S1/S2; G01–G05 and G15–G18 settled; charters C1–C4 run with findings filed; Issue 10 report filed.

## Spec gaps found
Each is also a dated qa-lead note under the named spec's `## Review notes`.
| ID | Gap | Proposal | Noted in | User? | Cases |
|---|---|---|---|---|---|
| G01 | **Newer-version save: own data or defaults?** Issue 3 and the in-build `ProfileStore.Load` give a **fresh default** profile (read-only). ui-ux §20.4/§20.5 show the player's own total "(read-only)" and "+65 · not saved". With defaults, a veteran sees 2 subjects and 0 research. Settings changes in that session aren't specified either | Best-effort read of the known v2 fields, read-only; defaults only if unreadable. Settings apply live, aren't saved, one notice | meta, ui-ux | no | 06, 26, 40, E19 |
| G02 | **Research rounding breaks with floating-point maths.** `round_half_up(raw × m)` in `double`: Easy at 0.70 (inside its range) × raw 45 = 31.4999… → **31, not 32**; 1.15 × 50 → 57, not 58 (10 misses in raw 0–249 over the spec ranges) | Store multipliers as fixed-point (‰ int) or `decimal`; `earned = (raw × m‰ + 500) / 1000`. Property test A2 | meta, difficulty | no | 22, E07 |
| G03 | **The lost-run floor can out-earn play.** The floor is flat (not × difficulty). Easy clear ≈ 49 per ~12 min ≈ 4/min; "clear W1, die in W2" pays 10 in ~2–3 min including select ≈ 3.5–5/min. A practice mode (`researchMultiplier` 0, allowed) still pays 10 on a loss and 0 on a clear. The "floor/min < clear/min" guard is only checked at Normal | Issue 10 checks the guard **per mode, with menu time**, using a wipe-at-slot bot policy; options: `floorMinSlotsEnded` 2, or floor × multiplier (0 → 0) | meta, difficulty | no (balance) | 23, 53, C2 |
| G04 | **"Never revoke" has a hole.** `unlocks` stores only bought IDs; `start` content is derived. An update that adds an `unlock` block to content that was `start` silently takes it from existing players | Release-diff lint: a previously `start` ID can't gain an `unlock` block unless a migration step grants it to existing profiles | meta | no | E05, A10 |
| G05 | **Snapshot for golden, runner and old replays isn't defined.** A fresh-profile snapshot removes 7 IDs from the pools, changes RNG draws and so the golden hash; pre-M4 replays have no snapshot | No `Available` (absent) = everything available: golden, pre-M4 replays, runner default. Runner `--unlocks all\|fresh\|<profile.json>`; Issue 10 sweeps use `fresh` | meta (tech) | no | 13, 31, E12 |
| G06 | **Replays record the difficulty ID, not its values.** Issue 10 retunes Easy/Hard in data; older replays then desync, and `simVersion` only covers code | Header records a content hash (or the resolved `RunScaling`); the verifier warns on a mismatch like `simVersion` | difficulty (tech) | no | 20 |
| G07 | **Elite speed stacks two ways.** difficulty.md: `eliteSpeedMultiplier` × `moveSpeed`. interactions.md §5 (enemy move speed): difficulty speed mods join the **additive** pool with chill and haste. Other knobs have no interaction row: enemy damage × vs the §5.10 order, `on-hurt` amounts (Reactive Plating, Myo 3) and ownership changes; telegraph × vs stun/freeze interrupts | Elite speed joins the additive pool (as registered); add §5/§12-style rows per knob: enemy damage × at the source, before DR and the vulnerability pool; projectiles that change owner drop it | interactions, difficulty | no | 14, C3 |
| G08 | **Earlier warnings may not fit.** Objective/arena warnings × 1.2 start earlier and "the event doesn't move" (Escape 90 → 108 f), but a scaled warning that would start before the wave start or the previous step's event is undefined | Clamp the start to max(wave start, previous event); the lint warns when a scaled warning doesn't fit | difficulty | no | 16, E17 |
| G09 | **Cold Storage reads `strainCounts ≥ 2`, the text says "2-set bonus".** Serum stacks, a replaced implant and exclusives can make the two differ | The plug-in calls the same sim query that grants the set bonus | meta | no | 43, 44, E14 |
| G10 | **Unlock reasons and save failure are incomplete.** `ProfileRules.Unlock` lists short / challenge-only / read-only. Missing: already unlocked (two devices, press-twice + hold), unknown or dormant ID, `start` content, save failed. The Lab has no save-failed state (results has one) | Add the four reasons. Atomic = build the new profile → save → swap in memory; on failure nothing is spent; toast "Couldn't save · nothing spent" | meta, ui-ux | no | 37–39, E10 |
| G11 | **Taint scope is a list.** "give / god / set" misses `spawn`, `wave win\|lose`, `level`, `drop weapon`, `zone` and the M3/M4 asks (`run slot`, `boss hp`, `player hp`) | Each console command declares `taints`; default true; only read-only commands (`help`, `stats`, `seed` print) are false. Runner `--god` taints | meta | no | 10, 26, C2 |
| G12 | **Crash and quit paths.** No pause in M4, so `abandoned` has no trigger. Alt-F4 / crash mid-run, or between results and the save, isn't described | State it: no `Apply` (nothing earned, nothing lost); results saves before showing the count-up | meta, ui-ux | no | E02 |
| G13 | **The pool lint only checks `start` characters.** A challenge or research character on an otherwise fresh profile (Cryo Failure with the 4 serums locked) also needs ≥ 3 offerable implants and serums | Run the rule for every character against "fresh + that character" | meta | no | 28 |
| G14 | **Accessibility ACs have no oracle.** "No full-screen flash" and "every screen fits at 130%" have no measurable check | Every flash goes through one `Feedback.Flash(area, peak, hz)` call the self-test logs and asserts; a `Ui.Text` fit probe reports overflow per screen × 1–4P × step | ui-ux | no | 49, 51, A11 |
| G15 | **Self vs ally value of one aura stat.** triage.md: "each Triage keeps its own self value" next to "strongest applies". The built tick (`World.Bridges.TickAuras`) puts the holder's *self* and every other holder's *ally* value into one max per stat: Triage A near Triage B (SP +50%) gets max(0.5, 0.75) = 0.75 HP/s, not 0.5 + 0.75. Same for Stim self +20% vs another Triage's ally up to +25% | Keep the built rule (self is one candidate in the per-stat max) and reword the spec rows | triage, stim-injectors, interactions | no | 58, E32 |
| G16 | **"Hand-aimed": the hit's origin or the owner's state at hit time?** interactions §1 says "hit aimed by hand"; the built `when: aimed` (`World.Conditions.HoldsNow`) reads the owner's **current** aim state, while Spotter Lens's `if: {aimed}` reads the hit's flag. A slow shot, lob, pool, mine or zone tick fired by hand and landing after grace loses the +25% / +10% crit but can still mark; a fallback shot landing while aiming gains them but can't mark. Sightline makes this worth ~25% | Every `when: aimed` / `if: aimed` reads the **origin** flag of the hit (deployables and zones carry the placing shot's flag; DoT already snapshots, §4.6). Also affects Neural 2 and Focus Serum | sightline, spotter-lens, interactions (tech) | no | 72, 73 |
| G17 | **Hybrid net value on Sightline.** The −25% `mode:auto` malus has no `when`, so at 50% it matches **every** hybrid hit: a hand-aimed Coilgun hit nets +12.5 − 12.5 = 0 and fallback −12.5, not "+12.5% hand-aimed" as written. Which hybrid hits are "the auto part" is still §5.3 TBD. Lens on a hybrid: the §5.3 non-numeric rule gives every other eligible crit unless the spec gives a hybrid value | State the net per aim state (proposal: the malus is `when: fallback` on hybrids, so hand-aimed +12.5%, fallback −12.5%); Lens on hybrids: every hand-aimed crit | sightline, interactions | no (balance) | 74 |
| G18 | **Lens `maxActive` edges.** Undefined: a Lens crit on a target already holding an equal or stronger mark (does it count as the active Lens mark, end the old one, refresh?); a re-crit on the same target (refresh vs re-apply); several crits in one Railgun pierce (which target); marks on vents, terminals, Hunt targets, the Lockdown core and immune bosses (§11.8); the mark after Lens replace or holder out. Field name drift: `maxActive` vs Flare's `maxActiveTargets` | The Lens instance counts only if it lands (equal or stronger refreshes); same target = refresh; pierce = last qualifying hit in hit order; enemies only, none while immune; existing mark runs to expiry. One field name | spotter-lens, interactions (tech) | no | 76–79, E26–E28 |
| G19 | **When regen ticks.** Triage makes regen common; nothing says whether it ticks on the objective-met tick, the wave-end pull-in, the break, the boss immune breather or Escape exit, or how 0.5 HP/s (1/120 HP per tick) shows on the HP number | Regen ticks only on live wave ticks (stops the tick the wave ends); HP stays float, display floors; break HP = return + partial heal only | triage, interactions | no | 60, E29, E30 |
| G20 | **Steady Hand reads `strainCounts` with a hard-coded `count: 2`.** "Reads `RunResult` only" can't call the sim's set-bonus query (G09), so if strain data moves a set threshold the text and the check drift. Name clash: "Steady hand" is also Sightline's rule 1 (UI, logs, test oracles). Card text says "you" but any player completes it | `PlayerBuild` carries `activeSets` (`strain/neural#2`) and params name the set key. Rename the rule (e.g. "Dead eye") or the challenge; text "a player holds…" | meta-unlocks, sightline (tech) | no | 81, 82 |
| G21 | **Unlock flow details.** Not stated: two challenges completed in one run (card order, focus); whether the unlock toast / Lab card names the exclusive implant that comes along; whether `challenge reset` relocks the reward (never-revoke says no) | Cards in a fixed order (challenge `order`, then ID), TP-m4-43 focus rule after the last; toast names exclusives like "+ new recipe" ("+ Stim Injectors"); `reset` clears progress only, `lock` relocks | meta-unlocks, ui-ux | no | 83, 84, E31 |

**User decisions this plan depends on** (no new entries): Q-112 (Hard knobs: 14, 53), Q-113 (income: 14, 53), Q-114 (starters and the two new characters: 29, 43, 54, 55–89), Q-115 (locked weapons: 28, 30), Q-116 (palette: 52), Q-117 (text steps: 51), Q-118 (buy in select: 33).

## Functional cases
| ID | Issue | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|---|
| TP-m4-01 | 2 | golden, 50 seeds | run before/after R2 | every hash identical | ✓ golden, `--hashes` | |
| TP-m4-02 | 2 | replay from another `simVersion` | verify | warns with both versions, no silent fail | ✓ runner tests | |
| TP-m4-03 | 2 | runner | `--god`, `--force-branch`, `--hashes` | each works; `--god` sets `Tainted` (G11) | ✓ / U | |
| TP-m4-04 | 3 | real v1 profiles (M3 playtest) | load, save, load | v2; nothing lost; `researchEarnedTotal` = v1 balance; settings kept | U | |
| TP-m4-05 | 3 | add-on fixture IDs in `unlocks`, `challenges`, `newUnlocks`, `runHistory`, `discoveredRecipes` | remove add-on, load, play, save, reinstall | every ID kept and back (Q-102); dormant hidden in UI | U, M | |
| TP-m4-06 | 3 | profile `version: 3` | load, play a run, quit | file bytes and mtime unchanged; notice shown; read-only per G01 | U, M | |
| TP-m4-07 | 3 | corrupt profile, good `.bak` / bad `.bak` | load | corrupt copy kept aside; `.bak` restored or fresh profile; notice | U | |
| TP-m4-08 | 3 | runs ending cleared / survived (AI withdrew) / lost in W4 | end | `RunResult` outcome, slots, per-slot builds, difficulty, seed, flags | U | |
| TP-m4-09 | 3 | any result | `Apply` twice on copies | equal outputs; input not mutated | U (property) | |
| TP-m4-10 | 3 | scenario run; tainted run | end | profile deep-equal to before (no research, progress, history, counters); replay saved | U | |
| TP-m4-11 | 3 | history at `runHistoryMax` | end a run | oldest dropped; `runsEnded`/`runsCleared` keep counting | U | |
| TP-m4-12 | 4 | registry + add-on difficulty fixture | open run setup | sorted by `order`, ties by `id`; add-on shows with no code change | U, S | |
| TP-m4-13 | 4 | Normal | golden + 50 seeds | bit-for-bit identical to pre-M4 (G05: no snapshot = all) | H | |
| TP-m4-14 | 4 | Easy, Hard | per knob, one fixture wave | exactly its targets change (budget incl. Purge quota/minAlive, enemy HP not bosses/vents, damage not gas/hazards, elite chance clamp 0.25, elite speed per G07, boss/objective HP, heals, XP/currency per Q-113, research). Hard per Q-112 | U | |
| TP-m4-15 | 4 | each mode × 1–4P | resolve `RunScaling` | matches the stacking table (budget, boss HP, revive pool, elite %) | U | |
| TP-m4-16 | 4 | Easy | read telegraphs | Guard 36, Lunger 44, Brute 51, AI sweep 48, ring 44, Escape warning 108; event times unchanged (G08) | U, V | |
| TP-m4-17 | 4 | Easy solo | go down twice | 2 second winds; the second one also obeys BUG-0006 | U | |
| TP-m4-18 | 4 | select run setup | fresh / last used / saved ID not installed | `default: true` / last / Normal + toast "Last difficulty not installed" | S, M | |
| TP-m4-19 | 4 | Hard run | play to results, Retry | "◈ HARD" on wave intro, break, results; **nothing in a wave**; Retry keeps it | M | |
| TP-m4-20 | 4 | each mode | record, verify replay | header, `RunResult` and history carry the ID; G06 mismatch warns | H | |
| TP-m4-21 | 4 | broken difficulty fixtures | `validate` | lint rules 1–7 each fire (two defaults, 0 or NaN multiplier, `display` > 12, unknown field, revive < 0) | V | |
| TP-m4-22 | 5 | Normal | the 6 spec example runs; cleared at Easy/Hard | 4 / 10 / 19 / 42 / 48 / 65; Hard 91, Easy 49 | U | |
| TP-m4-23 | 5 | lost runs | wipe in W1; wipe in W2 at Easy | W1: base only (4); W2: floor 10, flat, after the multiplier | U | |
| TP-m4-24 | 5 | `Abandoned` result (sim only, A4) | Apply | no outcome bonus, no floor | U | |
| TP-m4-25 | 5 | results 1P and 2P+ | end runs | breakdown from `ResearchBreakdown` sums to earned; multiplier line only ≠ ×1; floor line; 2P+ X opens modal | U, S, M | |
| TP-m4-26 | 5 | scenario / tainted / read-only / save failed | end | the four §20.4 lines; no challenge line on scenario/tainted | S, M | |
| TP-m4-27 | 5 | — | end, open menu and Lab | total before → after; Next goal line per `NextGoal` | U, M | |
| TP-m4-28 | 6 | broken unlock fixtures | `validate` | the 6 lint rules + Evolved with `unlock` = error + G13; recipe rule warns (error under Q-115 (a)) | V | |
| TP-m4-29 | 6 | fresh profile | open select | Baseline, Bulwark, Cryo Failure, Overclocked playable; Triage 🔒 research 100; Sightline 🔒 Steady Hand, "Not attempted yet" (Q-114) | S, M | |
| TP-m4-30 | 6 | fresh unlocks | 50 seeds × 1P/4P × each mode | no locked ID in shop, level/starting/item picks, branch rewards, special-shop card, recipe hints, Help | H (offer log) | |
| TP-m4-31 | 6 | unlock `weapon/auto-shotgun` | next run | offered; replay records the snapshot | U, H | |
| TP-m4-32 | 6 | 2 unlocked, 4P all Random | launch | only unlocked, duplicates ok; "?" tile "of 2" | U, S | |
| TP-m4-33 | 6 | locked tile | A; Y | A: bump + hint, never readied; Y: Details on the Unlock page; no buy in select (Q-118) | S, M | |
| TP-m4-34 | 6 | Triage locked/unlocked | picks for her | Stim Injectors follows her; recipes exist only when both parents are available | U | |
| TP-m4-35 | 7 | menu | open LAB | tabs + locked counts, ✔ on empty kinds, order on entry, 6 per page, no wrap | S, M | |
| TP-m4-36 | 7 | affordable card | hold A 0.5 s; tap + tap 0.3–1.5 s | deduct + unlock + save at once; toast "· saved"; cards don't move; NEW | U, M | |
| TP-m4-37 | 7 | balance = cost; cost − 1 | buy | 0 left; refused "Need 1 more", ring never starts | U, M | |
| TP-m4-38 | 7 | challenge-only card; already unlocked | try to buy | refused with the reason (G10) | U | |
| TP-m4-39 | 7 | store fails on save (fault hook) | buy | nothing spent, nothing unlocked, toast (G10) | U | |
| TP-m4-40 | 7 | read-only profile | open Lab | "(read-only)"; every UNLOCK Off; holds don't start | S, M | |
| TP-m4-41 | 7 | NEW cards | focus each; hover in select | NEW cleared and saved | U, M | |
| TP-m4-42 | 8 | challenge fixture from an add-on | load | appears in CHALLENGES with no code change; contract test passes | U | |
| TP-m4-43 | 8 | Warden **killed**, a player Cryo 2-set at its wave end | end run (any outcome) | completes once; Hypothermic Serum unlocked; results line + NEW UNLOCK card; focus starts on CHARACTER SELECT | U, M | |
| TP-m4-44 | 8 | Warden withdrawn (Cryo 3); killed with Cryo 1; Cryo 2 only after the Warden | end | not completed; "Best: Cryo n/2" updates to the best at a kill; never "failed" | U | |
| TP-m4-45 | 8 | completed | meet it again | no second completion, card or NEW | U | |
| TP-m4-46 | 8 | plug-in missing (add-on removed) | end runs | progress kept, not evaluated, no crash | U | |
| TP-m4-47 | 9 | Settings | LB/RB tabs; change each row; Reset all | live apply + preview; saved; reset covers both pages | S, M | |
| TP-m4-48 | 9 | flash reduction off/on | play the §20.7.2 effect list | every row as specced; never a full-screen flash at either setting | S (flash log), M | |
| TP-m4-49 | 9 | reduced motion on | 4P wave + break + results | decorative motion gone; telegraph fronts, projectiles, dash, camera unchanged | M | |
| TP-m4-50 | 9 | text 100 / 115 / 130 (Q-117) | every screen × 1–4P | no overflow, no scrolling; numbers, prices, costs, verbs, warnings never truncated | S (fit probe), M | |
| TP-m4-51 | 9 | palette data (Q-116) | lint | player pairs ΔE2000 ≥ 15 in every simulation; Y steps ≥ 0.10; hostile vs players checked | V | |
| TP-m4-52 | 10 | anchors per mode | sweeps | in band; ordering +10 points; research per run ascending; G03 per minute | H (report) | |
| TP-m4-53 | 10 | — | runs to each unlock | first unlock run 2–3; Triage run 4–6; all research in 8–11; Steady Hand 1–3 deliberate attempts | H (report) | |
| TP-m4-54 | 11 | exported build, fresh profile | playtest guide | first unlock, every mode, Cold Storage, Lab | M | |
| TP-m4-55 | Q-114 | Triage solo, damage off, 50% HP, no mutations | wait 10 s | +5.0 HP (self 0.5 HP/s, not × Support power); stops at max HP | U | |
| TP-m4-56 | Q-114 | 2P: Triage (SP +50%) + Baseline | ally centre-to-centre at 5.9 / 6.0 / 6.1 u | in range at ≤ 6.0 (built `>`): 0.75 HP/s; 0 at 6.1 from the next tick | U | |
| TP-m4-57 | Q-114 | Triage SP +200% (`set`) | read ally value | min(1.2, 0.5 × 3) = 1.2; self still 0.5 | U | |
| TP-m4-58 | Q-114 | 2 Triages (SP +50% / +100%), allies between them | read each player's regen | allies 1.0 (strongest, never summed); each Triage max(own self, other's ally) per G15 | U | |
| TP-m4-59 | Q-114 | Triage (Stim) + Bulwark (Taunt Gland), team within 6 u | stats panel | regen, attack speed and DR all apply (different stats); DR ≤ `playerDrCap` 0.65 | U | |
| TP-m4-60 | Q-114 | 2P, Triage goes out mid-wave | watch the ally | regen and Stim ally bonus stop the same tick; back from Triage's wave-end return; no regen in the break (G19) | U | |
| TP-m4-61 | Q-114 | ally out, Triage up next to the body | wait | the out ally gains 0 HP; returns at return HP only | U | |
| TP-m4-62 | Q-114 | solo Triage with Stim, second wind | go down | during the down: self regen and Stim self off; back at stand-up (§11.10) | U | |
| TP-m4-63 | Q-114 | Triage + ally with Reactive Plating, lifesteal, Myo 3 | 30 s in range, no hits | effect log: no `on-hurt`, no heal-pickup or heal events; HP ≤ max | U | |
| TP-m4-64 | Q-114 | Escape: Triage exited on the pad | ally on the floor at 5 u / 7 u | 5 u regens, 7 u doesn't (§11.11: support effects work) | U | |
| TP-m4-65 | Q-114 | 2P, Triage dropped ("Continue without P1") | next tick | the ally's aura modifiers removed; none left behind | U | |
| TP-m4-66 | Q-114 | Stim Injectors; Overclocked ally in range, 60 s | play | ally rate +10% × (1 + SP) ≤ +25%; more heat/s; vent latch and 300 f lockout hold | U | |
| TP-m4-67 | Q-114 | Stim; ally with Attack Drone; ally in range, drone 8 u away | play | drone fires at the owner's live rate (owner's position counts, §5.6) | U | |
| TP-m4-68 | Q-114 | Triage replaces Stim Injectors (Arms) | next wave | self and ally attack-speed aura gone | U | |
| TP-m4-69 | Q-114 | Sightline, pad, Railgun + SMG | Aiming; Grace frames 1–12; frame 13 (fallback); RT Focus | +25% damage and +10% crit on Aiming, Grace and Focus hits only; fallback base; SMG −25% always | U (scripted input) | |
| TP-m4-70 | Q-114 | Sightline, KB+M | LMB held; released 12 / 13 f; cursor moved with LMB up | bonus while held and 12 f after; never from moving the mouse alone | U, M | |
| TP-m4-71 | Q-114 | pad "trigger fires" on | stick past deadzone, RT up; then RT held | stick only = fallback (dim line), no bonus; RT held = bonus | U, M | |
| TP-m4-72 | Q-114 | Sightline + Spotter Lens; Cryo Grenade lob, a slow projectile | fire by hand, release before impact; fire on fallback, aim before impact | damage, crit and mark all follow the hit's origin state, the same way (G16) | U | |
| TP-m4-73 | Q-114 | Sightline with Attack Drone, Spore Pod, Acid Sprayer pools | play | −25% on drone shots and cloud ticks; aimed pools per G16 | U | |
| TP-m4-74 | Q-114 | Sightline with Coilgun | hand-aimed hits; fallback hits | net per G17 (proposal +12.5% / −12.5%); crit +5% hand-aimed | U | |
| TP-m4-75 | Q-114 | Sightline + Hydra Gland | hand-aimed parent shot | extra shots get the hand-aimed bonus at ×0.35 base; never mark | U | |
| TP-m4-76 | Q-114 | Spotter Lens | hand-aimed crit on A, then on B; non-crit; fallback crit; Ricochet bounce, chain jump, reaction crit | A's Lens mark ends as B is marked; the others never mark | U | |
| TP-m4-77 | Q-114 | 2P on a boss: Lens + Flare mark + Cryo 3 Brittle | stack all | one mark (strongest); mark + Brittle ≤ +60% | U | |
| TP-m4-78 | Q-114 | 4 Sightlines with Lens, one boss | all crit | one mark instance on the boss; vulnerability never above +60% | U | |
| TP-m4-79 | Q-114 | Railgun pierces 3, 2 crit | one shot | exactly one Lens mark, per G18 (last qualifying hit) | U | |
| TP-m4-80 | 8 | Baseline (Adaptive Cortex + Focus) kills the Warden, fresh profile | end run | Steady Hand once; Sightline unlocked; "P1 completed Steady Hand"; NEW UNLOCK; next run Spotter Lens offered only to Sightline | U, M | |
| TP-m4-81 | 8 | Neural 2 via Focus ×2; Neural 1 after replacing Hydra Gland; Neural 2 only after the Warden; Warden withdrawn | end | stacked counts (same as the set bonus, G20); the others not met; "Best: Neural n/2" | U | |
| TP-m4-82 | 8 | hand-built `RunResult` (no World, no content) | `Evaluate` | same verdict as the real run; reads nothing else (contract test) | U | |
| TP-m4-83 | 8 | P1 Neural 2, P2 Cryo 2 at the Warden kill | end | both complete; two cards in a fixed order (G21); TP-m4-43 focus rule after the last | U, M | |
| TP-m4-84 | 7 | balance 100 | buy Triage in the Lab | Triage + Stim Injectors from the next run, never mid-run; toast per G21 | U, M | |
| TP-m4-85 | 6 | fresh profile, then a Warden kill with Neural 1 | open select | Triage 🔒 "research 100"; Sightline 🔒 "Steady Hand · Not attempted yet" → "Best: Neural 1/2" | S, M | |
| TP-m4-86 | 6 | all unlocked, 4P Triage + Sightline + Baseline + Bulwark; then fresh | 50 seeds, offer log | Stim Injectors only to Triage, Spotter Lens only to Sightline; neither on a fresh profile | H | |
| TP-m4-87 | 6 | lint: "fresh + Triage", "fresh + Sightline" | `validate` | ≥ 3 implants and ≥ 3 serums each; Spore Pod and Railgun `start` | V | |
| TP-m4-88 | 10 | sweeps | solo Normal clear rate Triage / Sightline vs Baseline; Normal 4P turtle | in the character band; team regen ≤ 30% of damage taken per wave | H (report) | |
| TP-m4-89 | Q-114 | golden + 50 seeds; a 4P Triage + Sightline replay | run, verify | hashes unchanged without them; replay bit-for-bit | H | |

## Edge cases
| ID | Case | Expected | Verify |
|---|---|---|---|
| E01 | Profile file read-only, locked by another process (OneDrive / antivirus), disk full | no crash; results "couldn't save · will retry"; Lab per G10; profile stays dirty | U (fault hook), M |
| E02 | Process killed mid-save (`.tmp` left) and between results and save (G12) | next load uses the main file or `.bak`; stray `.tmp` ignored; nothing half-written | U, M |
| E03 | 0-byte file, truncated JSON, wrong types, negative `researchData`, missing `version` | corrupt path or per-field clamp to ≥ 0; never a crash | U |
| E04 | Unparseable file from a newer build | treated as corrupt, copy kept aside (no data loss) | U |
| E05 | **Downgrade:** the M3 export opens a v2 profile (it has no newer-version guard) | known issue: playtest guide says use a separate profile; G04 diff lint for later releases | M, known-issues |
| E06 | Saved `run.difficulty` and challenge from a removed add-on | Normal + toast; challenge dormant; both return with the add-on | U |
| E07 | Rounding table (G02): Easy 0.70 × 45 = 32; 0.75 × 9 = 6.75 → 7 then floor 10; Hard 1.4 × 65 = 91 | exact half-up at every multiplier in its range | U (property) |
| E08 | `researchMultiplier` 0 (practice fixture) | 0 on a clear; loss per G03 decision | U |
| E09 | `research add 2147483647` twice | clamp, no overflow or negative | U |
| E10 | Two devices confirm the same card in one frame; hold + press-twice | one purchase, second gets "already unlocked" | U, M |
| E11 | Mid-run `unlock`, `lock`, `research add`, `challenge complete` | next break's offers unchanged (snapshot); next run / Retry / Same team again rebuilds it | U, M |
| E12 | Verify a replay after unlocking everything, after `profile fresh`, with no profile file | bit-for-bit each time (replays never read the live profile) | H |
| E13 | Debug `give` of a locked weapon mid-run | run tainted; hints, fusion and results don't crash | M |
| E14 | Warden killed on the wipe tick (objective beats wipe); Cryo 2 held by an out player; holder dropped via "Continue without Pn" before the kill; Cryo 2 via stacked serum | Cleared → counts; out holder counts; dropped holder doesn't; stacked serum per G09 | U |
| E15 | Challenge reward already unlocked (debug `unlock`) | completes, no NEW card, no error | U |
| E16 | Mode × count clamps: Hard 4P elite chance at the 0.25 clamp; elite speed at `enemySpeedCap`; Easy Purge quota rounding (min 1); heal `maxPerWave` rounding up; Easy 4P revive pool 5 | per the stacking table; clamp warnings from the lint | U, V |
| E17 | Telegraph floors: every attack × every mode ≥ 24 f (objective 60 f); `ceil`; Bloater fuse floor on the total; Sniper track + lock each scaled; a warning that doesn't fit (G08) | never below the floor; unclamped-below warns | V |
| E18 | 130% text at 4P break, Lab page 2, results with NEW UNLOCK card; damage numbers in a crowded 4P Hard wave | fits; numbers readable, not overlapping HUD | S, M |
| E19 | Change settings on a read-only profile (G01) | apply live; not saved; one notice | M |
| E20 | Non-English OS culture (de-DE decimal comma) | profile dates, settings numbers and research round-trip identically | U |
| E21 | `profile fresh` | writes a temp profile; the real file untouched without confirm | U, M |
| E22 | Sightline's pad unplugged while aiming; reconnect | no stuck Aiming state: no bonus while gone (BUG-0010 overlay); idle → fallback on return | U, M |
| E23 | Stick magnitude 0.24 / 0.26 at deadzone 0.25; per-player deadzone changed | Aiming only past that player's deadzone | U |
| E24 | Steam Deck right stick and trackpad aim | same classification as a pad stick | M |
| E25 | Aim assist pulls a hand-aimed shot onto a target | still hand-aimed (bonus, can mark) | U |
| E26 | Lens crit on a vent, terminal, Hunt target, Lockdown core, Warden in the immune breather (G18) | per answer (proposal: enemies only; no new mark while immune) | U |
| E27 | Lens holder out; Lens replaced mid-run | existing mark runs to expiry; no new marks; replace clears the Lens key | U |
| E28 | Lens crit on a target holding an equal or stronger Flare mark (G18) | per answer; vulnerability never doubles | U |
| E29 | Regen on the objective-met tick, wave-end pull-in, break, boss immune breather (G19) | live wave ticks only | U |
| E30 | Regen 0.5 HP/s = 1/120 HP per tick | HP number floors; no flicker; hash stable | U, S |
| E31 | `challenge complete challenge/steady-hand`; then `challenge reset`; then `lock character/sightline` | unlocked + run tainted; reset keeps the unlock (G21); `lock` relocks | U |
| E32 | 4P, all four Triage (duplicates allowed) | each gets max(self, best ally) (G15); 4 rings don't hide telegraphs | U, M |

## Co-op and input matrix (pairwise selection)
| ID | Players | Devices | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|
| R1 | 1 | KB+M | — | just joined | select: difficulty change | toast names the editor; countdown restarts on launch |
| R2 | 2 | Xbox + PlayStation | — | both ready | P2 changes difficulty during P1's countdown | countdown cancelled + toast; ready kept |
| R3 | 4 | Xbox, PS, Switch Pro, generic | two pads swapped | ready | two Start presses same frame in run setup | the first device edits; no double toggle |
| R4 | 3 | KB+M + 2 pads | hotplug in | just joined | P3 presses A on locked Triage | not readied; others unaffected; Y opens Unlock page |
| R5 | 4 | all pads | — | ready | all Random, 2 unlocked | only unlocked, duplicates ok |
| R6 | 2 | Steam Deck + Switch Pro | unplug during a boss | P2 Cryo 2, "Continue without P2" | Warden kill by P1 (Cryo 1) | not completed (P2 not in the snapshot); research unaffected |
| R7 | 4 | mixed pads | — | P3 out at the kill, Cryo 2 | Warden kill | completed; "■ P3 completed Cold Storage" |
| R8 | 1 | pad | unplug mid-wave | out (second wind 2) | Easy wave | disconnect overlay (BUG-0010); second charge spent once |
| R9 | 2 | KB+M + Xbox | — | both | results NEW UNLOCK card, P2 mashes A | first press only closes the card; focus on CHARACTER SELECT; no Retry |
| R10 | 3 | 2 pads + KB | unplug mid-hold | — | Lab: P1 holds UNLOCK, P2 moves focus | hold cancels (move or unplug); no purchase; toast |
| R11 | 1 | Steam Deck | — | — | Lab press-twice at 0.29 / 0.3 / 1.5 / 1.51 s | buys only inside 0.3–1.5 s |
| R12 | 4 | mixed + KB+M | hotplug in | just joined | break, text 130% | join prompt and shared strip fit |
| R13 | 4 | all pads | two pads swapped | alive | Hard boss phase change | mode unchanged; nothing shows difficulty in the wave |
| R14 | 3 | PS + generic + KB+M | unplug mid-shop | alive | Easy break | overlay works; revive pool shows 4 |
| R15 | 1 | KB+M | — | alive | wave | Sightline: LMB released for 12 / 13 f → bonus only through frame 12 |
| R16 | 2 | Xbox + PlayStation | unplug mid-wave (Sightline's pad) | alive, aiming | wave | overlay; on reconnect starts idle, no bonus while gone (E22) |
| R17 | 3 | Switch Pro + generic + Steam Deck | — | Triage out | wave end | ally regen stopped while out; return HP only; no regen in the break |
| R18 | 4 | all pads, 2 Triages | two pads swapped | alive | boss phase change | auras follow players, not devices; strongest per ally; rings readable at the camera wall |
| R19 | 4 | KB+M + 3 pads | unplug mid-shop | Triage just took Stim Injectors | shop | pick kept; aura live from the next wave's first tick |
| R20 | 2 | Steam Deck + Xbox | — | Triage exited on the pad | Escape | ally on the floor within 6 u regens; outside doesn't |

## Interaction charters
| Charter | Time box | Focus combos | Pass bar |
|---|---|---|---|
| **C1 Profile torture** | 60 min | kill the process during save; read-only attribute; file open in an editor; every corrupt variant; v3 file; add-on add/remove ×3 with unlocks, a challenge and a saved difficulty; real M3 v1 profiles; M3 export on a v2 file (E05) | nothing lost except by the documented rules; every case tells the player; no crash |
| **C2 Research and unlock exploits** | 45 min | clear W1 then wipe in W2 at each mode (time it with menus, G03); Retry loops; every console command for taint (G11); scenario runs; double-buy; challenge reward already owned; research near int max | no path earns more per minute than clearing on the same mode; tainted and scenario runs change nothing |
| **C3 Difficulty × stacking and ownership** | 60 min | Hard enemy damage on projectiles that change owner and on `on-hurt` outputs (Reactive Plating, Myo 3); Easy telegraphs × chill/freeze/stun on a wind-up; elite speed × chill (G07); Hard 4P Hunt elites × objective HP; heal-drop stat at Easy to the 50% clamp; Easy 4P revive pool | one rule per pair, as registered (G07); caps hold; no telegraph under its floor |
| **C4 Support and precision** (Q-114) | 60 min | 2–4 Triages with mixed Support power; Triage + Bulwark + Stim turtle on Hard 4P; Stim × Overclocked × Adrenal ×3; Sightline aim-state flicking (stick, LMB, "trigger fires", RT focus) with Railgun, Cryo Grenade, Coilgun, Hydra Gland; Lens + Flare + Brittle on the Warden; 4 Sightlines on one boss | auras never sum; caps hold (1.2 HP/s, +25%, +60%, crit 100%); bonus and mark always agree on "hand-aimed" (G16); one Lens mark per player |

## Automation candidates
| # | Kind | What | Cases |
|---|---|---|---|
| A1 | Unit | `ProfileStore`: v1 fixtures, dormant in every field, newer = bytes unchanged, corrupt variants, IO fault hook, culture | 04–07, E01–E04, E20 |
| A2 | Unit | Research formula table + property test: every multiplier step in its range × raw 0–300 vs exact rational half-up (G02) | 22–24, E07–E09 |
| A3 | Unit | `Apply` purity + scenario/tainted deep-equal | 09, 10 |
| A4 | Unit | `ProfileRules.Unlock` reason table + atomic with a failing store | 36–39, E10 |
| A5 | Unit | Challenge contract + Cold Storage table (E14 rows, set-bonus query G09) | 42–46, E14, E15 |
| A6 | Unit | `RunScaling` table: every knob × mode × 1–4P; Normal = identity | 14–17, E16 |
| A7 | Headless | golden + 50-seed hashes at Normal with no snapshot | 01, 13 |
| A8 | Headless | `run --difficulty <each> --players 1,4 --seeds 50 --unlocks fresh --offer-log`: 0 crashes, 0 stalls, 0 locked offers | 30 |
| A9 | Headless | replay verify under a swapped / missing profile; content-hash warning (G06) | 20, E12 |
| A10 | Data lint | difficulty rules 1–7; unlock rules + G13; telegraph × modes; release-diff `start` lint (G04); palette lint | 21, 28, 51, E17 |
| A11 | Self-test | select with locked tiles, results with research + NEW UNLOCK, Lab (fresh / all / read-only), Settings; every screen × 100/115/130 × 1–4P with the fit probe; flash log assert | 25, 29, 35, 40, 47–50 |
| A12 | Runner sweep | Issue 10 bands per mode, ordering, research per minute incl. a `wipe-at <slot>` bot policy | 52, 53, G03 |
| A13 | Unit | Aura table: self / ally / range edge / two holders / out / down / dropped / replaced, per stat (regen, attack speed, DR) | 55–68, E32 |
| A14 | Unit | Aim-state × bonus × Lens table: Aiming, Grace 1–12/13, Focus, Fallback, "trigger fires", in-flight state change (G16), hybrid (G17) | 69–79, E22–E28 |
| A15 | Unit | Steady Hand contract test from hand-built `RunResult`s (G20) | 80–83, E31 |

## Debug tooling needed
Spec'd: `research add`, `unlock`, `lock`, `challenge complete|reset`, `profile fresh`; runner `--god`, `--force-branch`, `--hashes` (built).
| Tool | Purpose | Cases |
|---|---|---|
| Runner `--difficulty <id>`, `--unlocks all\|fresh\|<file>`, `--offer-log` (every offered ID per break) | A8, G05 | 13, 30 |
| Runner bot policy `--wipe-at <slot>` | floor farming (G03) | 52, C2 |
| `--profile <path>` for exports + `profile show` (balance, unlocks, dormant, read-only, dirty) | fixtures, C1 | 04–07, E19 |
| Store fault hook (`--profile-fault save-fail\|slow`) | atomicity and save failure | 39, E01 |
| `challenge eval <id>` (dry run on the last `RunResult`, prints, doesn't write) | challenge checks without taint | 43–46 |
| F3 rows: resolved `RunScaling` (budget, HP, damage, a sample telegraph, revive pool), `Available` count, `tainted` | see what the sim used | 14–17, E11 |
| Self-test `--text-scale <n>` + fit probe; `Feedback.Flash` log (G14) | accessibility oracles | 48, 50 |
| F3 row per player: aim state (Aiming / Grace n / Focus / Fallback); per hit "hand-aimed y/n" for the bonus and the Lens | G16 oracle | 69–74 |
| `stats` lists aura sources (stat, value, from Pn, self/ally) | two-Triage and range checks | 56–59, E32 |
| Mark log: target, owner, source key, expiry, replaced-by | Lens `maxActive` | 76–79, E26–E28 |
| Runner scripted aim input (`--aim-script`: state per frame) | aim-state table without a pad | 69–72 |

## Regression additions
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-m4-04/06/07 | Profile | migrate v1; newer save never written; corrupt recovers | A1 (to build) |
| TP-m4-10 | Profile | scenario/tainted runs change nothing | A3 (to build) |
| TP-m4-13 | Difficulty | Normal = pre-M4 golden; 50-seed hashes | A7 |
| TP-m4-16/E17 | Difficulty | telegraph floors at every mode | A10 lint |
| TP-m4-22/E07 | Research | formula + exact rounding | A2 |
| TP-m4-30 | Unlocks | no locked offer, 50 seeds × 3 modes | A8 |
| TP-m4-36–39 | Lab | purchase atomic; reasons | A4 |
| TP-m4-43/44 | Challenge | Cold Storage met / missed | A5 |
| TP-m4-50 | Accessibility | every screen fits at 130%, 1–4P | A11 |
| TP-m4-58, E32 | Auras | same-stat auras never sum | A13 |
| TP-m4-69, 72 | Aiming | hand-aimed gate incl. the grace edge and in-flight shots | A14 |
| TP-m4-76 | Spotter Lens | one Lens mark per player | A14 |
| TP-m4-80/81 | Challenge | Steady Hand met / missed | A15 |
| R9, R10 | Input | NEW UNLOCK card swallows the first press; Lab hold cancel on unplug | manual |
