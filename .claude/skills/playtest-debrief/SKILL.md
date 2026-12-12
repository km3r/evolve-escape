---
name: playtest-debrief
description: Turn raw playtest notes (typed notes, voice transcript, chat log, stats dump) into structured findings — categorized, deduplicated, assigned to owner agents, prioritized, with bug reports and open questions created. Use after any playtest session, or when the user dumps feedback like "we played, here's what happened".
---

# Playtest debrief

Input: notes pasted, a file path, or a **playtest session folder** (`%APPDATA%/Godot/app_userdata/Evolve/playtests/<session>/`, or that `playtests` root for every session; see `docs/tech/playtest-tools.md`). Ask only if there are no notes at all.

### Reading a session folder
- Run `dotnet run --project game/tools/Evolve.Runner -c Release -- playtest-report <folder>` first (rebuilds `report.md`; on a root it also writes `digest.md`).
- `report.md` is the main input: every note and mark in order with where it happened (run, wave, clock, HP, build), survey tallies (pulse difficulty / fun per wave, scenario questions), and per run the wave table, damage by weapon, what hurt each player, downs and close calls. `log.jsonl` has the raw lines; `shots/` the screenshots (look at the ones notes point to); `bugs/` replay snapshots for Bug notes (`evolve-runner replay <file>` checks them; the client's `--replay` shows them).
- Treat notes and survey answers as the tester's words (raw notes). Treat telemetry as evidence for or against a finding (e.g. "too hard in W2" + 3 downs to Lungers), not as findings on its own.
- Blind A/B runs (`variant` in `session.json`): compare answers per variant; never tell the tester which was which in follow-up questions.
- Tuned runs (`patches` in `session.json`, live `tune` lines in the log) didn't play the shipped numbers: say so next to any balance finding from them.

## Steps
1. **Save the raw notes** unchanged to `docs/playtests/YYYY-MM-DD-raw.md`, with a header: date, build or version (ask if unknown), player count, devices, characters played, waves reached, and the run result. From a session folder: the notes, marks and survey answers from `report.md` verbatim, plus the session folder's name; the header comes from `session.json`.
2. **Pull out observations.** One line each, quoting the player where possible. Keep *what happened* separate from *the player's suggested fix*: players are good at finding problems and less reliable at proposing solutions.
3. **Categorize** each observation and assign an owner:
   | Category | Owner |
   |---|---|
   | bug / crash / input issue | `qa-lead` (writes `docs/qa/bugs/BUG-####-*.md`) |
   | too hard / too easy / spike / snowball | `difficulty-designer` |
   | an item or weapon always or never picked, numbers | `balance-analyst` |
   | build or synergy confusion, progression feel | `systems-designer` |
   | combat feel, aiming, enemy behavior | `combat-designer` |
   | arena or boss readability and fairness | `level-boss-designer` |
   | confusing UI, couldn't find info, shop friction | `ui-ux-designer` |
   | couldn't see what was happening | `art-director` (and `audio-designer` if it's audio) |
   | "this isn't the game we want" | `game-director` |
4. **Prioritize.** P0 (blocks testing or makes it not fun), P1 (hurts most runs), P2 (noticeable), P3 (polish). Note repeats: the same issue from several players or sessions moves up a level.
5. **Write the debrief** to `docs/playtests/YYYY-MM-DD-debrief.md` using `docs/templates/playtest-debrief.md`: the top 5 takeaways, findings by owner, what worked (keep this; it protects good things from being "fixed"), metrics to watch next time, and proposed changes.
6. **Follow up.** Create bug files via `qa-lead`. Add direction-level questions to `docs/open-questions.md` via `game-director`. Show the user the top 5 and ask which proposed changes to pursue.
