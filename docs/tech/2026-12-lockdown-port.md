# Lockdown AI port: boss pattern + director (N1 Issue 9)

Status: Proposed · Owner: tech-architect · Last updated: 2026-12-19

The ADR-0004 "Lockdown AI port bar" (the Warden spike bar's rows 0–2 and 4–7 for `wave/lockdown-ai`, same port rule, plus `LockdownAiTests` and `ReviveDoorTests` keeping their assertions). Branch `n1-issue-9`, base `n1` at 36dd9c1. Sim measured on commit 1604490. Both arms come from one build. Legacy = `game/content`. Pattern = base plus the `lockdown-pattern` test pack (`--content`, built by `game/tools/boss-port-content.ps1`).

**Verdict: every row of the bar passes.** The pattern Lockdown AI plays the same fight as the C# behaviour + objective, tick for tick. Every seed at every player count gave the same outcome, wave time, kills, downs and phase times in both arms, with and without god.

## What was built
| Piece | Where |
|---|---|
| Director track (ADR §7): `boss.director` is a list of director pieces, every one run every tick in list order at the objective's place in the tick (after the enemies, where `objective/lockdown-ai` ran). On a threshold each piece's `OnPhase` runs first, then every piece's `Update` (timers), then every piece's `Apply` (decisions and the world). This keeps the old order: phase change → segments → revive doors → deck → cycle → zones → vents. Outcomes run the entry's `on` branch (instant `do` steps only). `objective/boss` ticks the director; the director's status line and sync view replace the objective's HUD line | `Encounters/Patterns/Director.cs`, `Simulation/World.Director.cs`, `ObjectiveDirectors.cs` (`BossObjective`) |
| Director pieces: `piece/terminal-sync` (the cycle: intro, lights, sync need with the latched A, widening and stall drops, windows, relight, Meltdown's expose; outcomes `armed`/`synced`/`failed`/`closed`; sets `channel/shell`, `window-left`, `sync-need`, `sync-armed`), `piece/feature-deck` (door segments: threshold seal, `alternate` line groups dropped by a step, the weighted `deck`, `drop-all`), `piece/revive-path-doors`, `piece/occupied-sector-spawns`. One shared door-segment table (`SegmentSet`) and one sector rule (`one`/`halves`/`quadrants`) | `Encounters/Patterns/DirectorPieces.cs` |
| Attack piece `piece/stripe-field` (the live floor; holds until its bands end) and the reused `piece/sweep-beam` (the check-3 reuse) | `Encounters/Patterns/CorePieces.cs` |
| Runner fields for the coded quirks: `boss.interruptGapFrames` (Lockdown 0, Warden default 30), telegraph `strike.delayFrames`, a ring step's age kept as the gap on an interrupt, `piece/sweep-beam` `interruptGap: elapsed`; `channel-closed:<id>` for an `immune` channel fires when the shell shuts (the old `ShellJustClosed`) | `PatternRunner.cs`, `World.Patterns.cs` |
| The Lockdown AI as a pattern: every value copied from `LockdownAiAttackParams`, `LockdownAiParams` defaults, base `lockdown-core.json` and `waves/lockdown-ai.json` | `sim/Evolve.Core.Tests/Fixtures/lockdown-pattern/` |
| Tooling: `boss-port.ps1` / `boss-port-content.ps1` / `boss-port-report.py` (the Warden spike's sweep and report for any boss wave and phase count), `boss-port-shots.ps1` / `boss-port-sheet.py` (row 4) | `game/tools/` |
| Frozen legacy baseline (rows 0–2, 1,000 records) | `game/fixtures/m6/boss-baseline-lockdown-ai.jsonl` |

Ported as coded (Q-176 (b)): the Purge after the P3 and Meltdown breathers (the shell event stays latched from spawn), one add pool, the live floor on the player nearest the core, the threshold sweep-clock bump (a no-op in practice: the clock is always ≥ 31 when an attack is in flight). Timing quirks the port had to reproduce: the purge ring's first strike tick comes a frame after impact; an interrupt leaves the attack's own timer as the gap (the frames the beam had turned, the ring's age, the floor's frames left, a deploy's 45 + 30 f) with no 30 f minimum; a deploy is one instant step followed by a 75 f gap; the live floor's lockout is the piece holding until its bands end (240 f), not a `wait` after it (ADR §2's `wait 240` + `gapFrames: 0` would be one frame and 30 f off). The Meltdown "end the bands" is the piece's interrupt at the threshold, as coded (not an `onEnter` after the breather). Dead path dropped (R-L-21): `segmentDropEvery`, `maxSegmentsDown`.

## Row 0: A/A noise (legacy, seeds 1–50 vs 51–100, `human-normal`, Normal)
| Target | P | Clears A | Clears B | Spread |
|---|---|---|---|---|
| `wave/lockdown-ai` | 1–4 | 0 | 0 | ±0 |
| `run/biome-1` | 1 | 1 | 1 | ±0 |
| `run/biome-1` | 4 | 19 | 21 | ±2 |

Kill-time noise (`--god`, median wave seconds over all seeds, A vs B): 1P 203.2 / 198.4 (−2.4%), 2P 188.3 / 181.7 (−3.5%), 3P 152.8 / 154.8 (+1.3%), 4P 146.2 / 145.8 (−0.2%). No spread is wider than ±2 of 50.

**Weak points (for the user):** as with the Warden, human-strength bots never clear the boss wave alone (0/50 at every count; level 1, starter weapons), so row 1 for the wave is 0 vs 0; at 1–2P they rarely leave phase 1. And unlike the Warden, god bots don't always kill the Lockdown AI before the 240 s hard limit (1P 47/50, 2P 48/50): kill time is the median over all seeds with a timeout counted at its time. The per-seed identity below carries the bar.

## Row 1: clear rate, legacy vs pattern (seeds 1–50, `human-normal`)
| Target | P | Legacy | Pattern | Diff | A/A spread | Same per seed | Result |
|---|---|---|---|---|---|---|---|
| `wave/lockdown-ai` | 1 / 2 / 3 / 4 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 0 | ±0 | 50/50 each | PASS |
| `run/biome-1` | 1 | 1 | 1 | 0 | ±0 | 50/50 | PASS |
| `run/biome-1` | 4 | 19 | 19 | 0 | ±2 | 50/50 | PASS |

"Same per seed" = outcome, wave time, kills, downs and every phase time. The wave alone, median survival: 1P 58.7 s, 2P 72.0 s, 3P 92.9 s, 4P 87.3 s, both arms.

## Row 2: kill time (`--god`, seeds 1–50, median over all seeds)
| P | Kills L / P | Legacy (s) | Pattern (s) | Diff | P1 / P2 / P3 / Meltdown medians, both arms (s) | Same per seed | Result |
|---|---|---|---|---|---|---|---|
| 1 | 47 / 47 | 203.20 | 203.20 | 0.00% | 65.5 / 76.9 / 42.5 / 13.8 | 50/50 | PASS |
| 2 | 48 / 48 | 188.31 | 188.31 | 0.00% | 50.7 / 82.9 / 36.6 / 11.1 | 50/50 | PASS |
| 3 | 50 / 50 | 152.75 | 152.75 | 0.00% | 45.4 / 55.8 / 36.4 / 10.3 | 50/50 | PASS |
| 4 | 50 / 50 | 146.16 | 146.16 | 0.00% | 44.4 / 52.3 / 36.5 / 9.6 | 50/50 | PASS |

The per-phase medians are identical (bar: ±10%). The final state hash differs by design (the boss's state now lives in the pattern), which is why "same per seed" compares the outcomes and times instead.

## Row 3: new vocabulary beyond the frozen §8 list
**0 verbs, 0 pieces.** The pieces are exactly §8's Lockdown row (`piece/sweep-beam` reused, `piece/stripe-field`, `piece/terminal-sync`, `piece/feature-deck`, `piece/revive-path-doors`, `piece/occupied-sector-spawns`); no piece ID names a boss. Fields added (not vocabulary): `boss.interruptGapFrames`; telegraph `strike.delayFrames`; `piece/sweep-beam` `interruptGap`; `piece/terminal-sync` outcome `closed` (beside §8's `armed`/`synced`/`failed`). Director pieces are a second plug-in interface (`IDirectorPiece`) in the same `piece/` ID namespace; an attack piece used in the director (or the reverse) fails validation with a hint.

## Row 4: screenshots (4P, arena-fit camera, 1280×800, legacy | pattern side by side)
Sheets `docs/tech/img/2026-12-lockdown-port-p1.png` … `-p4.png`, 15 pairs each, 1 s apart from 3 s, `--demo --demo-players 4 --wave wave/lockdown-ai --arena arena/lockdown-core` (phases 2–4 through `--console-at "0.5:boss phase n"`). Same shapes, sizes and poses in every pair: the iris (sealed, lamps; open and pulsing), the single lit terminal (P1), the horizontal line (P2), the full cross (P3), the sweep sector with its start beam and the turning beam, the purge ring's charge at r 2 and the travelling band, the live-floor stripes and their conduits, Sentry pods with impact rings, the sync row (`SYNC 2/4`, `needs 4 → 3`), CORE EXPOSED (Meltdown). Mean per-pixel difference per pair 0.0–2.4 of 255 (frames are taken on the wall clock, so a few land a tick apart).

## Row 5: telegraph rules
Wind-ups: purge 36 f, sweep 40 f, pod marker / impact 45 f, live-floor warning 60 f; director warnings: door drop 60 f, seal / line rise 90 f, revive hold 60 f. All ≥ 24 f and checked by the validator (§9, now also on director pieces' `WarningTicks`). Shapes: `circle`, `arc`, `line`, all in the `vfx-language.md` §2 table. **PASS**

## Row 6: co-op rules on the pattern
`LockdownAiTests` (every test, including the bot clear at 1P/2P) and `ReviveDoorTests` (2P and 4P line, the revive ending, no charges / same side, P3 opposite quadrants) run as theories over both arms with unchanged assertions: 45/45 pass. `LockdownPortTests` adds legacy-vs-pattern identity at 1–4P (god) and 1P/4P (human-normal). **PASS**

## Row 7: rule 9
See "After the port" below (the add-on fixture's data-only boss).

## Reproduce
```
pwsh game/tools/boss-port.ps1 -Wave wave/lockdown-ai -Pack lockdown-pattern -Seeds 50 -Jobs 16
python game/tools/boss-port-report.py game/build/lockdown-ai-port 50 wave/lockdown-ai 4
pwsh game/tools/boss-port-shots.ps1; python game/tools/boss-port-sheet.py game/build/lockdown-ai-shots 4 docs/tech/img/2026-12-lockdown-port
```
(Legacy no longer exists after this issue; the frozen baseline is the reference from here on.)
