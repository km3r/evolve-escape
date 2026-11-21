# PRD: N1 Foundations

Status: Proposed · Owner: game-director (with tech-architect) · Last updated: 2026-11-21
Parent: `docs/plan/next-phase-roadmap.md` (phase N1). Decisions: Q-160–Q-164 (decided 2026-11-21); ADR-0004, ADR-0005 (Proposed). Issues: `docs/plan/issues/n1-foundations.md`.

## Problem Statement
The Biome 1 slice works, but it was built for one biome. Content is about to roughly triple (Q-160: 3 biomes, 6 bosses, 24 + 24 weapons, 12–14 characters), and today's seams would make that slow and inconsistent:
- **Bosses and hazards are code.** Each boss is ~1,000 lines of bespoke C# plus its own client draw path; gas, doors and live floor are hardcoded `World` lists. Four more bosses and two biomes of hazards would each need core edits (CLAUDE.md rule 9).
- **Silent mistakes.** The presentation loader accepts unknown fields, nothing checks that every content ID has a model (the G9 orbiting cube), and `tags.json` isn't checked against `interactions.md`.
- **Balance can't be trusted at scale.** The bot isn't calibrated, it buys naively, the runner is single-threaded, and playtest replays get overwritten, so there's no data to calibrate against.
- **Art has no gate.** The lints exist only as reports; the review loop is one full round per asset, which doesn't scale to ~270 assets.
- **The UI is hand-placed.** ~144 inline colours, system fonts, an 18 px floor (the rule is 22 px), and fixed screen enums. A coherent redesign (Q-162) needs a design system first.
- The P1 "aimed vs idle fallback doesn't feel distinct" finding has come back three times.

## Solution
Rebuild Biome 1, with the **same content and the same behaviour**, on new seams, so every later phase is mostly data and review work. N1's playable build is Biome 1 as it is today, plus the aimed-feel fix and a first elements pass. It runs on:
- **Encounters as data** (ADR-0004, Q-163): boss patterns (phases, weighted attacks, telegraph shapes, verbs), generic arena features, a cue event, a generic deployable store and one part rig in the client. Custom boss behaviour is allowed only as **structured, typed, composable pieces registered by ID and parameterised in data**, never free per-boss C#.
- **One gate**: `check.ps1` (build, tests, validate, lints, goldens, self-test, export smoke) with frozen-fixture goldens, presentation and interaction lints, `new` scaffolding and a content gallery.
- **Balance tools**: bot policies as plug-ins, `--jobs` and JSONL, odds in C#, kept replays; bot v1 and warn-only bands once the N0 playtest supplies replays.
- **Art gate**: one `assetgen lint` gate, an art review tool (Q-164) and the golden-set additions.
- **UI design system**: tokens in data, a bundled font, a glyph atlas, components, a screen router and a gallery. Every screen's redesign is mocked on the gallery for **one** review; the all-screens build is N2 (Q-162).

**Sequencing with N0.** The user is away from the desk: the N0 couch playtest and the SFX listening run alongside N1. The perf branch is merged (2026-11-21). The SFX branch (`claude/m6-sfx-8d4b71`) isn't. All N1 code goes on one integration branch, `n1`, cut from the SFX branch, so nothing conflicts; `n1` merges into `main` once the user approves the SFX. The playtest build is `n1` tagged `playtest-m6` early on, with replay keeping, the goldens and, if ready, the aimed-fallback and load-order fixes (Q-174); the rest of N1 continues on `n1` during the wait. The Git LFS migration (Issue 28) runs first, so new art lands in LFS. The issue list's **Working order** has the steps.

## User Stories

### Players
1. As a player, I want to see and hear clearly when my aimed weapon is under my control vs firing on its own, so that hand-aiming feels like a choice (Q-165).
2. As a player, I want elements and reactions to read at a glance (impact sparks, a reaction readout, a first-element hint), so that I can build around them (M3 C13).
3. As a player, I want a new run to show my initial picks before the stage, so that the start doesn't feel janky (M4 debrief).
4. As a player, I want the Biome 1 bosses and hazards to play exactly as before after the port, so that nothing I learned breaks.
5. As a player on any screen size, I want text at 22 px or more and one consistent look, so that menus read on a TV and on a Deck.

### Creative director (the user)
6. As the creative director, I want each phase to end in a playable build, so that I steer with play.
7. As the creative director, I want to review volume art as contact sheets beside the golden set with lint results, and accept by exception, so that 270 assets don't need 60 review rounds (Q-164).
8. As the creative director, I want to see every screen of the redesign together on a gallery before it's built, so that the UI stays coherent (Q-162).
9. As the creative director, I want planning and specs to go ahead while I'm away, with code that would conflict with unmerged work held back.

### Designers and agents (content)
10. As a designer, I want to write a boss as data (phases, attacks, telegraphs, verbs) and reach for a registered, typed behaviour piece only when the data can't express it, so that a new boss is a data job (ADR-0004).
11. As a designer, I want hazards and objective props to be arena features in data, so that Biomes 2–3 need no core edits.
12. As an agent, I want `evolve-runner new <kind> <name>` to write the data file, a presentation stub, a spec stub and an interactions row, then validate, so that new content starts consistent.
13. As an agent, I want the presentation loader to reject unknown fields and `validate` to fail when an ID has no model, SFX or icon (or an explicit greybox flag), so that typos and missing art never reach a playtest.
14. As an agent, I want `tags.json` checked against `interactions.md`, and `interactions.md` regrouped by system with rows generated from tags, so that interactions stay traceable at 3× content.
15. As an agent, I want `--gallery <kind>` and `--boss <id> --phase n`, so that I can preview any content without playing to it.
16. As an agent, I want one `check.ps1` with an exit code, and goldens per wave type, boss and player count on a frozen fixture pack, so that refactors prove they changed nothing.
17. As an agent, I want sim math to go through one `SimMath` wrapper, so that replays match across Windows and Linux.

### Balance
18. As the balance analyst, I want every playtest replay kept with a summary, so that the bot can be calibrated against real play.
19. As the balance analyst, I want bot buying and picking as policy plug-ins with per-slot profiles, `--jobs N` and JSONL output, so that sweeps scale and co-op teams can mix skills.
20. As the balance analyst, I want the shop-odds model in C# (`odds`), so that the Python copy stops drifting.
21. As the balance analyst, I want a frozen `human-normal` v1 and warn-only bands, so that later content shows up as band shifts (after the N0 playtest).

### Art
22. As the art director, I want one `assetgen lint` gate (triangles, pivot, palette, reserved hues, value band, silhouette IoU, sockets, provenance, coverage), so that drift is caught before the user sees it.
23. As the art director, I want the style-guide gaps filled and the golden set extended (Lunger, Warden, an icon sheet), so that the lints and reviews have a fixed reference.

### UI
24. As the UI designer, I want tokens in `presentation/ui-theme.json`, a bundled OFL font, a glyph atlas in data and reusable components with a gallery, so that the N2 redesign is assembly, not hand-placement.
25. As the UI designer, I want a screen router and a break section registry, so that new screens and break sections need no enum edits.
26. As the UI designer, I want a `ui-matrix` script (1–4P × resolutions × text sizes × colour modes) with FitProbe failing on overflow, so that every screen is checked the same way.

### Platform
27. As the tech architect, I want a Linux export preset and a Steamworks binding spike, so that Deck performance and Steam Input are testable before N4 (Q-172 (a), decided).

## Implementation Decisions
- **Order: tests before moves.** Frozen-fixture goldens and `check.ps1` land before any port. Pure moves must not change golden hashes; deliberate changes update them with a note.
- **ADR-0004 first.** tech-architect revises the escape-hatch section to "structured custom behaviour" (Q-163) before the Warden spike. Spike bar: same clear rate, kill time within ±5%, at most 2 new verbs, the same screenshots, and telegraphs still meet the 24-frame floor and the `vfx-language.md` shape table. If it fails, the user decides (open-questions entry), not the implementer.
- **Structured custom behaviour (assumption, settled in the ADR revision):** a behaviour piece is a registered ID with a typed parameter schema, declared in the boss data (for example a phase node `{"use": "behaviour/sweep-track", "params": {...}}`), with a contract test and an add-on fixture example. No per-boss classes and no per-boss `EnemyState` fields.
- **Client follows the sim.** One part rig (node ← channel) and one renderer per arena-feature kind replace `IrisDef`, `MechDef` and the per-boss draw paths.
- **UI tech: keep the code-drawn `UiCanvas`** (Q-166 (a), no spike), recorded in ADR-0006. Tokens, glyphs, text (string keys, Q-167) and settings rows are data; components and layout solvers are code. Look: lab terminal (Q-167 (a)); icons: vectors for items, serums, strains and reactions, model renders for weapons and implants (Q-169 (d)).
- **Balance calibration waits for data.** Replay retention lands before the N0 playtest; bot v1 and the band gate come after it. Bands stay warn-only through N1, aimed at Q-170 (b): Easy 70–85%, Normal 35–50%, Hard 15–30%.
- **Git LFS migration** (Q-173 (c)): binaries move to LFS with a history rewrite, once only `main` is left; the force-push waits for the user (Issue 28).
- **Audio choices wait for the user's ears.** Buses and sliders, and Q-143–Q-146, come after the user has listened to the SFX branch.
- Rule 9 throughout: every new kind of thing is a registry or a plug-in with a contract test, and the add-on fixture gains a data-only boss and a data-only arena feature.

## Module Design
Changes to the first-playable modules (`first-playable-prd.md` Module Design):

| Module | N1 change | Interface |
|---|---|---|
| Encounters | Boss patterns and arena features as data; structured behaviour pieces | `BossPattern` (phases → weighted attacks → telegraph + verbs); `ArenaFeature` (kind ID, shape, flags, warning ticks, presentation key); `IBehaviourPiece` registered by ID with a param schema |
| Effects | `SimEventType.Cue` + `verb/play-cue` | cue ID + subject; presentation and audio subscribe by cue ID |
| Combat world | Generic deployable store; `SimMath` | deployables by kind with timers and a presentation key |
| Content | Godot-free presentation records, unknown-field rejection, coverage and interaction lints, `defaults.json`, roles registry | `validate` reports each as `file › field › message` |
| Presentation | Generic part rig; one renderer per feature kind | reads channels and feature state; no per-boss code |
| UI flow | Screen router, break section registry, tokens, glyph atlas, components, gallery | screens and sections registered by ID |
| Headless runner | `new`, `--gallery`, `--boss --phase`, `--jobs`, JSONL, bot policy registry, per-slot profiles, `odds`, replay telemetry summary | CLI with exit codes |
| assetgen (tool) | `assetgen lint` gate; review tool | exit code; contact sheet + review log entry |

## Testing Decisions
- Goldens per wave type, boss and player count on a frozen fixture pack, hash sequences; the ports must keep them unchanged.
- Contract tests for every new plug-in kind (behaviour pieces, arena features, bot policies, count sources if touched).
- The add-on fixture adds a data-only boss and a data-only arena feature and plays them in a bot wave.
- Engine self-test extended to the gallery and `--boss --phase` scenes; `ui-matrix` shots for the gallery.
- `check.ps1` is the single green bar for every issue.
- `/qa-plan` at the start (Issue 1); `/balance-pass` and `/playtest-debrief` at the end.

## Out of Scope
- New content (no new weapons, enemies, bosses or biomes; that's N2–N4).
- Re-skinning or rebuilding screens (the all-screens redesign is N2); N1 only mocks them on the gallery.
- Music, real SFX and the final mix (Q-145, Q-171).
- Wave modifiers, ascension, endless, codex (N2–N5).
- Steam Input, achievements, mid-run suspend (N4–N5).
- Mod packs with assets or plug-in assemblies (deferred).

## Open Questions
| Question | Owner | Needed by |
|---|---|---|
| Q-165–Q-173 | decided 2026-11-21 (see `open-questions.md`) | — |
| Q-174 what goes into the M6 playtest build | user | Issues 23 and 29 |
| Q-143–Q-146 audio (on the SFX branch) | user, once they can listen | Issue 26 |
| Exact pass bar for the Lockdown AI port (it has objective logic, not only attacks) | tech-architect + level-boss-designer | Issue 9 |

## Further Notes
- Size: L (~1.5 slice milestones). Biggest items: the boss ports (Issues 8–9), components and gallery (Issue 21), the art lint gate and review tool (16–17).
- N1 changes no balance numbers on purpose; any change found necessary is logged for N2.
- This PRD was written from the 2026-11-20 discipline passes (tech, art, UI, systems, balance) without a fresh user interview; the user's 2026-11-21 answers (Q-160–Q-164) are the direction.

## Review notes
- **2026-11-21 main session:** Q-165–Q-173 decided. Changes: Issue 19 drops the `Control` + Theme spike (Q-166 (a)); Issue 28 added for the LFS migration (Q-173 (c)).
- **2026-11-21 main session (user: move the LFS migration up; plan around the playtest):** Issue 28 runs first and no longer waits for any merge. The new-game load order is split out of Issue 24 as Issue 29. The issue list now has a working order around the M6 playtest, and Q-174 asks what goes into the playtest build.
