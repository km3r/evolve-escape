# 0004: Encounter features and boss patterns as data

Status: Accepted (2026-12-18: the Warden spike passed the bar, `docs/tech/2026-12-warden-spike.md`; revision approved by the user 2026-12-04) · Owner: tech-architect · Date: 2026-11-20 · Last updated: 2026-12-04 · Decided: 2026-11-21 (user, Q-163 (b) widened; gated by the Warden spike) · Supersedes: — · Superseded by: —

> **Revision 2026-11-24 (N1 Issue 1):** the escape hatch is now **structured custom behaviour** (Q-163). This revision also specifies the formats: boss patterns, behaviour pieces, channels, arena features, layouts and the part rig, plus the spike bar. The status stays Proposed until the user approves this revision and the Warden spike (Issue 8) passes.
>
> **Update 2026-12-04 (no approved decision changed):** folds in the user's Q-175 (a, amended) and Q-176 (b) and the N1 QA plan's gaps G01–G05 (`docs/qa/test-plans/n1-foundations.md`). Spike bar rows 0–2 now follow Q-175 (A/A noise step, god kill time, a frozen legacy baseline), and the port rule follows Q-176. §8 is the one frozen ID list, with the boss-spec aliases resolved (G01). §4 gains the specs' channels, and `jammed` is also set during Overheat for the port (G02). §2 pins the clock order (G03). Tests record the 2P/3P and per-phase goldens (G04). Kill time is defined (G05).

## Context
- The next phase grows from 2 bosses to 6 (3 mini-bosses and 3 biome bosses), and Biomes 2–3 bring new hazards. CLAUDE.md rule 9 says adding a boss or hazard must not need core edits.
- ADR-0003 §4 planned **phases and attacks built from verbs**, with `verb/behaviour` as the escape hatch. That model was never built.
- What happens today (measured 2026-11-20, re-checked 2026-11-24):
  - Each boss is a bespoke plug-in: `WardenBehaviour.cs` (262 lines), `LockdownAiBehaviour.cs` (203), `LockdownAiObjective.cs` (618). Their state is packed into `BehaviourState`'s generic floats (for example `A = last + 4 × repeats + 16 × deployed-phase mask`).
  - Bosses add fields to `EnemyState`: `Shelled`, `ShellJustClosed`, `VulnBonus` (`World.cs`).
  - Hazards are hard-wired `World` lists: gas, doors, pending live floor (`World.Objectives.cs`).
  - A boss phase is sent as a `Mechanic` event with the magic amount `10+n` (`World.Bosses.cs`).
  - The client has a draw path per boss (`WorldView.CoreSources.cs`, `WorldView.Doors.cs`, `WorldView.LiveFloor.cs`) and per-boss rig types `IrisDef` and `MechDef` (`Presentation.cs`). The Mech poses are guessed from telegraph shape and width.
  - The boss data lives in `enemies/<name>.json` as a `boss` block (`phases[].fromHp`, `armor`, `breatherTicks`, `hpByPlayers`), with its tuning in one `behaviours` entry. Many tuning values exist only as C# defaults (for example `SweepWindup = 40`), not in data.
- The M3 architecture review (`docs/tech/2026-11-07-architecture-review-m3.md`, R3) flagged this seam.

## Decision
**Option B, widened (user, 2026-11-21, Q-163):** boss patterns and arena features are data. Custom boss logic is allowed, but only as **behaviour pieces**: generic, typed and registered by ID, each used from a node in the pattern data. Free per-boss C# is never allowed.

Options considered, scored 2026-11-20 (weights: rule 9 ×3, agent-friendliness ×3, expressiveness ×2, determinism ×2, effort ×1; max 55):

| Option | Score | Note |
|---|---|---|
| A. One C# behaviour per boss (status quo) | 35 | ~1,000 lines per boss, plus client draw code |
| **B. Data patterns + generic features + structured pieces** | **47** | Chosen |
| C. Embedded scripting (for example Lua) | 36 | A second language and a replay risk. A judgment, not researched further |

### 1. Where the data lives
| What | File | Notes |
|---|---|---|
| Boss pattern | `enemies/<name>.json` › `boss` | Extends today's `boss` block in place. A boss stays an enemy (stats, rewards, resist, presentation by enemy ID). ADR-0003's planned `bosses/` folder is **not** created |
| Behaviour piece | C# class `piece/<name>` + its parameter record | Registered by `IPluginModule`, like verbs |
| Channel | `registries/channels.json` | A closed vocabulary, so typos fail validation |
| Cue | `registries/cues.json` (Issue 5) | Presentation and audio subscribe by cue ID |
| Arena feature kind | `features/<name>.json` (`feature/<name>`) | One kind per file. Instances come from layouts, verbs or objectives |
| Arena layout | `arenas/<name>.json` › `layouts` | Named points, zones and segments that waves and patterns reference |
| Look | `presentation/enemies/<name>.json` › `rig`; `presentation/features/<name>.json` | Client only (ADR-0003 §8) |
| Ranges, caps, the telegraph floor | `registries/combat.json` › `encounters` | For example `maxFeatures`, `maxPieceDepth` |

### 2. Boss pattern format
A pattern has **phases** (today's `fromHp` thresholds, with the breather), and each phase has **attacks**. Attacks are defined once, at boss level, and listed by ID per phase. An attack is a list of **steps**.

**Phase fields** (in `boss.phases[]`):
| Field | Meaning |
|---|---|
| `fromHp` | Existing: the phase starts at this HP share. It clamps and the breather runs (`breatherTicks`) |
| `armor` | Existing |
| `onEnter` | Steps run once when the phase starts, after the breather (Warden: pod deploy) |
| `idle` | Movement between attacks: a movement-only `behaviour/…` (Warden: `behaviour/chase`) or `"hold"` (Lockdown). The validator rejects one that attacks |
| `gapFrames` | The pause between one attack ending and the next being picked |
| `pick` | `priority` (list order; the first eligible one wins) or `weighted` (weighted random from the enemy-AI stream) |
| `usesAttackToken` | Default `true`: a pick also waits for `ctx.CanStartAttack` (on screen, plus a free attack token). Lockdown: `false`. `onEnter` steps never take a token (Warden deploy) |
| `attacks` | `[{ "attack": id, "weight"?, "if"?, "maxStreak"?, "everySeconds"?, "clock"?, "resetAt"?, "gapFrames"? }]`. A `gapFrames` here overrides the phase's gap after this attack. Clocked attacks: see Clocks |

**Pick rules:**
- One attack in flight at a time. When none is in flight and the gap is over, `priority` walks `attacks` in list order and starts the first eligible one. `weighted` starts a due clocked attack first (list order), else draws among the eligible unclocked ones.
- `if` conditions are checked against the picked target: `clearShot`, `inRange`, `outOfRange`, `phaseAtLeast`, `playersUpAtLeast`, and `pending` (a runner event is latched, for example `channel-closed:channel/shell`; it's consumed when the attack starts and, as coded, stays latched across phases). An attack that aims at a target isn't eligible while no player is up.
- An attack used `maxStreak` times in a row is skipped. If that leaves no valid attack, the pick ignores `if` among the attacks still allowed. This reproduces the Warden's "never three in a row" exactly.
- Conditions are a small built-in set. The first condition a new boss needs that isn't built in becomes a `condition/…` plug-in registry (assumption: not before N3).

**Clocks (`everySeconds`; QA G03):**
- An attack with `everySeconds` (a number or `byPhase`; 0 = never in that phase) is eligible when its clock is due. Clocks count every tick the runner runs (not in the breather), including while another attack is in flight, so a due clock waits.
- `clock` names a shared clock (Lockdown's live floor and timed purge share one); the default is the attack's own. `resetAt` is `start` (default) or `end` (Lockdown's sweep).
- **Clocks due on the same tick run in list order**, one per pick, each after the previous attack and its gap. Lockdown's list order is the coded priority: purge after a window → timed purge → deploy → live floor → sweep laser.
- **Lockouts are steps.** Lockdown's "nothing else during the live floor" is that attack's last step, `wait { frames: 240, move: hold }` (60 warning + 180 live, unscaled, as coded), with `gapFrames: 0`.
- A pattern-runner contract test pins this: two and three clocks due on one tick, a clock that comes due mid-attack, the shared clock's reset, and the lockout.

**Step kinds** (inside an attack, `onEnter` or a piece's `on` branch):
| Step | Fields | Does |
|---|---|---|
| `telegraph` | `shape` (`line`/`circle`/`arc`/`fan`), `aim` (`target`, `facing`, `self`, `layout:<name>`), `length` (or `"toWall": max`), `width`, `count`, `windupFrames`, `strike`, `async` | Shows the telegraph and waits for impact (unless `async`), then strikes: `once` (`damage`), `ring` (`start`, `speed`, `max`, `band`, `damage`) or `none` (a warning only) |
| `use` | `piece`, `params`, `on: { outcome: [steps] }` | Runs a behaviour piece until it returns an outcome, then runs that branch |
| `do` | a list of verb calls (ADR-0003 §4 shape) | Instant |
| `wait` | `frames`, `move` (`hold` or `idle`) | Recovery and pauses |
| `repeat` | `times`, `steps` | Chains |
| any step | `if` (same conditions) | Skipped when false |

An attack ends when its steps are done **and** every strike it started (an `async` ring) has finished.

**Adaptive values (co-op and phases).** Any numeric field in a pattern, piece parameter or verb parameter may be a plain number or one of:
- `{ "byUp": [1P, 2P, 3P, 4P] }`: players **up** now (A), read when the step starts (pods, sync windows, Q-097, Q-156).
- `{ "byRun": [..4] }`: the run's locked player count (N) (HP, rewards).
- `{ "byPhase": [..] }`: one value per phase; the length must equal the phase count.

The validator checks the lengths. Today's `hpByPlayers` and `rewardByPlayers` keep their names (they are `byRun`). Wind-ups still scale through `RunScaling` (difficulty × player count), as today.

**Targets** are `target/…` selectors, registered like plug-ins with a contract test: `target/nearest`, `target/not-last` (never the same player twice in a row while 2+ are up) and `target/spread` (a chain covers min(A, links) different players first). These are the Warden's M5 co-op rules, moved out of its class.

### 3. Structured custom behaviour (the escape hatch)
A **behaviour piece** is a C# plug-in for an attack part that steps can't express: a turning beam, a charge to the first wall.

```csharp
public interface IPatternPiece
{
    string Id { get; }                         // "piece/<kebab-name>", named by what it does, never by a boss
    Type ParamsType { get; }                   // a record; unknown JSON fields rejected; any number may be adaptive (§2)
    IReadOnlyList<string> Outcomes { get; }    // declared; the validator checks the data's "on" keys against them
    void Validate(object p, ParamValidation v);
    IEnumerable<int> WindupTicks(object p);    // telegraph-floor and vfx-language checks, as for behaviours
    IEnumerable<int> RecoveryTicks(object p);
    void Start(object p, ref PieceState s, IPatternContext ctx);
    PieceResult Tick(object p, ref PieceState s, IPatternContext ctx);   // Running, or Done(outcome)
    void Interrupt(object p, ref PieceState s, IPatternContext ctx);     // a phase threshold: clean up telegraphs and features
}
```

**Rules:**
- **Generic, not per boss.** A registry lint fails a piece ID that contains the name of any `enemy:boss` enemy. Each piece's doc comment names at least one use outside its first boss (Lockdown's sweep laser reuses `piece/sweep-beam`; §8).
- **No state outside `PieceState`.** That is a fixed-size struct the pattern runner owns (ints, floats and a telegraph-handle array), hashed with the pattern state. No `EnemyState` fields and no static or instance fields.
- **Effects only through `IPatternContext`.** That is the enemy context (`IEnemyContext`), plus channels, features and cues. Follow-ups go through the deferred queue, and randomness comes from the enemy-AI stream.
- **Composable from data.** A piece returns an outcome, and the data decides what follows (`on: { "wall": [...], "none": [...] }`). Pieces don't call each other.
- **Contract test for every registered piece** (`PluginContracts`): deterministic over a seeded scenario (same hash twice); unknown parameters rejected; `Validate` never throws; it only returns declared outcomes; every telegraph meets the floor; after `Interrupt`, no telegraph or feature it made is left; it never starts a telegraph while `CanStartAttack` is false at the attack's start.
- **Add-on fixture:** `addon-sonic` gains a data-only boss built from the existing steps and pieces, and one fixture piece registered from the fixture's own module. Both play in a bot wave with no core edit.
- `verb/behaviour` (ADR-0003 §4) stays for weapons and mutations (`IBehaviour`). Bosses use `use` + `piece/…`.

### 4. Channels (boss state the engine or client must see)
`registries/channels.json` entries: `id`, `default`, optional `role`, and `display` (debug overlay).

| Channel | Set by | Role (read by the engine) | Replaces |
|---|---|---|---|
| `channel/shell` | director steps | `immune` (no damage while > 0) | `EnemyState.Shelled`; `ShellJustClosed` becomes the `channel-closed:channel/shell` event (`pending`, §2) |
| `channel/vuln` | attack steps | `damage-taken` (joins today's vulnerability pool and its cap) | `VulnBonus` / `VulnTicks` |
| `channel/jammed` | attack steps | none (presentation only) | The Mech's guess from the vulnerability timer. **Port (Q-176):** also set during Overheat, as coded, so the jammed lean still plays after a sweep. Splitting it is a later spec fix |
| `channel/window-left` | `piece/terminal-sync` | none | Seconds left in the core window (iris creep); today read from the objective's `SyncView` |
| `channel/sync-need`, `channel/sync-armed` | `piece/terminal-sync` | none | The sync pips (`SyncView`) |
| `channel/phase` | the runner (read-only) | none | The `Mechanic` event's magic `10+n` |
| `channel/breather` | the runner (read-only) | none | 1 during the breather |

- They're set by `verb/set-channel` (`channel`, `value`, `frames`; 0 frames = until changed), by a piece, or (phase, breather) by the runner.
- Each patterned enemy has up to 8 channels (`encounters.maxChannels`, assumption; Lockdown uses 6), stored in one fixed array, hashed.
- The runner also exposes read-only built-ins: `attack` (the current attack's ID index, or −1), `stage` (idle, windup, active, recovery), `stageProgress` (0–1), `walk` (distance walked).

### 5. Arena feature format
Feature **kinds** are content files; feature **instances** live in one sim store that replaces the gas, door and pending-hazard lists.

`features/<name>.json`:
| Field | Meaning |
|---|---|
| `id` | `feature/<name>` |
| `blocksBodies`, `blocksShots`, `blocksFlow` | Collision and the enemy flow field. Doors today: bodies yes, shots no |
| `hurts` | `{ "damagePerTick" \| "maxHpSharePerSecond", "kind": "zone" }`. Zone damage ignores dash i-frames (today's rule). Units stay as today's parameters, so the goldens stay safe |
| `hurtsEnemies` | Live floor: yes |
| `warningFrames` | The minimum warning before `on` (≥ the telegraph floor); an instance may lengthen it |
| `onSolid` | `{ "pushOut": true, "damage": n }`: a player inside when it turns on is pushed out and hit (doors) |
| `presentation` | Defaults to the feature's own ID |

**Instance:** `kind`, `shape` (`rect` [minX, minY, maxX, maxY] or `circle` [x, y, r]), `state` (`off` → `warning` → `on` → `off`), timers, `owner` (an enemy ID or the objective), `handle` (a name a later step can address), and overrides of the kind's numbers (`with`).

- **Created and changed by:** `verb/feature-add` and `verb/feature-set` (patterns), `IObjectiveWorld.Features` (objective directors, which replaces `SetGas` and `SetDoors`), or an arena layout's `features` list (static).
- **An owner's features end with it.** This is today's `EndHazardStripes`, so a phase that bans the live floor cancels the bands.
- **Cap:** `encounters.maxFeatures` (assumption: 32 instances). Beyond it, adding a feature fails validation in tests and is dropped and logged at runtime.
- Breakable obstacles (`obstacles[].hp`) stay obstacles for now (TBD: whether they become features in N3).

**Layouts** (`arenas/<name>.json` › `layouts`) are named geometry: `points` (sockets), `zones` and `segments`. Wave params and patterns refer to them as `{ "layout": "terminals" }` instead of repeating coordinates. A typed `PointsRef` or `AreaRef` accepts either inline values or a layout reference, so today's wave files keep loading.

### 6. Client: one rig, one renderer per look
- **Part rig** (`presentation/enemies/<name>.json` › `rig`) replaces `IrisDef`, `MechDef` and `attackLooks`' shape-and-width guessing. It binds model node names (globs allowed, for example `petal_*`) to sources (a channel, `attack` + `stage`, `stageProgress` or `walk`) and a transform (`rotate`, `translate`, eased by progress). Driver kinds such as `gait` are a small client-side registry (`rig-driver/…`).
- **Feature renderers:** `presentation/features/<name>.json` picks a `renderer/…` (`stripes`, `wall-segment`, `volume`, `disk`) with parameters. A new feature kind that reuses a renderer is data only; a new renderer is a client plug-in.
- **Art brief rule:** a boss model's node names must match its rig (art pipeline brief; Q-164 anchors).

### 7. JSON sketches
Values are copied from today's `WardenParams` defaults and `warden-unit.json`. The data file is the authority, and after the port every value is explicit in data.

**Warden Unit** (`enemies/warden-unit.json`, the `boss` block only):
```json
"boss": {
  "breatherTicks": 120, "hpByPlayers": [1.0, 1.8, 2.6, 3.3],
  "channels": ["channel/vuln", "channel/jammed"],
  "attacks": {
    "sweep": { "steps": [
      { "use": "piece/sweep-beam", "params": {
          "aim": "target", "windupFrames": 40, "radius": 12, "width": 0.6, "damage": 18,
          "halfDegrees": { "byPhase": [90, 135, 90] }, "frames": { "byPhase": [72, 90, 90] },
          "beams": { "byPhase": [1, 1, 2] } } },
      { "do": [ { "verb": "verb/set-channel", "channel": "channel/vuln", "value": 0.25, "frames": 60 },
                { "verb": "verb/set-channel", "channel": "channel/jammed", "value": 1, "frames": 60 } ] },
      { "wait": { "frames": 60, "move": "hold" } } ] },
    "charge": { "steps": [
      { "use": "piece/ram-charge", "params": {
          "target": "target/spread", "windupFrames": 45, "chainWindupFrames": 30,
          "links": { "byPhase": [1, 1, 2] }, "speed": 16, "width": 2.4, "maxLength": 26, "damage": 28 },
        "on": {
          "wall":   [ { "do": [ { "verb": "verb/set-channel", "channel": "channel/vuln", "value": 0.5, "frames": 90 },
                                { "verb": "verb/set-channel", "channel": "channel/jammed", "value": 1, "frames": 90 } ] },
                      { "ref": "shock-ring" }, { "wait": { "frames": 90, "move": "hold" } } ],
          "cover":  [ { "ref": "shock-ring" }, { "wait": { "frames": 40, "move": "hold" } } ],
          "none":   [ { "ref": "shock-ring" }, { "wait": { "frames": 30, "move": "hold" } } ] } } ] }
  },
  "fragments": {
    "shock-ring": { "if": { "phaseAtLeast": 1 }, "telegraph": { "shape": "circle", "aim": "self", "length": 10,
                    "windupFrames": 36, "async": true,
                    "strike": { "mode": "ring", "start": 1.5, "speed": 9, "max": 10, "band": 1.0, "damage": 16 } } }
  },
  "phases": [
    { "fromHp": 1.0, "armor": 5, "idle": { "use": "behaviour/chase" }, "gapFrames": 45, "pick": "priority",
      "onEnter": [ { "ref": "deploy" } ],
      "attacks": [ { "attack": "sweep", "if": { "clearShot": true, "inRange": 12 }, "maxStreak": 2 },
                   { "attack": "charge", "maxStreak": 2 } ] },
    { "fromHp": 0.65, "armor": 5, "...": "same as phase 0 (deploy again)" },
    { "fromHp": 0.35, "armor": 0, "gapFrames": 30, "...": "no deploy; twin sweep and 2-link chains come from byPhase" }
  ]
}
```
`fragments` are named step lists that steps reuse with `ref` (deploy: `verb/spawn-enemy` with `enemy/sentry`, `count: { "byUp": [1, 2, 3, 3] }`, `at: "free-point"`, `minPlayerDistance: 4`, `markerFrames: 45`, then `wait 45`). A charge that hits a wall stays a wall outcome inside a chain until the last link, as in today's code. `piece/ram-charge` reports only the last link's outcome.

**Lockdown AI** (abridged; level-boss-designer's write-up and Issue 9 fill it in):
```json
"phases": [
  { "fromHp": 0.35, "pick": "priority", "idle": "hold", "usesAttackToken": false, "gapFrames": 30, "attacks": [
      { "attack": "purge",       "if": { "pending": "channel-closed:channel/shell" } },
      { "attack": "deploy",      "everySeconds": 20, "resetAt": "start" },
      { "attack": "live-floor",  "everySeconds": 10, "clock": "c", "resetAt": "start", "gapFrames": 0 },
      { "attack": "sweep-laser", "everySeconds": 7,  "resetAt": "end" } ] } ],
"attacks": { "live-floor": { "steps": [ { "use": "piece/stripe-field", "params": {
      "feature": "feature/live-floor", "stripeWidth": 2.5, "laneWidth": 2, "warnFrames": 60, "liveFrames": 180,
      "damagePerTick": 7, "target": "target/nearest" } },
    { "wait": { "frames": 240, "move": "hold" } } ] } },
"director": [ { "use": "piece/terminal-sync", "params": {
      "terminal": "enemy/terminal", "sockets": { "layout": "terminals" },
      "syncSeconds": { "byUp": [0, 3, 4, 4] }, "windowSeconds": { "byPhase": [5, 6, 6, 6] } },
    "on": { "synced": [ { "do": [ { "verb": "verb/set-channel", "channel": "channel/shell", "value": 0, "frames": "window" },
                                  { "verb": "verb/play-cue", "cue": "cue/core-open" } ] } ] } } ]
```
`director` is a second track that runs alongside the attacks (one director step list per boss). Lockdown's terminals, doors and windows go there instead of in `objective/lockdown-ai`. Doors become `feature/door` instances driven by a `piece/feature-deck` (a weighted deck, never the same set twice in a row). Meltdown lists the timed purge second (`everySeconds` 5, `clock` `c`); the live floor targets the player nearest the core (as coded, Q-176).

**Arena feature** (`features/door.json`) and layout:
```json
{ "id": "feature/door", "display": "Blast door", "blocksBodies": true, "blocksShots": false, "blocksFlow": true,
  "warningFrames": 90, "onSolid": { "pushOut": true, "damage": 8 } }
```
```json
"layouts": { "terminals": { "points": [[12, 7], [12, -7], [-12, -7], [-12, 7]] },
             "door-cross": { "segments": [ { "id": "n", "rect": [-0.25, 1.8, 0.25, 12] }, "..." ] } }
```

**Rig** (`presentation/enemies/warden-unit.json`; values from today's `mech` block):
```json
"rig": { "drivers": [ { "use": "rig-driver/gait", "nodes": ["leg_0", "leg_1"], "stride": 22, "stepLength": 1.6, "bob": 0.06 } ],
  "bindings": [
    { "node": "arm_ram",   "when": { "attack": "charge", "stage": "windup" }, "translate": [0, 0, -0.45], "ease": "progress" },
    { "node": "arm_ram",   "when": { "attack": "charge", "stage": "active" }, "translate": [0, 0, 0.6] },
    { "node": "arm_baton", "when": { "attack": "sweep",  "stage": "windup" }, "rotate": { "axis": "x", "degrees": 30 } },
    { "node": "body",      "from": "channel/jammed", "rotate": { "axis": "x", "degrees": 14 }, "shudder": true } ] }
```
The Lockdown core's iris becomes `{ "node": "petal_*", "from": "channel/shell", "rotate": { "axis": "x", "degrees": [50, 0] } }`, plus `openFrames`/`sealFrames` easing.

### 8. Starter vocabulary: the one ID list (frozen 2026-12-04)
Built in Issues 5–9. This is the **only** list of pattern IDs and field names; where a boss spec uses another name, this list wins (level-boss-designer maps the specs to it). It is **frozen on 2026-12-04 as the baseline for spike check 3**: any verb or piece added after that counts against the "at most 2". Items marked **(+)** were added on 2026-12-04 because the approved boss specs need them; they are part of the baseline.

| Kind | IDs and field names |
|---|---|
| Phase fields | `fromHp`, `armor`, `onEnter`, `idle` (`behaviour/…` or `"hold"`), `gapFrames`, `pick` (`priority` / `weighted`), `usesAttackToken` (+), `attacks` |
| Attack entry | `attack`, `weight`, `if`, `maxStreak`, `everySeconds`, `clock` (+), `resetAt` (+), `gapFrames` (+) |
| Boss-level blocks | `attacks`, `fragments`, `director`, `channels` |
| Steps | `telegraph` (strike `once`/`ring`/`none`), `use`, `do`, `wait`, `repeat`, `ref` |
| Conditions (`if`) | `clearShot`, `inRange`, `outOfRange`, `phaseAtLeast`, `playersUpAtLeast`, `pending` (+) |
| Runner events | `channel-closed:<channel>` (+) |
| Verbs (encounter context) | `verb/spawn-enemy` (optional `impact` {`radius`, `damage`}, an owner-less hit at each pod: + param), `verb/set-channel`, `verb/play-cue` (Issue 5), `verb/feature-add`, `verb/feature-set` (ops `drop`/`raise`/`end`) (Issue 6). These are the verbs ADR-0003 §4 and this ADR's option B already planned. Each verb declares the contexts it supports (player effect or encounter), and the validator rejects a verb used where it can't run |
| Targets | `target/nearest`, `target/not-last`, `target/spread` |
| Pieces (Warden) | `piece/sweep-beam`; `piece/ram-charge` (outcomes `wall`/`cover`/`none`) |
| Pieces (Lockdown, Issue 9) | `piece/sweep-beam` (reused: the check-3 reuse), `piece/stripe-field`, `piece/terminal-sync` (outcomes `armed`/`synced`/`failed`), `piece/feature-deck`, `piece/revive-path-doors` (+), `piece/occupied-sector-spawns` (+) |
| Channels | `channel/shell`, `channel/vuln`, `channel/jammed`, `channel/window-left` (+), `channel/sync-need` (+), `channel/sync-armed` (+), `channel/phase` (+), `channel/breather` (+) |
| Feature kinds | `feature/gas`, `feature/door`, `feature/live-floor` |

**Aliases (QA G01):** the boss specs' term → the §8 name.
| Boss specs / earlier ADR text | §8 name | Why |
|---|---|---|
| `pick: priority` / ADR `first` | `priority` | Says what it does |
| `maxStreak` / ADR `maxRepeat` | `maxStreak` | `repeat` is already a step |
| `gapTicks` / `gapFrames` | `gapFrames` | Every pattern duration is `…Frames` (1 frame = 1 sim tick, 60 Hz). Existing data fields (`breatherTicks`) keep their names |
| `between: walk` / `hold` | `idle: "behaviour/chase"` / `idle: "hold"` | One field for movement between attacks |
| `when`; clock `every` | `if`; `everySeconds` (+ `clock`, `resetAt`) | Unit in the name |
| events `phase-enter`, `window-closed` | `onEnter`; `if: { "pending": "channel-closed:channel/shell" }` | |
| cycle track | `director` | |
| `verb/charge`, its `repeat` / `onLast` | `piece/ram-charge` (`links`, `chainWindupFrames`; `on` = the last link's outcome) | Runs over many ticks and returns outcomes, so it's a piece; verbs are instant |
| charge outcomes `wall`/`cover`/`none` / ADR `wall`/`pillar`/`miss` | `wall`/`cover`/`none` | `cover` is generic |
| `spawn-area` (static; `motion: rotate`; `motion: expand`) | `telegraph` strike `once`; `piece/sweep-beam`; `telegraph` strike `ring`. Pod impact hits: `verb/spawn-enemy` `impact` | No `verb/spawn-area` |
| `piece/target-rotation` (`avoidLast`, `chainDistinct`) | `target/not-last`, `target/spread` | Targets are a selector registry, not attack pieces |
| `piece/stripe-field` / ADR `piece/hazard-stripes` | `piece/stripe-field` | A tie; the approved specs already use it |
| `piece/feature-deck` / ADR `piece/door-pattern` | `piece/feature-deck` | Any feature set, not only doors |
| channels `windowLeft`, `syncNeed`, `syncArmed`, `phase`, `breather` | `channel/window-left`, `channel/sync-need`, `channel/sync-armed`, `channel/phase`, `channel/breather` | IDs are kebab-case (ADR-0003) |
| `force-door` | `feature/door` | |

### 9. Validation (added to ADR-0003 §6)
- Every telegraph step and every piece's `WindupTicks` must be ≥ the floor (24 frames) at the fastest `RunScaling`.
- Telegraph shapes must come from the `vfx-language.md` §2 table. A new shape is an engine change with a new look, so it needs an ADR note and an art-director sign-off.
- `on` keys must match the piece's declared outcomes, and `ref` must name an existing fragment (no cycles).
- Adaptive value lengths: `byUp`/`byRun` 4, `byPhase` = the phase count.
- `idle` must be movement-only, and channel, cue, feature and layout IDs must resolve.
- Errors are reported as `file › field › message`.

## Warden spike bar (Issue 8; the gate for this ADR)
The pattern Warden ships in a test pack that overrides `enemy/warden-unit` (`"override": true`, ADR-0003 §1), so no runtime flag is needed and the C# version stays next to it until Issue 9.

| # | Check | How | Pass |
|---|---|---|---|
| 0 | Noise floor (A/A) | Legacy vs legacy on two disjoint seed sets (1–50 vs 51–100) at 1–4P, with row 1's commands | Records each player count's spread: the difference in clear count between the two sets. If any spread is wider than ±2 of 50, rows 0–2 re-run at 200 seeds |
| 1 | Clear rate | `evolve-runner run --wave wave/warden-unit --seeds 50 --players 1,2,3,4 --profile human-normal` (no god), plus `--run run/biome-1 --seeds 50 --players 1,4`, Normal; legacy vs pattern on the same seeds | **Q-175 (a), amended (user, 2026-12-04):** at each player count, the pattern's clear count is within that count's measured A/A spread (row 0) |
| 2 | Kill time (G05) | The same seeds with `--god` (every seed kills, so no survivorship bias), Normal | The median boss kill time over **all** seeds is within ±5% at each player count. Per-phase medians are reported beside it (not a pass criterion) |
| 3 | New vocabulary | Count verbs and pieces added beyond the frozen §8 list (2026-12-04) | At most 2. Each piece is generic (lint), and Issue 9 must reuse at least one of the Warden's pieces (`piece/sweep-beam`) |
| 4 | Screenshots | 4P max zoom, each phase, each attack's wind-up and strike frame (`-- --screenshot`; `--boss warden-unit --phase n` once Issue 13 lands) | Side by side with the legacy shots: same telegraph shapes, sizes and poses (reviewer judgment; not pixel-identical, since the RNG draws differ) |
| 5 | Telegraph rules | Validator (§9) plus the screenshots against `vfx-language.md` §2 | Every wind-up ≥ 24 frames; shapes match the table |
| 6 | Co-op rules | Port `BossTests` and the M5 co-op tests (charges never at the same player twice while 2+ are up; pods by players up at deploy) | Same assertions, now run against the pattern |
| 7 | Rule 9 | `AddonTests` with the data-only boss and fixture piece | Passes with no core edit |

- **One commit, one run:** the A/A and both arms are built from one commit and run in one runner invocation; the pattern arm loads through the override test pack (`--content`).
- **Freeze the legacy baseline:** before Issue 9 deletes the legacy code, save the legacy per-seed results for both bosses (rows 0–2, Issue 14's JSONL) as `fixtures/m6/boss-baseline-<boss>.jsonl` (path per the QA plan). Later comparisons read the file.
- **Port rule (Q-176 (b), user, 2026-12-04):** both ports play the boss **as coded**, quirks included, so the comparison stays valid. These are the five spec differences in the boss specs' "Spec vs code": beams pass pillars, Warden pods have no impact hit, the Purge after the P3 and Meltdown breathers, one add pool, and the jammed lean during Overheat. A row fixed to spec during the port fails the port. Each fix lands afterwards as its own change, with goldens updated on purpose and the 1–4P bot sweep.

**If the bar fails:** the issue stops. An open-questions entry goes to the user (fallback: keep option A for biome bosses, and use B for mini-bosses and hazards). The implementer doesn't decide.

**Lockdown AI port bar (Issue 9; proposed here, answering the PRD's open question):** checks 0–2 and 4–7 as above for `wave/lockdown-ai`, with the same port rule. In addition, `LockdownAiTests` and `ReviveDoorTests` keep their assertions (sync windows by players up, stall drops, revive doors), and the golden per phase changes once, on purpose, with a `SimVersion` bump.

## Plan impact
- **Modules:** Encounters (pattern runner, pieces, features), Enemies (`IEnemyContext` gains channels, features and cues; boss methods move into pieces), Content (loader, validator, channels and cues registries, `features/`, layouts), Presentation (rig, feature renderers), Effects (verb contexts).
- **Data changes:** `boss` blocks grow `attacks`, `fragments`, `director` and `channels`; new `features/`, `registries/channels.json`, `registries/cues.json`; `arenas/*` › `layouts`; `presentation/*` › `rig`; `combat.json` › `encounters`. Old `behaviours` entries on bosses go away in Issue 9 (`contentFormat` +1, with a migration).
- **Risks:**
  - The runner's RNG draws differ from the bespoke code, so goldens change (expected, once).
  - Lockdown's clock and objective logic is the hardest part: Issue 9 is L.
  - The step grammar could slowly turn into a language. Mitigation: no variables or loops beyond `repeat`; anything stateful is a piece.
- **Tests:** per-piece and per-target contract tests, the clock-order contract test (§2), validator tests per §9 rule, legacy-vs-pattern sweep (Issue 8), goldens per boss phase at 1P and 4P (Issue 3), the add-on fixture, and the engine self-test with screenshots.
  - **Golden follow-up (QA G04; built in Issue 8 on Issue 3's suite):** add `boss-2p`, `boss-3p`, `lockdown-ai-2p` and `lockdown-ai-3p`, plus per-phase cases started with a `boss phase <n>` console line. The suite fails if a boss case doesn't reach its last phase.
- **Performance (estimate):** at most 2 patterned bosses alive, so the runner and pieces add < 0.05 ms per tick (assumption). Features: ≤ 32 instances × 4 players of point-in-shape tests per tick, plus enemies for `hurtsEnemies`, using the spatial grid. That is negligible next to the measured ~0.45 ms per sim tick (`performance-baselines.md`). The spike logs both in the F3 overlay and the bench.

## Consequences
- The golden hash and replays change once (Issue 9). Bump `SimVersion` and record the reason.
- `IObjectiveWorld` and `IEnemyContext` shrink to features, channels, spawning and queries. `objective/lockdown-ai` goes away; `objective/boss` covers both bosses.
- The client loses its per-boss files. New bosses need a model whose node names match the rig, which goes into the art pipeline brief.
- Adding a boss becomes: data, plus at most a generic piece with a contract test. A new hazard is a `features/` file, plus a renderer only for a new look.

## Facts (with sources)
- Line counts, field names and parameter values come from this repo (`WardenBehaviour.cs`, `LockdownAiBehaviour.cs`, `LockdownAiObjective.cs`, `World.Bosses.cs`, `Definitions.cs`, `enemies/warden-unit.json`, `presentation/enemies/*.json`), read 2026-11-24 on branch `n1`.
- The telegraph floor (24 frames) and shape table come from `docs/art/vfx-language.md` §2 and `Telegraphs.cs`.
- Option C was not researched further. Rejecting it is a judgment (a second language, replay risk), not a measured result.

## Review notes
- **2026-11-20 game-director:** queued for the user as **Q-163** (blocks the start of N1). The Warden spike and the full port, rule-9 items 1–4, are planned in **N1 Foundations**. Pillar check: serves pillar 4 (bosses that fight back) and rule 9. The ±5% spike bar is the right gate. Also add one pass criterion: the ported Warden's telegraphs still meet the 24-frame floor and the `vfx-language.md` shape table (pillar 1), checked on the boss self-test screenshots. Boss art briefs need the rig's channel node names (art-director, Q-164 anchors). *(Done: bar checks 4–5.)*
- **2026-11-21 user (via main session), Q-163 decided (b), widened:** "Bosses can have some more custom behavior stuff, but have it expressable in a smart structure." Custom boss behaviour is allowed, but only as structured, typed, composable pieces that are registered by ID and declared and parameterised in data, never free per-boss C#. *(Done: §3.)*
- **2026-12-19 N1 Issue 9 (implementer note, for tech-architect):** the Lockdown port passed its bar (identical per seed; `docs/tech/2026-12-lockdown-port.md`). Choices the body doesn't pin, for the owner to fold in or overrule: (1) `director` is a list of director pieces (`IDirectorPiece`, same `piece/` namespace), each run every tick in list order in two passes (`Update`, then `Apply`, after `OnPhase` on a threshold), with `on` branches of instant `do` steps; the door segments are one shared table the deck and revive pieces use. (2) `channel-closed:<id>` on an `immune` channel fires when it turns on (the shell shutting). (3) The live-floor lockout is `piece/stripe-field` holding until its bands end, not `wait 240` + `gapFrames: 0` (that would be 1 + 30 frames off the code). (4) Added fields: `boss.interruptGapFrames`, telegraph `strike.delayFrames`, `piece/sweep-beam` `interruptGap`, terminal-sync outcome `closed`. (5) The rig matches poses by telegraph shape/width; §4's `attack`/`stage` built-ins aren't built yet.
