# M4 Meta + difficulty: issues

Parent PRD: `docs/plan/first-playable-prd.md` · Milestone outline: `docs/plan/milestones.md` · Created: 2026-11-13 (breakdown approved by the user 2026-11-13)

Order = dependency order. M4 is solo, but every system works for 1–4 slots. Issues 1, 2 and 3 can start right away; Issues 4–9 swap in Issue 1's approved numbers as data.

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`). Difficulties, unlock rules, research formulas and challenges are data; challenge logic is a plug-in registered by ID.
- **No permanent power** (`characters.md`): unlocks add options, never strength.
- The profile is never lost: migrations, dormant IDs (Q-102), corruption recovery, and a newer save is never overwritten.
- Each system ships its debug-console commands and keeps the add-on fixture, the registry lint, the state-coverage guard, the golden hash (updated on purpose), the bot runner and the engine self-test green.
- Q-101: the refactors this milestone needs (Issue 2) land before the systems that build on them, and a pure move never changes the golden hash.

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | M4 specs + QA plan | HITL | — | Not started |
| 2 | Architecture prerequisites (Q-101) | AFK | — | Not started |
| 3 | Profile v2: migrations, dormant IDs, run results | AFK | — | Not started |
| 4 | Easy / Normal / Hard | AFK | 1, 2 | Not started |
| 5 | Research data | AFK | 1, 3 | Not started |
| 6 | Locked content and unlock rules | AFK | 1, 3 | Not started |
| 7 | The Lab: spend research data | AFK | 5, 6 | Not started |
| 8 | Challenges + the first challenge | AFK | 1, 3, 6 | Not started |
| 9 | Accessibility settings | AFK | 1 | Not started |
| 10 | Balance pass: difficulties and the research economy | AFK | 4–8 | Not started |
| 11 | M4 playtest | HITL | 1–10 | Not started |

## Issue 1: M4 specs + QA plan

**Type**: HITL
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The design specs M4 builds from, each `Proposed` for the user's approval, plus the M4 QA plan:
- **Meta and unlocks** (systems-designer, `docs/design/content/meta/`): the research data formula per run (by result, waves cleared, difficulty), what starts unlocked and what's locked (characters, ~3 weapons, ~4 mutations, ~2 items), unlock costs, the first challenge and what it unlocks. Settles the starter-count conflict (PRD: 2 starters; `characters.md`: 4) as a user question.
- **Difficulty modes** (difficulty-designer, `difficulty.md` Base modes): Easy / Normal / Hard knobs and values, with the telegraph floor and the human-strength anchors.
- **UI** (ui-ux-designer, `ui-ux.md`): the difficulty pick, locked tiles in select (condition + progress), the research line on results, the Lab screen, challenge progress and completion, the accessibility subset (flash reduction, reduced motion, text size, colour-blind check).
- **QA plan** (`/qa-plan`, `docs/qa/test-plans/m4-meta-difficulty.md`).
User decisions go to `docs/open-questions.md`.

### How to verify

- **Manual**: the user reads the specs and approves them (or asks for changes).

### Acceptance criteria

- [ ] Given the specs, then every number has a data home and a range, and every choice the user must make is a `Q-1xx` entry.
- [ ] Given the QA plan, then each issue below has cases and automation candidates.

### User stories addressed

- User story 31: Easy / Normal / Hard
- User stories 33–36: starters, unlocks, saves, corruption recovery

---

## Issue 2: Architecture prerequisites (Q-101)

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

What `docs/tech/2026-11-07-architecture-review-m3.md` and Q-101 put at the start of M4: **R2**, the wave spawning and threat budget move out of `World` into their own class behind a narrow interface, as a pure move (where difficulty knobs will plug in); and the quick wins: a `simVersion` in replays (the verifier warns on a mismatch), runner flags `--god`, `--force-branch` and `--hashes`.

### How to verify

- **Automated**: the golden hash and the 50-seed per-seed hashes are identical before and after the move; replays from before still verify; the new runner flags are covered by runner tests.

### Acceptance criteria

- [ ] Given the refactor, when the golden scenario and a 50-seed sweep run, then every hash is unchanged.
- [ ] Given a replay from another sim version, then the verifier says so instead of failing silently.

### User stories addressed

- (enabling work; PRD Module Design: Encounters, Replay, Headless runner)

---

## Issue 3: Profile v2: migrations, dormant IDs, run results

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The profile becomes something M4 can build on (PRD module 8): a migration chain by version (v1 → v2), IDs for content that isn't installed kept **dormant** and written back (Q-102), a save from a newer build opened **read-only** (never overwritten), a `RunResult` record built by the sim at the run's end (outcome, slots, difficulty, character, seed, scenario flag) and a pure `ProfileRules.Apply(profile, result)` that later issues extend (research, challenges). Playtest scenario runs follow Q-107.

### How to verify

- **Automated**: a v1 save migrates to v2 and round-trips; unknown IDs survive a load and save; a newer-version save isn't overwritten and the player is told; Apply is pure (same inputs → same profile).

### Acceptance criteria

- [ ] Given a v1 profile, when loaded, then it migrates and nothing is lost.
- [ ] Given a profile with an add-on's IDs and the add-on removed, when saved, then the IDs are still in the file.
- [ ] Given a save from a newer version, then the game loads defaults read-only and never overwrites it.

### User stories addressed

- User story 35: progress persists
- User story 36: corrupted saves recover

---

## Issue 4: Easy / Normal / Hard

**Type**: AFK
**Blocked by**: Issues 1, 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A `difficulties` registry in data with the approved knobs (budget, telegraph multiplier with the 24 f floor, revive charges, elites, heal drops, …), `WorldSetup.Difficulty`, and one `RunScaling` object that resolves difficulty and player count for the systems that read them. Picked once for the team in select (the existing shared run setting), shown on the HUD and results, saved in replays and run results. Bots sweep every difficulty.

### How to verify

- **Manual**: pick Easy and Hard in select; the run plays and results say which.
- **Automated**: each difficulty changes exactly its knobs; the telegraph lint holds at every difficulty; a replay records its difficulty; a bot sweep runs Biome 1 at all three with no exceptions.

### Acceptance criteria

- [ ] Given Easy, then the knobs apply and no telegraph drops below 24 f.
- [ ] Given a difficulty from an add-on pack, then it appears in select without code changes.

### User stories addressed

- User story 31: Easy / Normal / Hard

---

## Issue 5: Research data

**Type**: AFK
**Blocked by**: Issues 1, 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Research data earned per run by the approved formula (data), computed from the `RunResult` in `ProfileRules.Apply`, shown on the results screen (replacing the "arrives in M4" placeholder), and banked in the profile.

### How to verify

- **Manual**: finish (or lose) a run; results show the research earned; the next run's menu shows the new total.
- **Automated**: the formula matches the spec for won, survived and lost runs at each difficulty; scenario runs follow Q-107.

### Acceptance criteria

- [ ] Given a run's result, then research earned matches the formula and is saved.

### User stories addressed

- User story 32: results show research data earned
- User story 34: earn research data each run

---

## Issue 6: Locked content and unlock rules

**Type**: AFK
**Blocked by**: Issues 1, 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An `unlock` rule on characters, weapons, mutations and items in data (starts unlocked / research cost / challenge ID), the profile's unlocked set, and a snapshot of available IDs in `WorldSetup` so the shop, picks, fusion offers and select only use unlocked content (no permanent power). Select shows locked characters with their condition and progress; Random picks unlocked only.

### How to verify

- **Manual**: a fresh profile sees the approved starters; locked characters show their condition.
- **Automated**: no locked ID ever appears in a shop, pick or recipe hint across a seed sweep; unlocking adds it; replays record the snapshot.

### Acceptance criteria

- [ ] Given a locked weapon, then no shop or pick offers it.
- [ ] Given a new unlock, then the next run offers it.

### User stories addressed

- User story 33: 2 characters at the start (per the approved spec)
- User story 34: unlock characters and content

---

## Issue 7: The Lab: spend research data

**Type**: AFK
**Blocked by**: Issues 5, 6

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A screen from the main menu (ui-ux spec from Issue 1) to spend research data on unlocks: what's locked, costs, a confirm, saved at once. Controller-first, works with any connected device like the main menu (Q-105).

### How to verify

- **Manual**: spend research on a character; it's selectable next run.
- **Automated**: the self-test builds the Lab; a purchase deducts and unlocks, and can't go negative.

### Acceptance criteria

- [ ] Given enough research, when buying an unlock, then it's unlocked and saved.
- [ ] Given too little, then the purchase is refused with the reason.

### User stories addressed

- User story 34: unlock characters and content with research data

---

## Issue 8: Challenges + the first challenge

**Type**: AFK
**Blocked by**: Issues 1, 3, 6

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A challenges registry; each challenge's logic is a `challenge/…` plug-in that reads the `RunResult` (and run events where needed). Progress lives in the profile; completion unlocks what the challenge names, with a results line and a toast. The first challenge per Issue 1's spec.

### How to verify

- **Manual**: meet the challenge; results announce it and the unlock is available.
- **Automated**: the challenge plug-in passes its contract test; meeting and missing the condition both behave; an add-on challenge loads without code changes.

### Acceptance criteria

- [ ] Given a run that meets the challenge, then it completes once and unlocks its reward.

### User stories addressed

- User story 34: unlock a character by a challenge

---

## Issue 9: Accessibility settings

**Type**: AFK
**Blocked by**: Issue 1

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The PRD's accessibility subset in the existing Settings page (replacing Q-106's "coming later" line): flash reduction, reduced motion, text size, and a colour-blind check of the default palette, wired through the HUD, VFX and feedback per the ui-ux spec. Saved in the profile.

### How to verify

- **Manual**: toggle each; the HUD and effects follow.
- **Automated**: settings round-trip in the profile; the self-test builds every HUD screen at each text size without overflow errors.

### Acceptance criteria

- [ ] Given flash reduction on, then no full-screen flash plays.
- [ ] Given the largest text size, then every screen still fits (no scrolling, Q-084).

### User stories addressed

- PRD open question: accessibility subset in the slice

---

## Issue 10: Balance pass: difficulties and the research economy

**Type**: AFK
**Blocked by**: Issues 4–8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

`/balance-pass` over M4: bots with the human-strength profiles at each difficulty against the per-slot bands (`difficulty.md`), and the research economy (runs to each unlock). A dated report in `docs/balance/`; data changes within the specs' ranges.

### How to verify

- **Automated**: the sweeps run headless; the report lists each difficulty's pass rate and slot times, and runs-to-unlock.

### Acceptance criteria

- [ ] Given the sweeps, then each difficulty sits in its band or the report says why not.

### User stories addressed

- User stories 31, 34

---

## Issue 11: M4 playtest

**Type**: HITL
**Blocked by**: Issues 1–10

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An exported build and a playtest guide; the user plays fresh-profile to first unlock, each difficulty, a challenge and the Lab, then `/playtest-debrief`.

### How to verify

- **Manual**: the user plays and reports.

### Acceptance criteria

- [ ] Given the build, then the user can play from a fresh profile to an unlock at each difficulty.

### User stories addressed

- User stories 31–36

---

## Issue 12: Triage and Sightline (the character unlock goals, Q-114)

**Type**: AFK
**Blocked by**: Issues 6, 8 (Sightline's challenge)

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The two new characters approved on 2026-11-14 (`docs/design/content/characters/triage.md`, `sightline.md`; exclusive mutations `content/mutations/stim-injectors.md`, `spotter-lens.md`; rows in `interactions.md` §13) as data, plus the small engine pieces they need: an `aura` field on characters (ally regen, self vs ally stacking per G15), `maxActive` on apply-status (Spotter Lens marks), and a hand-aimed flag stored on the shot at fire time (G16; Dead eye and Spotter Lens read it). Triage unlocks by research (80), Sightline by the Steady Hand challenge (`challenge/boss-kill-with-build`). Select, HUD and results show them like the other characters.

### How to verify

- **Automated**: rule tests for each character's rule and exclusive mutation at 1–4P (aura overlap, out and returning players, in-flight shots after the stick goes idle); the challenge completes from a `RunResult` and unlocks Sightline; bot sweeps with each character finish with no exceptions.
- **Manual**: unlock both from a fresh profile and play a run with each.

### Acceptance criteria

- [ ] Given a fresh profile, then Triage and Sightline are locked and every other character is playable.
- [ ] Given two Triages, then regen follows the G15 rule and never passes the cap.
- [ ] Given a shot fired while hand-aiming, when the stick goes idle before it lands, then it still counts as hand-aimed.

### User stories addressed

- User story 33: characters to unlock
