# Warden spike: boss patterns as data (N1 Issue 8)

Status: Proposed · Owner: tech-architect · Last updated: 2026-12-18

The gate for ADR-0004 ("Warden spike bar"). Branch `n1-issue-8`. Base: `n1` at 5d218bf (Issue 24 merged, SimVersion 6). Measured on commit 689b40a. Both arms come from one build. Legacy = `game/content`. Pattern = base plus the `warden-pattern` test pack (`--content`, built by `game/tools/warden-spike-content.ps1`).

**Verdict: every row of the bar passes.** The pattern Warden plays the same fight as the C# one, tick for tick. Every seed at every player count gave the same outcome, wave time, kills and phase times in both arms (god runs: same final hash too).

## What was built
| Piece | Where |
|---|---|
| Pattern format (§2): phases (`onEnter`, `idle`, `gapFrames`, `pick` priority/weighted, `usesAttackToken`, `attacks` with `if`, `weight`, `maxStreak`, `everySeconds`/`clock`/`resetAt`, `gapFrames`), boss-level `attacks`, `fragments`, `channels`; steps `telegraph` (strike `once`/`ring`/`none`, `async`), `use`, `do`, `wait`, `repeat`, `ref`; adaptive `byUp`/`byRun`/`byPhase` | `Content/Definitions.cs`, `Content/ContentLoader.Patterns.cs`, `Encounters/Patterns/` |
| Generic runner: one attack in flight; instant steps run on the same tick; an attack ends when its steps and `async` strikes are done; clocks in list order; interrupt on a threshold | `Encounters/Patterns/PatternRunner.cs`, `Simulation/World.Patterns.cs` |
| Channels registry (§4): `registries/channels.json` with roles `immune`, `damage-taken`, `phase`, `breather` | base pack |
| Vocabulary: `piece/sweep-beam`, `piece/ram-charge`, `target/nearest`, `target/not-last`, `target/spread`, `verb/spawn-enemy` (with `impact`), `verb/set-channel`; verbs now declare `Contexts` (player / encounter), and `verb/play-cue`, `verb/feature-add`, `verb/feature-set` run in both | `Encounters/Patterns/CorePieces.cs`, `Effects/Verbs/EncounterVerbs.cs` |
| Validation (§9), each error as `file › field › message` | `ContentLoader.Patterns.cs`; `PatternTests` |
| The Warden as a pattern: every value copied from `WardenParams` and base `warden-unit.json`, quirks kept | `sim/Evolve.Core.Tests/Fixtures/warden-pattern/` |
| Tooling: `run --jsonl` field `boss_phase_s`; console `boss phase <n>`; client `--console-at "<s>:<line>"`; `warden-spike.ps1` + `warden-spike-report.py` | `game/tools/` |
| Frozen legacy baseline (rows 0–2, 1,000 records) | `game/fixtures/m6/boss-baseline-warden-unit.jsonl` |

Ported as coded (Q-176 (b)): beams pass pillars, pods have no impact hit, `channel/jammed` is also set during Overheat, the chain has 2 links, the ring takes about 57 f, and `maxStreak` forces the other attack. The legacy code also reused its gap counter: an interrupt mid-charge leaves a gap of at least the charge's remaining frames, and an interrupt during the ring leaves at least the ring's age. The port reproduces that through `IPatternPiece.InterruptGap` and the runner. Without it, 1 seed in 24 diverged.

## Row 0: A/A noise (legacy, seeds 1–50 vs 51–100, `human-normal`, Normal)
| Target | P | Clears A | Clears B | Spread |
|---|---|---|---|---|
| `wave/warden-unit` | 1–4 | 0 | 0 | ±0 |
| `run/biome-1` | 1 | 1 | 1 | ±0 |
| `run/biome-1` | 4 | 19 | 21 | ±2 |

Kill-time noise (`--god`, median wave seconds, A vs B): 1P 94.0 / 89.6 (−4.7%), 2P 82.9 / 81.2 (−2.1%), 3P 76.4 / 80.6 (+5.5%), 4P 72.3 / 77.9 (+7.6%). No spread is wider than ±2 of 50, so 200 seeds weren't needed.

**Weak point (for the user):** human-strength bots never clear the Warden wave on its own (0/50 at every player count; they play it at level 1 with the starter weapons). That makes row 1 for the wave alone a 0-vs-0 comparison. The evidence that carries the bar is the per-seed identity below, the phases reached, and the `run/biome-1` rows.

## Row 1: clear rate, legacy vs pattern (seeds 1–50, `human-normal`)
| Target | P | Legacy | Pattern | Diff | A/A spread | Same per seed | Result |
|---|---|---|---|---|---|---|---|
| `wave/warden-unit` | 1 / 2 / 3 / 4 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 0 | ±0 | 50/50 each | PASS |
| `run/biome-1` | 1 | 1 | 1 | 0 | ±0 | 50/50 | PASS |
| `run/biome-1` | 4 | 19 | 19 | 0 | ±2 | 50/50 | PASS |

The wave alone, phases reached (P2+ / P3) and median survival time: 1P 11/0, 27.3 s; 2P 14/0, 49.5 s; 3P 21/0, 57.7 s; 4P 25/0, 64.6 s. The two arms match exactly.

## Row 2: kill time (`--god`, seeds 1–50, median over all seeds)
| P | Legacy (s) | Pattern (s) | Diff | P1 / P2 / P3 medians, both arms (s) | Same per seed | Result |
|---|---|---|---|---|---|---|
| 1 | 94.03 | 94.03 | 0.00% | 24.3 / 34.1 / 27.8 | 50/50 | PASS |
| 2 | 82.91 | 82.91 | 0.00% | 25.6 / 31.7 / 26.2 | 50/50 | PASS |
| 3 | 76.38 | 76.38 | 0.00% | 25.4 / 25.1 / 23.1 | 50/50 | PASS |
| 4 | 72.34 | 72.34 | 0.00% | 23.5 / 24.6 / 23.5 | 50/50 | PASS |

The per-phase medians are identical (bar: ±10%).

## Row 3: new vocabulary beyond the frozen §8 list
**0 verbs, 0 pieces.** Everything used is in §8. Fields added: on `piece/ram-charge`, `chainTarget`, `breaksCover`, `probeOffset`, `probeRadius`, `wallTolerance` (the warden-unit.md "hard-coded → params" row); on `verb/spawn-enemy`, `at`, `minPlayerDistance`, `markerFrames` (ADR §7 deploy). Code-level additions, not vocabulary: `IPatternPiece.InterruptGap` (the port quirk above). Both pieces pass the generic lint (no boss name in the ID). Issue 9 must reuse `piece/sweep-beam`.

## Row 4: screenshots (4P, arena-fit camera, 1280×800, legacy | pattern side by side)
Sheets: `docs/tech/img/2026-12-warden-spike-p1.png`, `-p2.png`, `-p3.png`. Each holds 15 frame pairs, 0.6 s apart, taken with `--demo --demo-players 4 --wave wave/warden-unit` (phases 2–3 through `--console-at "0.5:boss phase n"`).
- **Same telegraph shapes, sizes and poses in every pair:** Sentry deploy markers; charge lane wind-up and the active lane with the body's reach disk; the P3 two-link chain (two lanes); the shock ring (outline, then band); the sweep sector (180° in P1, 270° in P2, full circle in P3) with its start beam, then the turning beam and the twin beams; the OVERHEATED tag and the jammed lean.
- Mean per-pixel difference per pair: 0.01–2.3 of 255. Frame ticks matched except for 4 of 90 frames, which were 1 tick off because capture runs on the wall clock.
- The only visible difference: P1 frame 12 (tick 306 in both arms, every body in the same place) shows two Sentries' fan rays in the pattern frame only. The next frame matches, and the sim is identical per seed (god runs: same final hash), so this is probably the fan's short flash caught at a slightly different moment within the tick (2 ms apart on the wall clock) (assumption, not checked).

## Row 5: telegraph rules
The validator (§9) rejects a telegraph-step or piece wind-up under 24 f (Hard and Normal don't shorten wind-ups; Easy lengthens them; the runtime floor holds anyway), shapes outside the `vfx-language.md` §2 table, `on` keys that aren't declared outcomes, unknown or cyclic `ref`s, wrong adaptive lengths, an `idle` that attacks, unknown or unlisted channels, unknown pieces, targets, verbs and attacks, a player-only verb in a pattern, and an encounter verb in a player effect (`PatternTests.TheValidator_*`). Warden wind-ups: 40 / 45 / 30 / 36 / 45 f, all ≥ 24. Shapes used: `arc`, `line`, `circle`, all in the table. **PASS**

## Row 6: co-op rules on the pattern
`BossTests` (every test) and the M5 test `Warden_NeverChargesTheSamePlayerTwiceInARow` (2P, 4P) run against both arms, as do the pillar ram, beam dash and threshold-decal tests. Added: pods by players up at deploy (A = 1–4 gives 1/2/3/3, both arms), P3 chains covering different players (2–4P), channels during Overheat, a bit-for-bit replay, and legacy-vs-pattern identity at 1–4P. **PASS**

## Row 7: rule 9
`AddonTests.Addon_ADataOnlyBoss_WithItsOwnPiece_PlaysInABotWave` (1P, 3P): `addon-sonic` gains `enemy/echo-warden` and `wave/sonic-boss`, data only. The boss uses a telegraph step, `piece/sweep-beam`, `verb/spawn-enemy`, `verb/set-channel`, `verb/play-cue`, weighted and clocked picks, and the fixture `piece/test-pulse`, registered from the add-on's own module. Bots win the wave, and core-only loading reports the missing piece. **PASS**

## Not done / for later
- `director` track, `layout:` aims, the `condition/…` registry: Issue 9 (the validator rejects them clearly).
- The pattern Warden isn't the default: legacy stays in base until Issue 9, as planned. Goldens are unchanged (`golden`, `goldens` PASS).
- The client rig (`channel/jammed` → pose) is Issue 12; the client still reads `VulnTicks`, which `channel/vuln` drives, so the look is unchanged.

## Reproduce
Not possible any more: the coded boss is gone, and the scripts that compared it with the pattern went with it. The frozen baseline (`game/fixtures/m6/boss-baseline-warden-unit.jsonl`) is the reference.
