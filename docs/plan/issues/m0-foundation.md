# M0 Foundation: issues

Parent PRD: `docs/plan/first-playable-prd.md` · Milestone outline: `docs/plan/milestones.md` · Created: 2026-11-03

Order = dependency order. Issues 1 and 2 can start in parallel. Issue 1 (the only HITL issue) is done: ADR-0003 is accepted, so Issue 3 is unblocked. **Expandability is a cross-cutting requirement** (PRD: Extensibility): every issue keeps stats, tags, elements, reactions, wave types and rewards in data registries and adds new behaviour through registered plug-ins; Issue 14 proves it.

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | ADR-0003: content data format | HITL | — | **Done** 2026-11-03 (ADR-0003 accepted) |
| 2 | Walking skeleton | AFK | — | **Done** 2026-11-03 (.NET 10; build, tests, self-test, export all pass) |
| 3 | First content round-trip | AFK | 1, 2 | **Done** 2026-11-03 (JSON → validate → sim → Godot; 24 sim tests) |
| 4 | Commands and replay | AFK | 2 | **Done** 2026-11-03 (replays verified across runner and Godot; crash bundles) |
| 5 | Input for 4 slots | AFK | 4 | **Done** 2026-11-03 (engine-free mapping + slot router, 9 tests; Godot adapter + join screen) |
| 6 | Content validator CLI | AFK | 3 | **Done** 2026-11-03 (`validate`; dev error screen; release fallback verified on the exported build) |
| 7 | Stats and damage formula | AFK | 3 | **Done** 2026-11-03 (stat registry by role, items, 7-step formula, F3 overlay; 54 tests) |
| 8 | Effects skeleton | AFK | 7 | **Done** 2026-11-03 (queue: depth 3, 2,000/tick budget; `verb/apply-status` plug-in; burn status; DoT kill credit; proc log in F3) |
| 9 | Camera per style guide | AFK | 3 | **Done** 2026-11-03 (framing + hard wall in the sim, `registries/camera.json`; 46 × 33 greybox arena) |
| 10 | Instanced rendering port | AFK | 3 | **Done** 2026-11-03 (`--crowd`: 300 enemies + 2,000 projectiles at ~120 fps; status tint is generic by element color, not fixed channels, for tech-architect to confirm) |
| 11 | Bot runner | AFK | 4 | **Done** 2026-11-03 (`run --seeds N --players 1..4`; placeholder Survive wave via `objective/survive`; golden hash in `game/tools/golden-hash.txt`) |
| 12 | Debug console skeleton | AFK | 4 | **Done** 2026-11-03 (`` ` `` in Godot; spawn, give weapon/item, god, seed; recorded in replays) |
| 13 | Bench mode | AFK | 10 | **Done** 2026-11-03 (`game/tools/bench.ps1`; iGPU baseline 165 fps at 1280×800 in `docs/tech/performance-baselines.md`) |
| 14 | Expandability proof + extension guide | AFK | 8, 11 | **Done** 2026-11-03 (add-on fixture, plug-in contracts, save-without-add-on, registry lint; `docs/tech/extending.md`) |

---

## Issue 1: ADR-0003: content data format

**Type**: HITL
**Blocked by**: None (can start immediately)

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Write ADR-0003, which records how all game content is defined as data (PRD: Implementation Decisions, "Content data"). The user already chose JSON + schema. The ADR settles the details:
- the folder layout per content type and stable string IDs;
- the schema approach and validator behaviour;
- how the closed, namespaced tag list from `interactions.md` is enforced;
- the shape of the effect-verb library (trigger → action with parameters);
- how bespoke behaviours are referenced by ID;
- versioning and migrations;
- what the balance tools and agents read.

Include one fully worked example per content type: weapon, Evolved recipe, mutation (serum and implant), strain, item, character, enemy, wave, boss phase.

**Expandability (user requirement):** the ADR also defines the **registries** for stats, tags, elements, reactions, wave types, branch rewards and wave modifiers, so none of them is a hardcoded list. It defines the **plug-in interfaces** (effect verb, objective type, enemy behaviour, character mechanic, bespoke behaviour) and how each is registered by ID and referenced from data. It also covers how presentation data (models, VFX, sounds) is keyed by content ID with greybox fallbacks, and how content and save versions work (unknown IDs tolerated). See the PRD's Extensibility section.

### How to verify

- **Manual**: the user reads the ADR and the examples and approves it (Status → Accepted).
- **Automated**: none. The examples become test fixtures in issue 3.

### Acceptance criteria

- [ ] Given the ADR, when a designer agent wants to add a weapon, then the ADR's example shows every required field and its tags.
- [ ] Given a bespoke implant effect that the verb library can't express, then the ADR shows how it references a C# behaviour by ID.
- [ ] Given a content file with an unknown tag, then the ADR states that validation fails and how the error is reported.
- [ ] Given a request to add a new stat, element or wave type, then the ADR shows it's a registry entry (plus a plug-in only if the logic is new), with no core changes.
- [ ] Given the user's review, then the ADR is marked Accepted (or revised).

### User stories addressed

- User story 53: content validated against a schema

---

## Issue 2: Walking skeleton

**Type**: AFK
**Blocked by**: None (can start immediately)

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Create the fresh game folder (PRD: "Fresh game folder", "Modern C#"):
- a sim-core library, its test project, a headless runner console app, and a Godot 4.7 .NET project that references the sim core;
- the solution file Godot needs for export.

Run the .NET check: try .NET 10 for the Godot project, the sim core and the release export; fall back to .NET 8 if export fails, and record the result as a short amendment note in ADR-0002.

End to end: a minimal world steps at 60 Hz in the sim and a single dot moves on screen, driven by a hard-coded input.

### How to verify

- **Manual**: launch the Godot project and see the dot move; run the exported Windows build and see the same.
- **Automated**: `dotnet test` passes (one test steps the world and asserts the dot moved); the Godot headless self-test exits 0; the headless release export completes.

### Acceptance criteria

- [ ] Given a clean checkout, when the build commands from `CLAUDE.md` run, then build, tests, self-test and export all succeed with no editor opened.
- [ ] Given the .NET check, then the chosen target framework and the reason are recorded.
- [ ] Given the export fails on .NET 10, then the project uses .NET 8 and the failure is documented.

### User stories addressed

- User story 51: exported Windows builds

---

## Issue 3: First content round-trip

**Type**: AFK
**Blocked by**: Issue 1, Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The first tracer bullet through every layer (PRD modules 1, 4, 10):
1. One weapon and one enemy are defined as JSON in the ADR-0003 format.
2. The Content module loads and validates them.
3. The Combat world spawns a player with that weapon and one enemy.
4. The player's auto weapon fires at the enemy until it dies.
5. Godot shows it in greybox.

### How to verify

- **Manual**: launch the Godot project; the player shoots the enemy and it disappears.
- **Automated**: a test loads the fixture content, steps the world, and asserts that a Kill event with the right owner occurs within N ticks; a second test loads a file with an unknown tag and asserts that loading fails with a ValidationReport naming the file and field.

### Acceptance criteria

- [ ] Given valid weapon and enemy JSON, when the world runs, then the enemy dies to the weapon's damage and a Kill event credits the player.
- [ ] Given a JSON file with an unknown tag, then loading fails with an error that names the file, the field and the tag.
- [ ] Given changed weapon damage in the JSON, then the time-to-kill changes accordingly, with no code change.
- [ ] Given a second weapon added as a new JSON file only, then it loads and works with no code change; it renders with a greybox fallback when it has no asset.

### User stories addressed

- User story 2: auto weapons fire on their own
- User story 53: content validated against a schema

---

## Issue 4: Commands and replay

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD modules 7 and 9, the deterministic backbone:
- All player input reaches the sim as per-tick commands for 4 slots.
- Seeded random streams per system and per player.
- A command log and periodic state hashes make up a replay file, and playback reproduces the hashes.
- An unhandled exception writes a crash bundle: log, seed and replay.

### How to verify

- **Manual**: play a few seconds, quit, run the replay, and see the same movement.
- **Automated**: record a bot session, replay it, and assert identical hashes at every checkpoint; change one command and assert the hashes diverge; force an exception and assert the crash bundle contains a replay that reproduces the state up to the crash.

### Acceptance criteria

- [ ] Given the same seed and the same commands, then two runs produce identical state hashes.
- [ ] Given a recorded replay, when it's played back headless, then every checkpoint hash matches.
- [ ] Given an unhandled exception, then a crash bundle with log, seed and replay is written and the game exits cleanly.

### User stories addressed

- User story 55: replay and state hashes
- User story 58: crash writes log, seed and replay

---

## Issue 5: Input for 4 slots

**Type**: AFK
**Blocked by**: Issue 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 11. Port the spike's input router into the game: up to 4 pads plus keyboard/mouse map to commands for slots 1–4.
- Layout: LT dash, RT focus/fire, LB interact, RB reserved (Q-055).
- Keyboard/mouse aims at the cursor only while fire is held (Q-056).
- An unplug pauses the game until the pad reconnects (Q-053).

Joining happens at a placeholder pre-run screen, because the player count is locked at run start.

### How to verify

- **Manual**: with 2 pads and keyboard/mouse, join 3 slots, move each, and unplug one pad; the game pauses, and resumes on reconnect.
- **Automated**: unit-test the device → command mapping with simulated device states (deadzones, the KBM fire-held rule, unplug → pause command).

### Acceptance criteria

- [ ] Given a keyboard/mouse player not holding fire, then their aim command is "idle" (auto fallback applies).
- [ ] Given a pad unplugged mid-wave, then the sim receives a pause and resumes only after reconnect.
- [ ] Given 4 slots already joined, then a 5th device can't join.

### User stories addressed

- User story 6: keyboard/mouse aims while fire is held
- User story 48: unplug pauses until reconnect

---

## Issue 6: Content validator CLI

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 14 (validate command) and the failure defaults:
- `validate` checks every content file: schema, closed tag list, references between content, recipe-graph rules, element and family coverage rules.
- It prints every error with file, field and reason, and exits non-zero on failure.
- A dev build of the game refuses to start on invalid content and shows the same list.
- A release build falls back to the last valid content set and logs it.

### How to verify

- **Manual**: break a content file, run `validate` and launch the dev build; both list the error.
- **Automated**: fixture sets with known errors (unknown tag, missing reference, an Evolved weapon used as a fusion parent, duplicate ID), each asserting the exact error and a non-zero exit code; a valid set exits 0.

### Acceptance criteria

- [ ] Given 3 different errors in 3 files, then all 3 are reported in one run (not just the first).
- [ ] Given invalid content in a dev build, then the game shows the error list instead of starting.
- [ ] Given invalid content in a release build, then the last valid content set loads and the failure is logged.

### User stories addressed

- User story 53: content validated against a schema
- User story 63: release builds fall back to the last valid content

---

## Issue 7: Stats and damage formula

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 2:
- Every entity has a stat block (the full stat list from `characters.md`) built from base values plus modifiers that apply by tag filter (e.g. "+20% damage to `family:firearm`").
- Damage resolves through the 7-step formula in `interactions.md`, returning a breakdown.
- End to end: one item defined as JSON boosts the player's weapon, kills get faster, and a debug overlay shows the per-hit breakdown.

### How to verify

- **Manual**: give the player the item (via a temporary key or fixture); the overlay shows each formula step and the higher final damage.
- **Automated**: table-driven tests for each formula step, additive vs. "more" stacking, caps, tag-filter matching (including hybrid half-strength and the dual-family higher-stat rule), and armor floors.

### Acceptance criteria

- [ ] Given two "+10% damage" modifiers, then they add (+20%) in the increased pool.
- [ ] Given a modifier filtered to `family:firearm`, then it doesn't apply to a `family:bio` weapon.
- [ ] Given a `mode:hybrid` weapon and an `aimed` modifier, then it applies at half strength.
- [ ] Given any hit, then the breakdown lists all 7 steps with their values.
- [ ] Given a new stat added only to the stat registry (with its stacking rule and clamp), then items can modify it and the overlay shows it, with no code change (no hardcoded stat enum).

### User stories addressed

- User story 57: damage breakdown overlay

---

## Issue 8: Effects skeleton

**Type**: AFK
**Blocked by**: Issue 7

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 3, minimal but safe:
- The deferred event queue with depth limit 3 and a per-tick budget, carrying events over to later ticks.
- One data-driven verb (`on-hit` → apply status) and one status (Thermal burn: refresh and stack rules, ticking about 10 times a second).
- Kill credit for damage-over-time ticks.
- A proc-chain log overlay showing who applied, who triggered and who got credit.

### How to verify

- **Manual**: a burn weapon sets enemies burning; the proc log shows the chain; a burn kill credits the player who applied the burn.
- **Automated**: a test builds a chain deeper than 3 and asserts it stops at depth 3; a test floods the queue past the budget and asserts the rest finishes on later ticks with no events lost; refresh and stack tests; a DoT kill-credit test, including when the owner is out.

### Acceptance criteria

- [ ] Given a chain of follow-up effects, then nothing beyond depth 3 executes.
- [ ] Given more follow-up events than the per-tick budget, then the excess runs on the next ticks and the tick time stays within budget.
- [ ] Given a burn applied by P1 that kills an enemy, then the Kill event credits P1, even if P1 is out.
- [ ] Given the verb and the status, then both are registered by ID through the plug-in interface and referenced from data; the event queue has no code specific to them.

### User stories addressed

- User story 57: proc-chain log overlay
- User story 62: big cascades finish over several ticks instead of freezing

---

## Issue 9: Camera per style guide

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 10 (camera), following `docs/art/style-guide.md`:
- Orthographic camera at 60° pitch.
- It zooms to fit all players, between the closest zoom and the max zoom-out from the 48 px rule (Q-066).
- A hard wall at max zoom keeps players inside the frame, with a 5% inset (Q-059).
- A greybox arena sized to fit the frame (about 46 × 33 units).

### How to verify

- **Manual**: with 2–4 slots (bots or pads), spread players apart; the camera zooms out to the limit, and players can't move past the frame inset.
- **Automated**: a test computes the frame for given player positions and asserts the clamp; a test asserts players at the wall can't move outward.

### Acceptance criteria

- [ ] Given players spreading apart, then the camera zooms out until max zoom and no further.
- [ ] Given max zoom, then no player can move outside the frame inset.
- [ ] Given 1280×800, then a player at max zoom is at least 48 px tall on screen.

### User stories addressed

- User story 10: the camera never loses me

---

## Issue 10: Instanced rendering port

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 10 (crowds): port the spike's GPU-instanced rendering into the game client.
- Enemies and projectiles use buffer upload with fixed bounds.
- Enemies use the vertex-shader walk cycle with per-instance data, following the art style guide's crowd plan: status, elite trait, hit flash.
- Projectiles take their core color from their element, with the owner color as a trail, plus the friendly-vs-hostile edge rule for ground effects (greybox versions).

### How to verify

- **Manual**: a debug scene with hundreds of enemies and projectiles renders smoothly, with element colors and owner trails visible.
- **Automated**: the engine self-test asserts that the visible instance counts equal the sim's entity counts after N ticks.

### Acceptance criteria

- [ ] Given 300 enemies and 2,000 projectiles, then they render with one draw call per type (instanced).
- [ ] Given an enemy with a status, then its per-instance data shows it (greybox tint).
- [ ] Given a friendly ground effect and an enemy hazard side by side, then they use the different edge treatments from the style guide.

### User stories addressed

- User story 8: friendly ground effects look different from enemy hazards

---

## Issue 11: Bot runner

**Type**: AFK
**Blocked by**: Issue 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 14 (run command): `run --seeds N --players 1..4`.
- Bots fill player slots and play a placeholder Survive wave headlessly.
- It reports per-run results (time, kills, errors, sim ms per tick, event-queue peak) and an aggregate summary, and exits non-zero on any exception or budget breach.
- A golden-hash check compares a fixed scenario against a stored hash.

### How to verify

- **Manual**: run 50 seeds with 4 players; read the summary report.
- **Automated**: a test runs 5 seeds and asserts exit code 0; a test asserts the golden hash matches; a deliberately broken fixture (an exception in a bot run) asserts a non-zero exit.

### Acceptance criteria

- [ ] Given N seeds, then N runs complete and the summary lists each seed's result.
- [ ] Given an exception in any run, then the runner exits non-zero and names the seed.
- [ ] Given the fixed scenario, then its hash matches the golden value (or the test fails with both hashes printed).

### User stories addressed

- User story 54: bots play whole runs headlessly

---

## Issue 12: Debug console skeleton

**Type**: AFK
**Blocked by**: Issue 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 13: an in-game console whose commands become sim commands, so they also work headless and in replays.

First commands: spawn enemy (type, count, position), give weapon, god mode, set seed, show seed.

The rest of the QA list from story 56 is added as later milestones need it.

### How to verify

- **Manual**: open the console in Godot, spawn 20 enemies, give a weapon, toggle god mode.
- **Automated**: a test sends the same console commands through the headless runner and asserts the resulting state; a test asserts that console commands appear in, and replay from, the command log.

### Acceptance criteria

- [ ] Given "spawn enemy crawler 20", then 20 crawlers exist next tick, in Godot and headless alike.
- [ ] Given a replay that contains console commands, then playback reproduces their effects.
- [ ] Given an unknown command or bad argument, then the console prints usage and nothing changes.

### User stories addressed

- User story 56: debug console

---

## Issue 13: Bench mode

**Type**: AFK
**Blocked by**: Issue 10

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 14 (bench) plus the client: port the spike's bench mode into the game.
- A scripted stress scene with bots (4 players, a full wave's enemy count, projectiles) records frame times, main-thread CPU, GPU time and sim ms.
- It writes a Markdown row plus a CSV, then quits.
- It supports `--gpu-index` for the integrated GPU at 800p.

### How to verify

- **Manual**: run the bench on the desktop GPU and on the integrated GPU at 1280×800; read the report.
- **Automated**: a smoke test runs a 3-second bench and asserts the report file is written with the expected columns.

### Acceptance criteria

- [ ] Given `--gpu-index 1 --resolution 1280x800`, then the report names the integrated GPU and the resolution.
- [ ] Given a bench run, then avg/1%-low FPS, frame p50/p99, main-thread CPU, GPU ms and sim ms/tick are reported.
- [ ] Given the M0 greybox scene, then the integrated-GPU result is recorded as the baseline for later milestones.

### User stories addressed

- User story 60: performance bench mode

---

## Issue 14: Expandability proof + extension guide

**Type**: AFK
**Blocked by**: Issue 8, Issue 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Prove the architecture is expandable (PRD: Extensibility section, user stories 64–68):
- An **add-on fixture**: a separate content folder that adds a brand-new stat, tag, element, effect verb (a test plug-in), enemy and wave type.
- The add-on is loaded together with the base content, and a bot plays a wave that uses all of it, with no edits to core code.
- **Contract tests** for every plug-in interface that exists so far (effect verb, status, objective type).
- A save written with the add-on loads cleanly without it: unknown IDs are skipped and reported.
- Write `docs/tech/extending.md`: one short "how to add X" recipe per kind of addition from the PRD's Extensibility table. `/new-content` is pointed at it.

### How to verify

- **Manual**: read `docs/tech/extending.md` and follow one recipe (e.g. add an enemy) end to end.
- **Automated**: the add-on fixture test passes (a wave completes, and the new stat, element and verb all have observable effects); contract tests pass for every registered plug-in; the save-without-add-on test passes; a lint fails the build if sim or client code contains a hardcoded list of registry values (e.g. a stat enum).

### Acceptance criteria

- [ ] Given the add-on folder, when it loads with the base content, then a bot wave uses the new enemy, stat, element, verb and wave type with no core code edits.
- [ ] Given a new plug-in implementation that breaks its interface contract, then its contract test fails.
- [ ] Given a profile that references add-on content, when the add-on is removed, then the profile loads, the missing IDs are skipped and a notice lists them.
- [ ] Given `docs/tech/extending.md`, then every row of the PRD's Extensibility table has a recipe.

### User stories addressed

- User story 64: content by data files only
- User story 65: stats, tags, elements and reactions via registries
- User story 66: new mechanics as plug-ins
- User story 67: old saves survive removed content
- User story 68: "how to add X" guide

---
