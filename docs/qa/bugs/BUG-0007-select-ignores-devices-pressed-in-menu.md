# BUG-0007: Character select ignores any device that pressed A / Enter in the main menu

Severity: S1 blocker (no one can join or move in select, so no run can start)
Status: Fixed 2026-11-13 in f01fce2, verified (real key messages join the keyboard as P1 and move the cursor; self-test PASS; 609 sim tests pass)
Found: 2026-11-13 (M3 playtest, F00) · Build/version: M3 export, main @ 9da63ad, content 83253A9FBDF8CBC8 · Frequency: always (any device that confirmed in the menu)

## Setup
Players: 1 (any count is affected) · Devices: keyboard (pads too) · Characters: any · Build/items: n/a · Wave/arena: n/a (front end) · Seed/replay: n/a

## Repro steps
1. Launch the game. Press Enter on the title.
2. Press Enter on PLAY (or PLAYTEST › any scenario, e.g. `playtest/full-run`).
3. In character select, press Enter to join, then arrows / WASD.

## Expected
Enter joins the keyboard as ▲ P1 and the arrows move its roster cursor (ui-ux §6.6).

## Actual
Select ignores the keyboard: no join, no cursor. Menu navigation worked right before. The user's 10:17 log ends right after `playtest scenario: playtest/full-run`.

## Cause
| Where | What |
|---|---|
| `game/client/src/Main.cs` `UpdateMenu` | Called `GodotInput.Poll()` with `ManualJoin` false, so Poll joined into `SlotRouter` every device that pressed A / Enter in the menu. |
| `game/client/src/Ui/SelectScreen.cs` `Join` | Returned early when `router.SlotOf(device) >= 0`, so `SelectState` never joined that device. |
| `SelectScreen.Update` | Skipped the device as a free device ("already in the router") and found no joined slot for it, so it was stuck. |

Why automation missed it: the self-test and `--menu-keys` inject menu edges and never press physical keys, so `Poll()` never saw a press in the menu.

## Fix (f01fce2)
- `Main.UpdateMenu` sets `ManualJoin = true` before `Poll()` (hotplug only in the menu).
- The `SelectScreen` constructor calls `router.EndRun()` when the router is `Joining` with slots taken (clears stale joins).
- The self-test joins `Pad(90)` into the router before it builds select, then joins `Pad(90..93)` through select.

## Verification
- Reproduced before the fix and passed after it by posting real `WM_KEYDOWN` messages to the game window.
- `--selftest` PASS; `dotnet test` 609 pass.

## Notes
- Regression row added to `docs/qa/regression.md` (BUG-0007).
- Still manual: the self-test seeds a stale router join but doesn't go through `GodotInput.Poll()`. A smoke script that sends real key messages (title → PLAY → select join) would cover the whole path. Ask `tech-architect`.
- Re-check these paths by hand: pad only; keyboard + pad (both pressed in the menu); PLAYTEST › scenario; Results › "Same team again" (the slots must stay joined; `BackToSelect` re-joins after `EndRun`, so it should be unaffected).
- Spec gap: ui-ux §6.1 lets other devices press A in the main menu to join early ("▲ P2 joined" chips). With this fix the menu joins no one. That's fine while early join isn't built, but whoever builds it must join through `SelectState`, not the router alone.
