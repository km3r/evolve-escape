# BUG-0009: Character select ignores the mouse (no click to join, no hover, no click to confirm)

Severity: S3 minor (a keyboard or pad still works; a mouse-only player is stuck at select)
Status: Closed 2027-01-01: fixed 2026-11-13. The self-test joins, hovers and readies by mouse; not tried by hand with a real mouse
Found: 2026-11-13 (while fixing BUG-0007; debrief F25) · Build/version: main @ f01fce2 · Frequency: always

## Setup
Players: 1–4 · Devices: keyboard and mouse (mouse only) · Characters: any · Build/items: n/a · Wave/arena: n/a (select) · Seed/replay: n/a

## Repro steps
1. Launch the game and use only the mouse: click PLAY in the main menu (this works).
2. In select, left-click the "Press A to join" column.
3. With the keyboard joined, hover over roster tiles, click a tile, then right-click.

## Expected (ui-ux §6.6)
| Action | KBM |
|---|---|
| Join (free device) | Enter / **left click** |
| Move | arrows / WASD / **mouse hover** moves the bracket |
| Confirm | Enter / **click a tile** |
| Alt (Controls modal) | L / **right-click** |
| Page | Q / E, **wheel** |
- The mouse is confined to the roster band and its own column; clicks elsewhere do nothing.
- The empty-slot prompt reads "keyboard: Enter or click".

## Actual
- No mouse input at all: `MenuButtons.Read` (`game/client/src/Ui/MenuInput.cs`) reads keys only, and `SelectScreen` has no mouse handling.
- The main menu does take clicks (`MainMenu.Mouse`), so the mouse stops working between the two screens.
- The empty-slot prompt says "keyboard: Enter" (`SelectScreen.Column`).

## Notes
- Fix scope: join on left click (as the keyboard device), hover moves the bracket, click a tile to confirm, right-click opens Alt, wheel pages modals, all limited to the §6.6 area; update the prompt text.
- Test once built: KBM alone; KBM + 3 pads (clicks never act for a pad slot); a click on another player's column does nothing; a click during the countdown (join cancels it, §6.9); mouse hover while the debug console is open (suppressed, R19).
- Related: ui-ux §6.11 also confines the KBM cursor to the player's panel in the break. Check the break separately.
