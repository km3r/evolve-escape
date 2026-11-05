# BUG-0002: Overlapping clouds/pools from one weapon copy each tick the same enemy

Severity: S2 major (balance: Spore Pod ≈2× its spec eDPS in packs)
Status: Open
Found: 2026-11-04 (balance pass, `docs/balance/2026-11-04-m1-playtest.md`) · Build/version: main @ f944f65, content B827B8E5FBD2AD43 · Frequency: always when 2+ zones from one copy overlap

## Setup
Players: 1 · Devices: any · Characters: any · Build/items: Spore Pod (or Acid Sprayer pools) · Wave/arena: any · Seed/replay: any

## Repro steps
1. `give weapon spore-pod`, then `spawn guard 1` and stand still so clouds land on the same spot.
2. With F3 overlay, watch the damage per 30 f on the Guard while 2–3 clouds overlap.

## Expected
Spec `docs/design/content/weapons/spore-pod.md` (Overlap row): an enemy is ticked by **at most one cloud per weapon copy** (one tick timer per enemy per copy). Two copies or two players tick separately.

## Actual
Each overlapping cloud ticks separately. `World.ZoneTickDue` keys the timer on `(zone id, target)`, so N overlapping clouds from one copy deal N ticks. Balance model: Spore Pod 1.10× SMG single-target instead of 0.51×.

## Notes
- Suspected code: `game/sim/Evolve.Core/Simulation/World.cs` `ZoneTickDue` (key should be owner + weapon copy + target for player zones; check the Acid Sprayer pool spec for the same rule).
- Needs a sim test (one copy, 3 overlapping clouds → 1 tick per interval). Golden hash will change.
