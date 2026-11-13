# BUG-0008: Select launch countdown is cut off to "Starting on NORMAL…"

Severity: S4 cosmetic (the countdown still runs; the B-cancel and A-now hints are lost)
Status: Fixed 2026-11-13 in f01fce2 (checked with screenshots at 1P and 4P)
Found: 2026-11-13 (M3 playtest, F02: "Text on top bar of char select screen goes '...'") · Build/version: M3 export, main @ 9da63ad · Frequency: always while launching

## Setup
Players: 1 and 4 · Devices: any · Characters: any · Build/items: n/a · Wave/arena: n/a (select) · Seed/replay: n/a

## Repro steps
1. Open character select and join 1 player (then repeat with 4).
2. Ready every joined player so the launch countdown starts.
3. Look at the top strip.

## Expected
The full line (ui-ux §6.7 Launching): "Starting on NORMAL in 2 · A now · B cancels" at 1P, "Starting on NORMAL in 3 · B cancels" at 2P+.

## Actual
| Players | Shown |
|---|---|
| 1 | "Starting on NORMAL in 2 · A now ·…" |
| 4 | "Starting on NORMAL…" |

## Cause and fix
- `SelectScreen.TopStrip` capped the middle text at a fixed right edge (x = 1000) while the run bar ("NORMAL · Run setup") kept its place on the right.
- Fix: while launching, the run bar is hidden and the countdown uses its room. The countdown names the difficulty itself (Q-090), so nothing is lost.

## Notes
- The ready list's not-ready mark is also "…" by spec (ui-ux §6.2). If that's what the player meant, it's a ui-ux-designer question, not this bug.
- Check at 150% text scale (ui-ux §6.10) when that setting exists.
