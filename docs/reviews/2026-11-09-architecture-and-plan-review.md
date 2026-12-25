# Architecture and plan review: 2026-11-09

Status: Draft · Owner: main session · Last updated: 2026-11-09

Scope: the plan (`docs/plan/`, ADR-0002, ADR-0003, `docs/tech/extending.md`, vision, open questions) and the build (`game/` at 9da63ad, M0–M3 plus the main menu). This follows `docs/tech/2026-11-07-architecture-review-m3.md`; findings from that review are repeated only where their status changed.

## What was checked

| Check | Result |
|---|---|
| `dotnet build` + `dotnet test` (Release) | 0 errors, 609 tests pass in 11 s |
| `evolve-runner validate` | 0 errors, 0 warnings |
| `evolve-runner golden` | pass |
| Godot headless `--selftest` | pass (replay, instanced render, UI at 1–4P) |
| `evolve-runner run --run run/biome-1 --seeds 6 --players 1` | 0 crashes; **0/6 runs clear wave 1** (bots without god mode) |
| Code read | `World*.cs`, hash and coverage guard, `RunSession`, replay, profile, boss behaviours, client `Main.cs` and UI outline |

Not checked: the exported build, the GPU bench, 2–4P bot sweeps, the art pipeline, and playing the game.

## Verdict

**The foundation is good and the build is healthy. The main risk is in the plan, not the code: production has outrun validation.** The project is six days old with 134 commits, about 18k lines of sim, 9k of client and 9k of tests. In that time one human playtest has happened (M1, 2026-11-04). M2 and M3 are built but unplayed, and the bots cannot survive wave 1 without god mode, so nothing yet says whether build-craft or the run structure is fun or fair. Play the M3 build before any M4 work.

On architecture, the engine-free sim, the content pipeline and the test discipline all hold up. Three things need attention before content scales: bosses are bespoke C# with their numbers in code, the state hash is still hand-maintained with gaps the guard cannot see, and the client's `Main.cs` is the place M4 and M5 will pile onto.

## Plan findings

| # | Finding | Evidence | Recommendation |
|---|---|---|---|
| P1 | **Milestone gates are being skipped.** The PRD's premise is that every decision is at risk until a playable build answers it, and each milestone ends with a playtest. The M2 playtest was folded into M3; M3 is waiting. Three milestones of design now rest on M1 feedback about combat feel only | `milestones.md`; `docs/playtests/` has one debrief | Hold M4 until the M3 playtest and debrief are done. Treat a playtest as a hard gate, not a checklist item |
| P2 | **Headless balance has no survival signal.** Story 54 and the testing plan expect bots to finish Biome 1. Every sweep so far uses god-mode bots, which measure pace and economy only. Solo bots without god mode die in wave 1 at about 35 s | run above; `2026-11-07-biome1-bot-sweep.md`; known-issues "Balance watch" | Find out which it is: wave 1 too hard, or bots too weak. The playtest answers the first. Then give the bots enough skill (dodge telegraphs, kite) to make `--no-god` sweeps mean something before M4 adds Easy/Normal/Hard, which cannot be tuned without it |
| P3 | **Pillar 1 is untested until M5.** "Chaos you can read" with four players ranks first, but human co-op play is scheduled last. The sim and select screen already support 2–4 joined players | `vision.md`; selftest joins 4 at select | Add one 2-player couch session to the M3 playtest. It costs nothing and tests the top pillar, the shared camera wall and the simultaneous break panels months early |
| P4 | **"M5 risk is mostly UI and feel, not architecture" is half true.** The sim side holds (four slots, 4P sweeps). The client side does not: revives, Exchange handshake, continue-without-Pn and unplug pause all land on `Main.cs` and `BreakScreen.cs` (see A4), and break actions still run outside the tick (R4) | `Main.cs` 1,012 lines; `BreakScreen.cs` 1,848 | Keep R4 as the M5 prerequisite (Q-101) and add A4 to it |
| P5 | **Doc statuses no longer mean anything.** The PRD is still `Proposed`; nine of ten design docs are `Draft` though the game is built from them; pillars still say "await user confirmation" while rule 3 uses them to break ties; `milestones.md` says M1 and M3 are "In progress" | doc headers | One pass: the user confirms the pillars and approves the PRD; docs that shipped get `Approved` or a note saying which sections are. Fix the milestone table |
| P6 | **`extending.md` is stale**, and it is the guide agents follow. It says mutation, strain and recipe loading is "TBD: M2", bosses are `bosses/<name>.json` built from verbs (no such kind exists), presentation files are TBD for M1 | `extending.md:28,36,49,74,99` | tech-architect updates it to match the build, including the real boss recipe (A1) |
| P7 | **Docs are growing past rule 8.** `ui-ux.md` is 1,333 lines and `interactions.md` 851. The decided-questions table holds 100+ rows of long prose | `wc -l` | Split `ui-ux.md` by screen; archive decided questions older than a milestone into a log file |
| P8 | **No automated gate.** There is no CI and no hook; green builds depend on each session remembering to run four commands | no `.github/` | One script (`game/tools/check.ps1`: test, validate, golden, selftest) and a pre-push hook or a GitHub Action for the three that need no Godot |

## Architecture findings

### What holds up (keep)
- **The sim boundary.** `Evolve.Core` has no package references; the client drives it only through `RunSession.Step`, `Act` and `Console`; no client call to a `World` mutator was found.
- **Determinism habits.** Seeded PCG streams per system and per player, sorted dictionaries or sorted mixing for keyed state, console lines and break actions recorded in replays, crash bundles that reproduce.
- **Content pipeline.** Unknown fields rejected, registries in data, the add-on fixture, the registry lint. Adding the M3 arenas and waves was a data-only change.
- **Agent tooling.** CLI-scripted screenshots, fake pads, scripted key presses and the self-test make the client checkable without a human. This is unusually strong.
- **Follow-through.** The 2026-11-07 review's R1 guard, the kind-checked references, the freeze capability flag and the branch-reward flags were all done within a day.

### Problems

| # | Finding | Evidence | Recommendation | When |
|---|---|---|---|---|
| A1 | **Bosses break rule 6 and the ADR-0003 boss model.** ADR-0003 and the PRD say a boss is data: phases and attacks built from verbs, with an optional bespoke behaviour. In the build each boss is one monolithic C# behaviour (plus, for the Lockdown AI, a 365-line objective), and about 35 tuning numbers per boss are C# property defaults. `warden-unit.json` passes one parameter. Balance tools that read JSON see none of the boss's damage, wind-ups or cadence. The two bosses each carry their own sweep and deploy code. State is bit-packed into one int (`A = last + 4 × repeats + 16 × mask`) | `WardenBehaviour.cs:8-52`, `LockdownAiBehaviour.cs:10-18`, `enemies/warden-unit.json` | (1) Now, cheap: write every boss number into the JSON and make the params `required`, so data is the source of truth. (2) Before Biome 2: split attacks into reusable attack plug-ins (sweep, charge, ring, deploy) with a data-driven chooser per phase, and give behaviours named state fields. (3) Amend ADR-0003 to describe what a boss really is | (1) with the M3 playtest fixes; (2) with R3 |
| A2 | **The hash guard checks names, not contents.** `StateCoverageTests` is a hand-kept list of `World` field names. It catches a new field, but not a new member inside a struct, and it trusts that a listed field is really mixed. Outcome-affecting state still unhashed: projectile `Pierce`, `LastHit`, `Extra`, `Scale`, `Slot`; lob origin, duration, owner and weapon; mine `Y` and owner; enemy `MaxHp`, `ShieldMax`, freeze fields; weapon `PartLock`; `_modifiers` and `_itemEffects` by count only | `World.cs:2864-2990`, `World.HashExtras.cs`, `StateCoverageTests.cs` | Replace the hand-written hash with one `WriteState(IStateWriter)` per subsystem that feeds both the hash and a snapshot. Then the real test is automatic: snapshot, restore into a fresh world, step both N ticks, compare. That also delivers the save/restore that resync and mid-run saves need | start of M4 (it is the rest of R1) |
| A3 | **Numbers hidden in C# defaults (rule 6), beyond bosses.** About 330 numeric defaults on definition and parameter records (`Definitions.cs` 121, `MoreBehaviours.cs` 44, `Deliveries.cs` 27). `World` still has `PlayerSpeed = 6f` marked "placeholder until characters come from content" | grep `{ get; init; } = <number>` | `evolve-runner dump --resolved` (effective content with defaults filled in) for the balance tools, plus the JSON Schema export that ADR-0003 §6 promised and that still does not exist. Move `PlayerSpeed` into `combat.json` | start of M4 |
| A4 | **`Main.cs` is a god object.** One node holds seven modes, 50 fields, CLI parsing, the fixed-step loop, select, menu, profile, settings, scenarios, bench, replay and three self-tests. Flow is `if (_mode == …)` chains with early returns | `Main.cs:45-303` | Before M4 adds profile and unlock flow: extract an app-state machine (one class per screen with enter, update, exit), and move CLI parsing and the self-tests into their own files. No behaviour change; the self-test is the safety net | start of M4 |
| A5 | **`Evolve.Core` is more than the sim.** The same assembly holds profile storage, menu and playtest documents, demo scenes, bots, the economy simulator and the debug console. That is why `World` needs 270+ public members and public mutators (`GiveItem`, `SetPlayerPosition`, `SpawnProjectile`, `SetMechanicGaugeForTest`): everything outside `World` is a peer | `Menus/`, `Profile/`, `Scenes/`, `Bots/`, `Runs/EconomySim.cs`; `World.cs:419-955` | Split into `Evolve.Sim` (rules only) and `Evolve.App` (profile, menus, bots, tools). Mutators become `internal` with `InternalsVisibleTo` for tests and the console; the client gets a read-only view. The compiler then enforces ADR-0002 | with R4, before M5 |
| A6 | **Events are a closed enum, and meanings are packed into numbers.** `SimEventType` has 15 fixed values; a plug-in cannot emit a new kind. A boss phase start still travels as `Mechanic` with amount `10 + n`. ADR-0003 lists a `play-cue` verb that does not exist | `SimEvent.cs`, earlier review Q1 | Add a generic `Cue` event keyed by a string ID from data, and a `verb/play-cue`. Art and audio in M6 depend on this | before M6 |
| A7 | **Default content IDs are hardcoded in three places.** `"run/biome-1"`, `"weapon/security-smg"` and `"arena/cellblock-a"` appear in `Main.cs`, `MenuDocs.cs` and the runner defaults. The lint ignores content-ID prefixes | `Main.cs:482-494`, `MenuDocs.cs:169-172` | A `defaults` block in `pack.json` (default run, fallback weapon); extend the lint to content IDs outside tests and scenes | start of M4 |
| A8 | **Replays have no sim version.** A replay from an older build reports a hash mismatch, which looks like a determinism bug. Playtesters' crash bundles are the first real use | `ReplayData.cs` | Add `simVersion` (a constant bumped with each golden update) and report "made by another build" | before the next playtest build |
| A9 | **The golden hash is one narrow scenario that changes often.** It changed in 39 of 134 commits, so an update is routine and proves little. It covers one 2P scene | `git log -- game/tools/golden-hash.txt` | A frozen fixture pack with one golden per wave type, boss and player count, each a hash sequence so the first diverging tick shows. Base-content tuning then stops touching goldens | start of M4 |
| A10 | **Two PRD tests are still missing:** zero allocations per tick, and a fuzz or invariant test (random commands and actions; no NaN, HP ≤ max, caps hold, rejected action leaves the hash unchanged) | no `GetAllocatedBytes` or fuzz test in `Evolve.Core.Tests` | Add both; the fuzz test is the cheapest crash-finder available before human playtests | start of M4 |

### Still open from the 2026-11-07 review (scheduled by Q-101, no change)
R2 (spawner out of `World`), R3 (generic arena features and layouts), R4 (run controller, tick-boundary actions), `SimMath` wrapper for the 47 trig calls, the profile gaps (no migration chain, newer-version file treated as corrupt, Q-102 dormant IDs not built), unlock and difficulty plumbing. `World.cs` has grown from 3,590 to 3,713 lines since that review.

One caution on Q-101's schedule: R3 is set for "before M5", but M4's difficulty knobs and M3's playtest fixes will both touch objectives and arenas first. If the playtest leads to arena or hazard changes, do R3 before them.

## Suggested order

1. **Play the M3 build** (solo, plus one 2P session), then `/playtest-debrief`. Nothing below should jump this.
2. With the playtest fixes: boss numbers into data (A1 step 1), `simVersion` (A8), stale docs and statuses (P5, P6).
3. M4 prerequisites, alongside R2 already planned: state writer and snapshot (A2), resolved dump and schema export (A3), app-state machine (A4), fixture goldens (A9), fuzz and allocation tests (A10), default IDs (A7), the check script (P8), bots that can survive (P2).
4. Before M5: R3, R4, the assembly split (A5), boss attack plug-ins (A1 step 2).
5. Before M6: cue events (A6).

## Decisions for the user

1. **Gate M4 on the M3 playtest?** Recommend yes. Confidence: high.
2. **Add a 2-player session to the M3 playtest**, ahead of M5? Recommend yes. Confidence: high.
3. **Bosses: amend ADR-0003 to "bespoke behaviour with all numbers in data, attacks as shared plug-ins", or hold to "built from verbs"?** Recommend the amendment; verbs cannot express a rotating beam or a chained charge cleanly, and six bosses do not justify a boss scripting language. Confidence: medium.
4. **Take A2, A4, A9 and A10 as M4 prerequisites** on top of R2 (about 3–4 sessions)? Recommend yes; each gets more expensive after M4 adds profile, unlock and difficulty state. Confidence: medium.

## Review notes
