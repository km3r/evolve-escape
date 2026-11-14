# Test plan: M4 Meta + difficulty

Status: Proposed · Owner: qa-lead · Last updated: 2026-11-14 · Verdict: Not run

Spec: `docs/plan/issues/m4-meta-difficulty.md` (Issues 1–11; Issue 2 Done, Issue 3 in build), `content/meta/meta-unlocks.md`, `difficulty.md` § Base modes, `ui-ux.md` §20 (all Proposed). User questions: Q-112 to Q-118 (open).

**Scope:** profile v2, `RunResult` + `ProfileRules.Apply`, research data, locked content + `WorldSetup.Available`, the Lab, challenges (Cold Storage), Easy / Normal / Hard + `RunScaling`, accessibility subset, Issue 10 sweeps. **Out of scope:** ascension, pause/abandon UI (A4), 2P+ marker revives (M5), colour-blind modes, 150% text.
**Verify codes:** U = xUnit · H = headless runner · V = data lint · S = engine self-test · M = manual (exported build, console, F3). ✓ = already automated.
**Expected values follow the recommendations** of Q-112 (a), Q-113 (a), Q-114 (a), Q-115 (a), Q-116 (a), Q-117 (a), Q-118 (a). If the user picks otherwise, change only the rows tagged with that Q.
**Exit (Ready):** U/H/V/S green; golden + 50-seed hashes unchanged at Normal; A8 sweep (3 modes × 1P/4P × 50 seeds, fresh unlocks) with 0 crashes, 0 stalls and 0 locked offers; no open S1/S2; G01–G05 settled; charters C1–C3 run with findings filed; Issue 10 report filed.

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

**User decisions this plan depends on** (no new entries): Q-112 (Hard knobs: 14, 53), Q-113 (income: 14, 53), Q-114 (starters: 29, 43, 54), Q-115 (locked weapons: 28, 30), Q-116 (palette: 52), Q-117 (text steps: 51), Q-118 (buy in select: 33).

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
| TP-m4-29 | 6 | fresh profile | open select | Baseline, Bulwark playable; Overclocked 🔒 research 100; Cryo Failure 🔒 Cold Storage, "Not attempted yet" (Q-114) | S, M | |
| TP-m4-30 | 6 | fresh unlocks | 50 seeds × 1P/4P × each mode | no locked ID in shop, level/starting/item picks, branch rewards, special-shop card, recipe hints, Help | H (offer log) | |
| TP-m4-31 | 6 | unlock `weapon/auto-shotgun` | next run | offered; replay records the snapshot | U, H | |
| TP-m4-32 | 6 | 2 unlocked, 4P all Random | launch | only unlocked, duplicates ok; "?" tile "of 2" | U, S | |
| TP-m4-33 | 6 | locked tile | A; Y | A: bump + hint, never readied; Y: Details on the Unlock page; no buy in select (Q-118) | S, M | |
| TP-m4-34 | 6 | Cryo Failure locked/unlocked | picks for her | Shard Spine follows her; recipes exist only when both parents are available | U | |
| TP-m4-35 | 7 | menu | open LAB | tabs + locked counts, ✔ on empty kinds, order on entry, 6 per page, no wrap | S, M | |
| TP-m4-36 | 7 | affordable card | hold A 0.5 s; tap + tap 0.3–1.5 s | deduct + unlock + save at once; toast "· saved"; cards don't move; NEW | U, M | |
| TP-m4-37 | 7 | balance = cost; cost − 1 | buy | 0 left; refused "Need 1 more", ring never starts | U, M | |
| TP-m4-38 | 7 | challenge-only card; already unlocked | try to buy | refused with the reason (G10) | U | |
| TP-m4-39 | 7 | store fails on save (fault hook) | buy | nothing spent, nothing unlocked, toast (G10) | U | |
| TP-m4-40 | 7 | read-only profile | open Lab | "(read-only)"; every UNLOCK Off; holds don't start | S, M | |
| TP-m4-41 | 7 | NEW cards | focus each; hover in select | NEW cleared and saved | U, M | |
| TP-m4-42 | 8 | challenge fixture from an add-on | load | appears in CHALLENGES with no code change; contract test passes | U | |
| TP-m4-43 | 8 | Warden **killed**, a player Cryo 2-set at its wave end | end run (any outcome) | completes once; Cryo Failure unlocked; results line + NEW UNLOCK card; focus starts on CHARACTER SELECT | U, M | |
| TP-m4-44 | 8 | Warden withdrawn (Cryo 3); killed with Cryo 1; Cryo 2 only after the Warden | end | not completed; "Best: Cryo n/2" updates to the best at a kill; never "failed" | U | |
| TP-m4-45 | 8 | completed | meet it again | no second completion, card or NEW | U | |
| TP-m4-46 | 8 | plug-in missing (add-on removed) | end runs | progress kept, not evaluated, no crash | U | |
| TP-m4-47 | 9 | Settings | LB/RB tabs; change each row; Reset all | live apply + preview; saved; reset covers both pages | S, M | |
| TP-m4-48 | 9 | flash reduction off/on | play the §20.7.2 effect list | every row as specced; never a full-screen flash at either setting | S (flash log), M | |
| TP-m4-49 | 9 | reduced motion on | 4P wave + break + results | decorative motion gone; telegraph fronts, projectiles, dash, camera unchanged | M | |
| TP-m4-50 | 9 | text 100 / 115 / 130 (Q-117) | every screen × 1–4P | no overflow, no scrolling; numbers, prices, costs, verbs, warnings never truncated | S (fit probe), M | |
| TP-m4-51 | 9 | palette data (Q-116) | lint | player pairs ΔE2000 ≥ 15 in every simulation; Y steps ≥ 0.10; hostile vs players checked | V | |
| TP-m4-52 | 10 | anchors per mode | sweeps | in band; ordering +10 points; research per run ascending; G03 per minute | H (report) | |
| TP-m4-53 | 10 | — | runs to each unlock | first unlock run 2–3; Overclocked run 4–6; all in 8–12 | H (report) | |
| TP-m4-54 | 11 | exported build, fresh profile | playtest guide | first unlock, every mode, Cold Storage, Lab | M | |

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

## Co-op and input matrix (pairwise selection)
| ID | Players | Devices | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|
| R1 | 1 | KB+M | — | just joined | select: difficulty change | toast names the editor; countdown restarts on launch |
| R2 | 2 | Xbox + PlayStation | — | both ready | P2 changes difficulty during P1's countdown | countdown cancelled + toast; ready kept |
| R3 | 4 | Xbox, PS, Switch Pro, generic | two pads swapped | ready | two Start presses same frame in run setup | the first device edits; no double toggle |
| R4 | 3 | KB+M + 2 pads | hotplug in | just joined | P3 presses A on locked Overclocked | not readied; others unaffected; Y opens Unlock page |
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

## Interaction charters
| Charter | Time box | Focus combos | Pass bar |
|---|---|---|---|
| **C1 Profile torture** | 60 min | kill the process during save; read-only attribute; file open in an editor; every corrupt variant; v3 file; add-on add/remove ×3 with unlocks, a challenge and a saved difficulty; real M3 v1 profiles; M3 export on a v2 file (E05) | nothing lost except by the documented rules; every case tells the player; no crash |
| **C2 Research and unlock exploits** | 45 min | clear W1 then wipe in W2 at each mode (time it with menus, G03); Retry loops; every console command for taint (G11); scenario runs; double-buy; challenge reward already owned; research near int max | no path earns more per minute than clearing on the same mode; tainted and scenario runs change nothing |
| **C3 Difficulty × stacking and ownership** | 60 min | Hard enemy damage on projectiles that change owner and on `on-hurt` outputs (Reactive Plating, Myo 3); Easy telegraphs × chill/freeze/stun on a wind-up; elite speed × chill (G07); Hard 4P Hunt elites × objective HP; heal-drop stat at Easy to the 50% clamp; Easy 4P revive pool | one rule per pair, as registered (G07); caps hold; no telegraph under its floor |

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
| R9, R10 | Input | NEW UNLOCK card swallows the first press; Lab hold cancel on unplug | manual |
