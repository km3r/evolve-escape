# BUG-0013: A line is drawn through the prices on shop cards

Severity: S4 cosmetic (it can read as "discounted" or "not for sale")
Status: Fixed 2026-12-22 on `n1` (the divider is gone). The second line, drawn on purpose through prices you can't afford, goes with the N2 cards (`mockups.md` S.4)
Found: 2026-12-22 · Build/version: `n1` fbf6c0b, Windows export · Frequency: always (4/4 cards in one capture)

## Setup
Players: 1 · Resolution: 1280×800, 100% text · Screen: break, SHOP tab, after W3 or later with 4 weapons held

## Repro steps
1. Run a 1P break with a full loadout (for example `--demo --demo-players 1 --run run/biome-1 --console "run goto 4" --console "wave win" --ui-keys "1:RB"`, plus `give weapon` lines).
2. Look at the price on any card.

## Expected
The divider sits between the price and the bottom row ("FULL", "combines to T2", "permanent").

## Actual
The divider crosses the lower part of the price digits.

## Notes
`BreakScreen.cs` card layout. The N2 redesign replaces these cards, so fix it there unless N2 is far off. Not checked at 2–4P or other text sizes.
