# BUG-0003: The 2P+ break nudge force-readies the last player when it runs out

Severity: S3 minor (contradicts decided Q-051; no effect at 1P)
Status: Fixed 2026-11-06 (user: fix the build; Q-051 stands). The countdown stops at 0 and the panel says everyone is waiting; `RunLoopTests.Nudge_CountsDown_ButNeverForcesTheLastPlayer`.
Found: 2026-11-06 (M2 QA plan, code read) · Build/version: main @ 441bec8 · Frequency: always (2P+)

## Setup
Players: 2+ · Devices: any · Characters: any · Build/items: any · Wave/arena: `run/test-3` · Seed/replay: any

## Repro steps
1. `--run run/test-3` with 2 joined players; finish wave 1 (`wave win`).
2. P1 readies; P2 keeps shopping and doesn't ready.
3. Wait `breakNudgeSeconds` (20 s).

## Expected
Q-051 (decided 2026-11-03) and `core-loop.md` "The break": the countdown **nudges** the last player "but never forces". Only the optional hard cap (off by default) ends a break.

## Actual
At 0 every active player is set ready and the next wave starts (`game/sim/Evolve.Core/Simulation/World.Run.cs` `TickBreak`: "at 0 they're readied"). The test `RunLoopTests.Nudge_ReadiesTheLastPlayer` asserts this behavior.

## Notes
- Fix if Q-051 stands: keep the countdown as a display value, drop the forced ready, and change the test to "still in the break after the countdown". Golden hash may change (the nudge counter is hashed).
- Test plan: TP-M2-06, R6, R9, R15.
