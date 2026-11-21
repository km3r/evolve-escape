# N1 Foundations: issues

Parent PRD: `docs/plan/n1-foundations-prd.md` · Phase outline: `docs/plan/next-phase-roadmap.md` §3 · Created: 2026-11-21 · **Breakdown Proposed: awaiting the user's approval**

Order = dependency order. N1 changes seams, not content: Biome 1 must play the same at the end, except for the aimed-feel and elements polish.

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`, rule 9).
- **Pure moves keep the golden hashes.** A deliberate behaviour change updates them on purpose, with a note in the issue.
- Each issue keeps `check.ps1` green (once Issue 3 lands), plus the add-on fixture, the registry lint, the bot runner and the engine self-test.
- **SFX overlap:** `claude/m6-sfx-8d4b71` is not merged (the user hasn't listened yet). Issues marked *yes* touch the same files (`Main.cs`, `Feedback.cs`, `feedback.json`, `Feedback/*`, `Evolve.Runner/Program.cs`). Start them after that branch merges, or rebase on it.

| # | Title | Type | Blocked by | SFX overlap | Size | Status |
|---|---|---|---|---|---|---|
| 1 | N1 specs + QA plan | HITL | — | no | M | Not started |
| 2 | Keep every replay, plus a run summary | AFK | — | yes (`Main.cs`) | S | Not started |
| 3 | Frozen fixture pack, goldens and `check.ps1` | AFK | — | yes (`Program.cs`) | M | Not started |
| 4 | `SimMath` wrapper | AFK | 3 | low (`SfxSynth.cs`) | M | Not started |
| 5 | Cue event | AFK | 3 | yes (`Feedback/*`) | S | Not started |
| 6 | Arena features and arena layouts (R3) | AFK | 1, 3 | no | M–L | Not started |
| 7 | Generic deployable store | AFK | 3 | no | M | Not started |
| 8 | Warden spike on boss patterns | AFK | 1, 3, 5, 6 | no | M | Not started |
| 9 | Lockdown AI port, part rig, per-boss code removed | AFK | 8 | no | L | Not started |
| 10 | Small registries: defaults, roles, none-reward | AFK | 3 | yes (`Main.cs`) | S | Not started |
| 11 | Presentation and interaction lints | AFK | 3 | no | S–M | Not started |
| 12 | `interactions.md` by system, rows from tags | AFK | 11 | no | M | Not started |
| 13 | Scaffolding and preview: `new`, `--gallery`, `--boss --phase` | AFK | 9, 11 | yes (`Program.cs`, `Main.cs`) | M | Not started |
| 14 | Balance runner: `--jobs`, JSONL, bot policies, per-slot profiles, `odds` | AFK | 3 | yes (`Program.cs`) | M | Not started |
| 15 | Bot v1 freeze and warn-only bands | AFK | 2, 14, N0 playtest | no | S–M | Not started |
| 16 | `assetgen lint` gate | AFK | 1 | no | M | Not started |
| 17 | Art review tool | AFK | 16 | no | M | Not started |
| 18 | Golden set additions; style references approved | HITL | 1, 16, 17 | no | S | Not started |
| 19 | ADR-0006: UI on `UiCanvas` with tokens and a router | AFK | 1 | no | S | Not started |
| 20 | Design tokens, font and glyph atlas | AFK | 1, 19 | no | M | Not started |
| 21 | Components, gallery, screen router, break sections, `ui-matrix` | AFK | 19, 20 | likely (`Main.cs`) | L | Not started |
| 22 | All-screens redesign mock-ups on the gallery | HITL | 21 | no | M | Not started |
| 23 | Aimed vs idle fallback | AFK | 1 | yes (`Feedback/*`) | M | Not started |
| 24 | Elements pass 1 and new-game load order | AFK | 1 | yes (`Main.cs`) | M | Not started |
| 25 | Linux export preset and Steamworks binding spike | AFK | 3 | no | S–M | Not started |
| 26 | Audio buses and sliders; Q-143–Q-146 | AFK | SFX merge | yes | S | Not started |
| 27 | N1 balance pass and playtest | HITL | 1–25 | no | S | Not started |
| 28 | Git LFS migration with a history rewrite | HITL | SFX merge, this plan branch merged, 16 | yes (rewrites every branch) | S–M | Not started |

**Q-165–Q-173 were decided on 2026-11-21**, so no issue waits on an open question any more.

**Can run while the SFX branch waits:** 1, 6, 7, 11, 12, 16–19, then 8–9 and 20 as their blockers land. Issue 3 is the gate for most code issues, so the SFX merge decision mainly sets when Issues 2, 3 and 14 can start.

---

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
**Type**: AFK · **Blocked by**: none · **Must land before the N0 couch playtest**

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
- [ ] `new weapon test-gun` produces content that passes `validate` and appears in `--gallery weapons`.
- [ ] `--boss warden-unit --phase 2` starts in phase 2 in the self-test.

**Stories**: 12, 15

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
- [ ] The golden set renders into every review sheet; the three docs are Approved or have the user's change list.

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

## Issue 22: All-screens redesign mock-ups on the gallery
**Type**: HITL · **Blocked by**: 21

**What to build**: ui-ux-designer composes every existing screen (menu, select, HUD, level-up, break with fusion and Exchange, vote, pause, results, Lab, settings, help) from the components, as gallery scenes at 1P and 4P, using the stress fixture for the break. The user reviews them together once; the approved set is the N2 build spec.

**Acceptance criteria**
- [ ] One contact sheet per screen at 1P and 4P; the user approves or gives one change list.

**Stories**: 8

## Issue 23: Aimed vs idle fallback
**Type**: AFK · **Blocked by**: 1

**What to build**: Q-165 (b), decided: a clear state change when the stick goes live (held pose, reticle or laser, tracer colour, distinct fire sound), plus the fallback firing the plain shot while the burst and unique effect need hand aim.

**Acceptance criteria**
- [ ] Per the combat-designer spec from Issue 1; goldens updated on purpose; bot bands re-run (warn-only).

**Stories**: 1

## Issue 24: Elements pass 1 and new-game load order
**Type**: AFK · **Blocked by**: 1

**What to build**: per-element impact sparks, a reaction readout and a first-element hint (as specced in Issue 1); the new-game flow shows the initial picks before the stage loads (M4 debrief).

**Acceptance criteria**
- [ ] Each element and reaction is identifiable in a greyscale 4P screenshot by shape alone; the flash lint passes.
- [ ] New game: picks appear first; no stage frame before them.

**Stories**: 2, 3

## Issue 25: Linux export preset and Steamworks binding spike
**Type**: AFK · **Blocked by**: 3 (Q-172 (a), decided)

**What to build**: a Linux export preset in `check.ps1`'s export smoke; run the goldens and a replay on Linux (WSL or Proton) to check for drift (Issue 4); a one-session spike comparing GodotSteam and Steamworks.NET (terms, .NET 10, Steam Input), written up for tech-architect.

**Acceptance criteria**
- [ ] A Linux build exports headless; replay hashes match Windows or the drift is logged against Issue 4.
- [ ] The spike note recommends a binding; any licence question goes to the user.

**Stories**: 27

## Issue 26: Audio buses and sliders; Q-143–Q-146
**Type**: AFK · **Blocked by**: the SFX branch merge (user listens first)

**What to build**: Effects / Interface (/ Music later) buses; sliders per Q-146; pan and per-player identity per Q-143 and Q-144.

**Acceptance criteria**
- [ ] Per the audio-designer spec; settings rows are data (Issue 20).

**Stories**: none new (polish)

## Issue 27: N1 balance pass and playtest
**Type**: HITL · **Blocked by**: 1–25

**What to build**: `/balance-pass` to confirm the ports changed nothing; the user plays Biome 1 on the new seams (solo is fine; couch if possible); `/playtest-debrief`.

**Acceptance criteria**
- [ ] Biome 1 plays the same apart from the aimed and elements changes; findings routed.

**Stories**: 6

## Issue 28: Git LFS migration with a history rewrite
**Type**: HITL · **Blocked by**: the SFX branch merge, this plan branch merged into `main`, Issue 16 (so the size lint ships with it)

**What to build**: Q-173 (c). tech-architect revises ADR-0005 to option C first. Then, when `main` is the only unmerged branch:
- remove the stale `.claude/worktrees/*` worktrees and their merged branches (with the user's OK: there are about 20 today);
- back up the repo (a mirror clone outside the worktree tree);
- `git lfs migrate import --everything --include="*.glb,*.png,*.jpg,*.ogg,*.wav"` and update `.gitattributes`;
- check that the build, `check.ps1`, the export and the screenshots still work from a fresh clone;
- **the user approves the force-push** to `origin` (it replaces the remote history).

**Acceptance criteria**
- [ ] A fresh clone has the binaries as LFS objects and passes `check.ps1`.
- [ ] Agent worktrees made after the rewrite build with no extra steps (`git lfs install` documented in `game/README.md`).
- [ ] The LFS storage and bandwidth in use are logged against the GitHub quota.

**Stories**: 22
