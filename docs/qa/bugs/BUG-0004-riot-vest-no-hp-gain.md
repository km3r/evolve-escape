# BUG-0004: Buying Riot Vest raises max HP but not current HP

Severity: S3 minor
Status: Fixed 2026-11-06 for items: `GiveItem` raises current HP by the max-HP gain; `QaPlanFixTests.Bug0004_…`. Stat cards stay as they are until G04 is decided.
Found: 2026-11-06 (M2 QA plan, code read) · Build/version: main @ 441bec8 · Frequency: always

## Setup
Players: 1 · Devices: any · Characters: Baseline · Build/items: Riot Vest · Wave/arena: `run/test-3` · Seed/replay: any

## Repro steps
1. Take damage in wave 1 so HP is below max (e.g. 30/40), then `wave win`.
2. In the break, buy Riot Vest (or `give item riot-vest`).
3. Read HP in the corner panel / F3.

## Expected
`docs/design/content/items/riot-vest.md` (Approved), Rules: "Buying it raises current HP by the same 8 (a purchase is not a max-HP regrowth after a drop)". So 30/40 → 38/48.

## Actual
30/48: `World.GiveItem` adds the modifiers only; nothing raises current HP. Stat-card "+max HP" behaves the same (its rule is unspecified, plan gap G04).

## Notes
- Suspected code: `game/sim/Evolve.Core/Simulation/World.cs` `GiveItem` (and the stat-pick apply path if G04 is accepted for cards too).
- Needs a sim test (TP-M2-35). Golden hash may change if the golden scenario buys it.
