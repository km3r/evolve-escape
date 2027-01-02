# Playtest tools

Status: Draft
Owner: tech-architect (data and tuning: balance-analyst; scenarios and surveys: qa-lead)
Last updated: 2027-01-01

Temporary tooling for test builds: logging, live feedback, scenarios, tuning and stats. Remove the in-game parts (SCENARIOS menu, NOTE item, F-keys) before anything public. The sim pieces (content patches, `tune`, telemetry) can stay: bots and balance work use them.

## What a tester gets

| Tool | How | What it records |
|---|---|---|
| Session log | On by default for joined play | One folder per launch: `session.json`, `log.jsonl`, `run-NN.replay.json` + `run-NN.telemetry.json` per run (never overwritten), `shots/`, `bugs/`, `report.md`, `report.html` |
| Note card | **F2** anywhere; pad: **Start › NOTE** | Tags (from `playtest.json` `noteTags`), a −2…+2 rating, typed text, a screenshot from just before the card, the wave / clock / HP / build / enemies / tuning. A **Bug** tag also saves a replay snapshot to `bugs/`. The game holds while it's up. |
| Quick mark | **View** (pad) or **F1** in a wave | A timestamped marker + screenshot, no pause ("something happened here") |
| Pulse | After each wave, every player on their own pad | `playtest.json` `pulse` questions (default: difficulty 5-point, fun 1–5). B skips. Mode: always / scenarios only / off (SCENARIOS › TUNING & TOOLS) |
| Scenario questions | When a scenario's run ends (results) | The scenario's `questions` |
| Feel ratings | After each wave of a review scenario, every player on their own pad | 1 to 5 per piece, or `?` (couldn't tell). Read by the content review page (`tools/content-review`) |
| Live stats | **F4** | Per player: DPS (5 s and average), damage by mode (hand, fallback, auto, status, reaction), top weapons, this wave's damage and lowest HP, downs, close calls, what hurt them, aim-state time |
| Live tuning | **F6** (keyboard, then arrows or any pad) | The run's difficulty knobs, mid-run, as `tune` console lines (recorded) |
| Start-of-run tuning | SCENARIOS › TUNING & TOOLS | Knobs from `presentation/tuning.json`, applied to the next runs; shown as `TUNED` in the HUD |

The session root is `%APPDATA%/Godot/app_userdata/Evolve/playtests/` (SCENARIOS › TUNING & TOOLS › Open the playtest folder). Send the session folder, or run `/playtest-debrief` on it.

## Report

`report.html` (for people) and `report.md` (for `/playtest-debrief` and agents) are rebuilt after every run, after every note, and on exit. Order: headline tiles, feedback (notes with screenshots, marks), survey tallies, then per run: setup (scenario, blind variant, seed, tuning), a wave table (time, kills, peak alive, each player's damage taken and lowest HP, pulse answers), bar charts (team damage taken per wave, damage by weapon, damage taken by source), player and enemy tables, and a timeline with notes woven in.

`evolve-runner playtest-report <session-dir>` rebuilds one; on a root folder it rebuilds every session and writes `digest.md` (all notes and survey tallies, newest first).

## Telemetry (`Evolve.Core/Telemetry`)

`RunTelemetry` watches a world after each step; read-only, so a run hashes the same with or without it (tested). It records per wave (result, time, kills, spawned, peak / average alive, heal pickups, each player's damage dealt and taken, HP start / end / lowest, downs, close calls, build at the end), per player (damage by mode and by weapon with shots / hits / kills, damage taken by source, downs and who downed them, revives, dodges, dashes, level-ups, currency, distance moved, average distance to the nearest teammate, aim-state shares, reactions), per enemy type (spawned, killed, elites, damage to players, average life) and a timeline (wave start / end, downs, revives, close calls under 20% HP, level-ups, fusions, boss phases, console lines, break purchases, notes, marks).

Bots use the same recorder: `evolve-runner run ... --telemetry <dir>` writes each seed as a run of a session folder, so a bot sweep and a human session read the same report.

## Tuning

Two layers, both replay-safe:

1. **Content patches** (`ContentPatch`, start of run). Any numeric field in any content file: `files` (pack-relative glob), `path` (`stats.damage`, `difficulties.[id=difficulty/hard].budgetMultiplier`, `weaponPrice.*`), `op` (`mul` / `add` / `set`), `value`, `round`. The loader patches JSON in memory as it reads; the data files never change. The tuned set gets its own fingerprint, and the replay carries the patch list (`ReplayData.Tuning`), so `replay` and the client's `--replay` load the same numbers. A patch that changes nothing is a load error (a typo never looks like a no-op).
   - **Knobs** (`presentation/tuning.json`) are named patch templates with steps. `each: "weapon"` / `"enemy"` makes one knob per content item, so new content gets knobs with no edit.
   - CLI: `--tune knob:enemy-hp=1.3` or `--tune "weapons/*.json:stats.damage=1.2"` (add: `path+=v`, set: `path:=v`, round: trailing `~`), on the runner (every command but `validate` and `economy`) and the client.
2. **Live knobs** (`tune <knob> <value>`, console and F6). Every numeric field of `DifficultyDef` is a knob (`enemyHp`, `enemyDamage`, `budget`, `eliteChance`, `telegraph`, `reviveCharges` …), read by reflection, so a new difficulty knob is tunable with no code. Multipliers stack on the run's difficulty (1 = untuned); integer bonuses add. They're world state (hashed when set; untuned runs hash as before) and recorded as console lines. HP and damage apply to the next spawn or hit.

Any tuning or console line makes the run a debug run (no research), as before.

## Scenarios (`presentation/playtest.json`)

New fields on top of the M4 ones:

| Field | Meaning |
|---|---|
| `launch.seed` | Fixed seed: every tester and relaunch gets the same spawns and shops |
| `launch.tuning` | Start-of-run patches: `{ "knob": "enemy-hp", "value": 1.3 }` or a raw patch |
| `launch.variants` | Blind A/B: each launch takes the next variant in turn (stored in the playtest prefs), adds its `tuning` and `console`, and logs the variant without showing it. `note` says what differs (report only) |
| `questions` | Asked at results, each player on their own pad |
| top-level `pulse`, `noteTags` | The after-wave survey and the note card's tags |

The list scrolls (up to 40 scenarios a group); LB / RB steps through the groups. Shipped additions: Blind A/B Cellblock pace, Glass cannon, Hand-aim loadout, Elite gauntlet, Fixed seed full run.

### Review scenarios (`presentation/playtest-review.json`, 0.2 Issue 11)
Same format, added after the scenarios of `playtest.json`. Every piece and play style has one of at most 5 minutes (`ReviewScenarioTests`).

| Field | Meaning |
|---|---|
| `group` | The list it is shown in (`groups`) |
| `launch.character` | The character select starts on; players can still pick another |
| `stations` | One per wave of the run (`run/review-3`, `run/review-4`). `give`: handed out and rated. `with`: only handed out. `rate`: only rated (a character, or a play-style cell like `style/aimed/hard`). `keep`: add to the last station's build instead of starting empty. `tier`, `console`, `title` |

- The next station's build is handed out as soon as a wave ends, so the break already shows it. The console command `strip [slot\|all]` empties a build.
- A rating is a `rate` line in `log.jsonl`: `answers` is piece ID to `1`…`5` or `?`; `context` holds `build`, `content` (fingerprint), `scenario`, `character`, `piece:<id>` (the piece's own fingerprint, `PieceFingerprint`) and `tuned` when knobs or live tuning beyond the scenario's own were on.
- A character is rated only by whoever plays it. Alone, team pieces show little: play those with two.

## Flags

Client: `--playtest-log` (record in scripted agent runs, which are off by default), `--no-playtest-log`, `--playtest-dir <dir>` (sessions and prefs there), `--tune ...`, `--note-at <s>`, `--tune-at <s>`, `--stats-panel`, `--scenario <id>` (straight to select), `--survey-keys "right A"` (scripted presses on the survey cards).
Runner: `--tune ...`, `run --console <line>` (repeatable), `run --telemetry <dir>`, `playtest-report <dir>`.

## Co-op

Notes and marks name the player (the keyboard's slot, or the pad that chose NOTE / pressed View). The pulse and scenario questions ask every joined, connected player at once in their own column; anyone can skip. 1P works the same with one column. Live tuning and start-of-run tuning are team-wide.

## Privacy

Session folders hold gameplay only: no names, no account data. `session.json` records the OS family and the build. Nothing is sent anywhere; testers share folders by hand.

## TBD

- TBD: a "playtest build" switch that hides these tools in release exports.
- TBD: voice notes (the Deck has a mic).
- TBD: comparing a session with a bot sweep on the same seed and tuning, in one report.
