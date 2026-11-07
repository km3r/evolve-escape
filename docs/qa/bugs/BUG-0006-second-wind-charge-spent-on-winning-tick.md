# BUG-0006: The solo second wind spends its charge even when the objective is met on the same tick

Severity: S3 minor (rare timing; costs a solo player their only safety net)
Status: Fixed 2026-11-06: the charge is spent when the player comes back, so a wave won during (or on the tick of) the fall keeps it; `SecondWindTests`.
Found: 2026-11-06 (M3 QA plan, code read) · Build/version: main @ 1107419 · Frequency: always, when the timing lines up (solo)

## Setup
Players: 1 · Devices: any · Characters: any · Build/items: any · Wave/arena: any `run/biome-1` wave, e.g. W2 Purge · Seed/replay: any

## Repro steps
1. `--run run/biome-1`, solo, revive charge 1 (HUD ⚕ pip solid).
2. In W2 Purge, get to quota − 1 with low HP.
3. On one tick, take a lethal hit and make the last kill (easiest in a test: `DamagePlayer(0, 10000f)` plus `KillEnemy` before one `Step`).

## Expected
Same-tick order (`core-loop.md` G19): the objective goes first, so the wave succeeds. `interactions.md` §11.10 and `ui-ux.md` §14 (confirmed in the digest): **no charge is spent**, and the player returns at step 3.

## Actual
The wave succeeds, but the charge is gone. `World.DamagePlayer` → `OnPlayerOut` (`game/sim/Evolve.Core/Simulation/World.Revive.cs`) spends the charge at damage time, before the end-of-tick objective check. Wave end then calls `ClearSecondWinds`, and the charge stays spent.

## Notes
- Fix: mark the player as "pending second wind" at damage time, and spend the charge in the end-of-tick wipe step only if the objective isn't met. The golden hash may change (`_reviveCharges` is hashed).
- `SecondWindTests.WaveEnd_DuringASecondWind_…` covers a later wave end (charge spent, correct). This bug is only about the same tick.
- Test plan: `test-plans/m3-run-structure.md` G01, TP-M3-87, A2.
