# BUG-0010: A controller disconnect mid-run shows only a dev-text line, not the pause overlay

Severity: S3 minor (the game pauses correctly; the player gets no clear cue and has no take-over or continue options)
Status: Closed 2027-01-01: fixed 2026-11-13. Screenshots at 1P and 4P with `--drop-slot <n> <seconds>`: a card names the player, says how to take over, and at 2P+ offers to continue without them; not tried by pulling a real pad
Found: 2026-11-13 (M3 playtest, F08: "need controller disconnect popup") · Build/version: M3 export, main @ 9da63ad (unchanged at f01fce2) · Frequency: always

## Setup
Players: 1–4 · Devices: any pad (or a pad + KBM) · Characters: any · Build/items: any · Wave/arena: any wave, break, vote or results · Seed/replay: any

## Repro steps
1. Start a run with a pad.
2. Mid-wave, unplug the pad.
3. Look at the screen.

## Expected (ui-ux §6.11, Q-053, Q-064)
- A pause overlay: "▲ P2's controller disconnected · reconnect it, or press A on any free controller to take over ▲ P2".
- All timers freeze (wave, vote board, last call, results countdown).
- On reconnect: a 3-s resume countdown in waves; the vote gets +3 s (§12.4).
- Option "continue without Pn" (Q-064): their character stays out for the run, scaling keeps the run count, wallet frozen.
- The break, vote and results states show the same pause (§12.4, §15.4).

## Actual
- The sim pauses (`SlotRouter.Paused`) and the UI timers freeze.
- The only cue is a dev-text HUD line from `Main.UpdateHud`: "PAUSED: a controller disconnected. Reconnect it to continue."
- No overlay, no player shape or color, no take-over by a free controller, no resume countdown, no "continue without Pn".

## Notes
- Test once built, pairwise across: players 1/2/4; unplug mid-wave, mid-shop, during a vote, during a boss phase change, at results; take over with a free pad vs reconnect the same pad vs continue without; two pads unplugged at once; KBM + pad (KBM can't disconnect). Existing manual rows R8, R13, R15, R17 in `regression.md` cover parts of this.
- Solo: "continue without P1" must not be offered (it would end the run). TBD: ui-ux-designer to confirm.
