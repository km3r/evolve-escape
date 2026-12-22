# N1 Foundations: issues

Parent PRD: `docs/plan/n1-foundations-prd.md` · Phase outline: `docs/plan/next-phase-roadmap.md` §3 · Created: 2026-11-21 · **Breakdown Approved by the user 2026-11-21**

Numbers are IDs; the table is in working order (A → D, see **Working order** below). N1 changes seams, not content: Biome 1 must play the same at the end, except for the aimed-feel and elements polish.

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`, rule 9).
- **Pure moves keep the golden hashes.** A deliberate behaviour change updates them on purpose, with a note in the issue.
- Each issue keeps `check.ps1` green (once Issue 3 lands), plus the add-on fixture, the registry lint, the bot runner and the engine self-test.
- **Branches (no SFX conflicts):** `claude/m6-sfx-8d4b71` is not merged (the user hasn't listened yet), and many issues touch its files (`Main.cs`, `Feedback/*`, `feedback.json`, `Evolve.Runner/Program.cs`). So all N1 code is built on one integration branch, `n1` (made 2026-11-24 from `main` with the SFX and next-phase-plan branches merged in, so it also has the M6 perf work). Issue branches come off `n1` and merge back into it. `n1` merges into `main` once the user has listened to the SFX and approved them; SFX changes they ask for are made on `n1`. Nothing then conflicts, because `main` gets no other code meanwhile.

| Step | # | Title | Type | Blocked by | Size | Status |
|---|---|---|---|---|---|---|
| A now | 28 | Git LFS migration with a history rewrite | HITL | user OK (worktree cleanup, force-push) | S–M | Done 2026-11-22 (force-pushed with the user's go-ahead; ADR-0005 body rewritten 2026-11-24) |
| A now | 1 | N1 specs + QA plan | HITL | — | M | Done 2026-12-11: every spec and the QA plan approved by the user (group 1 on 2026-12-04, groups 2–5 by 2026-12-11); Q-175–Q-178 decided; Q-179 (Deck test device) open |
| B playtest build | 2 | Keep every replay, plus a run summary | AFK | — | S | Done 2026-11-24 (eea1e32) |
| B playtest build | 3 | Frozen fixture pack, goldens and `check.ps1` | AFK | — (after 2) | M | Done 2026-11-24 (278f51e) |
| B playtest build | 23 | Aimed vs idle fallback | AFK | 1 | M | Done 2026-12-04: merged into `n1` after the user approved the spec; in `playtest-m6` |
| B playtest build | 29 | New-game load order | AFK | 1 | S | Done 2026-12-04: merged into `n1`, in `playtest-m6`. Left for after Issue 20: the backdrop's top line and grid motif |
| C during the wait | 4 | `SimMath` wrapper | AFK | 3 | M | Done 2026-12-11 (134 calls; lint test; hashes unchanged). Found and fixed: the content fingerprint depended on line endings (02332a5) |
| C during the wait | 5 | Cue event | AFK | 3 | S | Done 2026-12-11: `SimEventType.Cue`, `verb/play-cue`, `registries/cues.json` (`cue/boss-phase`, `cue/cover-broke`); audio subscribes by cue ID; no visual hook yet |
| C during the wait | 6 | Arena features and arena layouts (R3) | AFK | 1, 3 | M–L | Done 2026-12-13: one feature store (gas, doors, live floor), `features/*.json`, arena `layouts`, `verb/feature-add`/`feature-set`, one renderer per look; hashes and screenshots unchanged. Left inline: Lockdown spawn points, checkpoint sockets, cellblock waves; shot-blocking features not built |
| C during the wait | 7 | Generic deployable store | AFK | 3 | M | Done 2026-12-11: `DeployableStore`, kinds in `registries/deployables.json`, behaviours `deploy/lob`/`mine`/`drone` by ID; hashes unchanged; add-on kind tested. Follow-up: contract tests for deployable behaviours |
| C during the wait | 10 | Small registries: defaults, roles, none-reward | AFK | 3 | S | Done 2026-12-11 (`presentation/defaults.json`, roles registry with slot roles, `IsNone`; data-only rename test) |
| C during the wait | 11 | Presentation and interaction lints | AFK | 3 | S–M | Done 2026-12-14: presentation records in `game/ui/Evolve.Ui/Presentation/`, validated by `validate` (unknown fields, model/greybox coverage, SFX, icons, tags ↔ `interactions.md` §1). Two tags (`trigger:on-dash-end`, `enemy:heavy`) allow-listed until systems-designer adds them to §1. Not done: QA 11-05 |
| C during the wait | 12 | `interactions.md` by system, rows from tags | AFK | 11 | M | Done 2026-12-19: doc regrouped by system (systems-designer; rule index §14); `evolve-runner interactions-rows [--check]` writes `interactions-rows.md` (77 rows, 25 checks for designers) and a `rows` step in `check.ps1`. ~163 links in other docs still point at old section numbers (resolved via §14) |
| C during the wait | 14 | Balance runner: `--jobs`, JSONL, bot policies, per-slot profiles, `odds` | AFK | 3 | M | Done 2026-12-11: `--jobs`, `--jsonl`, `--policy` (5 policies), per-slot `--profile`, `--set`, XP column, `odds` (matches Python exactly; Python retired). 1,800-run matrix: 5.8 min on 16 threads |
| C during the wait | 8 | Warden spike on boss patterns | AFK | 1, 3, 5, 6 | M | Done 2026-12-18: **bar passed** (`docs/tech/2026-12-warden-spike.md`): the pattern Warden matches legacy seed for seed (clear rate, kill time 0.00%, phase times); 0 new vocabulary; telegraphs 30–45 f; co-op and add-on tests pass. Baseline `game/fixtures/m6/boss-baseline-warden-unit.jsonl`. Check: one screenshot showed two Sentry fans in the pattern arm only (likely capture timing; unconfirmed) |
| C during the wait | 9 | Lockdown AI port, part rig, per-boss code removed | AFK | 8 | L | Done 2026-12-19 (SimVersion 7, contentFormat 2): bar passed seed for seed (`docs/tech/2026-12-lockdown-port.md`); per-boss classes, `EnemyState` boss fields, `IrisDef`/`MechDef` removed; one part rig; boss goldens re-recorded once + 9 G04 cases. Left: rig poses still from telegraph shape; m6 fixture presentation keeps old blocks |
| C during the wait | 13 | Scaffolding and preview: `new`, `--gallery`, `--boss --phase` | AFK | 9, 11 | M | Done 2026-12-19 (merged into `n1`, full check passes): `evolve-runner new <kind> <name>` for weapon, enemy, character, item, mutation, arena, boss (kinds and templates are data in `game/tools/scaffold/`), `--remove` undo; client `--gallery weapons\|enemies\|bosses\|characters\|implants` and `--boss <id> --phase n`; self-test cases for both |
| C during the wait | 16 | `assetgen lint` gate | AFK | 1 | M | Done 2026-12-11: `assetgen lint` (CPU, ~5 s), 85 assets: 28 pass, 57 pass with waivers (`lint-waivers.json`), 0 fail. The waivers wait for art-director and user review (Issues 17–18); Shock `#FFF05A` vs gold is ΔE 12.9, a style-guide conflict for art-director |
| C during the wait | 17 | Art review tool | AFK | 16 | M | Done 2026-12-11: `assetgen review sheet` / `record`; the weapon batch and the 67 pending waivers wait for the user's verdicts (Issue 18) |
| C during the wait | 18 | Golden set additions; style references approved | HITL | 1, 16, 17 | S | Done 2026-12-21: all 67 waivers reviewed by the user (13 cleared, 54 signed); Lunger, Warden and an icon sheet in the golden set; the three art docs were Approved 2026-12-11 |
| C during the wait | 19 | ADR-0006: UI on `UiCanvas` with tokens and a router | AFK | 1 | S | Done: ADR-0006 Accepted by the user 2026-12-21; the ui-ux-designer's note is still to come |
| C during the wait | 20 | Design tokens, font and glyph atlas | AFK | 1, 19 | M | Done 2026-12-14: `ui-theme.json` (82 tokens), Barlow + Semi Condensed bundled (tabular figures, no slashed zero), `glyphs.json` + 48 SVGs, settings rows as data, weapon `short`, 22 px floor. Not done: string keys (`en.json`), pad glyphs, motion wiring. Two colour pairs waived for art-director |
| C during the wait | 21 | Components, gallery, screen router, break sections, `ui-matrix` | AFK | 19, 20 | L | Done 2026-12-19: kit, `--gallery ui` (14 pages), `--screen`, menu/pause rows and break sections as data, `ui-matrix` PASS (1,712 states); select/break/results/pause move onto the router in N2; colour check approved by the user 2026-12-21 (`docs/design/ui/colour-check/`); `--keys` and string keys still to do |
| C during the wait | 22 | All-screens redesign mock-ups on the gallery | HITL | 21 | M | Done 2026-12-21: 14 contact sheets approved with one change (no 130% text at 3–4P, Q-182); `docs/design/ui/mockups.md` Approved is the N2 build spec |
| C during the wait | 24 | Elements pass 1 | AFK | 1 | M | Done 2026-12-18 (SimVersion 6): verbs on cards, impact sparks, layered status looks, reaction readout with ally pips, §16.5 numbers + Synapse Relay in one commit, `reactionBaseFloor`, Weaken per stack, `affinity/element-complement`, first-element hint. Balance: `docs/balance/2026-12-elements-pass-1.md` (Tesla T4 + Volt 2 + Relay 1.50×; flags: floor on Spore Pod ticks, Relay on Tesla-only builds). Thermal and Shock status looks are faint in greyscale at 4P zoom (art-director) |
| C during the wait | 25 | Linux export preset and Steamworks binding spike | AFK | 3 | S–M | Done 2026-12-13, merged into `n1`: Linux preset + `check.ps1` `export-linux` step; **Windows vs Linux drift found** (libm last-bit differences in `Atan2`/`Sin`/`Cos`, logged under Issue 4; fixed 2026-12-14 by Q-180 (a), deterministic `SimMath`: `determinism.ps1` matches); spike note recommends Steamworks.NET. User questions: Q-180 (deterministic maths), Q-181 (Steamworks terms) |
| D after the playtest | 15 | Bot v1 freeze and warn-only bands | AFK | 2, 14, the playtest | S–M | Not started |
| D after the playtest | 26 | Audio buses and sliders; Q-143–Q-146 | AFK | the user listens to the SFX | S | Not started |
| D after the playtest | 27 | N1 balance pass and playtest | HITL | all others | S | Not started |

**Q-165–Q-173 were decided on 2026-11-21**, so no issue waits on an open question any more.

## Working order
The M6 couch playtest waits until the user is back at the desk, so there is time to prepare it, and N1 keeps going meanwhile.

- **A. Now:** Issue 28 moves binaries to Git LFS first, so every new asset from here on lands in LFS with no second migration. Issue 1 writes the specs, starting with the aimed-fallback and load-order ones.
- **B. The playtest build**, the first things on `n1`: Issue 2 (keep replays: **required**), then Issue 3 (tooling only: goldens recorded on this build), then, per Q-174 (b) (decided 2026-11-21), Issue 23 (aimed fallback) and Issue 29 (load order) if they're ready in time. The build is tagged `playtest-m6`. If 23 or 29 isn't ready, the tag goes on without it: the playtest never waits for them.
- **C. During the wait**, on `n1` after the tag: every other issue that doesn't need playtest data or the user's ears: the ports, registries, lints, runner, art gate and review tool, UI system, elements and the Linux spike. The playtest uses the tag, so none of this changes what gets played.
- **D. After the playtest:** Issue 15 (bot v1 needs its replays), Issue 26 (audio buses and Q-143–Q-146, once the user has listened) and Issue 27.

The user's HITL steps (Issues 1, 18 and 22) are reviews they can do from anywhere; only the playtest itself and the SFX listening need the desk.

Playtest replays are calibration data through their run summaries (Issue 2), not by re-simulation, so N1 sim changes don't spoil them. The `playtest-m6` tag can still replay them exactly.

---

## Issue 28: Git LFS migration with a history rewrite
**Type**: HITL · **Blocked by**: the user's OK for the worktree cleanup and for the force-push · **Do first**

**What to build**: Q-173 (c), done now so new art goes straight into LFS. It does **not** need the SFX branch merged: `git lfs migrate import --everything` rewrites every local branch at once, the SFX and next-phase-plan branches included.
1. tech-architect revises ADR-0005 to option C (the Decision section already records the choice).
2. Save the one piece of real uncommitted work found on 2026-11-21: `docs/reviews/2026-11-09-architecture-and-plan-review.md` in the `architecture-design-review-5b9bfa` worktree. Everything else uncommitted in the worktrees is Godot reimport noise (`*.import`, `*.uid`).
3. With the user's OK, remove the worktrees and branches already merged into `main` (18 on 2026-11-21). Keep `main`, `claude/m6-sfx-8d4b71` and `claude/next-phase-plan-a63c20`.
4. Back up: a mirror clone outside the repo.
5. `git lfs migrate import --everything --include="*.glb,*.png,*.jpg,*.psd,*.fbx,*.ogg,*.wav,*.mp3"`. The command writes the LFS lines into `.gitattributes`; `*.blend` stays out of the repo (ADR-0005); fonts stay plain Git.
6. In each kept worktree, `git reset --hard` onto its rewritten branch (only reimport noise is lost; Godot regenerates it).
7. From a fresh clone: build, `dotnet test`, engine self-test, export, one screenshot.
8. **The user approves the force-push** of `main` to `origin` (only `main` is on the remote).

**Acceptance criteria**
- [ ] A fresh clone has the binaries as LFS pointers, smudged on checkout, and passes the build, tests, self-test and export.
- [ ] A new `git worktree add` builds with no extra steps; `git lfs install` is documented in `game/README.md`.
- [ ] A test commit of a new `.glb` lands as an LFS object.
- [ ] The LFS storage and bandwidth in use are logged against the GitHub quota (Free: 10 GiB each per month, ADR-0005).
- [ ] The >10 MB file-size lint moves into Issue 3's `check.ps1`.

**Stories**: 22

**Done locally, 2026-11-21** (user: "proceed, be careful, stop before force push"):
- 18 merged worktrees and branches removed. Their folders emptied, but 11 empty folders are still locked by Windows and can be deleted later. Saved first: the 2026-11-09 architecture review (committed on this branch), and untracked `gen/` raw generations (229 MB, from the m6-art worktree) plus two small build outputs, copied to `~\Documents\code\evolve-backups\2026-11-21-pre-lfs\untracked\`.
- Backup: a mirror of the pre-rewrite repo at `evolve-backups\2026-11-21-pre-lfs\evolve-mirror.git`, plus the old branch tips in `refs-before.txt`.
- Rewrite in a separate clone: `git lfs migrate import --everything --include="*.glb,*.png,*.jpg,*.jpeg,*.psd,*.fbx,*.ogg,*.wav,*.mp3"`. Each branch keeps the same commit count, authors, dates and messages; the only text change is `.gitattributes`; 167 LFS files per tip; `git lfs fsck` OK; every binary in a fresh clone is byte-identical to the original blob.
- Fresh-clone check: 907/907 sim tests, `validate`, `golden` (hash unchanged, 92369EAB9068D758), client build, Godot import, `--selftest`, Windows export and a 4P screenshot, all pass (the screenshot matches one from the original history).
- Live repo: `main` 0ed6375, `claude/m6-sfx-8d4b71` 52f1065, `claude/next-phase-plan-a63c20` 10e3dcd. Each worktree was moved with `reset --mixed`, so uncommitted files are as they were; LFS hooks are installed (`git lfs update`).
- **Left for the user:** `git push --force-with-lease=main:67ffbf2 origin main`. This replaces GitHub's `main` (old tip 67ffbf2), and the pre-push hook uploads the LFS objects (~27 MB at the tip).

## Issue 1: N1 specs + QA plan
**Type**: HITL · **Blocked by**: none

**What to build**: the specs N1 builds from, each `Proposed` for the user:
- **ADR-0004 revision** (tech-architect): the escape hatch becomes structured custom behaviour (Q-163): a behaviour piece is an ID with a typed parameter schema, used from a phase node in data, with a contract test. Also the boss pattern format, the arena feature format and the spike bar.
- **Boss pattern write-ups** (level-boss-designer): Warden and Lockdown AI as patterns, with the parts that need behaviour pieces named.
- **Aimed vs idle fallback** (combat-designer, Q-165) and **elements pass 1** (systems-designer + combat-designer, M3 C13).
- **UI design-system spec** (ui-ux-designer, `ui-ux.md`): tokens, type scale, components list, router, `ui-matrix`; Q-167 values.
- **Style-guide gap fill** (art-director): budgets, Biome 2–3 palette rows, new strain hexes, rig and icon standards, death/spawn grammar, `vfx_` naming; the lint thresholds for Issue 16.
- **QA plan** (`/qa-plan`, `docs/qa/test-plans/n1-foundations.md`), including the port regression checklist.

**Acceptance criteria**
- [ ] Every spec is Proposed, every number has a data home, and every user choice is a `Q-1xx` entry.
- [ ] The QA plan has cases and automation candidates for each issue below.

**Stories**: 1, 2, 10, 23, 24

## Issue 2: Keep every replay, plus a run summary
**Type**: AFK · **Blocked by**: none · **Must land before the N0 couch playtest** · on `n1`, in the playtest build

**What to build**: the client keeps every run's replay (dated, not overwritten) and writes a small JSON run summary next to it (content fingerprint, character, difficulty, player count, result, wave reached). Local only; nothing is sent anywhere. A README line tells the user where the files are.

**Acceptance criteria**
- [ ] Three runs in a row leave three replays and three summaries; each replay verifies with `evolve-runner replay`.
- [ ] Old replays never get overwritten; a cap or cleanup setting exists.

**Stories**: 18

## Issue 3: Frozen fixture pack, goldens and `check.ps1`
**Type**: AFK · **Blocked by**: none

**What to build**
- A frozen fixture pack (a copy of today's Biome 1, pinned) so content edits don't churn goldens.
- Goldens per wave type, per boss and at 1P and 4P, as hash sequences.
- `game/tools/check.ps1`: build, `dotnet test`, `validate`, the golden suite, the Godot self-test, an export smoke test and a file-size lint (ADR-0005 tripwire), one exit code. Runs in PowerShell and Git Bash (via `pwsh`).

**Acceptance criteria**
- [ ] `check.ps1` exits 0 on main and non-zero when any step fails (tested by breaking one step).
- [ ] Changing a base-pack number doesn't change the fixture goldens.

**Stories**: 16

## Issue 4: `SimMath` wrapper
**Type**: AFK · **Blocked by**: 3

**What to build**: every transcendental call in the sim (~71 `Math`/`MathF` calls) goes through `SimMath`; a lint test fails on new raw calls. Same results on Windows today (hashes unchanged); the wrapper is where a deterministic implementation goes if Linux replays differ (Issue 25 checks).

**Acceptance criteria**
- [ ] No raw transcendental calls left in `Evolve.Core`; the lint test guards it.
- [ ] Goldens unchanged.

**Stories**: 17

**Drift found by Issue 25 (2026-12-13)**: Windows and Linux (WSL Ubuntu 24.04, same CPU, same .NET 10.0.16) don't give the same hashes. First differing case: golden `boss-4p` at tick 120. Instrumenting `SimMath` showed the first different call is `MathF.Atan2(0xBFF84E48, 0x411490D9)` = `0xBE52E64C` on Windows, `0xBE52E64D` on Linux (1 ulp); in that case 74 `Atan2`, 9 `Sin` and 6 `Cos` float calls differ on identical inputs. So the C runtime's maths (UCRT vs glibc) is the cause, as the wrapper anticipated. A deterministic implementation of at least the float `Atan2`, `Sin` and `Cos` in `SimMath` (better: every covered function) fixes it; it changes every golden on purpose. Not started: it needs a go-ahead (tech-architect plan; see Issue 25's results). Re-check with `pwsh game/tools/determinism.ps1`.

**Fixed (Q-180 (a), 2026-12-14, branch `n1-detmath`)**: every covered function in `SimMath` (float and double) is a deterministic software implementation (fdlibm kernels, double-double reduction, IEEE basic operations only, no FMA; `Sqrt` stays forwarded, correctly rounded by IEEE). Accuracy: float ≤ 1 ulp (0 differences from the correctly rounded value in 20k samples per function), double ≤ 2 ulp against `Math`. `SimMathTests` pins bit patterns and hashes. SimVersion 5; goldens re-recorded (only `boss-4p` t4920 changed; the golden scenario hash didn't). The Issue 25 call `Atan2(0xBFF84E48, 0x411490D9)` now gives `0xBE52E64C` (the correctly rounded value) everywhere. Bot matrix (biome-1, 20 seeds, 1P/4P): same clears, waves, kills and downs; 39 of 40 final hashes unchanged. Sim cost per tick unchanged within noise (~0.12 ms avg at 4P). `determinism.ps1`: Windows and Linux match on every sweep and replay.

## Issue 5: Cue event
**Type**: AFK · **Blocked by**: 3

**What to build**: `SimEventType.Cue` with a cue ID and subject, plus `verb/play-cue`; replace the magic `Mechanic` amount `10+n` (`World.Bosses.cs:74`). Presentation and audio subscribe by cue ID from data.

**Acceptance criteria**
- [ ] The Warden and Lockdown phase cues arrive as named cues; no magic numbers remain.
- [ ] The add-on fixture fires a custom cue from data.

**Stories**: 10

## Issue 6: Arena features and arena layouts (R3)
**Type**: AFK · **Blocked by**: 1, 3

**What to build**: an `ArenaFeature` list (kind ID, shape, flags such as `blocksBodies`/`hurts`, warning ticks, presentation key) replaces the gas, doors and live floor `World` lists; arena `layouts` hold zone and socket geometry that wave params repeat today. The client gets one renderer per feature kind.

**Acceptance criteria**
- [ ] Hold, Lockdown and Escape goldens unchanged; same screenshots.
- [ ] The add-on fixture adds a data-only arena feature and plays it.

**Stories**: 4, 11

## Issue 7: Generic deployable store
**Type**: AFK · **Blocked by**: 3

**What to build**: one store for persistent deliveries (kind, timers, presentation key) replacing `Lobs`, `Mines` and `Drones`, so Evolved weapons with new deployable kinds are data.

**Acceptance criteria**
- [ ] Goldens unchanged; drone, mine and lob weapons look and behave the same.
- [ ] The add-on fixture adds a new deployable kind from data.

**Stories**: 10

## Issue 8: Warden spike on boss patterns
**Type**: AFK · **Blocked by**: 1, 3, 5, 6

**What to build**: the Warden Unit as a boss pattern with any needed behaviour pieces, behind a flag, next to the C# version.

**Acceptance criteria (the ADR-0004 bar)**
- [ ] Same bot clear rate; kill time within ±5%; at most 2 new verbs; the same screenshots.
- [ ] Telegraphs meet the 24-frame floor and the `vfx-language.md` shape table.
- [ ] If the bar fails, an open-questions entry goes to the user; nothing is decided in the issue.

**Stories**: 4, 10

## Issue 9: Lockdown AI port, part rig, per-boss code removed
**Type**: AFK · **Blocked by**: 8

**What to build**: port the Lockdown AI (including its objective logic) to a pattern; one client part rig (node ← channel) replaces `IrisDef`, `MechDef` and the per-boss draw paths; remove `WardenBehaviour`, `LockdownAiBehaviour`, the boss fields on `EnemyState` and the old Warden path. The add-on fixture adds a data-only boss.

**Acceptance criteria**
- [ ] Boss goldens updated on purpose once, with both bosses matching the spike bar.
- [ ] No per-boss C# class or `EnemyState` field remains; a data-only boss plays in the fixture.

**Stories**: 4, 10

## Issue 10: Small registries: defaults, roles, none-reward
**Type**: AFK · **Blocked by**: 3

**What to build**: `presentation/defaults.json` for default and bench IDs (`Main.cs`, `MenuDocs.cs`, `WorldView.Lineup.cs`, `CrowdScene.cs`); a roles registry with flags (slot roles and character roles; `ProfileRules.cs:179`, `SelectScreen.cs:696`); an `IsNone` flag instead of the `"reward/none"` ID check.

**Acceptance criteria**
- [ ] Renaming a base character, weapon or slot role needs only data edits (tested on a fixture).

**Stories**: 11

## Issue 11: Presentation and interaction lints
**Type**: AFK · **Blocked by**: 3

**What to build**: presentation records move to a Godot-free assembly so `validate` checks them; unknown fields fail; **coverage**: every content ID with a visual has a model or `"greybox": true`, plus SFX and icon coverage; `tags.json` ↔ `interactions.md` §1 check (every content tag documented).

**Acceptance criteria**
- [ ] A typo'd presentation field and an ID with no model both fail `validate` with `file › field › message`.
- [ ] The G9 orbiting-cube case would have failed.

**Stories**: 13, 14

## Issue 12: `interactions.md` by system, rows from tags
**Type**: AFK (systems-designer owns the doc) · **Blocked by**: 11

**What to build**: regroup `interactions.md` (~1,100 lines, grouped by milestone today) by system; a generator writes the per-content rows from the tag data, and the designer keeps the hand-written rules.

**Acceptance criteria**
- [ ] The Issue 11 lint passes against the regrouped doc; no rule is lost (diff reviewed by systems-designer).

**Stories**: 14

## Issue 13: Scaffolding and preview
**Type**: AFK · **Blocked by**: 9, 11

**What to build**: `evolve-runner new <kind> <name>` writes the data file, a presentation stub (greybox), a spec stub from `docs/templates/` and an interactions row, then validates. The client gets `--gallery <kind>` (every ID of a kind, with screenshots) and `--boss <id> --phase n`. Update `/new-content` and `extending.md` to use them.

**Acceptance criteria**
- [x] `new weapon test-gun` produces content that passes `validate` and appears in `--gallery weapons`.
- [x] `--boss warden-unit --phase 2` starts in phase 2 in the self-test.

**Stories**: 12, 15

**Results (2026-12-19, branch `n1-issue-13`)**
- `evolve-runner new <kind> <name> [--display] [--pack <dir|name>] [--docs <dir>] [--dry-run] [--remove]` (`game/tools/Evolve.Runner/NewCommand.cs`, library `game/ui/Evolve.Ui/Scaffold/ContentScaffold.cs`). Kinds: weapon, enemy, character, item, mutation, arena, boss (enemy with a two-phase pattern + its `wave-type/boss` wave in the Warden's yard). The registry and templates are data (`game/tools/scaffold/scaffold.json` + one template per file), so a new kind is an entry, not code. Each data file carries placeholder numbers and tags with a `SCAFFOLD (evolve-runner new, <date>)` note; modelled kinds get a `"greybox": true` presentation stub (lint passes, no waiver); the spec stub is the kind's `docs/templates/spec-*.md` with title, `Status: Draft` and date. The interactions row comes from the new data's tags: `new` regenerates `interactions-rows.md`, then runs `validate` (exit 1 on failure). It never overwrites (or reuses a loaded ID), prints every file, and `--remove` deletes only files still carrying the marker (then regenerates the rows), so `new` + `--remove` leaves `git status` clean.
- Tests: `Evolve.Ui.Tests/ScaffoldTests.cs` scaffolds every kind into a temp copy of the content and a temp docs folder (load OK, presentation lint 0 errors, row present, spec stub filled, second run refused, `--remove` restores); `Evolve.Core.Tests/BossStartTests.cs`.
- Client: `--gallery <kind>` (`client/src/ContentGallery.cs`, ID lists in `Evolve.Ui.GalleryKinds`): every ID as its model (scene or mesh with the entry's yaw/scale/offset) or a grey box, name under it, 24 per page (`--gallery-page n`, LB/RB, Q/E), B back, own SubViewport world, page IDs printed; `--gallery ui` unchanged. `--boss <id> --phase n` (`Evolve.Core.Runs.BossStart`): the boss's own wave in its arena, phase n entered with the recorded `boss phase n` once the boss is in (no sim change, goldens unchanged); with `--demo` scripted, else through select. Self-test: `--boss enemy/warden-unit --phase 2` reaches phase 2 at tick 1 and its replay verifies; every gallery kind lists its IDs. The G9 self-test check now lists (not fails) entries that say `"greybox": true`, matching the lint.
- Not done: arenas and items/mutations have no gallery page (arenas draw from kits, items/serums have no model; implants are the worn pieces); no `--tags` override on `new` (edit the placeholder tags); the client's `--wave <boss wave>` still defaults to Cellblock A unless `--arena` is given (`--boss` sets the wave's arena itself).

## Issue 14: Balance runner
**Type**: AFK · **Blocked by**: 3

**What to build**: `--jobs N`; JSONL output; bot buying and picking as a policy registry by ID (greedy-DPS, tag-focused, fusion-seeking, random) that rerolls, sells, locks, buys charges and trades; per-slot `--profile a,b,c,d`; `odds` (the Q-140 logic as shared C#, retiring `shop_odds_model.py`); the open runner asks (XP column, `run --set`).

**Acceptance criteria**
- [ ] A 16-core matrix of 1,800 runs takes under ~20 min (estimate to verify).
- [ ] `odds` matches the Python model's numbers on the slice pool, then the Python copy is retired.
- [ ] Each policy has a contract test.

**Stories**: 19, 20

## Issue 15: Bot v1 freeze and warn-only bands
**Type**: AFK · **Blocked by**: 2, 14, the N0 couch playtest (targets: Q-170 (b), Easy 70–85% · Normal 35–50% · Hard 15–30%)

**What to build**: calibrate `human-normal` against the N0 replays and freeze it as v1; `bands.json` per difficulty × profile × player count; a `bands` command, warn-only in `check.ps1`.

**Acceptance criteria**
- [ ] v1 lands inside the playtest band with confidence intervals reported.
- [ ] A deliberate +30% weapon damage change shows up as a band warning.

**Stories**: 21

## Issue 16: `assetgen lint` gate
**Type**: AFK · **Blocked by**: 1 (thresholds)

**What to build**: one `assetgen lint <glb|class>` gate with the thresholds from Issue 1: triangles, size class and pivot, palette ΔE, reserved hues, value band, silhouette IoU (≤ 0.80 within a size class, ≤ 0.70 enemy vs character), smallest shape, sockets, UVs and texel density, name and provenance, icon stroke and dHash, biome-accent ΔE ≥ 15. Turn today's reports into gates. Local tools only; any GPU step goes through gpushare.

**Acceptance criteria**
- [ ] Every shipped asset passes, or has a logged waiver.
- [ ] Each lint has a failing fixture asset that proves it bites.

**Stories**: 22

## Issue 17: Art review tool
**Type**: AFK · **Blocked by**: 16

**What to build** (Q-164): for a batch of 8–12 assets, a contact sheet beside the golden set (colour + silhouette lineup, a 4P max-zoom crowd shot, greyscale and squint copies) with each asset's lint results. The user marks accept or reject per asset (a simple local page or a text reply the tool parses), and the tool writes the review log entry in `docs/art/reviews/` and updates the ledger. Anchors still get a full round.

**Acceptance criteria**
- [ ] One existing batch (for example the slice weapons) runs through end to end and produces a review log entry.
- [ ] Review shots follow Q-122 (working shots gitignored, one accepted pair committed).

**Stories**: 7

## Issue 18: Golden set additions; style references approved
**Type**: HITL · **Blocked by**: 1, 16, 17

**What to build**: add the Lunger, the Warden and an icon sheet to the golden set (`art-src/ref/`, auto-added to briefs); the user reviews the style-guide gap fill and moves `style-guide.md`, `vfx-language.md` and `asset-list.md` to Approved.

**Acceptance criteria**
- [x] The golden set renders into every review sheet; the three docs are Approved or have the user's change list.

**Results (2026-12-21)**
- The user reviewed 61 assets in six rounds with the new `tools/art-review` app (`docs/art/reviews/2026-12-21-*.md`). Reworked and accepted: Triage, Shield Projector, Gunship Drone, Bone Saw, door, Brute (display size +32%, hitbox unchanged), Guard rig names. Rules changed on the user's notes: four-legged and machine rig names, 8 colours for mini-bosses and bosses.
- The review renderer drew overlapping parts in the wrong order, which made clean models look jagged; it now uses per-pixel depth.
- Golden set: Lunger and Warden (`tools/assetgen/data/review.json`), `art-src/ref/icon-sheet.png`.

**Stories**: 23

## Issue 19: ADR-0006: UI on `UiCanvas` with tokens and a router
**Type**: AFK · **Blocked by**: 1

**What to build**: the user decided Q-166 (a) without a spike: keep the code-drawn `UiCanvas`. tech-architect writes ADR-0006 with ui-ux-designer recording it: token source, router, component and layout-solver boundaries, how 4 simultaneous cursors work, and the accepted trade-off (no built-in focus navigation or AccessKit for menus).

**Acceptance criteria**
- [ ] ADR-0006 is Proposed and matches Q-166 (a).

**Stories**: 24

## Issue 20: Design tokens, font and glyph atlas
**Type**: AFK · **Blocked by**: 1, 19 · lab-terminal look with string keys (Q-167 (a)); vector glyphs for items, serums, strains and reactions, model renders for weapons and implants (Q-169 (d))

**What to build**: `presentation/ui-theme.json` (type scale in screen-height %, neutrals, spacing, radii, focus, motion with reduced-motion twins) plus a lint (CVD + greyscale, 22 px floor); a bundled OFL font; a glyph atlas keyed by name in data, replacing the `Icon` enum and `Glyphs` map; a weapon `short` field replacing `Ui.ShortName`; settings rows as data (the `ComingLater` list). Today's screens read tokens with no layout change, so the 22 px floor fix ships now.

**Acceptance criteria**
- [ ] No inline colour literals in `Ui/`; a new strain or element glyph is a data edit.
- [ ] The text-size lint passes at 100/115/130%.

**Stories**: 5, 24

## Issue 21: Components, gallery, screen router, break sections, `ui-matrix`
**Type**: AFK · **Blocked by**: 19, 20

**What to build**: components (PlayerFrame, Card, Chip, StatDelta, HintBar, Stepper, Tabs, Modal, Toast, HoldConfirm, ReadyBar, a 1–4P quadrant solver); a gallery screen showing every component in every state; a screen router replacing the `Page`/`Item` enums; a break section registry; a `ui-matrix` script (1–4P × 800p/1080p/4K × text sizes × normal/deutan/protan/tritan/grey) with FitProbe failing on overflow; a launch-size stress fixture (~30 weapons, 15+ stats, 8 strains) for N2's break layout.

**Acceptance criteria**
- [ ] The gallery passes `ui-matrix`; a new screen or break section registers with no enum edit.

**Stories**: 24, 25, 26

**Results (2026-12-19, branch `n1-issue-21`)**
- Pure (`game/ui/Evolve.Ui`, tested): quadrant solver (reproduces today's 1–4P break rects at 800p; 16:9 widens, never adds cards), cell paging, focus graph + per-slot `FocusSet`, HoldConfirm timer, HintBar drop order (now used by `Ui.Hints`), StatDelta text, CVD filter; `UiRouter` (base + overlays, cover before swap), `IUiModule`/`UiRegistry`, condition plug-ins by ID. Data: `presentation/screens.json`, `break-sections.json`, `menu.json`, `pause.json`; `validate` checks them. Add-on fixture test: a pack adds a screen, a break section and a menu row with zero core edits.
- Client: components in `client/src/Ui/Kit/Kit.cs`; `screen/gallery` (`--gallery ui`, 14 pages, every state, P1–P4 owners, live colour views); `--screen <id>`. MainMenu pages are router screens with page plug-ins (the `Page` enum and item constants are gone), PauseMenu rows come from data (`Item` enum gone), BreakScreen takes order, labels, enabled state and opening focus from the section registry.
- `game/tools/ui-matrix.ps1`: gallery × 1–4P × 800p/720p/1080p/4K (+21:9, 4:3 smoke) × 100/115/130% with the fit probe, contact sheets for the colour views. The self-test runs the gallery fit pass at 800p and 1080p. Stress fixture: `game/fixtures/ui-stress/stress.json` (30 weapons, 18 stats, 8 strains; gallery page `stress`).
- Not done: `--keys <screen>:<player>:<keys>` (the old per-screen key flags stay), strings as keys (no `strings/en.json` yet; labels are English in data), `input.holdMode` settings row, select/break/results/pause as router screens (N2 ports them).

## Issue 22: All-screens redesign mock-ups on the gallery
**Type**: HITL · **Blocked by**: 21

**What to build**: ui-ux-designer composes every existing screen (menu, select, HUD, level-up, break with fusion and Exchange, vote, pause, results, Lab, settings, help) from the components, as gallery scenes at 1P and 4P, using the stress fixture for the break. The user reviews them together once; the approved set is the N2 build spec.

**Acceptance criteria**
- [x] One contact sheet per screen at 1P and 4P; the user approves or gives one change list.

**Stories**: 8

**Review (2026-12-21):** the user approved the set: "Don't need text that big in 4p. Otherwise approved". Recorded as Q-182 (3–4P text capped at 115%; `GameSettings.EffectiveTextScale`, ui-matrix skips 3–4P at 130%). C1–C7 decided as recommended. Fit pass with the cap (`ui-matrix -Gallery mockups`): 76 issues left, all N2 work: 3–4P break at 115% (55: break-ready 16, prep 12, shop 18, picks 4, trade 3, build 2; the kit's taller header/tabs/tiles), Settings GENERAL and Help at 1P 130% (17, expected), 2P picks 130% (3), Lab chip (1). Applying the cap in the live game (break/HUD when a 3rd player joins) is N2.

**Results (2026-12-20, branch `n1-issue-22`)**
- Part 1: the spec, `docs/design/ui/mockups.md` (ui-ux-designer, Proposed): every screen's layout, mock state, redesign delta, choices C1–C7, page IDs and gaps.
- Part 2: `--gallery mockups` (gallery full-screen page mode, the spec's first gap) with all 23 page IDs of §13.1 and their sub-pages, composed from the Issue 21 kit and tokens (`client/src/Ui/Mockups/`), fake data in `game/fixtures/ui-mockups/mockups.json`, a real Cellblock frame as the HUD / break backdrop (`--no-hud` capture). Recommended option for C1–C7; C3 (b) and C4 (a) also rendered as "alt" sub-pages. Gaps are dashed "GAP: …" placeholders with their content sketched; existing static routines (body figure, limit rail, element and strain marks, body map, font pad glyphs) are called and captioned "legacy draw".
- `pwsh game/tools/mockup-sheets.ps1`: 105 shots at 1280 × 800 → 14 sheets ([smallest count 100%] [4P 100%] [4P 130%], plus 2P / 3P rows) in `docs/design/ui/mockups/sheets/` with `index.md` (deltas, choices, gaps, findings, fit table). Fit probe (`ui-matrix.ps1 -Gallery mockups`): 0 issues at 100%, 55 at 115%, 111 at 130% (3–4P break quadrants, Settings GENERAL, Help topics: see the index).
- Real screens unchanged (break 1P / 4P and pause screenshots compared before / after; the kit additions are optional parameters and a compact card row for cards shorter than their parts).

## Issue 23: Aimed vs idle fallback
**Type**: AFK · **Blocked by**: 1 · on `n1`, in the playtest build if ready (Q-174)

**What to build**: Q-165 (b), decided: a clear state change when the stick goes live (held pose, reticle or laser, tracer colour, distinct fire sound), plus the fallback firing the plain shot while the burst and unique effect need hand aim.

**Acceptance criteria**
- [ ] Per the combat-designer spec from Issue 1; goldens updated on purpose; bot bands re-run (warn-only).

**Stories**: 1

## Issue 24: Elements pass 1
**Type**: AFK · **Blocked by**: 1

**What to build**: per-element impact sparks, a reaction readout and a first-element hint (as specced in Issue 1).

**Acceptance criteria**
- [ ] Each element and reaction is identifiable in a greyscale 4P screenshot by shape alone; the flash lint passes.
- [ ] The §16.5 number changes and the Synapse Relay change (Q-177 (b), `interactions.md` §16.10) land together: jolt base jumps 2 and Relay's jumps removed in one change, never Relay first.
- [ ] Balance-analyst checks the Relay values before they land: Tesla Coil T4 + Volt 2 + Relay (about 2.8× pack damage vs without Relay; re-run S-4 at share 1.0) and Relay without Volt 2 against the implant bar.

**Stories**: 2

**Results (2026-12-15, branch `n1-issue-24`)**
- Sim: `vulnerabilityPerStack` (corrode 0.03, slot cap 5 = +15%), `reactionBaseFloor` 10 × tier factor (root triggers only), Reaction event owner mask (combo pips), `StatusAdded` event (sparks, H1), `affinity/element-complement`. Data: §16.5 numbers and the Relay change in one commit; verbs/blurbs; Help F8; `hints.json` H1. Goldens unchanged.
- Client: 4-channel crowd shader and layered model looks; per-element impact sparks (throttle, cap 32, 60% under flash reduction, `A11y.Flash`); reaction name popup in the trigger's colour with ally pips and `reaction/combo`; glyph + verb on cards; H1 in the player's panel (`--no-hints` off). Review page: `--vfx-lineup layers`.
- Balance check before the data: `docs/balance/2026-12-elements-pass-1.md` (Relay 1.50× pack output, not 2.8×; Tesla T4 3.0× T1; S-4 pass; flags on the S-1 floor and Relay on Tesla-only builds).

## Issue 25: Linux export preset and Steamworks binding spike
**Type**: AFK · **Blocked by**: 3 (Q-172 (a), decided)

**What to build**: a Linux export preset in `check.ps1`'s export smoke; run the goldens and a replay on Linux (WSL or Proton) to check for drift (Issue 4); a one-session spike comparing GodotSteam and Steamworks.NET (terms, .NET 10, Steam Input), written up for tech-architect.

**Acceptance criteria**
- [ ] A Linux build exports headless; replay hashes match Windows or the drift is logged against Issue 4.
- [ ] The spike note recommends a binding; any licence question goes to the user.

**Stories**: 27

**Results (2026-12-13, branch `n1-issue-25`)**
- Linux export: preset `Linux` (x86_64) in `export_presets.cfg`; `export.ps1 -Platform Linux` exports headless to `game/build/linux` and runs the exported self-test in WSL. `check.ps1` has a new `export-linux` step (export only; skipped with the reason when the Linux templates are missing). The exported Linux self-test passes everything except **text fit and text trims**: Linux has no Bahnschrift, so `SystemFont` falls back to the wider DejaVu Sans. Issue 20's bundled font (Q-178) fixes that; then `export-linux` can run the self-test too.
- Determinism (`pwsh game/tools/determinism.ps1`; the Linux side is a self-contained linux-x64 publish of `Evolve.Runner`, no .NET in WSL): the golden scenario and the smoke replay match; **6 of 16 goldens differ** (`boss-4p` t120, `escape-1p` t960, `escape-4p` t600, `lockdown-4p` t1560, `lockdown-ai-1p` t360, `lockdown-ai-4p` t2040); `run/biome-1` final hashes differ for 1 of 4 seeds at 1P and at 4P; **all 8 Windows-recorded full-run replays** (`run --replay-out`, new) fail on Linux at their first divergent checkpoint (ticks 2,040–8,460). Cause and fix: logged under Issue 4.
- Steamworks binding spike: `docs/tech/2026-12-steamworks-binding-spike.md` recommends Steamworks.NET behind a client interface; three licence/terms questions for the user.

## Issue 26: Audio buses and sliders; Q-143–Q-146
**Type**: AFK · **Blocked by**: the SFX branch merge (user listens first)

**What to build**: Effects / Interface (/ Music later) buses; sliders per Q-146; pan and per-player identity per Q-143 and Q-144.

**Acceptance criteria**
- [ ] Per the audio-designer spec; settings rows are data (Issue 20).

**Stories**: none new (polish)

## Issue 27: N1 balance pass and playtest
**Type**: HITL · **Blocked by**: 1–26, 28, 29

**What to build**: `/balance-pass` to confirm the ports changed nothing; the user plays Biome 1 on the new seams (solo is fine; couch if possible); `/playtest-debrief`.

**Acceptance criteria**
- [ ] Biome 1 plays the same apart from the aimed and elements changes; findings routed.

**Stories**: 6

## Issue 29: New-game load order
**Type**: AFK · **Blocked by**: 1 · on `n1`, in the playtest build if ready (Q-174)

**What to build**: the new-game flow shows the initial picks before the stage loads (M4 debrief).

**Acceptance criteria**
- [ ] New game: picks appear first; no stage frame before them; 1–4P.

**Stories**: 3
