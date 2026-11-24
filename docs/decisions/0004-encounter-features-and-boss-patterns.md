# 0004: Encounter features and boss patterns as data

Status: Proposed · Owner: tech-architect · Date: 2026-11-20 · Last updated: 2026-11-20 · Decided: — · Supersedes: — · Superseded by: —

## Context
- The next phase grows from 2 bosses to 6 (3 mini-bosses and 3 biome bosses), and Biomes 2–3 bring new hazards. CLAUDE.md rule 9 says adding a boss or hazard must not need core edits.
- ADR-0003 §4 and its boss example planned **phases and attacks built from verbs**, with `verb/behaviour` as the escape hatch. That model was never built.
- What happens today (measured 2026-11-20):
  - Each boss is a bespoke plug-in: `WardenBehaviour.cs` (262 lines), `LockdownAiBehaviour.cs` (203), `LockdownAiObjective.cs` (618).
  - Bosses add fields to `EnemyState`: `Shelled` and `VulnBonus` (`World.cs:50-53`).
  - Hazards are hard-wired `World` lists: gas, doors, pending live floor (`World.Objectives.cs:14-26`).
  - A boss phase is sent as a `Mechanic` event with the magic amount `10+n` (`World.Bosses.cs:74`).
  - The client has a draw path per boss: `WorldView.CoreSources.cs:26` (`CoreId = "enemy/lockdown-core"`), `WorldView.Doors.cs`, `WorldView.LiveFloor.cs`, and the per-boss rig types `IrisDef` and `MechDef` (`Presentation.cs:63,69`).
  - In total that is about 2,000 lines of boss-specific code for 2 bosses.
- The M3 architecture review (`docs/tech/2026-11-07-architecture-review-m3.md`, R3) flagged this seam. R1 (hash coverage) and R2 (`WaveSpawner`) landed; R3 did not.

## Options
1. **A. Status quo:** one C# behaviour plug-in per boss (plus an objective if needed), with matching client draw code.
2. **B. Data patterns plus generic features, with an escape hatch:**
   - `bosses/<name>.json` holds phases (HP or time gates). Each phase is a weighted attack list.
   - Each attack has a telegraph shape (line, circle, arc, fan), wind-up and recovery frames, and a `do` list of verbs (`spawn-area`, `spawn-enemy`, `projectile-pattern`, `move-to`, `set-flag`).
   - Generic `ArenaFeature` entities: a kind ID, a shape, flags (`blocksBodies`, `blocksShots`, `hurts`), warning ticks and a presentation key. They replace gas, doors and the live floor, and arenas get named `layouts`.
   - Boss state that the client must show becomes generic **channels**: named floats or flags per enemy, such as `shell` and `vuln`.
   - A new `SimEventType.Cue` event carries a cue-ID index.
   - The client gets one feature renderer per feature kind and one **part rig**: named model nodes driven by channels, replacing `IrisDef` and `MechDef`.
   - Logic that verbs can't express stays a `behaviour/…` plug-in, now the exception.
3. **C. Embedded scripting** (for example Lua) for boss scripts.

## Criteria and scores (1–5)
| Criterion | Weight | A | B | C |
|---|---|---|---|---|
| Rule 9: a new boss or hazard with no core edit | 3 | 1: ~1,000 lines per boss | 5: data, plus a plug-in only for truly new logic | 4 |
| Agent-friendliness (validate, lint, test, examples) | 3 | 3: plain C# | 4: validated JSON, one renderer per kind | 3: a second language, weaker tooling |
| Design expressiveness | 2 | 5 | 4: the escape hatch covers the rest | 5 |
| Determinism and testability | 2 | 4 | 5: the same queue and telegraph path, contract tests per verb | 2: interpreter numerics, GC |
| Effort | 1 | 5 | 2: 3–5 sessions | 1 |
| **Weighted total (max 55)** | | **35** | **47** | **36** |

## Facts (with sources)
- Line counts and file locations come from this repo at commit c2a84f4 (`wc -l`, `grep`), checked 2026-11-20.
- Option C was not researched further. Rejecting it is a judgment (a second language, and replay risk), not a measured result.

## Recommendation
**B**, confidence **medium-high**.

What would change it: if porting the Warden Unit to patterns (the spike below) needs more than 2 new verbs, or if it plays visibly worse, keep A for biome bosses and use B only for mini-bosses and hazards.

## Validation spike (1–2 sessions)
- Re-express the **Warden Unit** as `bosses/warden-unit.json` patterns.
- Re-express **gas and doors** as `ArenaFeature` kinds.
- Pass bar:
  - The 50-seed bot sweep (`run --run run/biome-1 --seeds 50 --players 1,4`) gives the same clear rate and kill time within ±5%.
  - The boss self-test screenshots look the same.
  - The add-on fixture gains one data-only boss and one data-only feature kind, and `AddonTests` passes.

## Consequences
- The golden hash and replays change once. Bump `SimVersion` and record the reason.
- `IObjectiveWorld` and `IEnemyContext` shrink to features, spawning and queries.
- The client loses its per-boss files. New bosses need a model whose node names match the rig's channel map, which goes into the art pipeline brief.
- Presentation entries for features and rigs get a validated schema (see the content pipeline plan).

## Decision
(Filled in by the user.)

## Review notes
- **2026-11-20 game-director:** queued for the user as **Q-163** (blocks the start of N1). `docs/plan/next-phase-roadmap.md` plans the Warden spike and the full port, rule-9 items 1–4, in **N1 Foundations**, before any Biome 2 boss or hazard. Pillar check: serves pillar 4 (bosses that fight back) and rule 9. The ±5% spike bar is the right gate. Also add one more pass criterion: the ported Warden's telegraphs still meet the 24-frame floor and the `vfx-language.md` shape table (pillar 1), checked on the boss self-test screenshots. Boss art briefs need the rig's channel node names (art-director, Q-164 anchors).
- **2026-11-21 user (via main session), Q-163 decided (b), widened:** "Bosses can have some more custom behavior stuff, but have it expressable in a smart structure." So custom boss behaviour is allowed, but only as structured, typed, composable pieces that are registered by ID and declared and parameterised in data (for example state or sequence nodes with typed params), never free per-boss C#. tech-architect: revise option B's escape-hatch section to match before the Warden spike, and keep the spike gate. Status stays Proposed until that revision and the spike are done.
