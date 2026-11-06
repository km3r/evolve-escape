# BUG-0005: Console `help` doesn't list `give mutation`

Severity: S4 cosmetic (debug tooling; matters for the M2 playtest)
Status: Fixed 2026-11-06: `help` and the `give` usage list `give mutation`; `QaPlanFixTests.Bug0005_…`.
Found: 2026-11-06 (M2 QA plan) · Build/version: main @ 441bec8 · Frequency: always

## Setup
Players: 1 · Devices: keyboard · Characters: any · Build/items: — · Wave/arena: any · Seed/replay: —

## Repro steps
1. Open the console (`` ` ``), type `help`.
2. Type `give foo`.

## Expected
`give mutation <id> [player]` is listed in `help` and in the `give` usage line (it works: `DebugConsole.Give`).

## Actual
Neither `DebugConsole.Usage` nor the `give` failure message mentions it.

## Notes
- Also worth a line in `help`: the number after `give weapon <id>` is the **player**, not the loadout slot (README's "`give weapon flare-pistol 2` (adds to a free slot)" reads like a slot), and `give mutation` replaces a filled implant slot silently (no confirm).
