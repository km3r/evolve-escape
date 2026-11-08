# Architecture review after M3

Status: Draft · Owner: tech-architect · Last updated: 2026-11-07

Scope: `game/` at commit 3918498 (M0–M3 done). Checked against ADR-0002 (engine-free sim), ADR-0003 (content data), CLAUDE.md rule 9 (build for expansion), and the PRD Module Design and M4–M6 plan. Method: reading code, `git log`, line counts and greps. Nothing was built or run.

## Verdict

**Sound foundation, but rule 9 is starting to slip at one seam.** The sim is genuinely engine-free and careful about determinism. Content, registries and most plug-in kinds work as ADR-0003 intended. The weak seam is **encounters, bosses and arena mechanics**: every M3 objective and boss issue had to edit `World.cs`, `World.Objectives.cs` and the `IObjectiveWorld` interface, and the client gained a dedicated draw path for each one. Biome 2 and 3 will add 4 bosses and new hazards, so that cost will repeat unless the seam is fixed first. The state hash is curated by hand and has gaps. M4 (profile, unlocks, difficulty) has almost no structure yet.

## Facts (measured)

| Measure | Value | Source |
|---|---|---|
| Sim core (`Evolve.Core`) | 17,785 lines | `wc -l` |
| `World` partial class | 6,734 lines in 20 partials (38% of the sim); `World.cs` alone is 3,590 | `game/sim/Evolve.Core/Simulation/World*.cs` |
| `World` fields | ~153 private fields (112 of them in `World.cs`) | grep |
| `World` public members | ~460 (271 in `World.cs`) | grep |
| Tests | 463 `[Fact]`/`[Theory]` methods, 8,995 lines | `Evolve.Core.Tests` |
| Golden hash churn | changed in 36 of 120 commits (30%) | `git log -- game/tools/golden-hash.txt` |
| M3 issues that edited `World.cs` | Issues 2, 3, 4, 5, 7, 8, 11, 12, 13, 14, 15 and 17 (the content pass: +102 lines) | `git log -- World.cs` |
| Plug-in context interfaces | `IEnemyContext` ~35 members, `IObjectiveWorld` ~28, `IWeaponContext` ~26, `IEffectContext` ~19, `IStatusContext` ~15 | `Behaviours.cs:24`, `ObjectiveDirectors.cs:34`, `Deliveries.cs:10`, `Plugins.cs:77`, `StatusLogic.cs:8` |
| Numeric defaults in C# records (invisible to the data) | ~360 (`Definitions.cs` 169, behaviours 104, deliveries 27, objectives 41, …) | grep `{ get; init; } = <number>` |
| Client | 7,354 lines; `BreakScreen.cs` 1,840, `WorldView.cs` 1,234, `Main.cs` 742 | `game/client/src` |

## Q1. ADR-0002: does the boundary hold?

**Yes in practice, but only by convention.**
- **Sim → engine:** `Evolve.Core` has no Godot reference (its csproj has no packages). The only wall-clock uses are file stamps and bot timing (`ProfileStore.cs:61`, `RunSession.cs:98`, `BotRunner.cs:180`), none of them in the tick path. All sorts in the tick path use integer tie-breaks, content loads in ordinal order (`ContentLoader.cs:233,243`), and keyed state uses `SortedDictionary`.
- **Client → sim:** the client steps only through `RunSession.Step`/`Act`/`Console`. The crowd and replay worlds call `World.Step` directly, which is fine. No client call to a `World` mutator was found.
- **Leaks:**
  - **The boundary isn't enforced by the compiler.** The client holds the whole `World`, and `World` exposes public mutators and RNG: `GiveItem` (`World.cs:616`), `SetPlayerOut` (630), `SetPlayerPosition` (781), `SpawnProjectile` (858), `public RngStreams Rng` (495), `AddCurrency`/`GiveXp` (`World.Progression.cs:54,88`), and `SetMechanicGaugeForTest` (476).
  - **The client knows rule IDs.** It checks `"reward/exchange"` and `"reward/none"` to decide rule text (`BreakScreen.Vote.cs:261`, `ObjectiveHud.cs:111,153`, `ResultsScreen.cs:142`), and it hardcodes default content (`Main.cs:426,434,438`: `weapon/security-smg`, `run/biome-1`, `arena/cellblock-a`).
  - **Event meanings are encoded in numbers.** A boss phase start is sent as `Mechanic` with amount `10+n` (`World.Bosses.cs:57`). There is no generic cue event keyed by ID, even though ADR-0003 lists the `play-cue` verb.
  - **Bot-only code lives in `World`.** `PathToNearestEnemy` and `PathToNearestObjectiveTarget` keep unhashed flow fields (`World.cs:509-560`). That's harmless today, but it's the wrong home.

## Q2. Rule 9: what still forces a core edit?

| What gets added | Data only today? | Evidence |
|---|---|---|
| Weapon, item, mutation, strain, recipe, character, elite trait, enemy, stat, tag, element, status, reaction | **Yes** | Add-on fixture `Fixtures/addon-sonic`; registry lint `ContractTests.cs:221` |
| Wave of an existing type, biome, run | **Yes** | M3 Issue 17 added 4 arenas and 9 waves as data |
| **Objective type that acts on the world** (Hunt, Hold, Lockdown, Escape, Boss) | **No.** Each one added `IObjectiveWorld` members plus `World` state | Gas, doors, exits and pending hazards live in `World.Objectives.cs:14-26`. About 12 `IObjectiveWorld` members have exactly one caller (`SetGas`, `Exit`, `SpawnObjective`, `SpawnUnmarked`, `Remove`, `BossHpShare`, …) |
| **Boss mechanics** | **No.** They added fields to `EnemyState` and to the contexts | `EnemyState.VulnBonus`/`Shelled`/purge flag (`World.cs:46-56`); `IEnemyContext.SetVulnerable` and `TakeShellClosed` |
| **Arena hazard or feature** (gas, doors, live floor) | **No.** It needs a `World` list, a hash entry, a `World` view property and a client draw path | `GasAreas`/`Doors`/`DoorWarnings` views; `WaveHud.cs:218-242` |
| **Delivery with persistent entities** | **No.** `_lobs`, `_mines` and `_drones` are `World` fields (`World.cs:219-221`), with dedicated client code (`WorldView.cs:531-561`) | |
| Count source (for count modifiers) | **No.** It's a static dictionary in `World` (`World.Items.cs:16`); `extending.md` documents this as a core edit | |
| Status logic with engine meaning | **No.** `World` checks the plug-in ID `"status-logic/freeze"` (`World.cs:924`, `World.Implants.cs:202`) | |
| Difficulty, wave modifier | **Not built.** There is no registry and no knob path (Q5) | |

The add-on fixture proves only the easy half. Its objective is a pure `Evaluate` (`AddonTests.cs:47`), not a director, and it has no boss, arena feature, branch reward or delivery.

## Q3. `World`: size, cohesion, coupling

The responsibility clusters in `World.cs`:

| Lines | Cluster | Size |
|---|---|---|
| 183-265 | Fields for everything | ~85 |
| 869-1300 | Statuses, reactions, shields | ~430 |
| 1315-1800 | Step, movement, zones, contact damage, enemy movement | ~490 |
| 1801-2350 | Weapons, projectiles, `WeaponRunner` | ~550 |
| 2491-2770 | Wave spawning and threat budget | ~280 |
| 2773-2960 | `ComputeHash` | ~190 |
| 3021-3590 | `EnemyRunner`, `StatusRunner`, `EffectRunner` | ~570 |

**Hidden coupling between partials:**
- Spawning reads `_objSpawnPoints`, `_objSpawnScale` and `_objAliveCap` (set by objectives), plus `SoftLimitSpawnScale` (set by the run). See `World.cs:2505,2600,2626`.
- `Step` branches on the run phase (`World.cs:1321`).
- The Lockdown AI's objective and behaviour talk to each other through `EnemyState.Shelled`.

**The hash has gaps.** About 20 pieces of gameplay state are never mixed into `ComputeHash`: `_spawnMarkers`, `_pendingPurchase`, `_threatSpent`, `_dashBuffered`, `_dashHeld`, `_faceX`/`_faceY` (the dash direction), `_contactGrace`, `_burstGrace`, `_reactionVictim`, `_shieldLeash`, `_weaponMemory`, `_gasShare`, `_wasByHand`, `_elementOverride`, `_earned`/`_spent`, `_runEndTick`, `_nextMineId`, and others. A divergence in any of these shows up late or not at all. That also weakens the contract "a rejected break action leaves the hash unchanged".

**Recommended refactors, smallest first:**

| # | Refactor | Value | Effort | Golden-hash risk |
|---|---|---|---|---|
| R1 | **State-coverage guard.** Mark every `World` field `[SimState]` or `[Derived]`; a reflection test fails on unmarked fields; mix in the ~20 missing ones; each subsystem gets its own `MixInto` | Catches desyncs early; a prerequisite for netcode | S (1 session) | Changes once, on purpose; `golden --update` |
| R2 | **Move `WaveSpawner` out** (TickWave spawning, budget, markers, spawn points: ~300 lines, ~12 fields) behind a small interface. It's also where difficulty knobs plug in | Cohesion; the M4 difficulty hook | S–M | **Must not change** (a pure move; same RNG draw order and mix order) |
| R3 | **Arena features and layouts.** Replace gas, doors, live floor, Hold zones and objective zones with a generic `ArenaFeature` list (kind ID, shape, flags `blocksBodies`/`blocksShots`, damage rule by plug-in ID, warning ticks, presentation key). Arenas gain named `layouts` overlays (containment.md:59,202); waves name a `layout`. `IObjectiveWorld` shrinks to features, spawning and queries; the client draws features generically | Fixes the main rule-9 leak before Biomes 2–3 and their 4 bosses | M (2–3 sessions) | Changes; re-baseline once, after a 50-seed bot sweep shows the same outcomes |
| R4 | **Split the run from the combat.** A `RunController` (phases, slots, votes, revives, outcomes) owns a combat `World`; break actions get an `IBreakContext` instead of `World`; actions are applied at tick boundaries from an input queue | Ready for M5 (Exchange handshake) and lockstep | M–L | Should not change if the order is kept |

**Keeping replays stable during refactors:** never mix a refactor and a behaviour change in one commit. For a pure move (R2, R4), the golden hash **and** per-seed final hashes from `run --seeds 50` must stay the same. That needs a `--hashes` output in the runner, which is a tiny addition. When a hash must change (R1, R3), change it once, record the reason in the commit, and add a `simVersion` to `ReplayData` (today it has only `ContentFingerprint`, `ReplayData.cs:17`), so a stale replay reports "the sim changed" instead of a mismatch.

## Q4. Content pipeline

**Good:**
- Unknown fields are rejected (`ContentLoader.cs:31`).
- 232 error checks and 6 warnings.
- Errors carry file › field › message.
- The registry-literal lint works.

**Gaps:**
- **No JSON Schema export.** ADR-0003 §6 promised it; `content/schemas/` doesn't exist. That costs agents editing JSON.
- **References aren't checked by kind.** `ParamValidation.HasId` (`Plugins.cs:67`) accepts any ID, so `"boss": "weapon/railgun"` would validate.
- **Geometry is never checked against the arena.** Sockets, zones, gates and `at` points are validated only for shape (`ObjectiveDirectors.cs:130-410`). Waves without an `arena` take the biome's arena at run time, so their geometry can't be checked statically at all.
- **Defaults hide values.** About 360 numeric defaults live in C#, so balance tools that read JSON don't see the effective numbers (rule 6). Fix: `evolve-runner dump --resolved` writes the effective content, and the schema export emits the defaults.
- **The lint misses content IDs.** It ignores content-ID prefixes (`weapon/`, `run/`, `arena/`) and the client's plug-in IDs.
- **Arena layouts live in wave params.** The containment.md overlays are debt (`m3-run-structure.md` Issue 17 notes it). Spawn points repeat across waves: 6 points in each of 5 Cellblock waves. **Worth paying as part of R3, before any Biome 2 content.** Not urgent for M4, which doesn't touch arenas.

## Q5. Readiness for M4 and for netcode

**Profile** (`ProfileStore.cs`):
- There is no migration chain: `CurrentVersion = 1` and no per-step migrate hook.
- A newer-version file is treated as **corrupt**: it's set aside, and a fresh or `.bak` profile is used and then saved over it. A Steam beta rollback would lose progress. Make that case read-only instead.
- Unknown IDs are **dropped on the next save**, so reinstalling an add-on doesn't restore its unlocks (question below).
- There is no challenge state, no `Apply(runResult)` step, and no `RunResult` record. The results screen reads `World` directly.

**Unlocks:**
- Only characters have `unlocked` (`Definitions.cs:451`).
- Offer pools iterate content directly in at least 4 places (`World.Shop.cs:147,151,211`, `World.Mutations.cs:97`).
- Needed: a generic `unlock` block on any content, `WorldSetup.Available` (a snapshot of unlocked IDs, so the sim never reads the profile and replays capture it), and a single `IsAvailable(id)` filter.

**Difficulty:**
- `SelectState.Difficulty = "NORMAL"` is a string placeholder (`SelectState.cs:43`). There is no `difficulties` registry and no field in `WorldSetup`.
- Needed: knobs by engine role (like `StatRole`) in `registries/difficulties.json`, resolved once into a `RunScaling` object.
- `RunScaling` is applied at the spawn budget (R2), the telegraph start (already central in `EnemyRunner`), revive charges, the elite trait roll and drops.
- The 11 scattered player-count lookups (`[PlayerCount - 1]`) should move into it too. The same path then serves wave modifiers and ascension.

**Netcode (lockstep):**
- Commands are already inputs. But break actions run immediately via `RunSession.Act`, outside the tick. They need to be stamped with a tick and applied at the start of `Step` (R4).
- There is no snapshot or restore of `World` (needed for resync or rollback). R1's field marking is the first step.
- **Fact:** `Math.Sin`/`MathF.Sin` call the platform C runtime, and results can differ in the last bit across operating systems and even Windows versions ([R blog](https://blog.r-project.org/2025/05/21/sensitivity-to-c-math-library-and-mingw-w64-v12-part-2/); Microsoft's remark as quoted on [CoreMathSharp](https://www.nuget.org/packages/AndanteSoft.CoreMathSharp)). The sim makes 45 such calls (Sin, Cos, Atan2, Acos, Asin).
- **Judgment:** route them through one `SimMath` wrapper now (cheap). Pick a correctly rounded implementation only if a cross-machine replay test (Deck vs dev PC) fails. This also matters today, for playtesters' crash replays.

## Q6. Tests

**Strong:**
- 463 rule tests through the world API.
- Plug-in contract tests.
- The replay verifier and crash bundles.
- The registry lint.
- 50-seed bot sweeps.

**Gaps, by priority:**
1. **The golden scenario is narrow and noisy.** It's one 2P, 40 s scenario on base content (`BotRunner.cs:241`). It covers no M3 objective or boss and no 1P, 3P or 4P. It changed in 30% of commits, so it gets rubber-stamped. Fix: freeze a fixture content pack for golden runs and keep one golden per wave type, boss and player count, each with a hash sequence (which shows the first diverging tick).
2. **Hash coverage** (R1).
3. **No zero-allocation-per-tick test**, although the PRD lists one and the spike had one. `World.cs` has 19 allocation sites, some per tick (zone expiry, `World.cs:1489-1496`).
4. **The add-on fixture doesn't cover** a director objective, a boss, an arena feature, a branch reward or a delivery with entities. Extend it with R3.
5. **No fuzz or invariant test** (random commands and actions; no NaN; HP ≤ max; caps hold; a rejected action leaves the hash unchanged).
6. **No cross-machine replay test.**

## Quick wins (each well under a session)

- Add `HasId(kind, id)`.
- Replace the `status-logic/freeze` string check with a capability flag on `IStatusLogic`.
- Turn count sources into an `ICountSource` plug-in registry.
- Give branch-reward views flags (`OpensOnFail`, `IsNone`) so the client stops matching IDs.
- Add a generic `Cue` event keyed by string ID.
- Make `World` mutators `internal` (tests already see internals) and give the client a read-only view.
- Move the client's default IDs into data.
- Add `simVersion` to replays.
- Add the runner's `--hashes` output.

## Decisions for the user

1. **When to pay the refactor debt.**
   - (a) A short hardening milestone, M3.5, before M4.
   - (b) Make each refactor a prerequisite issue of the milestone that needs it: R1, R2 and the quick wins at the start of M4; R3 and R4 before the M5 co-op and boss work.
   - (c) Defer until after the first playable.
   - **Recommend (b).** Confidence: medium. I'd change to (a) if Biome 2 content starts before M5.
2. **Unknown IDs in the profile** (ADR-0003 §7 is ambiguous).
   - (a) Keep them dormant and write them back, so reinstalling an add-on restores its unlocks.
   - (b) Drop them on save (today's behaviour).
   - **Recommend (a).** Confidence: high.

## Review notes
