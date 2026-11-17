# Mechanic: In-run pause menu

Status: Approved (user, 2026-11-16); §9 Proposed (2026-11-17, M5 Issue 1) · Owner: ui-ux-designer · Last updated: 2026-11-17

Source: 2026-11-16 M4 playtest, finding F10 (user: "We need a pause menu"). Fills the TBDs in `ui-ux.md` §3 (Start = pause), §4 (Pause › Builds), §6.11 (Pause › Controllers), §8 (Pause › Controls), §11.5 (Pause › Wave), §18.1 ("Quit to menu once pause exists") and `content/meta/meta-unlocks.md` §1.4 (abandoned run). Kept in its own file so it doesn't collide with other open `ui-ux.md` work; it moves into `ui-ux.md` (or stays here as the screen file, `ui/README.md`) once Approved.

User questions **Q-130 to Q-133 decided** by the user 2026-11-16 (`docs/open-questions.md`), each as recommended: anyone drives, 1 s READY, results marked abandoned, a cancelable co-op countdown for abandon/restart.

## Problem it solves
A run is ~35 min. Today the only way to stop it is to unplug a pad (the disconnect pause) and the only way to leave it is to lose or close the window. Players need to step away, change a setting (volume, shake, text size) or read HELP mid-run, check their build during a wave (Q-087 made Pause › Builds the only full build view in waves), and leave or restart a bad run on purpose. Serves pillar "co-op is the default": one player's real-life interruption shouldn't cost the team the run.

## Rules

### 1. Opening and who controls it
| Rule | Value |
|---|---|
| **Opens with** | Start / Menu (pad) or Esc (keyboard) from **any joined, connected player**, including out (spectating) and second-wind-down players (`coop.md` "pause still works") |
| **Where** | waves (incl. wave intro, banners, boss phase breathers), the break (panels, modals, vote board, last call), the starting picks (§19.7) |
| **Not** | title, main menu, select (Start has its own meaning there), **results** (no timers; Start does nothing, §19.3), during the disconnect overlay (§19.5: Start does nothing there), debug console open (keyboard suppressed, R19; pads still open it) |
| **Shared pause** | the whole game stops for everyone; there is one menu on the shared screen |
| **Who drives** (Q-130) | **shared focus, no owner**, like the main menu (§18.2) and results (§19.3): any joined, connected player moves the focus and confirms; the 18 px shape of the player who last moved it sits at the focused item's top-left. Same-frame rule from §18.2 (first device in fixed order wins). A hold belongs to the device that started it; any focus move cancels it |
| **Title shows who paused** | "PAUSED" + "by ▲ P2" in the title row's right slot (shape + colour + word) and the card frame in that player's colour. Auto-pause (§5) puts the reason in the same slot ("window lost focus", "Steam overlay", "resumed from sleep", 26 px Txt2) and the frame is Txt2 (no player) |
| **Per-player pages** | BUILDS: every player drives their own sheet in their own quadrant at once (§3). All other pages use the shared focus |
| **Free devices** | a pad in no slot does nothing in the pause menu (it can only act in the disconnect overlay) |

### 2. Root menu (layout at 1280×800, `UiCanvas { Center = true }`)
```
                full screen: 60% black dim over the frozen world (bleeds to the edge)
+------------- card x 360–920, y 80–720 (560 × 640), ModalBg 96%, radius 8, 3 px frame in the opener's colour -------------+
|  PAUSED                                                           by ▲ P2          |  Bold 36 at (392, 104) · right slot 26 px, right-aligned at 888
|  Containment · W3 of 6 · Normal · 12:34                                            |  22 px Txt2 at y 156, ≤ 40 characters (run time = sim ticks)
|  ───────────────────────────────────────────────────────────────────────────────  |  1 px Rule y 192
|  ┏━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┓  |  items x 392–888 (496 × 52), pitch 60, from y 208
|  ┃▸ RESUME                                                                      ┃  |  label Bold 30 at x + 52; ▸ 30 px at x + 16
|  ┗━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┛  |  focus as §18.3 (Card fill + 2 px Txt frame + ▸, text Txt)
|    BUILDS                                                                          |  y 268
|    WAVE            (waves only; hidden elsewhere, the rest close up)               |  y 328
|    HELP                                                                            |  y 388
|    SETTINGS                                                                        |  y 448
|    RESTART RUN                                                                     |  y 508
|    ABANDON RUN                                                                     |  y 568 (ends 620; 6 items end 560)
|  help line for the focused item                                                    |  24 px Txt2 at y 636, one line ≤ 40 characters
|  Ⓐ Select   Ⓑ Resume   ↑↓ Move                                                    |  hint bar 24 px at y 672, glyphs of the last device that sent input
+------------------------------------------------------------------------------------+  card bottom 720 (inside the 3% inset y 24–776)
```
| Item | Does | Help line |
|---|---|---|
| **RESUME** | resume (§4). Focus starts here every time the menu opens | "Back to the run." |
| **BUILDS** | the Build sheet for every player (§3) | "Every player's weapons and mutations." |
| **WAVE** | the full objective text and limits in words (§11.5, as specced there). Waves only | "This wave's goal and time limits." |
| **HELP** | the main menu's Help page (§18.4), unchanged; B returns to the pause root (focus HELP) | "Controls and rules." |
| **SETTINGS** | the main menu's Settings pages (§18.5 + §20.7), unchanged, live apply, saved on leaving; B returns to the root (focus SETTINGS) | "Sound, display and accessibility." |
| **RESTART RUN** | A → confirm card (§6, the hold is there) → new run with the same team (§19.3 RETRY rules) | "Same team, new seed; counts as abandoned." |
| **ABANDON RUN** | A → confirm card (§6, the hold is there) → the run ends as **abandoned** (§7) | "End the run now (counts as abandoned)." |
- **→ §9 (Proposed 2026-11-17, M5 Issue 1):** a **PLAYERS** item between SETTINGS and RESTART RUN (2P+ only) and the 8-item geometry.
- **One guard, not two:** the root items open the confirm card on a plain A; the hold lives only on the card's destructive button. Focus starts on RESUME, so a mashed A resumes and can never reach a destructive action.
- **Later, not in this build (no dead items):** CONTROLS (per-player remap, hold/toggle, deadzones, aim assist; §8) when per-player controls exist; CONTROLLERS (swap devices between slots without a disconnect; §6.11) when someone asks for it: today the disconnect overlay's take-over covers the real case. **No "Quit to desktop"**: abandon, then QUIT in the main menu; Alt+F4 / window close still work (§8).
- **Text size 130%** (Q-117): the card widens to x 280–1000 (content 656 wide) and grows to y 40–760: title Bold 47 at y 64 · run line 29 px at y 124 (≤ 40 characters; drop the difficulty first) · rule y 164 · items 656 × 64 at pitch 72 from y 176 (7th ends 672) · help line 31 px at y 684 · hint bar 31 px at y 724. All inside the 3% inset.

| Input (root) | Pad | KBM | Does |
|---|---|---|---|
| Move | d-pad / LS ↑↓ (repeat as §18.2) | ↑↓ / W S, mouse hover (≥ 8 px move) | item; no wrap |
| Confirm | A | Enter / click | open the item (RESTART / ABANDON open the confirm card) |
| Back | B | Backspace / right-click | resume |
| Start | Start | Esc | resume (from any page: Start / Esc always resumes; B steps back one page). Exception: during a §6 countdown only B acts |
| Other | X, Y, LB/RB, View, triggers | — | nothing on the root |

### 3. BUILDS page
- The Build sheet (§5.4) of each player at full size: 1P centred; 2P halves; 3–4P quadrants, as the break panels (§5.2). Each player pages **their own** sheet with LB/RB (Q/E) and leaves nothing behind: **B from anyone** returns everyone to the root (focus BUILDS).
- A disconnected or "left" player's quadrant shows their sheet greyed with "LEFT" / "DISCONNECTED" (Bold 26 Txt + their shape, never the grey alone); an out player's sheet is normal (they still own the build).
- Read-only: nothing can be bought, sold or swapped here. Pages, never scrolling (the sheet's own paging).
- Hint bar (shared, y 744): "Ⓑ Back · LB/RB Page" in the last device's glyphs; each quadrant's page count "1 / 3" 22 px Txt2 at its top right.

### 4. What a pause does
| System | While paused | On resume |
|---|---|---|
| **Sim** | the client stops calling `Step` (the disconnect pause's path, `Main.cs` `paused`). The sim never knows: no command, no tick. Every sim clock (wave clock, limits, quick-clear bonus, revive channels, cooldowns, DoTs, boss timers, run time) is frozen because no tick runs | the accumulator restarts at 0 (no catch-up burst) |
| **Replay** | nothing recorded: replays are per-tick input, so a run paused 10 times replays and hashes **identically** to the same inputs unpaused. Pause is never in the replay | — |
| **Game timers** | frozen. The break nudge and the vote grace / last call are **sim** ticks (in the state hash), so they freeze because no tick runs; client-side game timers (vote board, wave-intro banner, toasts) get `uiDelta = 0` | **no top-up** (Q-135): every timer resumes with the time it had. The disconnect overlay's +3 s (§19.5) goes too |
| **Menu clocks** (G02) | **real time** keeps running only for the pause UI itself: the READY count, the 2 s abandon countdown, hold rings, the press-twice window, focus repeat | — |
| **Holds in progress** | cancelled (hold-to-confirm, hold-to-leave, Sell) | the button must be released and pressed again |
| **The closing press** (G07) | — | the B / A / Start that closes the card is **consumed**: every device's menu edges are primed, so it never reaches a break panel, the vote board or the wave. The press-twice memory resets when a card closes |
| **Break modals and focus** | a detail modal, the vote board, last call and each player's panel focus **stay as they were** under the pause (modals stay home, §5.12) | everything is exactly where it was; nothing reopens or resets |
| **Held fire / dash** | ignored | RT/LMB and LT/Space held at resume are ignored until released (§7 rule "a held RT from the wave is ignored until released"), so nobody dashes or fires into the countdown. **The filter sits in the client input layer, before the replay recorder** (G08): the recorded input is the filtered one, so replays match what played |
| **Presentation** | **frozen too**: `WorldView.Render` gets delta 0 (particles, gait, hit-stop, screen shake, recoil, damage numbers hold still). Today the disconnect pause still passes the real delta: fix both | resumes from where it stopped |
| **Vibration** | stopped at once | not replayed |
| **Audio** | SFX bus paused (voices stop where they are, not cut with a click: 50 ms fade); music, if any, −12 dB with a low-pass; **UI sounds** (focus, confirm, Settings volume tick) on a UI bus that is never paused | SFX resume; music back to level over 0.3 s |
| **Mouse** | in waves the reticle hides and the OS cursor shows for the menu | the reticle returns at the cursor's position |

**Resume** (Q-131): READY runs **if and only if the sim phase at resume is a wave** (incl. intro, boss breathers, second wind; G03). A pause opened over the wave-end banner resumes without it. In waves: a **1 s "READY"** countdown. The card closes at once, "READY" Bold 49 at the screen centre, the dim fades 60% → 0 over 1 s, then the sim steps. Start / Esc during it reopens the menu. **Break, vote, starting picks:** no countdown; the menu closes and the panels work at once. The disconnect pause keeps its 3 s count (§19.5): an unplanned stop deserves more warning than a chosen one.

### 5. Auto-pause (focus loss, Steam overlay, Deck suspend)
| Trigger | When | Does |
|---|---|---|
| **Window loses focus** (`NotificationApplicationFocusOut`) | in a wave or the break, setting on | opens the pause menu, "PAUSED" + "window lost focus" in the right slot, no opener shape, Txt2 frame (anyone drives). Regaining focus does **not** resume (the player resumes on purpose) |
| **Steam overlay opens** (Shift+Tab, Steam button) | same | same, reason "Steam overlay". Today it arrives as a focus loss; when Steamworks lands, also hook `GameOverlayActivated` (some overlay modes keep focus). TBD: tech-architect, with the Steam integration |
| **Long frame** (Steam Deck suspend/resume, a debugger break, a multi-second OS hitch) | any frame delta **> 0.5 s** during a run (proposal; data), **armed only after 30 steady frames** in a wave or break (data; G05), so a load, arena switch or RESTART never trips it | the time is **dropped** (today: clamped to 0.25 s, which runs ~15 ticks blind after a resume), then the pause menu opens, reason "resumed from sleep" |
| **Pad drops while suspended** | Bluetooth pads often reconnect late after a Deck resume | the disconnect overlay (§19.5) draws **over** the pause menu; once every slot is back, the overlay closes and the pause menu is still there (no 3 s count, since the game is still paused) |
- **Setting:** SCREEN & HUD › *Pause when the game loses focus* `ui.pauseOnFocusLoss` **true** / false (§18.5 row list; one definition entry). The long-frame pause is always on (it protects the run, not a preference).
- Not in the main menu, select or results (nothing to protect; §18.7 "nothing pauses").

### 6. Restart and abandon confirm
```
          the pause card stays behind, dimmed to 50%; its hint bar (y 672) shows the card's actions
+-------- confirm card x 320–960, y 216–584 (640 × 368), ModalBg, radius 8, 3 px Off frame (never a player colour) --------+
|  ABANDON RUN?                                                                         |  Bold 36 at (352, 240)
|  The run ends now. Research data +14                                                  |  line A 26 px Txt, y 292, ≤ 44 characters
|  Fights cleared · 2 +10                                                               |  22 px Txt2, y 328, ≤ 2 lines at pitch 28 (the sim's ResearchBreakdown)
|  Lost: outcome bonus · lost-run floor                                                 |  line B 26 px Txt, y 392 (losses never hidden, §1)
|  Kept: discoveries · challenge progress                                               |  line C 26 px Txt2, y 426
|  ┏━━━━━━━━━━━━━━━━━━━━━━━━━━━┓   ┌───────────────────────────┐                        |  buttons 276 × 56, y 472: x 352–628 · x 652–928
|  ┃▸ CANCEL                   ┃   │ hold Ⓐ  ABANDON        ◔  │                        |  labels Bold 26; "hold Ⓐ" 24 px Txt2; ring 24 px at x 892 (§18.3)
|  ┗━━━━━━━━━━━━━━━━━━━━━━━━━━━┛   └───────────────────────────┘                        |  focus starts on CANCEL
|  Hold Ⓐ, or press Ⓐ twice.                                                            |  status line 24 px Txt2, y 544 (card bottom 584)
+---------------------------------------------------------------------------------------+
```
- The research line is a **sim query** (`ProfileRules.Research` on the current `RunResult` with `Abandoned = true`), never UI math. Scenario and debug-tainted runs: line A "Scenario run · no research data" (meta-unlocks §1.5); the breakdown and line B rows stay empty (rows never move).
- **RESTART's card:** title "RESTART RUN?" · line A "Counts as abandoned. Research data +14" · breakdown · line B "Lost: outcome bonus · lost-run floor" · line C "Same team and characters · new seed" · buttons CANCEL / "hold Ⓐ RESTART".
- **Status line:** CANCEL focused: "Back to the pause menu." · destructive button focused: "Hold Ⓐ, or press Ⓐ twice." · after one tap: "Press Ⓐ again to abandon" (§18.6 timing 0.3–1.5 s) · countdown: "▲ P2: abandoning in 2 · Ⓑ cancels" Bold 26 Txt (shape in colour + "P2"). Glyphs follow the last device that sent input.
- **Press-twice always works** here (§18.6): per-player hold/toggle settings don't exist yet; when they do (CONTROLS, §8), the pressing player's option applies.
- **2P+ (Q-133):** one player's hold starts a **2 s countdown** on the status line that **any** joined player's B cancels (the §19.3 results pattern). Focus and every other input lock during it (Start / Esc too). 1P: the hold acts at once.
- **RESTART unavailable** when a slot "left" (continue without) or is disconnected, as RETRY (§19.3): the root item in Off text, still focusable so the reason reads; its help line "▲ P2 left the run: use ABANDON instead"; A does nothing.
- A disconnect, a focus loss or a long frame during the countdown or a hold cancels it (G06); the overlay or the auto-pause title goes on top.

| Input (confirm card) | Pad | KBM | Does |
|---|---|---|---|
| Move | d-pad / LS ←→ | ←→ / A D, mouse hover | CANCEL ↔ destructive button; no wrap; cancels a running hold |
| Confirm | A on CANCEL | Enter / click | back to the root, focus on the item that opened the card |
| Hold confirm | hold A 0.5 s (or press twice) on the destructive button | hold Enter / LMB | 1P: act now · 2P+: start the 2 s countdown |
| Back | B | Backspace / right-click | countdown running: cancel it (any joined player) · else back to the root (focus stays home on RESTART / ABANDON) |
| Start | Start | Esc | close the card and resume (nothing during a countdown) |

### 7. Abandoning and the profile
| Step | Rule |
|---|---|
| **Result** | `RunSession.BuildRunResult() with { Abandoned = true }` at the current tick; `Outcome` stays `Running`. `ProfileRules` already handles it: history outcome "abandoned", `RunsEnded + 1`, no `RunsCleared`, research = raw **without** the outcome bonus and **without** the floor (meta-unlocks §1.4), so abandoning is never better than playing on and losing. **No fight finished = 0 research** and there is no starting research (Q-134): line A reads "No fight finished · no research data", so a restart loop at the starting picks pays nothing |
| **Discoveries** | recipes found, wave types seen, mutations seen: **kept** (they happened; same as a lost run) |
| **Challenges** | progress that already counted (cumulative counters) is kept; challenges that need a run outcome ("clear Biome 1 with …") can't complete. Completion still only shows at results, never mid-run (§20.6) |
| **Replay** | saved with an end marker `ended: abandoned` at the last tick (metadata, not an input); the verifier replays to that tick and checks the hash as usual |
| **Then** (Q-132) | the **results screen** with outcome "RUN ABANDONED · W3 of Containment" + run time, the research line (§20.4) and RETRY · CHARACTER SELECT · MAIN MENU (§19.3). **RESTART** skips results: abandon is recorded, then straight into the new run (load → starting picks → W1) |
| **Scenario / playtest runs** | earn 0 (Q-107); restart re-runs the same scenario **with the same seed** (G09; a normal restart gets a new seed) |

### 8. Edge cases
| Case | Behaviour |
|---|---|
| Two players press Start on the same frame | one menu opens; the first device in the fixed order is the opener (§18.2) |
| Start pressed during the 1 s READY | reopens the menu; the sim never stepped |
| Pad unplugged while paused | the disconnect overlay draws over the menu (§5 row). "Continue without" works from there as usual |
| Pad unplugged during the READY count | back to paused: the disconnect overlay, then the pause menu |
| The opener's slot goes "left" | the title keeps "by ▲ P2" greyed; nothing else changes (no owner) |
| Pause on the tick a wave ends / the run ends | the sim finished that tick; the pause opens over the wave-end banner or results-in-transit. If the run is already over (results about to open), Start does nothing |
| Window close / Alt+F4 / Steam "Exit" mid-run | treated as **abandon**: record the abandoned result and save the replay, then quit (no confirm: closing the window is the confirm). **Only while the run's outcome is still Running and nothing was recorded yet** (G04): a close after the run ended records the real outcome once. A crash records nothing |
| Settings → Display mode changes while paused | applies live; the world behind re-renders at the new size, still frozen |
| Debug console opened while paused | keyboard goes to the console (R19); pads still drive the menu |
| Solo second wind down | can pause; the down's own timers are sim ticks, so they freeze |
| Pausing to "read" the frozen field | allowed. The 60% dim keeps it from being free scouting (proposal); no limit on how often |

### 9. PLAYERS page and continue without (Proposed 2026-11-17, M5 Issue 1)
Serves M5 Issue 8 ("offered from the disconnect overlay and the pause menu, with a confirm"; Q-064). What the left slot shows elsewhere: `ui-ux.md` §22.4.
- **Root item PLAYERS** (2P+ only; hidden in solo): help line "Who's in; continue without someone." With 8 items (a 2P+ wave) the root packs to items 496 × 50 at pitch 56 from y 208 (8th ends 650), help line y 664, hint bar y 700, card bottom 744. 130%: card y 24–776, title y 48, run line y 104, rule y 144, items 656 × 60 at pitch 66 from y 156 (8th ends 678), help y 690, hints y 730. Fewer items use the §2 geometry.
- **Page** (same card, shared focus): one row per run slot, 496 × 52, pitch 60 from y 208: shape 26 px + "P2" + character + device glyph + state word: playing · out · DISCONNECTED · LEFT at W3. B returns to the root (focus PLAYERS).
```
  PLAYERS                                                      by ● P1
  ● P1  Baseline      ⓧ pad      playing
  ▲ P2  Bulwark       ⓧ pad      out
▸ ■ P3  Overclocked   ⌨          playing        ← focused
  ◆ P4  Cryo Failure  —          LEFT at W3
  Ⓐ Continue without ■ P3   Ⓑ Back
```
- **Rows:** A on a playing, out or disconnected row opens the confirm card. A LEFT row is Off text, "already left"; the **last active player's** row is Off, "last player in · use ABANDON". Any joined player may act on any row (Q-159 decided (b), 2026-11-17); at 2P+ the 2 s countdown can be cancelled by any player's B, the named player's included.
- **Confirm card** (§6 geometry and inputs): title "CONTINUE WITHOUT ■ P3?" · line A "■ P3 sits out the rest of this run." · breakdown (22 px) "Money frozen at ◎54 · build kept for results" · line B "Enemies stay at 3-player numbers." · line C "Revives, votes and trades skip ■ P3." (when it leaves one active player: "You'll play on alone: nobody can revive you.") · buttons CANCEL / "hold Ⓐ CONTINUE". **2P+ countdown:** 2 s "● P1: continuing without ■ P3 in 2 · Ⓑ cancels"; any joined player's B cancels, **including ■ P3's own**. Then the sim command `action/continue-without` (replayed) and the menu returns to the root; resume follows §4 (READY in a wave).
- **Edge cases:** the named player disconnects during the countdown → the disconnect overlay goes on top and the countdown cancels (G06); that overlay's own hold X still works · the named slot is mid-revive channel → the channel aborts, nothing spent, their marker goes · an Exchange request involving them cancels with a toast (`ui-ux.md` §22.3).
- **Accessibility:** shape + "P3" + state words; the hold has press-twice; the countdown digit is the twin of its tick.

## Player-facing explanation
"Press Start (Esc) to pause. Anyone can pause; the whole game stops." One line in HELP › Controls and the select screen's control hints.

## Interactions
| Interacts with | How | Guard / cap |
|---|---|---|
| Disconnect pause (§19.5) | both stop the sim; the overlay always draws over the menu | the router's disconnect state and the menu's pause are two flags, either holds the sim |
| Break timers, vote, last call (§5.10, §12.4) | frozen | +3 s only when < 3 s left on resume |
| Revive channel, Hold zones, Escape pad, limits, quick-clear bonus | sim ticks: frozen | none needed |
| Research, challenges, run history (meta-unlocks) | abandon = `Abandoned` result | abandoned ≤ lost |
| Replays and the golden hash | none | a self-test pauses N frames mid-wave and checks the hash equals the unpaused replay |
| Settings (§18.5, §20.7) | same pages, live | saved on leaving the page |
| Hit-stop, screen shake, particles (presentation) | delta 0 | — |

## Co-op
| Players | What differs |
|---|---|
| **1P** | Start pauses; restart/abandon act on the hold (no countdown); BUILDS centred. Auto-pause matters most here (Deck) |
| **2P** | shared focus; BUILDS in halves; abandon/restart = one player's hold + 2 s countdown, any B cancels |
| **3–4P** | as 2P; BUILDS in quadrants; the opener's shape and colour on the card frame tell the room who stopped the game |
| **Out / down players** | can pause and drive the menu (they're still joined) |
| **"Left" players** | can't (their slot has no device); their BUILDS quadrant greys |
- One shared screen, no camera effect: the world freezes under the dim; the camera doesn't move.

## Accessibility
- Text ≥ 22 px everywhere (run line, breakdown, page counts); items Bold 30, title Bold 36, READY Bold 49. Everything inside the §1 3% inset at 1280×800 (Deck 1:1); 720p and 16:9 scale by height.
- Never colour alone: the opener is shape + "P2" + colour; focus is fill + white frame + ▸; unavailable is Off text + the reason in words; LEFT / DISCONNECTED are words; the confirm frame is Off (no meaning in its hue).
- Every hold has press-twice and a ring + label; any pause / resume / countdown sound has the card or digit as its visual twin; UI sounds stay audible while the SFX bus is paused.
- No flash: the dim and READY fade over 1 s; with reduced motion (§20.7) READY shows static for 1 s with no fade. Screen shake and hit-stop are frozen, never replayed on resume.
- No scrolling: HELP and Settings page as in §18.4–§18.5; BUILDS pages per player.

## Cost
| Area | Size | Notes |
|---|---|---|
| Code | M | pause flag + sim/UI/presentation freeze (S); menu overlay (S); hosting Help/Settings outside `MainMenu` (M: they are `MainMenu` partials today); BUILDS (S–M: reuse the break's Build sheet); abandon/restart + results (S); auto-pause (S) |
| UI | S | one card + a confirm card, both from existing parts |
| Audio | S | SFX/UI bus split (`Feedback` uses one voice pool today) |
| Testing | M | input matrix 1–4P × pad/KBM, disconnect × pause, Deck suspend, replay hash |

## Smallest test
Issue 2 alone (Start pauses and resumes, sim + timers + presentation freeze, replay hash unchanged) on a 2-pad couch session: does anyone get hit coming out of a pause? If yes, lengthen READY before building the rest.

## Alternatives considered
- **Opener owns the menu** (others locked out until they resume): clearer who's in charge, but strands the team if the opener walks off. Rejected (Q-130).
- **Per-player pause / time keeps running for others** (Brotato-style solo menus in co-op): breaks the shared screen and the one-world sim. Rejected.
- **No resume countdown:** fastest, but bullets on screen resume instantly. Rejected (Q-131).
- **Abandon needs every player to confirm:** fair but slow at 4P; the 2 s cancel window gives a veto. Rejected (Q-133).
- **Quit to desktop in pause:** one more destructive item for little gain; the main menu has QUIT. Not offered.

## Open / TBD
- TBD (tech-architect, with Steamworks): `GameOverlayActivated` hook; whether Steam Input's own pause binding needs mapping.
- TBD (audio-designer): pause duck values and the UI bus once there is music.
- TBD (qa-lead): `/qa-plan` for this spec (Issue 1).
- CONTROLS and CONTROLLERS pages land with per-player controls (§8) and when device swapping is asked for.
- TBD (ui-ux): character budgets (run line ≤ 40, help line ≤ 40, confirm line A ≤ 44) assume ~0.5 em average Latin width; recheck with the shipped font and any localisation. The 130% layout follows Q-117; §18.5 still lists `ui.textScale` 100/125/150, so a 150% step would need fewer items per card (TBD with §20.7).
- TBD (ui-ux): whether the root's RESTART / ABANDON items need a visual "destructive" marker beyond their help line (the confirm card carries the losses today).

## Review notes
- 2026-11-16 · ui-ux-designer (owner pass): card was too narrow for the run line, help lines and 130% text and too cramped at the bottom → card x 360–920, y 80–720, items 496 × 52 from y 208 (7th ends 620), help y 636, hints y 672; 130% layout recomputed inside the inset. Root RESTART / ABANDON now open the confirm on A (one hold, on the card, not two). Confirm card resized to x 320–960, y 216–584 with every row placed, CANCEL instead of KEEP PLAYING (it returns to the menu), a status line for press-twice and the countdown, a Kept line, and an input table. Auto-pause reason moved to the title's right slot (it didn't fit the title). Break modals and focus stay home under a pause; pause top-up is to 3 s, not +3 s. Added BUILDS hint bar and an Accessibility section. Section numbers and Q-130–Q-133 unchanged.
- 2026-11-16 · qa-lead (QA plan `docs/qa/test-plans/pause-menu.md`), G01 **needs a decision**: the break nudge and the vote grace (last call) are **sim** ticks (`World.Run.cs`, in `StateHash`), not client UI timers as §4 says. A "top up to 3 s" is then a sim command that goes into the replay, which breaks "pause is never in the replay". Recommend dropping the top-up for sim timers (they already freeze); else a recorded command. The same question applies to §19.5's +3 s.
- 2026-11-16 · qa-lead, G02: say which clocks run while paused. READY, the 2 s countdown, hold rings, the press-twice window and focus repeat need real time; game UI timers get 0.
- 2026-11-16 · qa-lead, G03: READY if and only if the sim phase at resume is a wave (incl. intro, breathers). Pause opened over the wave-end banner → no READY.
- 2026-11-16 · qa-lead, G04: a window close after the run ended (results in transit, not yet saved) must record the real outcome, not abandoned.
- 2026-11-16 · qa-lead, G05: a long frame from a load, arena switch or RESTART must not set off "resumed from sleep". Arm the check only after N steady frames; N in data.
- 2026-11-16 · qa-lead, G06: focus loss or a long frame during the 2P+ countdown or a hold should cancel it, as a disconnect does.
- 2026-11-16 · qa-lead, G07: the press that closes the pause (B / A / Start) is consumed and never reaches a break panel or the wave; the press-twice memory resets when the card closes.
- 2026-11-16 · qa-lead, G08: the held-RT/LT filter must run before the replay recorder.
- 2026-11-16 · qa-lead, G09: §2 says restart uses a "new seed"; §7 says a scenario restart "re-runs the same scenario". Proposal: scenarios keep their seed.
- 2026-11-16 · qa-lead, G10 **needs a decision (meta-unlocks owner)**: if an abandon with 0 waves cleared still earns base research (§6 example "base 4"), a restart loop at the starting picks out-earns a clear. Proposal: 0 waves cleared → 0 research.
- 2026-11-16 · qa-lead, G11: `interactions.md` has no pause rows beyond §11.9's wave clock. Add a "Pause (menu / disconnect / auto)" group: second-wind down, revive channel, held-input filter, disconnect +3 s, presentation (systems-designer).
- 2026-11-17 · main session, at the user's direction ("fix the risks"; Q-134, Q-135 decided): G01 → no top-up, sim timers resume as they were (§4); G02 menu clocks row; G03 READY only in a wave phase; G04 window close only abandons a Running, unrecorded run; G05 long-frame check armed after 30 steady frames; G06 focus loss / long frame cancel holds and the countdown; G07 the closing press is consumed; G08 held-input filter before the recorder; G09 scenario restarts keep their seed; G10 → Q-134 (no starting research, no finished fight = 0). G11 (pause rows in `interactions.md`) left to systems-designer.
- 2026-11-17 · ui-ux-designer (M5 Issue 1, revision): added §9 PLAYERS page with continue-without (Proposed) and a pointer in §2; root geometry for 8 items at 100% and 130%. The approved §1–§8 text is otherwise unchanged. Open: Q-159 (who may remove whom).
