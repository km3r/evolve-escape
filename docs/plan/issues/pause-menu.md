# In-run pause menu: issues

Spec: `docs/design/ui/pause-menu.md` (Approved by the user 2026-11-16) · Source: 2026-11-16 M4 playtest, F10 · Created: 2026-11-16

Order = dependency order. Each issue is a thin vertical slice that ships something playable on its own. Q-130 to Q-133 were decided by the user on 2026-11-16 (all as recommended), so Issues 2–7 are settled.

**Cross-cutting rules for every issue:**
- **The sim never knows about pause.** Pause = the client doesn't call `Step`. No new sim command, no tick, no replay entry; the golden hash never changes because of pause.
- One pause path: the menu pause and the disconnect pause (`SlotRouter.Paused`) are two flags that both hold the sim, UI timers and presentation; the disconnect overlay always draws on top.
- 1–4 players, pad and KBM, for every slice (rule 5). Holds have the press-twice option.
- Screen text is ≥ 22 px at 1280×800 and fits the 130% text step (Q-117). Settings rows and help text are data (rule 9).
- Keeps the engine self-test, `dotnet test`, the replay verifier and the screenshot runs green. Every new screen gets a `--screenshot` path and a scripted-keys flag so agents can check it.

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | Pause spec approval + QA plan | HITL | — | Done (QA plan `docs/qa/test-plans/pause-menu.md`; Q-134, Q-135 open) |
| 2 | Start pauses and resumes the run | AFK | — | Done 2026-11-17 (needs a couch check with real pads) |
| 3 | Abandon run → profile → results | AFK | 2 | Done 2026-11-17 |
| 4 | Restart run | AFK | 3 | Done 2026-11-17 |
| 5 | HELP and SETTINGS from pause | AFK | 2 | Done 2026-11-17 (the focus-loss setting row moved to Issue 7) |
| 6 | BUILDS and WAVE pages | AFK | 2 | Done 2026-11-17 |
| 7 | Auto-pause: focus loss, Steam overlay, Deck suspend | AFK | 2 | Done 2026-11-17 (Steam overlay = focus loss until Steamworks; thresholds are client consts, TBD data) |
| 8 | Pause playtest check | HITL | 1–7 | Deferred 2026-11-17 (user): check in the next general playtest, no session of its own |

Issues 2's sim/timer/presentation freeze doesn't depend on the open questions, so it can start before Issue 1 closes. 3, 5, 6 and 7 can run in parallel after 2 (5 and 6 both touch the pause overlay's page switch: land one first or agree the page interface).

## Issue 1: Pause spec approval + QA plan

**Type**: HITL
**Blocked by**: None — can start immediately

### What to build
- The user reads `docs/design/ui/pause-menu.md` and answers Q-130 (who drives), Q-131 (resume countdown), Q-132 (where abandon goes), Q-133 (team abandon consent).
- `/qa-plan pause-menu` → `docs/qa/test-plans/pause-menu.md`: the 1–4P × pad/KBM matrix, disconnect × pause, auto-pause triggers, replay hash, profile results.

### How to verify
- **Manual**: the user approves the spec (or asks for changes); the spec moves to Approved.

### Acceptance criteria
- [x] Given the spec, when the user has answered Q-130–Q-133 (2026-11-16), then the spec reflects each answer and its status is Approved.
- [x] Given the QA plan, then each issue below has cases and automation candidates.

---

## Issue 2: Start pauses and resumes the run

**Type**: AFK
**Blocked by**: None

### What to build
The smallest real pause, end to end (spec §1, §2 RESUME only, §4):
- Start / Esc from any joined, connected player opens a pause card over a 60% dim in waves, the break, the vote and starting picks; not in menus, select, results, or under the disconnect overlay.
- Card: "PAUSED · by ▲ P2", the run line (biome, wave, difficulty, run time from sim ticks), RESUME focused, the hint bar. Shared focus per Q-130.
- While paused: no `Step`; `uiDelta = 0`; **`WorldView.Render` gets delta 0** (fix the disconnect pause too, it passes the real delta today); holds cancelled; vibration stopped; SFX paused with a 50 ms fade on a bus separate from UI sounds.
- Resume with B, Start/Esc or RESUME: waves get the 1 s READY (Q-131) with a fading dim; break/vote resume at once (a timer under 3 s is topped up to 3 s, never extended past it). Accumulator reset to 0. Held RT/LMB/LT/Space ignored until released.
- Disconnect while paused or during READY: overlay on top; after it clears, the game is still paused.

### How to verify
- **Automated**: engine self-test pauses a scripted run mid-wave for N frames and resumes; the final state hash equals the same inputs unpaused; world tick, wave clock and break timers unchanged across the pause.
- **Automated**: `--pause-keys` (or the existing scripted-keys flag) + `--screenshot` of the card at 1P and 4P, 100% and 130% text.
- **Manual**: 2 pads: pause from P2, resume from P1; pull a pad while paused.

### Acceptance criteria
- [ ] Given a wave at 1–4P, when any joined player presses Start/Esc, then the sim, UI timers, particles and shake all stop on that frame and resume where they were.
- [ ] Given a replay recorded with 5 pauses, when it is verified, then its hash equals the same inputs with no pauses.
- [ ] Given RT held through resume, then no shot fires until RT is released and pressed again.
- [ ] Given the results screen, title, menu or select, when Start/Esc is pressed, then no pause opens.

---

## Issue 3: Abandon run → profile → results

**Type**: AFK
**Blocked by**: 2

### What to build
Spec §2 ABANDON RUN, §6, §7:
- ABANDON RUN item (plain Ⓐ) → confirm card, focus on CANCEL; the hold (0.5 s, press-twice option) is on the card's ABANDON button. The card shows with the research line from the sim (`ProfileRules.Research` on `BuildRunResult() with { Abandoned = true }`) and "Lost: the outcome bonus and the lost-run floor". Scenario/tainted runs show "no research data".
- 2P+: one hold starts the 2 s countdown, any joined player's B cancels (Q-133); a disconnect cancels it. 1P: acts at once.
- On abandon: record the result in the profile (outcome "abandoned"; `ProfileRules` already handles research, history, counters), save the replay with an `ended: abandoned` marker, open results as "RUN ABANDONED · W3 of Containment" (Q-132).
- Window close / Alt+F4 / Steam Exit mid-run records an abandon and saves the replay before quitting.
- Replay verifier accepts the end marker and checks the hash at the last tick.

### How to verify
- **Automated**: sim test: an abandoned `RunResult` earns raw without outcome bonus or floor and never more than the same run lost (property test over fixture runs).
- **Automated**: self-test abandons a scripted run at W2: profile history gains one "abandoned" entry, the replay verifies.
- **Manual**: 2P: P1 holds abandon, P2 cancels with B; then let it run out.

### Acceptance criteria
- [ ] Given a run at W3, when a player abandons, then the profile's research, history and `RunsEnded` change as `meta-unlocks.md` §1.4 says, and `RunsCleared` doesn't.
- [ ] Given 2P, when P2 presses B during the countdown, then the run isn't abandoned and the game stays paused.
- [ ] Given the window is closed mid-wave, then the next launch shows that run as abandoned in history.

---

## Issue 4: Restart run

**Type**: AFK
**Blocked by**: 3

### What to build
Spec §2 RESTART RUN, §6, §7: plain Ⓐ → confirm card with the hold on its RESTART button ("This run counts as abandoned: research +N · same team, characters and difficulty, new seed"), the same 2P+ countdown; records the abandon (Issue 3's path) and starts the new run the way results RETRY does (load → starting picks → W1), skipping results. Unavailable (Off + reason) when a slot left or is disconnected. Playtest scenarios restart the same scenario.

### How to verify
- **Automated**: self-test restarts at W2: one abandoned history entry, a new seed, same slots/characters/difficulty.
- **Manual**: 3P with one player "continued without": RESTART shows the reason and does nothing.

### Acceptance criteria
- [ ] Given a 2P run, when restarted, then both players keep their device, character and difficulty and the seed changes.
- [ ] Given a slot that left, then RESTART is unavailable with "▲ P2 left the run".

---

## Issue 5: HELP and SETTINGS from pause

**Type**: AFK
**Blocked by**: 2

### What to build
Spec §2 HELP / SETTINGS: lift the Help and Settings pages out of the `MainMenu` partials into page components both the main menu and the pause overlay host (same layout, data and live apply; B returns to the host's item). Add the *Pause when the game loses focus* row (`ui.pauseOnFocusLoss`, default true) as one settings definition. Settings save on leaving the page. Volume ticks play on the UI bus while the SFX bus is paused.

### How to verify
- **Automated**: screenshot both pages from pause and from the main menu; the main menu's pages are pixel-identical before and after the refactor.
- **Manual**: change text size and shake while paused; resume; the HUD reflects both.

### Acceptance criteria
- [ ] Given pause › SETTINGS, when master volume changes, then the tick is heard while the game is paused.
- [ ] Given a setting changed in pause, when the game is relaunched, then it is kept.

---

## Issue 6: BUILDS and WAVE pages

**Type**: AFK
**Blocked by**: 2

### What to build
Spec §3 and §2 WAVE: BUILDS shows every player's Build sheet (the break's §5.4 sheet) in the break-panel geometry for the player count; each player pages their own with LB/RB; any B returns to the root; left/disconnected players grey. WAVE shows the full objective text and limits in words (§11.5), hidden in the break.

### How to verify
- **Automated**: screenshots at 1P–4P mid-wave with a fused weapon and a 2★ strain; 130% text fits.
- **Manual**: 4P: two players page their sheets at once.

### Acceptance criteria
- [ ] Given 3P, when BUILDS opens, then each player sees their own sheet in their quadrant and LB/RB only pages their own.
- [ ] Given the break, then WAVE isn't in the list and the items close up with no gap.

---

## Issue 7: Auto-pause: focus loss, Steam overlay, Deck suspend

**Type**: AFK
**Blocked by**: 2

### What to build
Spec §5: `NotificationApplicationFocusOut` in a wave or break opens pause ("window lost focus") when the setting is on; regaining focus doesn't resume. A frame delta > 0.5 s (data) during a run drops the time (instead of today's 0.25 s clamp) and opens pause ("resumed from sleep"). The Steam overlay arrives as focus loss for now; leave a single hook for Steamworks' `GameOverlayActivated` (TBD with the Steam integration).

### How to verify
- **Automated**: self-test fakes a focus-out and a 2 s frame: pause opens, no extra ticks ran.
- **Manual**: Steam Deck: suspend mid-wave, wake: the game is paused, no damage taken; Shift+Tab on PC opens pause.

### Acceptance criteria
- [ ] Given a wave and a 3 s hitch, when the next frame runs, then zero extra ticks run and pause is open.
- [ ] Given the setting off, when the window loses focus, then the game keeps running (long-frame pause still applies).

---

## Issue 8: Pause playtest check

**Type**: HITL
**Blocked by**: 1–7

### What to build
A short couch session (2–4 pads + the Deck) against the QA plan: pause from each player, settings mid-run, abandon and restart, a pad pulled while paused, a Deck suspend. Findings go through `/playtest-debrief`.

### How to verify
- **Manual**: the user plays and signs off F10.

### Acceptance criteria
- [ ] Given the session, then nobody takes a hit they blame on resuming (else revisit Q-131), and F10 is closed.
