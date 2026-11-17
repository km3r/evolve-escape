# Test plan: In-run pause menu

Status: Proposed · Owner: qa-lead · Last updated: 2026-11-16 · Verdict: Not run

Spec: `docs/design/ui/pause-menu.md` (Approved by the user 2026-11-16; Q-130 to Q-133 decided as recommended) · Issues: `docs/plan/issues/pause-menu.md` (1–8) · Related: `ui-ux.md` §18.2, §18.6, §19.3, §19.5; `content/meta/meta-unlocks.md` §1.4; `interactions.md` §11.9 (wave clock), §11.10 (second wind).

**Scope:** opening and shared focus, the sim / UI / presentation freeze, READY, BUILDS, WAVE, HELP, SETTINGS, abandon and restart (profile, replay, results), window close, auto-pause, disconnect × pause. **Out of scope:** CONTROLS and CONTROLLERS pages, the Steamworks `GameOverlayActivated` hook, music ducking (no music yet).
**Verify codes:** U = xUnit · H = headless runner · S = engine self-test · P = `--screenshot` · M = manual (exported build).
**Exit (Ready):** U/H/S/P green; golden + 50-seed hashes unchanged; replay with 5 pauses = same replay unpaused; no open S1/S2; G01 and G10 decided; charters C1–C3 run with findings filed (Issue 8).

## Spec gaps found
Each is also a dated qa-lead note under `## Review notes` in the spec.
| ID | Gap | Proposal | Decision? | Cases |
|---|---|---|---|---|
| G01 | **The "top up to 3 s" rule can't be done by the client.** The break nudge and the vote grace (last call) are **sim** ticks (`World.Run.cs` `_nudgeLeft`, `_voteGraceLeft`, both in `StateHash`), not client UI timers as §4 says. Raising them means a sim command, which then goes into the replay, against "pause is never in the replay" and the paused = unpaused hash check | (a) **Drop the top-up for sim timers** (they already freeze; the frozen number is on screen under the dim). Or (b) a recorded `TopUpGrace` command, accepting that pause can show up in replays. Recommend (a). Same question for §19.5's +3 s after a disconnect | **yes** (ui-ux + tech-architect) | 09, E13, E14 |
| G02 | **Which clocks run while paused** isn't stated. `uiDelta = 0` freezes "UI timers", but READY, the 2 s countdown, hold rings, the press-twice window and focus repeat must keep real time, or abandon can never complete | Two clocks: game UI (frozen while paused) and menu UI (always real time). Name them in §4 | no | 08, 24, 25 |
| G03 | **When READY applies** at phase edges: pause opened on the wave-end tick (banner), during the wave intro, or a boss breather | READY if and only if the sim phase at resume is a wave (incl. intro, breathers); the wave-end banner already belongs to the break → no READY | no | E01 |
| G04 | **Window close after the run has ended** (results in transit, not yet saved) would record "abandoned" and cost the lost-run floor | If `Outcome != Running`, record the real outcome; abandon only applies while `Running` | no | E02, E28 |
| G05 | **A long frame after a load** (run start, arena switch, shader compile, the first frame after RESTART) would set off a false "resumed from sleep" pause | Arm the long-frame check only after N steady frames in a run phase; each load disarms it. N in data | no | E22 |
| G06 | **Focus loss or a long frame during a 2P+ countdown or a hold**: not covered (only disconnect cancels) | Cancel the countdown and any hold, as a disconnect does | no | E23, M13 |
| G07 | **Closing input leaks.** The B / A / Start that closes pause could also reach a break panel or the wave on the same frame (B closes a detail modal; A buys the focused card). A press-twice first tap could survive a close and reopen | Consume the closing press; the next action needs a new press-down. Reset the press-twice memory when the card closes | no | E18, E19 |
| G08 | **Held-input filter vs replay.** "RT held at resume is ignored" must be applied **before** the replay recorder, or the replay records fire = true while the sim saw false | Filter before recording. The hash test (case 20) holds only when no input is held across a resume | no | 10, 20 |
| G09 | **Scenario restart: new seed or same?** §2 says "new seed"; §7 says "restart re-runs the same scenario" | Scenarios keep their fixed seed (they reproduce a setup); normal runs get a new seed | no | 34 |
| G10 | **Restart farming.** If an abandoned run with 0 waves cleared still earns base research (the §6 example shows "base 4"), a restart loop at the starting picks pays every ~15 s, more per minute than a clear (M4 G03 rate) | 0 waves cleared → 0 research (and decide whether it writes a history entry). Check `ProfileRules` and the economy guard | **yes** (meta-unlocks owner) | E25, C3 |
| G11 | **Missing interaction rows.** `interactions.md` mentions pause only in §11.9 (the wave clock). Missing: pause × second-wind down timers, × revive channel, × held-input filter, × disconnect +3 s, × hit-stop / shake (presentation) | Add a "Pause (menu / disconnect / auto)" row group (systems-designer) | no | 05, E11, E12 |

## Functional cases
| ID | Iss. | Preconditions | Steps | Expected | Verify |
|---|---|---|---|---|---|
| TP-pause-01 | 2 | 2P pads, mid-wave | P2 presses Start | Card over 60% dim; "PAUSED" + "by ▲ P2", frame in P2's colour; run line (biome · W · difficulty · run time from ticks); RESUME focused | S, P |
| TP-pause-02 | 2 | 1P KBM, mid-wave | Esc | Same card, "by ▲ P1"; KBM glyphs in the hint bar | S |
| TP-pause-03 | 2 | Run in each phase | Start in wave intro, wave, boss breather, break, detail modal, vote board, last call, starting picks | Pause opens in each | S, M |
| TP-pause-04 | 2 | — | Start / Esc on title, main menu, select, results, under the disconnect overlay; Esc with the debug console open | Nothing opens (pad Start with the console open does open it) | S |
| TP-pause-05 | 2 | Mid-wave with a revive channel, burn DoT, quick-clear bonus running, boss timer | Pause 300 frames | World tick, wave clock, limits, bonus, channel, DoTs, cooldowns, boss timers, run time unchanged | S |
| TP-pause-06 | 2 | Mid-wave, shake + hit-stop + particles active | Pause; screenshots 1 s apart | Identical frames (presentation delta 0); damage numbers, gait, recoil hold | S, P |
| TP-pause-07 | 2 | Mid-wave | Fake a disconnect; screenshots 1 s apart | Identical frames (the §19.5 overlay path is fixed too) | S, P |
| TP-pause-08 | 2 | Paused in a wave | Resume via RESUME, B, Start | Card closes; "READY" 1 s, dim 60% → 0; 0 ticks during READY; first resumed frame runs ≤ 1 tick (accumulator 0) | S |
| TP-pause-09 | 2 | Paused in break with a detail modal, vote board open, panel focus set | Resume | No READY; modal, vote board, each panel's focus as before; timers per G01 | S, M |
| TP-pause-10 | 2 | RT/LMB and LT/Space held through pause and resume | Keep holding past READY, then release and press | No shot or dash until released and pressed again | S |
| TP-pause-11 | 2 | Hold in progress: break hold-to-confirm, Sell, hold-to-leave | Pause mid-hold, resume holding | Hold cancelled; ring reset; needs release + new press | S |
| TP-pause-12 | 2 | Vibration running (hit) | Pause | Rumble stops at once; not replayed on resume | M |
| TP-pause-13 | 2 | SFX playing | Pause; move focus; resume | SFX fade out over 50 ms (no click); UI focus sounds audible; SFX resume | M |
| TP-pause-14 | 2 | KBM in a wave | Pause; move mouse; resume | Reticle hidden, OS cursor shown; on resume reticle at the cursor | M |
| TP-pause-15 | 2 | 3P pads | P2 opens, P3 moves focus, P1 confirms | All drive; the 18 px shape follows the last mover; title keeps "by ▲ P2" | S, M |
| TP-pause-16 | 2 | 2P with P2 out; 1P in second-wind down | Out / down player presses Start | Opens; they can drive | S |
| TP-pause-17 | 2 | A pad in no slot | Press Start, A, d-pad while paused | Nothing | M |
| TP-pause-18 | 2 | Root open | Move past the ends; X, Y, LB/RB, View, triggers | No wrap; help line per item; other buttons do nothing | S |
| TP-pause-19 | 2 | Mid-wave | Mash A 10× while opening | Lands on RESUME → resumes; never opens a confirm card | S |
| TP-pause-20 | 2 | Scripted 2P run | Record with 5 pauses (no input held across); verify; compare with the unpaused run | Replays identical; hashes equal | S, H |
| TP-pause-21 | 2 | — | Screenshot root 1P / 4P × 100% / 130% text; READY | Fits the card and the 3% inset; ≥ 22 px; run line drops difficulty first | P |
| TP-pause-22 | 3 | Run at W3 | ABANDON (plain A) | Confirm card, focus CANCEL; line A research = `ProfileRules.Research` with `Abandoned = true`; breakdown; Lost / Kept lines | S, P |
| TP-pause-23 | 3 | Confirm card | A on CANCEL; reopen; B | Both return to the root, focus on ABANDON | S |
| TP-pause-24 | 3 | 1P confirm card | Hold A 0.5 s; separately: tap twice within 0.3–1.5 s; tap once and wait 2 s | Hold and double tap act at once; single tap resets after 1.5 s (status line text per §6) | S |
| TP-pause-25 | 3 | 2P+ | P1 holds ABANDON; P2 presses B in the countdown; repeat with Start, d-pad, A from others | Countdown "▲ P1: abandoning in 2 · Ⓑ cancels"; any joined B cancels → still paused; all else locked | S, M |
| TP-pause-26 | 3 | 2P countdown | Let it finish | Results "RUN ABANDONED · W3 of Containment", run time, research line, RETRY · CHARACTER SELECT · MAIN MENU | S, P |
| TP-pause-27 | 3 | Temp profile | Abandon at W3 | History "abandoned"; `RunsEnded + 1`; `RunsCleared` same; research = raw, no bonus, no floor; discoveries kept; outcome challenges don't complete | U, S |
| TP-pause-28 | 3 | Abandoned run | Load the saved replay; verify | Header `ended: abandoned` at last tick; verifier replays to it, hash matches | H |
| TP-pause-29 | 3 | Scenario run; debug-tainted run | Open the abandon card; abandon | Line A "Scenario run · no research data", rows empty but in place; earns 0 | S, P |
| TP-pause-30 | 3 | Mid-wave | Alt+F4 / window close / Steam Exit; relaunch | No confirm; history shows the run abandoned; replay saved and verifies | S, M |
| TP-pause-31 | 4 | 2P at W2 | RESTART, hold | One abandoned entry; new run, new seed; same slots, devices, characters, difficulty; load → starting picks → W1; no results | S |
| TP-pause-32 | 4 | 3P | RESTART hold; P3 B cancels; then let it finish | Same countdown rules as 25 | S |
| TP-pause-33 | 4 | 3P, P2 "continued without" | Focus RESTART; A | Off text, focusable, help line "▲ P2 left the run: use ABANDON instead"; A does nothing | S, P |
| TP-pause-34 | 4 | Scenario run | Restart | Same scenario (seed per G09) | S |
| TP-pause-35 | 5 | Paused | HELP; page; B; reopen; Start | Main-menu Help unchanged; B → root focus HELP; Start resumes from inside HELP | S, P |
| TP-pause-36 | 5 | Paused | SETTINGS: volume, text size, shake; leave; resume; relaunch | Volume tick heard while paused; HUD shows the new size and shake on resume; saved on leaving; kept after relaunch | S, M |
| TP-pause-37 | 5 | Main menu | Screenshot Help and Settings before and after the refactor | Pixel-identical | P |
| TP-pause-38 | 5 | Settings › SCREEN & HUD | Look for *Pause when the game loses focus* | Present, default on, one data definition (`ui.pauseOnFocusLoss`) | S |
| TP-pause-39 | 5 | Paused | Change display mode | Applies live; world re-renders at the new size, still frozen | M |
| TP-pause-40 | 6 | 1P / 2P / 3P / 4P mid-wave, a fused weapon, a 2★ strain | BUILDS; each pages with LB/RB (Q/E); one presses B | Centred / halves / quadrants; each pages only their own; B from anyone → root focus BUILDS | S, P |
| TP-pause-41 | 6 | 4P: P2 left, P3 disconnected→continued, P4 out | BUILDS | P2/P3 greyed with "LEFT" + shape; P4 normal | P |
| TP-pause-42 | 6 | BUILDS open | A, X, Y, sell / swap inputs | Nothing bought, sold or swapped | S |
| TP-pause-43 | 6 | Wave vs break vs picks | Open root; open WAVE in a wave | WAVE in waves only, items close up elsewhere; full objective text and limits | S, P |
| TP-pause-44 | 7 | Wave, setting on | Fake focus-out; refocus | Pause "window lost focus", Txt2 frame, no shape; refocus doesn't resume | S |
| TP-pause-45 | 7 | Setting off | Focus-out | Game keeps running | S |
| TP-pause-46 | 7 | PC with Steam | Shift+Tab mid-wave | Pause, reason "Steam overlay" (today via focus loss) | M |
| TP-pause-47 | 7 | Wave, setting off | Fake a 2 s frame | 0 extra ticks; pause "resumed from sleep" | S |
| TP-pause-48 | 7 | Steam Deck | Suspend mid-wave 30 s; wake | Paused; no damage taken; ticks unchanged | M |
| TP-pause-49 | 7 | Main menu, select, results | Focus-out; 2 s frame | Nothing pauses | S |

## Edge cases
| ID | Iss. | Case | Expected |
|---|---|---|---|
| E01 | 2 | Start on the wave-end tick | Sim finished the tick; menu over the banner; resume per G03 (no READY) |
| E02 | 2, 3 | Start on the run-ending tick (wipe, boss kill) | Start does nothing once results are in transit; window close records the real outcome (G04) |
| E03 | 2 | Start during READY | Menu reopens; 0 ticks ran |
| E04 | 2 | Start pressed 10× in 1 s | Consistent state; ticks only after a completed READY |
| E05 | 2 | Two Start presses on the same frame | One menu; opener = first device in fixed order; the second press doesn't close it |
| E06 | 2 | Pad unplugged while paused; then reconnect; then "continue without" instead | Overlay over the menu; back → menu still open, no 3 s count; continue without → slot left, RESTART unavailable |
| E07 | 2 | Pad unplugged during READY | Paused again: overlay, then the menu |
| E08 | 3 | Pad unplugged during the abandon countdown | Countdown cancelled; overlay on top |
| E09 | 2 | The opener goes "left" | "by ▲ P2" greyed; others still drive |
| E10 | 2 | Start under the disconnect overlay | Nothing |
| E11 | 2 | Solo second-wind down, paused 10 s | Down and i-frame ticks frozen; stand-up time unchanged after resume |
| E12 | 2 | 2P revive channel at 60%, pause, resume | Channel resumes at 60%; reviver must still stand on the marker |
| E13 | 2 | Last call at 0.5 s, pause, resume | Per G01: (a) resumes at 0.5 s with the timer visible; (b) 3.0 s |
| E14 | 2 | Votes cast, then pause on the vote board | Votes kept; board unchanged on resume |
| E15 | 2 | Break nudge mid-count, pause 60 s | Nudge frozen; never forces |
| E16 | 2 | Break hold-to-confirm (implant replace) at 90%, pause | Cancelled; A still held at resume doesn't complete it |
| E17 | 3 | P1 holds ABANDON; P2 moves focus | Hold cancelled (any focus move) |
| E18 | 3 | Tap ABANDON once, Start (resume), reopen, tap once | Not a double tap; nothing happens (G07) |
| E19 | 2 | B to resume over a break detail modal; A on RESUME over a focused shop card | Modal stays; nothing bought (G07) |
| E20 | 2 | Pause right after a 0.24 s hitch | No catch-up burst on resume |
| E21 | 7 | 0.3 s frame (between the 0.25 clamp and the 0.5 s threshold) | Clamped, ~15 ticks, no pause (as specced; record it) |
| E22 | 7 | Load, arena switch, first frame after RESTART takes 0.8 s | No false "resumed from sleep" (G05) |
| E23 | 3, 7 | Focus-out or a 2 s frame during the countdown, a hold, or READY | Countdown and hold cancelled (G06); during READY → paused |
| E24 | 2 | Debug console opened while paused | Keys go to the console; pads still drive the menu |
| E25 | 3, 4 | Abandon and restart at the starting picks, in the break, in a boss breather | Valid result each time; 0-wave research per G10 |
| E26 | 4 | Restart, then abandon the new run at once | Two abandoned entries; both replays verify |
| E27 | 3 | Window close during the countdown, on results, in the main menu | Abandon only while `Running`; results / menu record nothing new |
| E28 | 3 | Window close after the last boss dies, before results save | Real outcome (cleared), not abandoned (G04) |
| E29 | 2 | Pause at the peak of shake / hit-stop | Frozen exactly; not replayed on resume |
| E30 | 2, 3 | 4P, 130% text, longest biome name, confirm card | Everything fits; run line ≤ 40 characters |
| E31 | 2 | Opened by KBM, driven by a pad | Hint glyphs follow the last device |
| E32 | 2 | Mouse resting while a pad drives | No focus change unless the mouse moves ≥ 8 px |
| E33 | 7 | Deck wake, BT pad reconnects 5 s late | Overlay over the pause; once back, still paused |
| E34 | 2 | Paused 30 min | No drift; resume is a normal READY (frame deltas while paused aren't long frames) |

## Co-op and input matrix (pairwise selection)
| ID | Players | Devices | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|
| M01 | 1 | Deck | suspend / wake | down (second wind) | wave | "resumed from sleep"; down ticks unchanged |
| M02 | 1 | KBM | none | alive | break, detail modal | Esc pause / resume; modal kept; no leak (E19) |
| M03 | 1 | pad | unplug while paused | alive | break | Overlay over the menu; replug → still paused |
| M04 | 2 | Xbox + PS | none | P2 out | wave | P2 opens, P1 resumes; READY; glyphs follow device |
| M05 | 2 | pad + KBM | unplug P1 pad while paused | alive | wave | Overlay first; KBM P2 drives only after it clears |
| M06 | 2 | pads | unplug in READY | alive | boss phase change | Back to paused; boss timers unchanged |
| M07 | 3 | Switch Pro + generic + Xbox | hotplug a free 4th pad | alive | vote board | Free pad does nothing |
| M08 | 3 | KBM + 2 pads | none | P3 left | break | RESTART unavailable with reason; P3 quadrant LEFT |
| M09 | 3 | pads | two pads swapped while paused | being revived | wave | Overlay take-over; channel progress kept |
| M10 | 4 | mixed pads | none | one out, one being revived | wave-end tick | Menu over the banner; resume per G03 |
| M11 | 4 | 3 pads + KBM | unplug during abandon countdown | alive | last call | Countdown cancelled; last call per G01 |
| M12 | 4 | pads | none | alive | starting picks | No READY; picks focus kept |
| M13 | 2 | KBM + pad | focus loss (alt-tab) | alive | abandon countdown | Countdown cancelled (G06) |
| M14 | 4 | Deck (P1) + 3 pads | Steam button (focus loss) | P1 out | boss wave | Auto-pause "Steam overlay"; anyone drives |

## Interaction charters
| Charter | Time box | Focus |
|---|---|---|
| C1 Couch chaos | 45 min | 4 mixed pads + KBM; pause / resume from every slot at boss phase changes, bullet peaks and revives. Look for: hits blamed on resume (Q-131 check), input leaks, wrong opener, sound clicks |
| C2 Pull the plug | 30 min | Deck + 2 BT pads; suspend / wake, pull pads in pause, READY, countdown, BUILDS; continue without, then RESTART; alt-tab during holds |
| C3 Leave the run | 30 min | Abandon and restart from every phase, Alt+F4, scenario and tainted runs; check history, research and replays; try a restart loop for research (G10) |

## Automation candidates
| ID | Type | Check | Issue | Cases |
|---|---|---|---|---|
| A1 | U | Abandoned research ≤ the same run lost, over fixture runs; 0-wave abandon per G10 | 3 | 27, E25 |
| A2 | U | `ProfileRules.Apply` for abandoned: history, counters, discoveries | 3 | 27 |
| A3 | H | Verifier accepts `ended: abandoned` and checks the hash at that tick | 3 | 28 |
| A4 | S | Pause 300 frames mid-wave: ticks, clocks, nudge, vote grace, revive channel unchanged; final hash = unpaused | 2 | 05, 20 |
| A5 | S | Presentation hash (particles, shake, hit-stop) unchanged across a menu pause and a fake disconnect | 2 | 06, 07 |
| A6 | S | Resume: 0 ticks during READY; ≤ 1 tick on the first frame; held RT → no `on-fire` until release | 2 | 08, 10 |
| A7 | S | Start ignored on title, select, results, overlay; same-frame Start from 2 slots → one menu | 2 | 04, E05 |
| A8 | S | Abandon at W2 (temp profile): history entry, replay saved and verifies; 2P countdown cancelled by P2 B | 3 | 25–28 |
| A9 | S | Close request mid-wave → abandoned recorded; after run end → real outcome | 3 | 30, E28 |
| A10 | S | Restart at W2: new seed, same slots / characters / difficulty | 4 | 31 |
| A11 | S | Fake focus-out and a 2 s frame → paused, 0 extra ticks; setting off → runs; long load frame → no pause | 7 | 44, 45, 47, E22 |
| A12 | P | Root 1P / 4P × 100 / 130%, READY, confirm cards, BUILDS 1–4P, WAVE, auto-pause reasons | 2–7 | 21, 22, 40, 43 |
| A13 | P | Main-menu Help and Settings pixel-identical before and after the refactor | 5 | 37 |
| A14 | U / V | `ui.pauseOnFocusLoss` and the long-frame threshold exist in data; pause strings within their budgets (fit probe, M4 G14) | 5, 7 | 38, E30 |

## Debug tooling needed
| Tool | For | Issue |
|---|---|---|
| Scripted keys per slot with Start / B / A / hold (extend the existing flag, e.g. `--pause-keys "<frame>:<slot>:<key>[:hold]"`) | A4–A10 | 2 |
| `--fake-disconnect <slot>@<frame>` and reconnect | A5, E06–E08 | 2 |
| `--fake-focus-out <frame>`, `--fake-hitch <frame>:<seconds>` | A11 | 7 |
| Presentation state hash in the self-test (particles, shake, hit-stop, damage numbers) | A5 | 2 |
| `--profile-dir <tmp>` so tests never touch the real profile (if not already there) | A8, A9 | 3 |
| Console `pause` print: menu flag, router flag, auto reason, READY left, accumulator, world tick, nudge and vote grace ticks | M, charters | 2 |
| F3 line "paused: menu / disconnect / auto (reason)" | C1, C2 | 2 |

## Regression additions
Add to `regression.md` when Issues 2–7 ship.
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-pause-05/20 | Pause | sim frozen; paused replay = unpaused hash | A4 |
| TP-pause-06/07 | Pause | presentation frozen (menu and disconnect) | A5 |
| TP-pause-08/10 | Pause | READY, accumulator reset, held RT ignored | A6 |
| E06/E07 | Pause × input | unplug while paused / in READY | manual |
| E19 | Pause × break | closing press doesn't reach the break | manual → S |
| TP-pause-27/28 | Abandon | profile and replay | A2, A3, A8 |
| TP-pause-30 | Abandon | window close records abandoned | A9 |
| TP-pause-47 | Auto-pause | long frame drops time | A11 |
| TP-pause-40 | BUILDS | 4P quadrants, own paging | A12 + manual |
