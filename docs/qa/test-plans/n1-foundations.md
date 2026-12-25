# Test plan: N1 Foundations

Status: Approved (user, 2026-12-11) · Owner: qa-lead · Last updated: 2026-12-11 · Verdict: Not run

Spec: `docs/plan/n1-foundations-prd.md`, `docs/plan/issues/n1-foundations.md` (Issues 2–29) · ADR-0004 (rev. 2026-11-24) · `combat-and-controls.md` "Aimed vs idle fallback, third pass" · `weapons.md` "Plain shot vs hand shot" · `content/bosses/warden-unit.md` + `lockdown-ai.md` "Pattern form (N1)" · `levels-and-bosses.md` "Boss pattern vocabulary", "Arena features and layouts for Issue 6" · `interactions.md` §16 · `ui-ux.md` §23–24 · `ui/design-system.md` · `art/style-guide.md` §18 (all Proposed 2026-11-24).
Related: `regression.md`, `known-issues.md`, `test-plans/m5-coop.md`, `pause-menu.md`. Open user questions this plan depends on: Q-175 (spike clear-rate bar), Q-176 (port as coded), Q-177 (Synapse Relay), Q-178 (font).

**Scope:** N1's seams (tooling, ports, registries, lints, runner, art gate, UI system) plus the two player-facing changes (aimed fallback, elements pass 1) and the load order. N1 must play Biome 1 **the same** except Issues 23, 24 and 29. **Out of scope:** new content, the N2 screen rebuild, final audio, Steam Input.
**Verify codes:** U = xUnit · H = headless runner · V = `validate` / data lint · C = a `check.ps1` step · S = engine self-test probe · P = `--screenshot` / contact sheet (agent looks) · M = manual (exported build, real devices, a person). ✓ = automated today (test named).
**Exit (Ready):** `check.ps1` green on `n1`; golden changes only where this plan expects them (§ Goldens rules), each with a note; port bar met for both bosses (or the user ruled on a fail); every U/S candidate marked "add" below exists; matrix rows M01–M16 run; charters C1–C7 run; no open S1/S2; Issue 27 debrief routed.

## Spec gaps found
Route each to its owner (not written into their docs).
| ID | Gap | Proposal | Owner | Cases |
|---|---|---|---|---|
| G01 | **Two vocabularies for one port.** ADR-0004 §2/§8: `pick: first`, `maxRepeat`, `gapFrames`, `idle`, `piece/sweep-beam`, `piece/ram-charge`, `piece/hazard-stripes`, `piece/door-pattern`, `target/not-last`, `target/spread`. Boss specs: `priority`, `maxStreak`, `gapTicks`, `between`, `verb/charge`, `spawn-area motion`, `piece/target-rotation`, `piece/stripe-field`, `piece/feature-deck`, `piece/revive-path-doors`, `piece/occupied-sector-spawns`. Spike check 3 ("≤ 2 beyond §8") gives a different count under each list | ADR §8 is the one ID list; the boss specs map to it in one table. Freeze the §8 baseline **before** Issue 8 starts, so the count is honest | tech-architect + level-boss-designer | 08-03, 09-03 |
| G02 | **Channels missing from ADR §4:** the specs need `windowLeft`, `syncNeed`, `syncArmed`, `phase`, `breather`. Also ADR splits `channel/jammed` from `vuln`, so the jammed lean **stops** playing during Overheat: a visible change the port rule (Q-176) forbids | Add the five channels; for the port, set `jammed` on Overheat too (as coded), then fix to spec after the port | tech-architect | R-W-14, R-L-20 |
| G03 | **Two clocks due on one tick.** ADR: `everySeconds` clocks "queue" (TBD). Lockdown code: priority order purge-after-window → timed purge → deploy → live floor → sweep, and nothing for 60 + 180 f after a live floor | ADR states: due clocks run in list order, the live-floor lockout is a step (`wait`), and a contract test pins the order | tech-architect | R-L-12 |
| G04 | **Golden coverage gaps.** `fixtures/m6/goldens.json` has 1P and 4P only, one case per boss (god, 7,200 ticks). The A-dependent branches (Warden pods 2 / 3, sync need at A = 2 and 3, door interval) never run at 2P/3P, and nobody checks the cases reach P3 or Meltdown. ADR and PRD both say "per boss phase" | Add `boss-2p`, `boss-3p`, `lockdown-ai-2p`, `lockdown-ai-3p`; add per-phase cases started with a `boss phase <n>` console line (tooling T1); the suite fails if a boss case doesn't reach its last phase | tech-architect (qa asks) | 03-04, 03-05 |
| G05 | **How kill time is measured** isn't defined: god or profile bots, median over all seeds or cleared runs only. A cleared-only median under `human-normal` is biased when the clear rates differ | Kill time: `--god`, 50 seeds × 1–4P, median over all (every seed clears). Clear rate: `--profile human-normal`, no god. Both arms on **one commit, one run** | tech-architect | Port § bar |
| G06 | **Lob sight rule with two targets:** the nearest enemy is behind cover and a farther one is in sight. Throw at the visible one, or hold? A2 only covers "the only enemy is hidden" | Retarget to the nearest in sight (the `NearestEnemies` clear-shot rule); hold only if none is | combat-designer | 23-03 |
| G07 | **Aim state across wave start, the break, pause and a reconnect** isn't stated (only "out → revive starts Idle silently") | Every wave starts Idle with no cue; pause and the disconnect overlay freeze grace; after a resume the stick is re-read, and a flip plays its normal cue | combat-designer | 23-08, 23-09 |
| G08 | Cue anti-spam: third pass says `minGapFrames` 20, the second-pass table 15 f | One value in `feedback.json`; the test reads it | combat-designer + audio-designer | 23-07 |
| G09 | **Issue 29 checks only 1P and 4P**, and the 33 ms hitch budget names no machine | Probe at 1–4P; measure the hitch on the iGPU bench profile at 1280×800 (`bench.ps1 -GpuIndex 1`), the Deck stand-in | ui-ux-designer | 29-01, 29-06 |
| G10 | **H1 "per player, once per profile"** on a couch with one shared profile: does P2 still see it after P1 did? | Track it per profile **and** per character slot of that session: a player who hasn't seen it this session sees it, once per profile per slot (assumption); or say plainly "first player only" | ui-ux-designer + systems-designer | 24-07 |
| G11 | **Issue 24 scope vs the PRD.** The issue text lists sparks, readout and hint; §16 adds number changes (F5) and an affinity plug-in (F6). The PRD says "N1 changes no balance numbers on purpose", while Issue 27 allows "the aimed and elements changes" | game-director confirms F5 and F6 are in Issue 24. Either way, new fields must default to neutral (0, off) so the frozen fixture goldens hold, and the number changes go only into `base` | game-director | 24-09 |
| G12 | **Issue 24's acceptance has no bar:** "identifiable by shape alone in a greyscale 4P screenshot" | A 4P greyscale sheet with one of each element and reaction, labels hidden; a reviewer names ≥ 9 of 10 (assumption); plus a dHash distinctness lint on isolated spark renders (as icon lint 16) | systems-designer + art-director | 24-02 |
| G13 | **Replay summary has no build ID.** It records `simVersion` and the content fingerprint, but not the tag or commit, so a balance agent can't tell which runner verifies a playtest replay | Add `build` (`git describe`, baked at export) to the summary | tech-architect | 02-08 |
| G14 | **`check.ps1` can't be broken on purpose** without editing code or data, so "non-zero when any step fails" can't be re-tested. Also open (design-system TBD for QA): does `ui-matrix` run on every check? | Add `-Fault <step>` (forces that step to fail, for the harness test only). **QA answer:** `ui-matrix -Smoke` (gallery, 1P and 4P, 1280×800, 130%) in every `check.ps1`; the full matrix before every tag and nightly when it exists | tech-architect | 03-02, 21-01 |
| G15 | **"Same screenshots" has no baseline.** Issues 6, 7, 8 and 9 compare against "the legacy shots", which nobody has recorded | Record a baseline set on the `playtest-m6` tag (same seeds and ticks, 4P, max zoom, 1280×800): Hold, Lockdown, Escape, Warden per phase and attack, Lockdown AI per phase, each deployable weapon. Store one accepted sheet (Q-122) | qa-lead (this plan) | PT-07 |
| G16 | **`--boss <id> --phase n`**: does phase *n* run its `onEnter` (Warden P2 deploy) and skip the breather? | Yes to `onEnter`, no breather (the screenshot needs the attacks); stated in Issue 13 | tech-architect | 13-04 |
| G17 | **Replay save has no error path.** `Main.SaveReplay` calls `ReplayArchive.Save` with no try/catch; a read-only folder, a full disk or a replay held open by another program (`Prune`'s `File.Delete` on Windows) would throw on the results frame | Catch, log and toast "replay not saved"; never block results or the next run | main session | 02-06 |

## Cases per issue
One row per case. **F** = functional, **E** = edge. "add" in Verify = an automation candidate that doesn't exist yet.

### Issue 28: Git LFS migration (done locally; the force-push waits for the user)
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 28-01 | F | After the user's force-push: fresh clone with `git lfs install` | binaries smudged; build, tests, self-test, export, one 4P screenshot pass | M (once) |
| 28-02 | E | Clone **without** LFS installed | `.glb` opens as a pointer; README's `git lfs pull` fixes it; `validate` or the import names the file instead of a vague load error (assumption) | M |
| 28-03 | F | Commit a new `.glb` / `.ogg` in a fresh worktree | stored as an LFS object (`git lfs ls-files`) | M |
| 28-04 | F | Size lint | moved into `check.ps1` `size` | C ✓ |

### Issue 2: Keep every replay, plus a run summary (built)
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 02-01 | F | Three runs in a row | 3 replay + summary pairs + `last.replay.json`; each verifies | U ✓ `ThreeRunsInARow_…` |
| 02-02 | F | Cap 20, 21 sessions; cap 0 | the oldest **pair** goes, never `last.replay.json`; 0 keeps all | U ✓ `Cap_DropsTheOldestPairs…` |
| 02-03 | E | Two sessions in the same second (fast Retry) | second gets `-2`; nothing overwritten | U add (`FreeStem` collision) |
| 02-04 | E | Run ends, then the window closes | the same pair is rewritten, no third file | U ✓ `SavingTheSameSessionAgain…` |
| 02-05 | E | Results per path: clear, lose, abandon, Retry, Restart from pause, close mid-run, sim crash | `result` = cleared / lost / abandoned / running; a crash leaves the crash bundle **and** a pair | U (outcomes) add; M (close, crash) |
| 02-06 | E | Folder read-only; a replay held open by an editor during `Prune`; disk full | the run and results go on; an error is logged (G17) | M; U add once G17 lands |
| 02-07 | E | Demo, `--replay` and self-test sessions | write only `last.replay.json`; nothing in the archive | S add |
| 02-08 | F | Summary fields | fingerprint = `validate`'s; `simVersion`; characters by slot; difficulty; `debug` true after any console line; `ticks` excludes pause; (G13) build | U add |
| 02-09 | E | A full 4P Biome 1 run (~35 min) | replay verifies; file size logged (assumption: well under the 10 MB lint) | M on the tag |

### Issue 3: Frozen fixture pack, goldens, `check.ps1` (built; verify)
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 03-01 | F | `pwsh game/tools/check.ps1` on `n1` | exit 0; every step listed with time | C |
| 03-02 | F | Break each step once (G14 `-Fault`) | exit 1; the other steps still run and report; an unknown step name exits 2 | M today → add a harness test |
| 03-03 | F | Change a number in `content/base` | fixture goldens unchanged; `golden` (base) changes | U add: the goldens loader reads only `--fixture` |
| 03-04 | E | Edit a file inside `fixtures/m6` by accident | a clear "fixture changed: fingerprint X ≠ A7D3…" error, not a wall of hash diffs | H add |
| 03-05 | E | Boss cases' coverage (G04) | each boss case reaches its last phase; 2P and 3P boss cases exist | H add |
| 03-06 | F | Git Bash via `pwsh`; `-Skip "a,b"`; `-Only goldens,size` | as documented | M |
| 03-07 | E | A hung test; a fresh checkout without `.godot/imported` | fails after 3 min; imports first, then passes | M |
| 03-08 | E | Run time | per-step seconds recorded; whole run ≤ 10 min (assumption) so agents run it per issue | M (record) |

### Issue 4: `SimMath`
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 04-01 | F | A raw `MathF.Sin` added to `Evolve.Core` | the lint test fails and names file and line | U add |
| 04-02 | F | Goldens and `golden-hash.txt` | unchanged | C |
| 04-03 | F | `run --run run/biome-1 --seeds 50 --players 2 --god --hashes` (and 3P) before vs after | no seed hash differs (covers 2P/3P, which the goldens don't) | H |
| 04-04 | E | Overloads (float/double), `Atan2` argument order, `Pow` with 0 and negatives | `SimMath` = raw call bit-for-bit on a sample grid (Windows) | U add |

### Issue 5: Cue event
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 05-01 | F | Warden P2/P3; Lockdown P2/P3/Meltdown | named `Cue` events on the same tick as today's `Mechanic 10+n` | U add |
| 05-02 | F | Source lint | no `10+n` amounts left | U add |
| 05-03 | F | Add-on fixture fires a custom cue from data | presentation and audio resolve it by ID | U (`AddonTests`) + S |
| 05-04 | E | Unknown cue ID; a cue with no subscriber; a cue during the breather or pause | validate error; silent, no error; plays on the tick it fires (pause: none fire) | V, U |
| 05-05 | F | Goldens | unchanged (assumption: events aren't hashed; if they are, this is a deliberate update) | C |
| 05-06 | F | Phase banner and phase sound | same frame as before | S log + M |

### Issue 6: Arena features and layouts
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 06-01 | F | Goldens `hold-*`, `lockdown-*`, `escape-*` **and `lockdown-ai-*`** (its doors move too) | unchanged | C |
| 06-02 | F | 4P screenshots: gas, doors (drop 60 f / rise 90 f warnings), live floor | match the G15 baseline | P |
| 06-03 | F | Add-on data-only feature in a bot wave | plays, no core edit | U (`AddonTests`) |
| 06-04 | F | Old wave files with inline coordinates; layout references; an unknown layout name | both load; error `file › field › message` | V, U |
| 06-05 | E | Feature cap (32): the 33rd | fails in tests; dropped + logged at runtime | U |
| 06-06 | E | Owner ends (Meltdown, boss dies) | its features end the same tick (`EndHazardStripes` rule) | U |
| 06-07 | E | Door rises on: a player, two players, a downed player's marker, a reviver mid-channel, an enemy | push-out + 8 dmg as today; marker and revive behave as M5 (`ReviveDoorTests`) | U ✓ (port) |
| 06-08 | E | Zone damage during a dash | lands (ignores i-frames) | U |
| 06-09 | E | Flow field at go-live; shots through doors (`blocksShots` false); purge and sweep through doors | current; pass; pass | U |
| 06-10 | E | `warningFrames` below the floor at the fastest scaling (Hard, 4P) | validate fails | V |
| 06-11 | F | Perf: `bench.ps1 -Run w5-hold`, `lockdown-ai` | within the baseline (`performance-baselines.md`) | H (bench) |

### Issue 7: Generic deployable store
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 07-01 | F | Goldens + `run --hashes` 2P/3P | unchanged | C, H |
| 07-02 | F | Drone, mine, lob weapons (incl. Cryoflare Beacon) at 4P | same look and behaviour (G15 baseline) | P |
| 07-03 | F | Add-on new deployable kind from data | plays | U |
| 07-04 | E | Mine cap; wave end; owner out; owner left (`leave`); fusing the weapon that owns live deployables; pause | as today (pure move); known issues stay as they are (arming mines don't detonate on a mark) | U ✓ existing (`CryoflareBeacon_…`) + add per row |

### Issues 8–9: boss ports
See **Port regression checklist** below; these are the extra cases.
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 08-01 | F | Pattern Warden in the override test pack | determinism: same hash twice; its replay verifies | U add |
| 08-02 | F | Spike bar checks 1–2 | per Q-175 (rows in the Port section) | H add (`compare`, T2) |
| 08-03 | F | Vocabulary count (check 3) | ≤ 2 beyond the frozen §8 list (G01); every piece passes the "no boss name" lint | U (registry lint) |
| 08-04 | F | Each piece's contract test (ADR §3 list: determinism, unknown params, `Validate` never throws, declared outcomes only, floor, `Interrupt` cleans up, no start while `CanStartAttack` is false) | pass | U add |
| 08-05 | F | Validator §9 rules, one failing fixture each (shape not in the table, `on` key not an outcome, `ref` cycle, `byUp` length 3, attacking `idle`, unknown channel) | each fails with `file › field › message` | V add |
| 08-06 | E | Threshold crossed mid-wind-up, mid-charge, mid-ring | interrupt: telegraph gone, idle, gap ≥ 30 f, an async ring already started still finishes or ends (state which: today's code) | U |
| 08-07 | F | Failing the bar | issue stops; an `open-questions.md` entry; nothing decided in the issue | M (review) |
| 09-01 | F | `LockdownAiTests`, `ReviveDoorTests`, `BossTests`, M5 co-op tests ported | same assertions; the test diff is reviewed so no assertion is loosened or deleted | U ✓ + M review |
| 09-02 | F | Data-only boss in the add-on fixture | plays a bot wave with no core edit | U |
| 09-03 | F | Issue 9 reuses ≥ 1 Warden piece | yes (G01 decides which) | U (registry) |
| 09-04 | F | No per-boss C# class or `EnemyState` boss field left | source test fails on `Shelled`, `VulnBonus`, `WardenBehaviour`… | U add |
| 09-05 | F | `contentFormat` +1 migration | `base`, `fixtures/m6` and the add-on fixture all migrate by the tool, not by hand; old-format files load with a migration note | U, V |
| 09-06 | F | Boss goldens changed once | only `boss-*` and `lockdown-ai-*` IDs change; `SimVersion` bumped; note in `goldens.json` | C (see Goldens rules) |

### Issue 10: Small registries
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 10-01 | F | Rename a base character, weapon and slot role in a fixture copy | only data edits; validate, tests, select and `--demo` work | U add (fixture) |
| 10-02 | F | `IsNone` reward | vote, results and the reward path as before | U |
| 10-03 | E | `defaults.json` names a missing ID | validate error | V |
| 10-04 | F | Goldens | unchanged | C |

### Issue 11: Presentation and interaction lints
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 11-01 | F | A typo'd presentation field | `file › field › message`, exit 2 (runner and headless client) | V, U add |
| 11-02 | F | An ID with no model and no `"greybox": true`; the G9 orbiting cube as a fixture | both fail | U add |
| 11-03 | F | SFX and icon coverage | each missing one is named | V |
| 11-04 | F | `tags.json` ↔ `interactions.md` §1 | an undocumented tag fails; a doc-only tag warns | U add |
| 11-05 | F | An aimed weapon whose hand and plain shots are identical (weapons.md lint ask) | warning | V add |
| 11-06 | E | Add-on presentation overrides; `greybox` true **and** a model present | validated too; warning | V |

### Issue 12: `interactions.md` by system
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 12-01 | F | Issue 11 lint vs the regrouped doc | passes | C (`validate`) |
| 12-02 | F | Run the generator twice | second run changes nothing | C add ("generated rows up to date") |
| 12-03 | F | No rule lost | the set of matrix-row keys (A × B) before ⊆ after; hand-written prose untouched; systems-designer reviews the diff | H add (script) + M |

### Issue 13: Scaffolding and preview
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 13-01 | F | `new weapon test-gun` | data, greybox presentation, spec stub, interactions row; validate passes; shows in `--gallery weapons` | H + S add |
| 13-02 | F | `--boss warden-unit --phase 2` | starts in phase 2 in the self-test | S add |
| 13-03 | E | `new` with an existing name, a bad kind, a non-kebab name | exit 2; nothing written or overwritten | H |
| 13-04 | E | `--phase 0`, Lockdown Meltdown, out of range; at 4P | runs `onEnter`, no breather (G16); out of range exits 2 | S |
| 13-05 | F | Gallery count | screenshots = registry count per kind | S add |

### Issue 14: Balance runner
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 14-01 | F | `--jobs 1` vs `--jobs 16`, same seeds | identical per-seed results and hashes (order-independent output) | H add |
| 14-02 | F | JSONL | one line per run; schema test; parses | U add |
| 14-03 | F | Each policy (greedy-DPS, tag-focused, fusion-seeking, random) | contract test: deterministic, legal commands only, rerolls/sells/locks/charges/trades used | U add |
| 14-04 | E | `--profile a,b` at 4P | exit 2 with a message | H |
| 14-05 | F | `odds` vs `shop_odds_model.py` on the slice pool | same numbers, then the Python copy retires | H (once) |
| 14-06 | F | 1,800 runs, 16 cores | under ~20 min (record the time) | H (timed) |
| 14-07 | E | One job crashes | its crash bundle written; the others finish; exit 3 | H add |

### Issue 15: Bot v1 and warn-only bands (after the playtest)
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 15-01 | F | v1 vs the playtest summaries | inside the band, CIs reported; fewer than 10 runs flagged as weak data (assumption) | H report |
| 15-02 | F | +30% weapon damage in a temp content copy | a band **warning**; `check.ps1` still exits 0 | C |
| 15-03 | E | Calibrating on summaries from the tag's sim while `n1` has 23/24 | the report names which sim produced each band | M (review) |

### Issues 16–18: Art gate, review tool, golden set
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 16-01 | F | Each of the 20 lints (style guide §18) | one failing fixture asset per lint, and it fails | U add (assetgen tests) |
| 16-02 | F | Every shipped asset | passes or has a waiver row (asset, lint, reason, approver, date) | H add (assetgen) |
| 16-03 | E | Waiver missing a field; waiver for an asset that no longer fails | fails; warns (stale waiver) | U |
| 16-04 | E | Change a reserved colour in `palette.json` | the lint follows (no private copy) | U |
| 16-05 | E | Same asset twice; gpushare broker down | same result; a step that needs the GPU fails loudly, never passes silently, and no GPU work runs outside gpushare | U, M |
| 17-01 | F | One existing batch (slice weapons) end to end | sheet, lint results, review log entry, ledger updated | M |
| 17-02 | E | Reply parsing: a typo'd asset name, a duplicate, a missing verdict | rejected with a message; nothing logged half-way | U add |
| 17-03 | F | Q-122 | working shots gitignored; one accepted pair committed; size lint passes | C |
| 18-01 | F | Golden set (Lunger, Warden, icon sheet) | renders into every review sheet | P |

### Issues 19–22: UI system
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 19-01 | F | ADR-0006 | Proposed; matches Q-166 (a); covers 4 cursors, font rendering, string-key path | M (review) |
| 20-01 | F | Colour literals in `client/src/Ui/` | none (source lint) | U add |
| 20-02 | F | "Tokens change no pixels" | before/after screenshot diff of a fixed screen set is identical except the listed 22 px reflows | P add (pixel diff) |
| 20-03 | F | Text-size lint at 100/115/130 with the 22 px floor | passes | S ✓ (fit probe; floor 18 → 22) |
| 20-04 | F | A new element or strain glyph | data edit only | U add (fixture) |
| 20-05 | F | Unknown token; contrast pairs; ΔE rules | validate fails / passes per table | V add |
| 20-06 | E | Exported build | glyphs render (runtime SVG in export templates); font + `OFL.txt` shipped | C (export) + P |
| 20-07 | E | 4K | text crisp (MSDF or oversampling) | P |
| 21-01 | F | Gallery under `ui-matrix` | passes (G14: smoke every check, full before tags) | C / H |
| 21-02 | F | Register a fixture screen and break section | no enum edit | U add |
| 21-03 | F | **Cover before swap** for every router transition | no frame shows neither screen (the Issue 29 probe, generalised) | S add |
| 21-04 | F | Quadrant solver: 1–4P × 16:10 / 16:9 / 21:9 / 4:3 × safe 0–5% × text 100–130 | no overlap; size classes per `ui-ux.md` §5.2 | U add |
| 21-05 | F | Every component state in the gallery | count rendered = states listed | S add |
| 21-06 | E | 4 cursors at once (`--keys` per slot) | each slot moves only its own focus; mouse moves only the KBM slot (BUG-0009 rules) | S add |
| 21-07 | E | An injected over-long string | `ui-matrix` fails (proves the probe bites) | H add |
| 21-08 | E | Old `--menu-keys`, `--select-keys`, `--ui-keys` | still work as aliases | S |
| 22-01 | F | Each mock-up | contact sheet at 1P and 4P; passes the fit pass | P + H |

### Issue 23: Aimed vs idle fallback
Maps the spec's A1–A9; extra edges added.
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 23-01 | F | A1 cone: 5 enemies in a 30° fan at 3 u | fallback ≤ `fallbackTargets`, all within `fallbackHalfAngleDegrees` of the lock; by hand up to `targets`; hybrid auto parts unchanged | U add |
| 23-02 | F | A2 lob: the only enemy behind a wall | fallback: no throw, weapon stays ready; by hand: lands behind | U add |
| 23-03 | E | Lob: nearest hidden, farther visible (G06) | per G06 | U add |
| 23-04 | F | A3 plain shot per weapon (Railgun 1 vs 5, Flare no mark, Grenade core 0, Acid 0 pools in 3 s, Napalm Toxic only) | as listed | U (extend existing) |
| 23-05 | F | A4 state machine | one `AimState`=hand event at T; fallback at R + `aimGraceTicks` + 1; KBM only with LMB; out player none; a flick inside grace none | U add |
| 23-06 | F | A5 sound keys | fallback → `shot/fallback/<id>` → `shot/fallback`; `SoundCoverage` includes it | U add |
| 23-07 | F | A6 rate-neutral over 600 ticks per state (TP-m1-12–15, rescale, volleys); cue `minGapFrames` (G08) | counts match; jitter at the deadzone makes no cue chatter | U |
| 23-08 | E | Pause or disconnect overlay during grace (G07) | grace frozen; resume re-reads the stick | U add |
| 23-09 | E | Wave end while Live; next wave start; revive | starts Idle, silent | U add |
| 23-10 | E | Railgun with attack speed so the hand cooldown < `chargeFillFrames` | fill starts at once; no negative or skipped glint | S add |
| 23-11 | E | Hybrid (Coilgun, Shatter Baton, Cryoflare Beacon) | Live/Idle cues only; no pattern change, no rate penalty | U |
| 23-12 | E | "Trigger fires" option: stick past the deadzone, RT up | Idle, dim line α 0.3; RT → Live | U + S |
| 23-13 | F | A7 scripted 1P flip | on the event frame: indicator + reticle ↔ AUTO ring; fallback projectile scale/trail read `aimState`; held weapon pitch changes | S add |
| 23-14 | F | A8 contact sheet, 4 bots, max zoom 1280×800 | cues ≥ 3 px line and 12 px reticle; Live and Idle differ in greyscale | P (human look) |
| 23-15 | F | A9 goldens + bands | updated once with a note (only cases with aimed weapons change); bands re-run, warn-only | C, H |
| 23-16 | M | Observer test and couch question | ≥ 18/20 correct calls; "can you tell when your gun is yours?" | M (playtest) |

### Issue 24: Elements pass 1
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 24-01 | F | Spark on each hit that adds stacks (fallback shots included); none when `statusEvery` skips | per §16.3 | U (event) + S |
| 24-02 | F | Greyscale 4P sheet, labels hidden (G12) | ≥ 9/10 named by shape; spark dHash lint passes | P + M; U add (dHash) |
| 24-03 | E | Spark throttle 6 f per enemy per element; screen cap 32 at 4P | oldest dropped; never over the cap | S add (count probe) |
| 24-04 | F | Flash lint; flash reduction at 60% | passes | S ✓ (flash rules) |
| 24-05 | F | Layered statuses: burn + corrode on one crowd enemy and one model enemy | both visible, no averaged tint | P |
| 24-06 | F | Readout: name popup in the trigger's colour; combo pips at 2P+; never at 1P; `reaction/combo` ≤ 1 per 20 f | as §16.4; the Reaction event carries the owner bitmask | U (bitmask) + P |
| 24-07 | F | H1 hint: first element per player; never pauses; once per profile (G10) | per G10 | S add |
| 24-08 | F | §16.5 numbers (if in scope, G11): chill 0.10, jolt 2 × 0.3, Weaken 0.03 / stack, Thermal shock 1.0, floor 10 × tier | unit vectors per row incl. T4, E2, weaponless T1, Volt 3 raw hit, pool cap +60% | U add |
| 24-09 | E | New fields absent (fixture pack) | neutral defaults: fixture goldens unchanged | C |
| 24-10 | F | `affinity/element-complement` | applies only with exactly 1 distinct element; bounded by `targetShare` / `maxMultiplier` | U add; H (offer share ≤ ~50%) |
| 24-11 | F | Help line (F8); `verb` + `blurb` on cards; every element row has both | text right; lint fails a missing field | V add + P |

### Issue 25: Linux export and Steamworks spike
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 25-01 | F | Linux preset in the export step | exports headless | C |
| 25-02 | F | Goldens + one playtest replay on Linux (WSL / Proton) | hashes match Windows, or the drift is logged against Issue 4 | H (once) |
| 25-03 | E | Case-sensitive paths; CRLF content files | load on Linux | H |
| 25-04 | F | Spike note | recommends a binding; licence questions go to the user | M (review) |

### Issue 26: Audio buses and sliders (after the user listens)
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 26-01 | F | Effects / Interface buses; sliders per Q-146 | persist in the profile; rows are data | U + S |
| 26-02 | E | Slider 0; `--mute`; 4P voice caps | silent bus; mute wins; caps hold | S + M |

### Issue 27: Balance pass and playtest
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 27-01 | F | `/balance-pass` | no band shift except Issues 23/24; port rows within the bar | H report |
| 27-02 | F | The whole regression list and this plan's additions | pass | C + M |
| 27-03 | F | Play session + `/playtest-debrief` | findings routed | M |

### Issue 29: New-game load order
From `ui-ux.md` §23.5, extended to 2P and 3P (G09).
| ID | Kind | Case | Expected | Verify |
|---|---|---|---|---|
| 29-01 | F | Frame-order probe: launch from select at 1–4P | every pre-reveal frame has select or the opaque backdrop over the world; no HUD, objective line or HP bars before the reveal; no gap frame | S add |
| 29-02 | F | Old arena: Retry after a run that ended on W2 Hold; Pause › Restart; Results › Same team again | no pre-reveal frame draws the world | S add |
| 29-03 | F | Pixel check on frames +1 and +30 (1P right of the build column; 4P centre cross; 2P/3P the strip) | within 2 per channel of `surface.0` | S add |
| 29-04 | F | Reveal tick = the sim leaving the prep break | goldens unchanged (presentation only) | C |
| 29-05 | E | Pad unplugged in PREP; pause in PREP; a scenario that skips prep (`run goto`); a character with no starting picks | overlay over the backdrop, reveal waits; backdrop stays; backdrop then fade; focus on READY | S + M |
| 29-06 | F | Hitch log from the reveal through the WAVE 1 intro | no frame over 33 ms on the iGPU bench at 1280×800 (G09) | H (bench) |
| 29-07 | E | 130% text at 4P | backdrop line steps to 22 px, then drops the arena name; never under a panel | P |
| 29-08 | E | Real input (BUG-0007 path): physical A/Enter on title → select → launch | same as the probe | M |

## Port regression checklist (Issues 8–9)
**Rule (Q-176 recommended (b)):** the pattern plays the boss **as coded today**, quirks included. A row "fixed to spec" during the port is a failure, not a bonus. Spec fixes come later as their own change.

### How the bar is measured
| Check | Method | Pass |
|---|---|---|
| Same commit | legacy and pattern in **one build**: pattern via the override test pack (`--content`); both arms in one runner invocation (tooling T2) | — |
| Noise floor first (A/A) | legacy vs legacy on two disjoint seed sets (seeds 1–50 vs 51–100), 1–4P | records the natural spread of clear count and median kill time; reported beside the result |
| Clear rate | `run --wave wave/warden-unit --seeds 50 --players 1,2,3,4 --profile human-normal` (no god), Normal; plus `--run run/biome-1 --seeds 50 --players 1,4` | **Q-175 open.** (a) recommended: within ±2 of 50 per count. (b) identical per seed: can't pass (RNG order differs), so (b) = fail by design. (c) ±5 pp. **QA note:** with two independent 50-seed samples at a mid clear rate (~50%), the difference has an SD of about 5 runs, so (a) can fail a correct port most of the time. (a) is only sound if the A/A spread is ≤ ±2; otherwise use 200 seeds, or a bar of "within the A/A spread" |
| Kill time | the same seeds with `--god` (every seed kills, no survivorship bias), median per count | within ±5% per count (G05), **and** each phase's median duration within ±10% (assumption), so two errors can't cancel out |
| Freeze the baseline | before Issue 9 deletes the legacy code: save the legacy per-seed JSONL (Issue 14) as `fixtures/m6/boss-baseline-<boss>.jsonl` | Issue 9 compares against the file |
| Screenshots | 4P, max zoom, 1280×800; each phase, each attack's wind-up and strike frame; side by side with G15 | same shapes, sizes and poses (reviewer, not pixel-exact) |

### Warden Unit (Issue 8)
| ID | Must stay the same | How |
|---|---|---|
| R-W-01 | HP 2400 × `hpByPlayers` 1 / 1.8 / 2.6 / 3.3 (N, not A); phases 1.0 / 0.65 / 0.35, armor 5 / 5 / 0; breather 120 f, shielded, no adds, behaviours paused | U |
| R-W-02 | Pick: Sweep if the nearest up player is in clear shot and ≤ 12 u, else Charge; a 3rd same pick flips **regardless of its condition** | U |
| R-W-03 | Gaps 45 / 45 / 30 f; walk during gaps, hold in wind-up, active and recovery | U |
| R-W-04 | Deploy on P1 start and after the P2 breather, **before** the attack-token check: pods 1 / 2 / 3 / 3 by A at deploy, free points ≥ 4 u, 45 f marker, **no impact hit** | U (M5 `BossTests` ✓) |
| R-W-05 | Sweep: arc r 12, half 90° / 135°, 40 f; 72 / 90 f turn; 18 dmg once per player; **passes through pillars** | U + P |
| R-W-06 | P3 twin sweep: 2 beams at 180°, each its own telegraph (hit-once keys per telegraph) | U |
| R-W-07 | Overheat +25% for 60 f after a sweep; hold 60 f | U |
| R-W-08 | Charge: line 2.4 wide to the first shot-blocking wall or pillar (≤ 26 − radius); 45 f wind-up; 16 u/s ignoring slows; 28 dmg once per player per link | U |
| R-W-09 | Outcomes: wall (lane < max − 0.1, no cover broken) → +50% Jammed 90 f, hold 90; cover → pillar breaks, flow field rebuilds, hold 40; none → hold 30 | U (three fixtures) |
| R-W-10 | P3 chain: 2 links (data), 30 f re-aim, recovery only after the last link; the outcome reported is the last link's | U |
| R-W-11 | Targets: charge never the same player twice in a row at A ≥ 2; a chain covers min(A, links); out players skipped; A = 1 always the same player | U (M5 tests ✓, ported) |
| R-W-12 | Shock ring P2–P3: r 1.5 → 10 at 9 u/s (~57 f), band ±0.5, 16 dmg; the recovery lasts until the ring ends | U |
| R-W-13 | Threshold mid-attack: interrupt → idle, gap ≥ 30 f; wind-ups scale through the same difficulty path; every wind-up ≥ 24 f at Hard 4P | U + V |
| R-W-14 | Rig: gait on `leg_0`/`leg_1`, `arm_ram` and `arm_baton` poses by attack ID, jammed lean **also during Overheat** (G02) | P |
| R-W-15 | Limits soft 100 s / hard 150 s (withdraw); `boss-start` spawn; HP bar, phase cue and sound (Issue 5) | U + S |
| R-W-16 | Draw order: enemy-AI stream, one free point per pod | U (replay of the pattern verifies) |

### Lockdown AI (Issue 9)
| ID | Must stay the same | How |
|---|---|---|
| R-L-01 | HP 4500 × `hpByPlayers`; phases 1.0 / 0.7 / 0.35 / 0.1; breather 120 f; never moves; displace immune; intro 8 s; limits 180 / 240 s | U |
| R-L-02 | P1: one terminal, first the farthest from the team centre, then clockwise; window 7 s; relight 2 s; override damage 60 | U (`LockdownAiTests` ✓) |
| R-L-03 | P2: line rises (90 f warning) on entry; light all 4; sync over 2 sectors; window 8 s (A = 1: 7 s); line drops 60 f, down 3 s, the other line rises; terminals relight on its warning tick | U |
| R-L-04 | P3: full cross, 4 quadrants, window 8 s (7 s solo), plus the door deck | U |
| R-L-05 | Sync need `max(1, min(A, sectors) − stallDrops)`, A latched at the lowest since light-up; never raised mid-cycle; table A = 0–4 × sectors 1/2/4 × stallDrops 0–3 | U (contract table) |
| R-L-06 | Sync window by A at the first arm: none / 3 / 4 / 4 s; fail → disarm all, +1 s (cap +4), every 3 fails `stallDrops` +1, relight 1.5 s; a success resets the streak and stallDrops | U ✓ |
| R-L-07 | Meltdown: terminals cleared, shell closed, every segment drops (60 f), revive holds cleared, 121 f, then open for good; live-floor bands end | U |
| R-L-08 | Door deck: weighted (`single` 3, `pair` 2, `ring` 1, `hub` 1), never the same twice in a row, waits until all segments are up (revive holds too), then 5–7 s at A = 1 else 8–12 s | U |
| R-L-09 | Doors: block bodies, not shots; push-out + 8 dmg on rise; flow field current at go-live | U |
| R-L-10 | Revive path doors (2P+): neighbouring quadrant opens one arm, opposite opens two via the closer neighbour, ≤ 6 s; overlap with a pattern keeps the segment down | U (`ReviveDoorTests` ✓) |
| R-L-11 | Add vents weighted by up players per sector; downed bodies don't count; all equal when nobody is up; pool Crawler / Guard / Lunger for the whole fight (as coded) | U |
| R-L-12 | Attack priority on a shared tick: purge after window → timed purge → deploy → live floor → sweep; 30 f gap; no attack token (G03) | U |
| R-L-13 | Purge ring after a window from P3, **and right after the P3 and Meltdown breathers** (latched flag, as coded); r 2 → 24 at 12 u/s, 25 dmg, passes doors | U |
| R-L-14 | Timed purge every 5 s in Meltdown only | U |
| R-L-15 | Turret deploy every 16 / 16 / 20 / 0 s; pods 1 / 2 / 2 / 3 by A; ≥ 4 u; 10-dmg owner-less impact r 1.2; 45 f | U |
| R-L-16 | Live floor P3 only, every 10 s; quadrant of the player nearest the core; ≥ 2 safe lanes ≥ 2 u per quadrant; 7 dmg/tick; hurts enemies, no kill credit or drops; 60 f warning, 180 f live, nothing else meanwhile | U |
| R-L-17 | Sweep laser every 5.5 / 5.5 / 7 / 5.5 s: arc r 24, half 60°, 40 f, 120° over 60 f, 18 dmg, passes doors | U |
| R-L-18 | Clock resets: sweep at its end; deploy at its start; clock C (live floor + timed purge) at start; a threshold bumps the sweep clock up to 30 | U |
| R-L-19 | Tick order: phase change → segments → revive doors → deck → cycle → zones → vents | U (hash per phase, once updated) |
| R-L-20 | Iris: petals ease open, creep with `windowLeft` in the last second, fast slam; lamps while shut; core dark / hot 1 Hz pulse / 4 Hz flicker in the last second / 2-frame white flash on open; one petal skewed from P2; sync pips | P + S |
| R-L-21 | Dead path removed: `segmentDropEvery`, `maxSegmentsDown` (no effect with base data) | U (validate rejects them after the format bump) |

### Goldens rules (all issues)
- **Pure moves keep every hash:** Issues 4, 5, 6, 7, 10, 11, 12, 13, 14, 20, 21, 29 (and 8, since the pattern Warden lives only in a test pack). Both `goldens` (fixture) and `golden` (base) unchanged, plus `run --hashes` at 2P and 3P (the goldens don't cover them).
- **Deliberate changes:** Issue 23 (aimed cases), Issue 24 (only if the code defaults aren't neutral, G11), Issue 9 (boss cases, once, `SimVersion` +1, format migration). Update with `goldens --update --only <prefix> --note "<issue>: why"`. Any case outside the expected prefixes that changes is a bug, not part of the update.
- `fixtures/m6` changes only through the migration tool (Issue 9); never hand-edited (03-04 guards it).
- The playtest replays stay verifiable with the `playtest-m6` tag's runner, not `n1`'s.

## Co-op and input matrix (pairwise)
`ui-matrix` covers the full players × resolution × text size × colour product automatically (Issues 21–22; screens, not devices). The manual rows below cover what it can't: devices, device events, player state and timing. Pairwise over players × device (all 16 pairs once), with text size and resolution spread so each player count and each device sees 100, 115 and 130%.
Devices: **X** all Xbox pads · **K** keyboard + mouse (P1) + pads · **B** mixed brands (PS5, Switch Pro, generic) · **D** Steam Deck built-in controls (+ external pads), 1280×800. Q-179 (user, 2026-12-21): a Windows handheld stands in for the Deck when they get to it. Until then use a 1280×800 window with `--fake-pads`. The handheld is 1080p and much faster, so keep the 1280×800 window for layout and the iGPU bench for performance.
| ID | Issues | P | Dev | Text | Resolution | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|---|---|---|
| M01 | 29 | 1 | X | 100 | 1920×1080 | none | alive | select → PREP → reveal | no stage pixel before the reveal; picks focused |
| M02 | 23 | 1 | K | 115 | 1280×800 | mouse moves with LMB up, then held, then released | alive | wave | Live only while LMB held; grace 12 f; cues once per flip |
| M03 | 29 | 1 | B (PS5) | 130 | 3840×2160 | unplug in PREP, replug | — | PREP | overlay over the backdrop; reveal waits; PS glyphs |
| M04 | 23, 24 | 1 | D | 130 | 1280×800 | none | alive | boss phase change | Live/Idle readable on the 7" screen; sparks readable; cues ≥ min px |
| M05 | 23 | 2 | X | 130 | 1280×800 | unplug P2 mid-wave while Live | alive | wave | pause holds grace; on replug P2 resumes per G07 |
| M06 | 29 | 2 | K | 100 | 3840×2160 | none | — | Results › Retry after W2 Hold | old arena never drawn |
| M07 | 24 | 2 | B | 115 | 1920×1080 | none | P2 being revived | wave | combo pips name only the up contributors; H1 for each player (G10) |
| M08 | 29, 21 | 2 | D | 100 | 1280×800 | two pads swapped in PREP | — | PREP | each slot keeps its own panel and focus |
| M09 | 29 | 3 | X | 115 | 3840×2160 | none | — | Pause › Restart | PREP backdrop; 3P quadrant + shared quadrant |
| M10 | 23 | 3 | K | 130 | 1280×800 | none | P3 out → revived | wave, then wave end | out: no cues, no sound; revive and next wave start Idle, silent |
| M11 | 21 | 3 | B | 100 | 1920×1080 | hotplug a 4th pad in the gallery | — | menu | gallery input unaffected; glyphs per device |
| M12 | 23 | 3 | D | 115 | 1280×800 | "trigger fires" on for P2 only | alive | wave | P2's dim line is Idle; others normal |
| M13 | 23, 24 | 4 | X | 130 | 1280×800 | none | alive | wave, max zoom | ≤ 8 brackets, 4 reticles; own shots findable by colour; sparks capped |
| M14 | 29 | 4 | K | 100 | 1920×1080 | KBM P1 readies with Enter, pads with A | just joined (Same team again) | PREP | no gap frame; KBM hints keycaps |
| M15 | 23, 24 | 4 | B | 115 | 3840×2160 | unplug P4 during the boss | alive | boss phase change | overlay; cues hidden while paused; reaction readout resumes |
| M16 | 21, 29 | 4 | D | 130 | 1280×800 | none | alive | PREP and break | 22 px floor holds; backdrop line drops the arena name; no overflow |

## Interaction charters (exploratory)
Each with the F3 overlay (damage breakdown, proc log) and `god all on` where survival isn't the point.
| Charter | Time box | Focus combos | Watch for |
|---|---|---|---|
| C1 Floor × fast triggers | 45 min | Spore Pod cloud + Incinerator (S-1), T1 vs T4; Acid Sprayer + a Thermal fill; Frost Treads (weaponless T1 floor) | Combust per victim ≤ 2/s; spreads snapshot the floored base; per-victim blast cap |
| C2 Team Weaken on bosses | 45 min | 4P corrode + mark + Brittle + Warden Overheat/Jammed (`channel/vuln` after Issue 9) + Cryo 3 | the +60% pool cap holds with the boss channel in the pool; 4P TTK |
| C3 Chains and Shatter | 30 min | Tesla Coil with 2 base jumps + Volt 2/3 + Synapse Relay (Q-177) on frozen packs | 3-jump cap; chain hits don't Shatter at the floor; the wasted jump is visible or not |
| C4 Ownership | 45 min | combo pips from: mines and drones (Issue 7 store), Frostbite patch, Conduct spread, an **out** or **left** player's stacks, Cryoflare Beacon flares | the bitmask names the original owner; no pip for a left player (assumption; confirm); credit unchanged |
| C5 Fallback × elements | 30 min | idle Incinerator / Acid narrow jet vs status stacks; Napalm Lance idle = Toxic only, so no idle self-Combust; Cryo Grenade sight rule + Cryo-Lattice; H1 from a fallback shot | sparks on fallback shots; stack rates drop with the jet as balance expects |
| C6 Fallback × aimed readers | 45 min | Neural 2/3, Focus Serum, Sightline, Spotter Lens, Steady Hand, Hydra Gland with cones; deployables carrying the origin flag (G16, Acid pools) | the hit's origin flag decides, not the current state; a Live flip mid-volley drops the follow-up |
| C7 Input chaos | 30 min | 4P: KBM + 3 brands, "trigger fires" mixed, swap pads during grace, unplug mid-volley, all four on Railguns at max zoom | no stuck Live state; cue voices ≤ 1 per player; no lost RT focus after a reconnect |

## Automation candidates (first ones to add)
1. **Golden scope and coverage** (03-04, 03-05, G04): fixture fingerprint guard, 2P/3P boss cases, per-phase boss cases, "reached the last phase" assertion, `--update --only` scoping.
2. **Port comparison harness** (T2): legacy vs pattern in one run with an A/A noise row, per-phase medians, baseline JSONL frozen before Issue 9.
3. **Frame-order probe** (29-01 to 29-03), then generalised to every router transition (21-03).
4. **Issue 23 tests** A1–A6 (23-01 to 23-09) and the A7 self-test probe (23-13).
5. **`check.ps1 -Fault`** harness test (03-02).
6. **Contract tests** per piece, target, feature kind and bot policy (08-04, 14-03); validator §9 failing fixtures (08-05).

## Debug tooling needed
| # | Tool | For |
|---|---|---|
| T1 | `boss phase <n>` console line (sim command, recorded), available **in Issue 8**, before Issue 13's `--boss --phase` | per-phase goldens, screenshots, G04 |
| T2 | runner `compare --a <content> --b <content> --wave <id> --seeds N --players 1..4 [--god] [--profile p]`: clear count, median kill time and per-phase medians per arm, with an A/A option | the port bar |
| T3 | F3 rows: aim state per player + last flip tick; channels per boss; feature instances (kind, state, owner, timers); spark count vs cap | 23, 8–9, 6, 24 |
| T4 | `--fake-unplug <slot>:<seconds>` (like `--fake-hitch`) | M03, M05, M15 in the self-test |
| T5 | scripted right stick: `--aim-script "<slot>:<tick>:live|idle"` and a per-slot `HandAimShare` for bots in the client | A7, A8 contact sheet |
| T6 | `check.ps1 -Fault <step>` | 03-02 |
| T7 | `goldens` prints changed case IDs, and `--update` refuses an unscoped update when more than one prefix changes (assumption) | Goldens rules |

## `playtest-m6` build check (before the couch playtest)
On the tagged commit, in the **exported** build.
| ID | Check | Pass |
|---|---|---|
| PT-01 | `check.ps1` on the tag commit | all steps pass; goldens recorded on this commit (re-record if 23 landed after Issue 3) |
| PT-02 | Three sessions in the exported build: a full run, an abandon from pause, a Retry | 3 replay + summary pairs + `last.replay.json`; each verifies with the **tag's** `evolve-runner replay` |
| PT-03 | One 2P physical-pad session (one unplug and replug inside it) | replay verifies; summary has 2 players, both characters, the right result |
| PT-04 | Summary fields vs the build | fingerprint = `validate`'s on the tag; `simVersion` noted; `debug` false for clean runs |
| PT-05 | Replay folder | the path is in the playtest brief; cap = 100; nothing older is deleted during the session |
| PT-06 | Regression list "every build" line + BUG-0007/0008 physical-input rows | pass; known issues updated for the tag |
| PT-07 | G15 baseline screenshots recorded on the tag | stored for Issues 6–9 |
| PT-08 | If Issue 23 is in: 23-01 to 23-15; M02 and M05 by hand; cue volume audible over the SFX-branch mix | pass; else the tag ships without it (Q-174) |
| PT-09 | If Issue 29 is in: 29-01 to 29-04 and 29-08 | pass; else ships without it |
| PT-10 | Record the tag SHA, content fingerprint and `simVersion` in the playtest brief | done (G13 until a `build` field exists) |

## Regression additions (once shipped)
`regression.md` gets: 02-01/02/05 (replays kept), 03-01 (check green), 03-04, the Goldens rules line, R-W-04/09/11, R-L-05/06/10/13, 23-05/14 (aim state and the contact sheet), 24-02/06, 29-01/02 (frame order), 21-03 (router cover), and M05/M15 (unplug while Live, during the boss) as manual rows.
