# All-screens redesign mock-ups (N1 Issue 22)

Status: Approved · Owner: ui-ux-designer · Last updated: 2026-12-22

**Approved by the user 2026-12-21 with one change: no 130% text at 3–4P (Q-182).** C1–C7 are decided as recommended (§12). **2026-12-22 (Q-184 (a)):** the user asked for one cutting pass before N2 builds this. **Approved by the user 2026-12-22**, with S-a to S-e as recommended (§S.6) and the Breakdown as a character sheet (§5.2). This set is the N2 build spec.

**Changed since (2027-01-01, `docs/reviews/2027-01-01-ui-ux-review.md`):** the character sheet (§5.2) is now FULL BUILD, with your own character and weapon pictures; the vote cards, stat picks, results and the objective box were redrawn. `rules.md` has the names and symbols in force.

Part 1 of Issue 22: what every gallery mock-up shows. A builder then composes each one from the Issue 21 kit as a gallery page and renders contact sheets. Rules come from `design-system.md` (Approved), `ui-ux.md` §1–§24, `pause-menu.md` and ADR-0006. The break keeps the icon language of build legibility round 3 (`docs/reviews/2026-12-13-build-legibility-ux-review.md`), but shows less of it at once.

## Simplify pass (2026-12-22)
From playtest H6, H7 and List E (`docs/playtests/2026-12-22-debrief.md`). Where an older doc (`ui-ux.md` §4, §5, §19.4a, §21.4–§21.5) shows more on a main screen, this pass wins (approved 2026-12-22).

**Rules:** one question per screen · each fact once per screen · only what the choice in front of you needs · the rest is one press away: **Ⓨ Details** (about the focused thing) or **View Breakdown** (about your whole build) · cut or move, never add.

### S.1 The question each screen answers
| Screen | Question | What stays |
|---|---|---|
| HUD | Am I OK, and what's left to do? | HP, money, ⇧n, the objective and its limit |
| PICKS | Which of these three? | 3 cards, what the focused one does, now → after |
| SHOP | Which of these is worth my money? | 4 offers, what the focused one does and changes, your 4 weapons |
| BUILD | What can I combine, or sell? | your 4 weapons, crafts ready now, crafts one step away, body and strains as icons |
| Breakdown | What is my build made of, and what feeds what? | every part of the build as a shape in its own place; words only for the thing in focus (§5.2) |
| TRADE | What do I give, and to whom? | 3 actions, your open offer |
| READY | Have I forgotten anything? | the warnings |
| PREP | Which start do I want? | 3 cards |
| Vote | Which wave next? | wave, goal, reward, votes |
| Pause | What now? | rows, THIS WAVE |
| Results | How did it go, and again? | outcome, wave track, weapons, research earned |

### S.2 Text count, 1P at 100%
One element = one separately placed run of text. Icons, button glyphs and "GAP" / "legacy draw" labels don't count. "Before" is counted from the 2026-12-20 page code; the built 1P shop has about 75.

| 1P SHOP | Before | After | | 1P BUILD | Before | After |
|---|---|---|---|---|---|---|
| Header | 6 | 3 | | Header | 6 | 3 |
| Tabs | 4 | 3 | | Tabs | 4 | 3 |
| Cards | 15 | 16 | | Tiles + bracket label | 9 | 8 |
| Reroll, second wind | 2 | 2 | | Craft list | 9 | 7 |
| Focus lines | 2 | 2 | | Focus lines | 2 | 0 |
| Rail → weapon strip | 33 | 5 | | Rail | 27 | 0 |
| Tip | 1 | 0 | | Tip | 1 | 0 |
| Hints | 5 | 4 | | Hints | 5 | 4 |
| **Total** | **68** | **35** | | **Total** | **63** | **25** |

1P PICKS (stat pick): 60 → 21.

1P Breakdown: **65 over two pages → 42 on one page** (the frame's header, tabs and hints count once: 8 → 7; title 1 → 1; the sheet itself 56 → 34). Sentences and source lists: **22 → 2**, both in the detail panel. The 34 are 4 weapon names, 3 implant names, 8 stat names, 8 values, 7 chips and 4 in the detail panel.

### S.3 Where things went
| Moved off the main screen | Now |
|---|---|
| Element pairings, reactions, "boosted by", "fits n of your weapons" | Ⓨ on the card or tile: "With your build" rows in words ("Cryo + your Shock = Shatter: …"). This is also the reaction help; all reactions are in Help |
| Strain set progress and what each set does | View: the Breakdown's strain medallions show progress; focus one for its words (3–4P: BODY page). Mutation picks and BUILD also show your strain rings and pips in the strip |
| What a stat comes from | View: each stat tile has a source bar; focus it for the amounts, and its sources light up (3–4P: STATS page). Ⓨ on a stat or item card lists that stat's sources too |
| Implants, serums, items | View |
| Where a weapon's element comes from, recipe hints, what it does by hand and idle | Ⓨ on its BUILD tile or shop card |
| Character name, level, XP | the Breakdown's title. In waves, the XP line on the corner panel stays |
| Difficulty, biome, run time, branch reward, wave limits | Pause (run line and THIS WAVE) |
| The tip text | off by default (choice S-b). Hold View still labels the whole screen, and a first break still opens on that one line |

**A card still says it when it completes something.** One ribbon, in words, first match wins: `FULL · sell one first` · `→ combines to T3` · `⛓ fuses with Cryo GL` · `▲ feeds Minigun` · `★ Graft 2: set ON`. A price you can't pay shows `⊘ need n` in the chip row, so it doesn't take the ribbon. FULL follows today's shop rule; Q-183 may remove those cards.

### S.4 Build table
Files: `Mockups/MockupPages*.cs`, `Kit/Kit.cs`, `ui-mockups/mockups.json`. Rects are 1P unless said.

| Page | Region | Change | New text / size |
|---|---|---|---|
| **all changed pages** | gap marks | Remove from shots: "GAP: …", "legacy draw" and the HUD legend. Draw the part solid; list its gap in the sheet header | — |
| all `break-*` | Header | Remove name, Lv, XP meter, next-wave line and difficulty. Keep shape + "P1", ◎, READY | — |
| all `break-*` | READY | **One control:** remove the READY tab. The header button stays, and RB past the last tab or ↑ from the top row lands on it (choice S-a) | `☐ READY` / `✓ READY` |
| all `break-*` | Tabs | Drop the "✓" badge (no badge = nothing waiting). 1P: LB and RB glyphs sit at the row's ends, and leave the hint bar | `PICKS ⇧4 · SHOP · BUILD ⛓2` (+ `TRADE 1`) |
| all `break-*` | 1P rail | **Remove** `BuildRail`. The body takes the full width, x 38–1242 | — |
| all `break-*` | Tip line | Remove (Tips off). The section grows into the space | — |
| all `break-*` | Shared strip (2P+) | Reword, drop the difficulty | `Next: W4 · ⬡ HOLD` |
| `break-shop` | Cards | Resize to 4 × 292 × 260, y 128–388. Items: replace "permanent" with what the item does, wrapped ≤ 3 lines. Weapons: element icon at the right of the kind row (1–2P), never its word | `Coolant Reservoir` "Cryo weapons deal +10% damage." · `Riot Vest` "+2 armor, +8 max HP." |
| `break-shop` | Cards, 3–4P | Item short form when it fits (new optional data field, ≤ 11 characters). The focus line always has the full text | "+10% cryo" · "+2 armor" |
| `break-shop` | Price (BUG-0013) | No divider and no strike-through on any card. The price ends ≥ `space` 4 above the ribbon band. Can't afford = grey price + chip | `⊘ need 41` |
| `break-shop` | Buttons, y 404–444 | Reword. The next reroll price shows after you reroll | `↻ Reroll ◎4` · 1P `+1 second wind ◎80` · 2P+ `+1 revive ◎20 each` (3–4P `+1 rev ◎20`) |
| `break-shop` | Focus lines, y 464–524 | Two lines: what it does, then what changes. No name, mode or tier (the card has them). An item skips line 1 at 1P. 3–4P: 1 line, a weapon shows the change, an item its full text | weapon "Mines drop behind you and burst on contact." / "≈ 22 → 33 DPS (est.)" · no match: "≈ 33 DPS · your Cryo GL T3 ≈ 41 (est.)" · item: `StatDelta(Inline)` "Armor 0 → 2 ▲" |
| `break-shop` | Strip | 1P: caps label y 636, four cells 292 × 48 at y 664, aligned under the cards; the one the offer touches is outlined. 2–4P: weapons only, no body figure or rings | `YOUR WEAPONS` · `Cryo GL T3` + element icon |
| `break-shop` | P4 | Toast only after a blocked press, over the button row, never over the cards | `Loadout full · sell first` |
| `break-shop` 3P | Shared quadrant | Remove "SHARED · NEXT WAVE", TEAM and "1 request pending" (P3's TRADE badge has it) | `Next: W4 · ⬡ HOLD` in `type.title` + ready list |
| `break-picks` | Cards | Resize to 3 × 393 × 260. Stat: value only, no "II" (→ Details). Serum and implant: what it does, wrapped ≤ 3 lines; a trade-off gets its own ▼ line; implant slot as the value; set ribbon | `+12%` · "+15% attack speed" / "▼ −10 max HP" · `HEAD` + `★ Graft 2: set ON` |
| `break-picks` | Under the cards | Remove "STAT for Lv 21 · 4 waiting" (the kind word and ⇧4 say it) and "then ◎6". Two lines: what the stat does, then now → after. 3–4P: the change only | "Heals, shields and auras you cast are stronger." / "Support power 0% → +12% ▲" |
| `break-picks` | Strip | Stat pick: none. Mutation pick: body figure + strain rings with pips, no weapons, no words | — |
| `break-picks` | Replace confirm | Keep both lines and the hold. `:2`: remove the two `StatDelta` rows (same facts again) | see the fixture row below |
| `break-picks` | Empty state (P4) | One box; remove the disabled Reroll and the second line | `No picks waiting · next at Lv 22` |
| `break-build` | Tiles | Resize to 4 × 292 × 86. The bracket keeps its lines and loses its label (the READY NOW row says it) | — |
| `break-build` | Craft list, from y 262, full width | READY NOW + ONE STEP AWAY only; the fee goes in the row's value. **HINTS** → Ⓨ on the weapon they belong to. Remove the "▸ Breakdown" row | `⛓ Fuse Cryo GL + Mines → Cryo Minefield` / `◎96` · `Feed Minigun E1 → E2` / `◎40` · `Cryo GL T4 · needs another Cryo GL T3` |
| `break-build` | Craft list, empty | Reword | `Nothing to combine yet. A second copy of a weapon you own combines.` (3–4P: first sentence) |
| `break-build` | Focus lines | Remove. The sell value goes in the hint, the element's source to Ⓨ | hint `hold Ⓧ Sell ◎42` |
| `break-build` | Strip; 3–4P body row | The body row loses its words and focus. At every count the strip shows the body figure + strain rings with pips (you asked for the implant diagram here on 2026-12-12). View opens the Breakdown | no text |
| `break-build` | Fusion preview (P2) | Cut to 3 lines; the feed tip and by-hand text → Ⓨ | "Uses both weapons: 4 → 3 slots" · "◎412 → ◎316" · "Can't be undone." |
| `break-breakdown` | 1P | **Redesigned as a character sheet on one page.** Rects, states, links and text: the Breakdown tables in §5.2 | title `BREAKDOWN · Baseline Subject 07 · Lv 23` |
| `break-breakdown` | Removed | Every sentence list, the section labels, "Free: TORSO", "Everything else is at base." and page 2 | — |
| `break-breakdown` 4P | Pages | 4 → 3: BODY (with strains) · WEAPONS (with serums and items) · STATS. Same parts, one detail line (§5.2) | title = page + focused thing: `BODY · ★ Cryo 2 of 3` |
| `break-trade` | Cards | One line under each name | `GIFT ◎` "10% tax" · `POOL A BUY` "chip in for a card" · `PASS A WEAPON` "fee ◎9" |
| `break-trade` | Summary line | Remove; the consent rule moves to the composer's last line | "■ P3 has to say yes · weapons 2 → 3" |
| `break-ready` | Big button, "Waiting on the team…" | Remove (the header button is READY). The body is the checklist only, own data per player | P1: `◎ 1,284 unspent → SHOP` · `4 picks waiting (carry over) → PICKS`. Nothing to warn: `Nothing left to do.` |
| `break-ready` | Next wave, 1P | One line above the checklist (moved from the header) | `Next: W4 · ⬡ HOLD` in `type.title` |
| `break-ready` | Nudge | The countdown shows once, in the strip | banner `Everyone else is ready` · strip `Waiting on ■ P3 · 0:12` |
| `break-prep` | Header and tabs | Remove ◎, all tabs and the strip. The start label takes the tab row; keep the top line and READY | `STARTING IMPLANT · 1 of 2` |
| `break-prep` | Cards, line under | What it does, in words; the slot only once (as the value). Remove the sentence below | "Your hits slow enemies." · `ARMS` |
| `hud` | Objective box | Remove row 0 (wave, biome, reward) and the 5 pips. Resize to ≤ 512 × 80 | `▦ VENTS 2 / 5 SHUT` + limit track + chip |
| `hud` | Corner panels | Remove the character name (shape + "P1" stay) | — |
| `hud` | World marker | Remove "REVIVING"; the arc and ■ show it, and P2's panel has the word | — |
| `hud` 1P | Build strip | Remove by default (choice S-c); the setting stays | — |
| `hud` | First-element hint (4P: P4) | 360 px wide at every count. 2 lines at 100%, 3 at most, never "…". One element icon | "Shock · Chain. Two elements on one enemy react." |
| `vote` | Branch cards | Remove "REWARD", limits, prize rule and arena. No chip when there's no modifier. If failing loses the prize, say so in the reward text | `⊛ HUNT` / goal / `Elites +1` / `★◎ SPECIAL SHOP` / "Rare offers at the next shop; one per player." |
| `vote` | Top strip | Title + timer only | — |
| `vote` | Player row | State without the wave name (the pips on the card show it) | `✓ voted` · `◌ choosing` · `» later` · last call: `waiting on you` |
| `vote:2` | Last call | 4P only (1P has no timer). Remove the subtitle | `LAST CALL` + timer |
| `pause` | Help line, hints | Help line only on NOTE, RESTART and ABANDON. Remove "Move" | Ⓐ Select · Ⓑ Resume · View Tips |
| `pause-builds` | Whole page | Follows the new Breakdown at every count (same draw code). 1P: the 100 px of extra height goes to the weapons, figure and stats | — |
| `pause-builds` | Strip; left or dropped player | Reword; say it once | `BUILDS` · `Controller disconnected · build kept` |
| `results` | Track | Remove "waves 6 / 7 · 1 failed" (the track shows it) | — |
| `results` 1P | Your build | Weapons + strain rings. Implants, serums and items → Ⓨ Build | hint `Ⓨ Build` |
| `results` 1P | Research | Keep the amount, the next unlock and the challenge. The 5 lines and the total → Ⓧ | `+91` · "Next: Overclocked · ready in the LAB" · hint `Ⓧ Research` |
| `results` 1P | RUN STATS | 3 rows here; all 6 on the last page of Ⓨ Build (as at 2P+) | Damage dealt · Kills · Best weapon |
| `results` 4P | Band and columns | Remove "Total", "Ⓧ Research for the breakdown", the body figure and "Lv · implants". Empty slots draw nothing. The bottom bar loses Ⓨ and Ⓧ (each column has them) | — |
| `break-trade:2`, `break-ready:2`, `pause:2` | whole page | Remove: they compared options you've already decided (C2–C4) | — |

**Fixture fixes** (`mockups.json`; the old values contradicted each other): P1 holds Mines **T2** and the shop's Mines is **T2 ◎59**, so both "FUSE READY" and "→ combines to T3" are true · P1's shop focus moves to that card; Spitter's ribbon is `FULL · sell one first` (4 of 4 held) · P2's replace swaps LEGS for LEGS: "You lose: Spring Tendons · Myo 2 → 1 · Myo 2-set OFF" / "You gain: Frost Treads · Cryo 1" · P3's implant offer is Ocular Graft (HEAD, completes Graft 2) · Max HP's source is picks, not the Myo set · P4's hint uses Shock, which they own. The Breakdown needs more: see "Fixture for the Breakdown" in §5.2.

**Kit changes:** `Card` wraps `detail` to ≤ 3 lines and takes an optional element icon. `BuildStrip` takes what to show (weapons, body + strains, nothing) and covers 1P. BuildRail and TipLine-by-default are no longer needed. The Breakdown adds `Medallion`, `StatTile` with `SourceBar`, `SlotCard`, `DetailPanel` and a `Linked` state (§5.2).

### S.5 Live build notes (for N2, or sooner)
- **BUG-0013:** `BreakScreen.cs` draws two lines near the price: the ribbon's divider (`Ribbon`), and a deliberate strike-through when you can't afford the card (`ShopCard`). Remove both.
- **Hint cut-off:** `WaveHud.Hint` stops at 4 lines of 308 px, and today's text needs more. Changing the row in `hints.json` to "{glyph} {element} · {verb}. Two elements on one enemy react." fixes it with no code.

### S.6 Choices for the user
**Decided 2026-12-22 (user: "Yes"): S-a (a) · S-b (a) · S-c (a) · S-d (a) · S-e (a).** The table keeps the options for the record.

| # | Choice | Options | Recommendation |
|---|---|---|---|
| S-a | READY is both a tab and a button. You asked for the button on 2026-11-13 (F17) and approved the checklist on 2026-12-21 (C2) | (a) one READY: the header button, which opens the checklist · (b) keep both | **(a)**: keeps both things you asked for, and a tab fewer |
| S-b | Tips line on a new controller | (a) starts off; turn on in character select or pause · (b) starts on, as now | **(a)**: hold View explains more, and a first break still points to it |
| S-c | 1P build strip during waves | (a) off by default · (b) on, as now | **(a)**: you can't change your build in a wave |
| S-d | Your weapons on PICKS. The 2026-12-12 review counted "weapons always visible" as one of your needs | (a) on SHOP, BUILD and TRADE only; on a mutation pick, Ⓨ names the weapons it affects · (b) on PICKS too, as now | **(a)**: stat picks don't need them |
| S-e | Strain names on the Breakdown | (a) the medallion is a symbol; its name shows when it's focused, or while View is held · (b) the name always sits under each medallion (up to 8 more texts, and medallions shrink from 72 to 48 px) | **(a)**: fewer words, bigger symbols. Pick (b) if you find yourself focusing rings just to learn their names |

---

## 0. Rules for every mock-up
| Rule | Value |
|---|---|
| Canvas | 1280 × 800 design space (Deck 1:1). All rects below are design px. `safe.menu` content box x 38–1242, y 24–776; `safe.hud` x 64–1216, y 40–760 |
| Tokens only | colours, type (`type.min` 22 · body 24 · label 26 · num 30 · title 36 · display 48), space 4–48, radius, stroke. No literal sizes. The 22 px floor holds at every count and text size |
| Players | colour + shape always: ● P1 blue · ▲ P2 amber · ■ P3 mint · ◆ P4 violet. Owner colour only as lines, frames, brackets, shapes; panel text white/grey |
| Input | controller-first. Each player's hint bar uses their own device. The mock cast mixes devices on purpose: **P1 Steam Deck · P2 Xbox pad · P3 keyboard + mouse · P4 PlayStation pad** |
| Run moment | Containment (Biome 1) on ◈ NORMAL. W3 was a Lockdown with ⇄ Exchange (chosen at choice point 1). Break after W3 = the Exchange break. Break after W4 = choice point 2 (vote). Run time ≈ 11:40 at W3 |
| Each page | renders 1P and 4P; 2P / 3P only where §-noted. Contact sheet: [1P 100%] [4P 100%] / [4P 115%] [4P greyscale] (§13) |
| Text size (Q-182) | 130% applies at 1P–2P and on screens with no players joined (title, menu, Lab, Settings, Help from the menu). **At 3–4P everything renders at most 115%**, so 3–4P risks are judged at 115%; 130% risks are judged at 1P and 2P. The 2026-12-20 sheets show a [4P 130%] cell: read it as over-stress, not a requirement |
| Legend | `Comp(state)` = kit component from `Kit.cs` in that state. **GAP:** = no kit component yet (list in §13.3) |

### 0.1 Chrome grammar shared by every full-screen page (new: today each screen places its own)
| Band | Rect | Component |
|---|---|---|
| Backdrop | full window, bleeds | `Backdrop` (surface.0 + 1 px grid) on title, menu, Help, Settings, Lab, Playtest, select, results, PREP. Later breaks use `scrim.break` over the frozen arena instead |
| Title row | x 38–1242, y 24–72 | caps title `type.title` left · context right (totals, ready list, timer) |
| Rule | y 88, 1 px `line.rule` | — |
| Body | y 100–728 | per screen |
| Help line | y 704–728 | `type.body` `text.2`: one line about the focused thing |
| Hint bar | y 744–776 | `HintBar` (device glyphs, drop order View → LB/RB → trailing) |
- Per-player screens (break, select, vote, results) swap the single hint bar for one `HintBar` per `PlayerFrame`.
- Lab-look restraint: corner ticks on **shared** frames only (menu, Lab, pause, modals, the vote board). Player-owned frames keep the plain 2 px owner line (Choice C1).

---

## 1. Title and main menu (`mockup/title`, `mockup/menu`, `mockup/menu-playtest`)
**Purpose:** the way in and the way home. Start a run in one press. Any device drives (Q-105). No players exist yet.
**Mock state:** home with 4 devices connected (Steam Deck, Xbox pad, PS pad, Keyboard). PLAY is focused. LAB shows "🔓 2" + NEW. PLAYTEST shows (TEMP badge). Toast "Controller connected" (PS pad, 2 s).

| Region | Rect | Component (state) |
|---|---|---|
| Version | right-aligned x 1242, y 24 | text `type.min` `text.off` "v0.4.0 · N1 · 1a2b3c4" |
| Device chips | right-aligned, y 56–88 | 4 × **GAP: DeviceChip** (pad glyph + "Steam Deck"); newest one framed for 2 s |
| Toast | x 440–840, y 96–136 | `Toast(shared)` |
| Wordmark | x 80, y 136 | "EVOLVE" 96 px (**GAP: token `type.wordmark`**; display is 48) |
| Rows | x 64–424, y 328 + 60·i, 360 × 52 | 6 × `ListRow`: PLAY (focus) · LAB (`Chip(Count) "🔓 2"` + `Chip(Status) NEW`) · PLAYTEST (`Chip(Status) TEMP`) · HELP · SETTINGS · QUIT (`HoldButton` when focused) |
| Right area | x 560–1242, y 120–700 | backdrop only (Choice C6) |
| Help line · hints | y 708 · y 744 | "Join and pick your subjects · 1–4 players, one screen" · `HintBar`: Ⓐ Select · ✥ Move (glyphs of the last device that sent input) |
- **1P vs 4P:** identical (no player panels). "4P" = 4 device chips. **Title:** wordmark centred y 236, "Press any button" `type.title` y 520 (1 Hz pulse, static with reduced motion), sub-line `type.min` y 572, version bottom-right.
- **Playtest page (light, dev only):** list x 38–398 (`ListRow` × 9) + pane x 430–1242 (TextBlock: TRY / WATCH FOR). The TUNING & TOOLS sub-page isn't mocked.

**Redesign delta**
- Grid `Backdrop` replaces the vignette. Rows, badges and the hold ring come from `ListRow`, `Chip` and `HoldButton`. No change to layout or rows.
- The LAB row gets a `Chip` NEW plus a 🔓 count instead of today's drawn text.
- Everything else: **no change** (§18 as built).

**Risks at 130%:** 6 rows at a 60 px pitch with the help line run to y 728. At 130% the row box grows to 64 px, which pushes the help line onto the hint bar. Proposal: at 130% the wordmark steps to 72 px and the rows start at y 300. 5 device chips at 130% ≈ 800 px collide with the wordmark column, so a 5th chip shows as "+1".

## 2. Character select (`mockup/select`, sub-page `:2` = launch-size roster)
**Purpose:** join, pick a subject and ready up, all players at once. The run launches itself after a countdown that names the difficulty (Q-090).
**Mock state, 4P:** ● P1 (Deck) ready as Baseline · ▲ P2 (Xbox) browsing Bulwark · ■ P3 (KBM) hovering a locked Sightline (challenge-locked, progress 1/2) · ◆ P4 (PS) in the Details modal on page 2 of Cryo Failure. Top strip: "waiting on ▲ P2 ■ P3 ◆ P4". **1P:** P1 browsing Triage, Tips OFF (the new default, choice S-b), 3 join columns (only the first one invites). **`:2`:** 20 dummy roster tiles in two rows of 96 px.

| Region | Rect | Component (state) |
|---|---|---|
| Top strip | x 38–1242, y 24–72 | title "SELECT SUBJECTS" `type.title` · `ReadyBar(4 joined, 1 ready)` centre · run bar `Chip(Difficulty) "◈ NORMAL"` + "≡ Run setup" right |
| Roster | centred, y 112–312 | 6 subjects + Random = 7 × **GAP: RosterTile** (Portrait + role icon) 120 px; `Bracket` per slot at a fixed corner (P1 TL, P2 TR, P3 BL, P4 BR). Locked = silhouette + `lock` glyph |
| Columns | 4 × 295 × 456 at x 38 / 341 / 644 / 947, y 320–776 | `PlayerFrame`: P1 Ready · P2 Active · P3 Active (locked card) · P4 Active + `Modal(in-panel, page 2/3)`. 1P: P1 Active + 3 × `PlayerFrame(Empty)` |
| Column body | inside each frame | header (shape, "P1", device glyph, ready chip) · Portrait 128 · name `type.num` + role · stat mods `StatDelta(Inline)` ≤ 3 · rule `TextBlock` · Tips row `Stepper("Tips", OFF)` · weapon line (mode badge + **GAP: ElementMark**) · "Leans: ◯ Cryo strain" (**GAP: StrainMark**) · `HintBar` |

- **Focus start:** each slot's bracket on its last character (Baseline for a new slot). **Hints:** browsing "Ⓐ Ready · Ⓨ Info · Ⓧ Ctrl · View Tips" · ready "Ⓑ Not ready · Ⓨ Info" · locked "Ⓨ How to unlock" · P3 shows key caps (Enter, Tab, L).

**Redesign delta**
- Grid `Backdrop` replaces the vignette. Columns become `PlayerFrame` (its Empty state is the join prompt, its Ready state the ✔ frame). The strip's ready list becomes `ReadyBar`.
- **Floor fixes:** the Tips label and the unlock-goal line are drawn at 20 px today (`SelectScreen.cs` TipsRow, goal text). Both go to `type.min` 22.
- The Tips row becomes a `Stepper` (ON/OFF), so it reads as a setting rather than a sentence.
- Rows 2–6 and the modals: **no change** (§6, §19.6, §20.3 and round-3 Tips as built).

**Risks at 4P / 115% (Q-182 cap):** a 295 px column holds name + role + 3 stat lines + rule + Tips + weapon + leans. If it doesn't fit, the rule moves to "Rule → Info" and the stat mods to "+n more → Info" (built). Check that the role word ("BALANCED") still fits in the header. The `:2` roster at 96 px tiles with 4 brackets: each bracket shape must stay ≥ `icon.min` 22.

## 3. In-wave HUD (`mockup/hud`, sub-pages `:2` boss, `:3` wave intro)
**Purpose:** during a wave, show only what changes decisions: own HP, the objective and its limit, currency, revives. Weapon readiness lives on the model, not the HUD (user, 2026-11-06; aim cues per Issue 23).
**Background:** a static PNG of a real Cellblock wave, captured from the build (**GAP: mock backdrop capture**, §13.2). In-world widgets are drawn in 2D at fixed points.

**Mock state, `:1` (4P, W3 Lockdown):** row 1 "▦ VENTS 2 / 5 SHUT" · row 2 limit track past ◆, chip "◎ +4 ▼ · 0:03" · "⚕ ×1". P1: HP 84/120, ◎ 1,284, ⇧4. P2: OUT, being revived by P3 (arc at 60%; "REVIVING" in P2's panel only). P3: HP 18/90, low pulse. P4: the first-element hint by its panel ("Shock · Chain. Two elements on one enemy react."). One edge pointer to an open vent at the right edge. Damage numbers on Own only (the 3–4P default). Aim cues: P1 live laser + tip reticle, P4 idle AUTO ring + lock brackets.
**1P:** P1 only, top-left panel, second-wind pip ready, no ⚕ counter, no build strip (choice S-c). HP shows twice on purpose: a bar at your character, where you look, and the number in the corner.

| Region | Rect (`safe.hud`) | Component (state) |
|---|---|---|
| Corner panels | 236 × 80, at x 64 / 980, y 40 / 680 (1P: top-left only) | **GAP: HudPanel**: plate `surface.panel` 78%, 4 px owner bar, shape + "P1" (no character name), `Meter` HP + number, coin + ◎, ⇧n, 3 px XP line · states normal · low (pulse; hatched with reduced motion) · OUT · REVIVING (mini bar) · LEFT |
| Under a panel | panel x, +8 px (above it for bottom panels) | recap `Chip` (`:3` only) · first-element hint, 360 px wide, ≤ 3 lines, never "…": `TextBlock` `type.min` + 1 element glyph · 1P build strip only if the setting is On |
| Objective line | centred, ≤ 512 × 80, y 40 | **GAP: ObjectiveLine + LimitTrack** (◆, fade ticks, ┊, ✗; bonus or fail chip) + `Chip(Count) "⚕ ×1"` right of row 1 |
| Boss block (`:2`) | centred, ≤ 590 × 120, y 40 | **GAP: BossBlock**: Lockdown AI, phase 2/3, "SYNC 1 / 2 · 0:02", zone map, limit track, fail chip "✗ WITHDRAWS IN 0:18" |
| In world | at each character | identity/dash ring, in-world HP bar 42 × 8 (P1, P3; P3 pulsing), revive marker + channel arc (P2) with P3's shape on the ring, aim laser and reticle (P1), AUTO ring (P4): all **GAP: world widgets drawn in 2D** |
| Edge pointer | right edge inside `safe.hud` | **GAP: EdgePointer** (vent glyph + ▶ notch, hostile frame) |
- **Focus / hints:** no focus, no hints in waves (§3). `:3` intro: "WAVE 3 · LOCKDOWN · Shoot vents until they shut" `type.title` centred, plus one recap `Chip` per player ("★ Myo 3", "☆̸ Cryo 2", "▣ Coilgun").

**Redesign delta**
- **Floor fixes:** the corner shape is 20 px and the coin glyph 16 px today; both go to `icon.min` 22. The HP number goes 22 → `type.label` 26 Bold (priority 1). The panel grows 72 → 80 px tall.
- The corner panel becomes one kit component (HudPanel) with every state in the gallery. It loses the character name.
- Objective line: loses row 0 and the pips (Pause has the wave, biome, reward and limits). Limit track and boss block move to kit components with **no visual change** (§11, §13 as built).
- Revive marker: loses its word. HP bar, aim cues, recap chips: **no change**.

**Risks (4P at 115%, 1–2P at 130%):** the corner panel is 22% × 11% at 130% (≈ 282 × 92). It must clear the 512 px objective box: 64 + 282 = 346 < 384 = 640 − 256, OK. The boss block (590 px) at 130%: 640 − 295 = 345 < 346, a **1 px collision with the top-left panel at 1–2P**, so the boss block caps at 576 px at 130%. At 3–4P the panel stops at 115% (20% × 10% ≈ 256 × 80): 64 + 256 = 320 < 345, clear. The first-element hint over a bottom panel grows upward into the play area: 2 lines at 100%, 3 at most at any text size. Own-only damage numbers at 4P: check the P2 revive scene for clutter.

## 4. Level-up and PICKS (`mockup/break-picks`)
**Purpose:** spend level-ups (stat / mutation, alternating) knowing what each card does to your build. The in-wave side is the corner panel's ⇧n only (no popup: pillar 1). **No in-wave change.**
**Mock state (break after W3, stress worst case):** see §5.0 for the cast. P1: a stat pick, card 1 focused ("Support power +12%"), now → after under the cards. **P2: implant replace confirm** (Spring Tendons → Frost Treads, "You lose: Spring Tendons · Myo 2 → 1 · Myo 2-set OFF", `HoldConfirm` at 40%). P3: a mutation pick, serum card focused with a trade-off ▼ line; the implant card's ribbon says "★ Graft 2: set ON". P4: "No picks waiting · next at Lv 22" (empty state, no Reroll).

| Region (1P) | Rect | Component (state) |
|---|---|---|
| Panel | x 26–1254, y 14–786 (content 38–1242 × 24–776) | `PlayerFrame(Active)`, no name |
| Header | y 30–66 | shape, "P1" · right: ◎ 1,284 · READY button 132 × 36 at x 1110 (`ListRow` as a compact button; the only READY, S-a) |
| Tabs | x 38–1242, y 80–112, LB / RB glyphs at the ends | `Tabs`: PICKS ⇧4 (current) · SHOP · BUILD ⛓2 (2P+ at an Exchange: + TRADE 1) |
| Cards | x 38–1242, y 128–388 | 3 × `Card(Stat)` 393 × 260 (focus on card 1): kind word, name, "+12%". Serum / implant: kind word, name, what it does ≤ 3 lines, ▼ line, slot, set ribbon |
| Reroll · focus lines | y 404–444 · y 464–524 | `ListRow` "↻ Reroll ◎4" · 1 description line + `StatDelta(Inline)` "Support power 0% → +12% ▲" |
| Strip | y 664–712 | mutation picks only: **GAP: BuildStrip** (body figure + strain rings with pips) |
| Hints | y 735–768 | `HintBar`: Ⓐ Pick · Ⓨ Details · View Breakdown |
- **4P quadrant** (596 × 352 at x 38 / 646, y 24 / 424; shared strip y 382–418): header · tabs · 3 × `Card` 185 wide · Reroll + 1 focus line (the change) · strip as above · `HintBar` (≤ 4 actions, LB RB "Tabs"). P2's replace confirm = `Modal(in-panel)` 580 × 272 at quadrant + (8, 42) with `HoldButton(irreversible)`: hazard edge, losses on page 1.
- **Focus start:** PICKS card 1 (an offer waits).

**Redesign delta:** the cutting pass (S.4): no rail, no tip line, no pick label, wider cards that say what they do. Kit port: `Card` serum pill / implant square + band, `Tabs` badges, `HoldButton` irreversible variant (hazard-stripe edge, new on the replace confirm).

**Risks at 4P / 115%:** 4 tabs in 572 px at an Exchange (C3 (a) glyph tabs only if the probe finds no room). What a mutation does may not fit a 185 px card: then it's on the focus line. Implant card names ("Synapse Relay") take 2 lines at 185 px. If the replace modal pages (1–2P at 130%, or 4P at 115%), losses stay on page 1 (rule).

## 5. The break: SHOP, BUILD + fusion, Breakdown, TRADE, READY, PREP
### 5.0 Shared fake data (stress fixture worst case)
Built from `game/fixtures/ui-stress/stress.json` (names, 30 weapons, 18 stats, 8 strains) plus the break additions in §13.2. All four players are on the same tab in each page, each in a different state, so one sheet compares the states.
| | P1 ● "Baseline Subject 07" (Deck) | P2 ▲ "Overclocked Bulwark" (Xbox) | P3 ■ "Triage Medic" (KBM) | P4 ◆ "Sightline Marksman" (PS) |
|---|---|---|---|---|
| ◎ · Lv · picks | 1,284 · 23 · ⇧4 | 412 · 22 · ⇧1 | 96 · 22 · ✓ | 12 · 21 · ✓ |
| Weapons | Gravity Well Projector E2 (hybrid, Evolved) · Cryo Grenade Launcher T3 (aimed, own Cryo) · Proximity Mine Layer T2 (auto, filled Cryo ← Coolant Serum) · Overclocked Minigun E1 | Bioluminescent Spitter T1 · Acid Sprayer T2 · Thermite Gauntlet T2 · Marksman Carbine T3 | Swarm Hive T3 · Leech Tendril T2 · — · — | Railgun T2 · Tesla Coil T2 · Security SMG T1 · Flare Pistol T1 |
| Implants | HEAD Synapse Relay · ARMS Cryo-Lattice · TORSO empty · LEGS Spring Tendons | 4 / 4 | 1 / 4 | 0 / 4 |
| Strains | Myo 3 · Cryo 2 · Volt 2 · Neural 1 (4 rings) | 3 rings | 1 | none |
| Crafts | READY NOW: ⛓ fuse Cryo GL T3 + Mines T2 → Cryo Minefield (fee ◎96); FEED Minigun E1→E2 · ONE STEP: Cryo GL T4, needs another T3 (recipe hints: Ⓨ on a weapon) | READY NOW 1 (preview open) | none | none |

### 5.1 SHOP (`mockup/break-shop`; also renders 2P and 3P)
**Purpose:** buy weapons and items with your build in view; compare an offer with what you own without leaving it.
**Mock state:** offers: Bioluminescent Spitter T1 (aimed, Toxic icon, ◎38, ribbon "FULL · sell one first") · **Proximity Mine Layer T2 (focus, ◎59, "→ combines to T3")** · ITEM Coolant Reservoir ◎55 "Cryo weapons deal +10% damage." · ITEM Riot Vest ◎60 🔒 "+2 armor, +8 max HP." The strip outlines the held Mines. P2 in a weapon detail `Modal` page 1/2 (◀▶ neighbours) with its "With your build" rows. P3 can't afford 3 of 4 cards ("⊘ need 41"). P4 "Loadout full · sell first" `Toast` after a blocked press. **2P:** halves 596 × 708, 36 px top strip. **3P:** shared BR quadrant = next wave (`type.title`) + `ReadyBar` large, nothing else.

| Region (1P) | Rect | Component |
|---|---|---|
| Cards | x 38–1242, y 128–388 | 4 × `Card` 292 × 260 (Aimed notched, Auto rounded, Item ×2 with what they do; Locked; ribbon). No line touches the price (BUG-0013) |
| Buttons | y 404–444 | `ListRow` "↻ Reroll ◎4" + `ListRow` "+1 second wind ◎80" (only when offered, as §22.2) |
| Focus lines | y 464–524 | 2 lines: what it does · what changes ("≈ 22 → 33 DPS (est.)", or `StatDelta(Inline)` for an item) |
| Strip | label y 636 · cells y 664–712 | "YOUR WEAPONS" · 4 cells 292 × 48 (mode icon, short name + tier, element icon; outlined when the offer touches it) |
| Hints | y 735–768 | `HintBar`: Ⓐ Buy · Ⓧ Lock · Ⓨ Details · View Breakdown |
- 4P: 4 × `Card` 137 wide (short names, 1 name line, the item's short form when it fits), Reroll + charge on one row, 1 focus line, strip = 4 weapons.

**Redesign delta:** the cutting pass (S.4): no rail, no tip line, item cards say what they do, one comparison line. Kit port: `Card` states (CantAfford reason chip, Locked, ribbon priority), `Toast(per-player)`.

**Risks:** "Bioluminescent Spitter" at 137 px → short "Spitter" (data `short`); a price of 4 digits plus a ribbon on a small card; the longest item text (72 characters) needs 3 lines at 292 px and drops to the focus line at 130%.

### 5.2 BUILD, fusion and the Breakdown (`mockup/break-build`, `mockup/break-breakdown`)
**Purpose:** see the build, do crafts (combine, fuse, feed, sell), and open the detailed Breakdown.
**Mock state, BUILD:** P1 focus on the Cryo GL tile. The `CraftBracket` joins Cryo GL + Mines (lines only). The craft list shows READY NOW (2) and ONE STEP AWAY (1). **P2 in the fusion craft preview** (`Modal` + `HoldButton(irreversible, 50%)`: "→ ⟳ AUTO · CRYO MINEFIELD · EVOLVED", "Uses both weapons: 4 → 3 slots", "◎412 → ◎316", "Can't be undone."). P3 and P4: the empty state "Nothing to combine yet."
**Mock state, Breakdown:** 1P: focus on Cryo (the default), so Cryo-Lattice, Coolant Serum, Mines and Freeze duration are lit and the rest is dimmed. `:2` 1P: focus on Max HP, Adrenal Serum lit. 4P: P1 BODY (focus Cryo) · P2 STATS (focus Armor) · P3 WEAPONS (focus Swarm) · P4 BODY, empty (focus HEAD). `:2` 4P: P1 WEAPONS (focus Mines) · P2 BODY, 4 implants (focus Myo) · P3 STATS, empty · P4 WEAPONS (focus Tesla).

| Region (1P BUILD) | Rect | Component |
|---|---|---|
| Tiles | x 38–1242, y 160–246 | 4 × `Tile` 292 × 86 (Evolved double frame, mode badge, tier, ElementMark solid/hollow) + **GAP: CraftBracket** above, no label |
| Craft list | x 38–1242, from y 262 | group labels (caps) + `ListRow` × ≤ 7 (READY NOW, then ONE STEP AWAY; the fee is the row's value; "+n more" when it runs over) |
| Strip | y 664–712 | **GAP: BuildStrip**: body figure + strain rings with pips, no words |
- 4P: tiles 4 × 137 × 81 · craft rows as fit (≤ 3) · strip as above.
- **Hints:** BUILD "hold Ⓧ Sell ◎42 · Ⓐ Preview · Ⓨ Details · View Breakdown" (2P+: LB RB) · preview "hold Ⓐ Fuse · Ⓑ Back" · Breakdown 1P "Ⓑ Back", 3–4P "Ⓑ Back · LB RB Page" (+ "Ⓨ More" at 115%).

#### The Breakdown: a character sheet
Everything you own has a fixed place and a shape. The stick moves the focus over all of it; one panel at the bottom puts the focused thing into words; whatever feeds it lights up. No section labels and no sentence lists.

```
BREAKDOWN · Baseline Subject 07 · Lv 23
[weapon ]                 ( O )---[HEAD card]     [Max HP ][Armor  ]
[weapon ]  [ARMS card]---/|   |\                  [Atk spd][Crit   ]
[weapon ]                 |   |---[TORSO dashed]  [Freeze ][Jumps  ]
[weapon ]  [LEGS card]---- | |                    [Reach  ][Move   ]
     (medallion)  (medallion)  (medallion)  (medallion)
(serum)(serum x2)(serum)(serum)     [item][item x2][item]
[ detail: the focused thing, in words                               ]
```

**1P build table** (modal x 38–1242, y 120–716; body x 54–1226, y 171–708)

| Part | Rect at 100% | Component | What it shows |
|---|---|---|---|
| Weapons | x 54–270, 4 × 216 × 67 at y 176 / 251 / 326 / 401 | `Tile`, new `pips` option | mode icon, short name (`type.label`), element icon. Row 2: one 12 px pip per tier, no "TIER 3" text; Evolved = double frame + its glyph before the pips. Empty slot = dashed, no text |
| Figure | x 486–646, y 176–468 | **GAP: BodyFigure** | filled part solid, empty part dashed |
| Slot cards | 176 × 68. HEAD x 670, y 176 · TORSO x 670, y 268 · ARMS x 286, y 232 · LEGS x 286, y 372 | **new `SlotCard`** | strain ring 22 px over the implant's name (`type.min` Bold). A 2 px `line.frame` line runs from the card to a dot on its body part, drawn over the figure. Empty = dashed card, no text |
| Strains | x 54–846, y 480–556, one equal cell each (up to 8) | **new `Medallion`** 72 px | strain glyph 36 px inside a ring cut into one segment per piece of the largest set (3 today): filled = thick, missing = thin outline. A 22 px ★ at the top right when a set is on. Only strains you have |
| Stats | x 862–1226, 2 columns × 4 rows of 178 × 89, gap 8, from y 176 | **new `StatTile`** | name (`type.min`), value (`type.num`), then the source bar, 162 × 10. Changed stats only, in registry order |
| Serums, items | one row, y 568–596, from x 54; 8 px between chips, 24 px between the groups | `Chip`: serum = pill with its strain glyph, item = square outline | short name, `×2` when stacked |
| Detail | x 54–1226, y 606–708 | **new `DetailPanel`** | glyph 40 px at x 70 · name (`type.label`) at x 126, y 614 · "From …" right-aligned on the same line (`type.min`, `text.2`) · two lines (`type.body`) at y 645 and 673 |

**The source bar.** Pieces follow a fixed order (base, character, picks, serums, implants, sets, items), sized by amount, at least 12 px, 3 px apart. Seven patterns can't be told apart at 10 px from a couch, so there are three fills; the detail panel names each source.

| Fill | Means |
|---|---|
| Outline | base and character: what you started with |
| Solid | your stat picks |
| Striped | serums, implants, sets, items: things on this page, which light up |
| Dashed outline, after the end | only counts sometimes ("while you aim"); not in the number |
| ▼ (22 px) at the right of the value | something is lowering this stat |

**States.** Focus = the usual 3 px white frame. **Linked** = 2 px `text.1` frame + a filled 10 px dot on its top edge (on a medallion, an outer ring + dot); its slot line and body part turn `text.1`. While anything is linked, the rest dims to `text.2` text and `text.off` icons. Nothing linked = nothing dims. The change is instant and nothing pulses, so reduced motion looks the same.

| Focus on | Lights up |
|---|---|
| Strain | the implants and serums that count toward it, weapons one of them gave an element, stats its active sets change |
| Stat | every serum, implant, item and strain set in its sources (picks and base have nothing to light) |
| Implant or serum | its strain, the stats it changes, the weapons it gave an element |
| Item | the stats it changes, the weapons it applies to |
| Weapon | the mutation that gave its element, the items that apply to it |

All of this is in the sim today: `StatSources` (kind and id per source), `FillSourceOf`, `StrainCount`, active sets, each mutation's strain, and item filters against a weapon's tags. No new rules.

**Input.** Stick or d-pad: nearest thing in that direction; mouse: hover. Ⓑ or View closes. Ⓐ does nothing. **First focus:** the strain one piece short of its next set (highest count first, then registry order) → any strain → first implant → first weapon.

**When there's more than fits:** the block shows a full window and ends in `+n`; pushing past the end brings in the next ones. Same rule for stats, chips and strains. No page buttons at 1P.

**Detail text (1P, from the fixture)**

| Focus | Name | From | Line 1 | Line 2 |
|---|---|---|---|---|
| Cryo (default) | `★ Cryo · 2 of 3` | `From Cryo-Lattice · Coolant Serum` | Freezes you cause last 30% longer. | Next (3): frozen enemies take +20% damage |
| Max HP (`:2`) | `Max HP 140` | — | Base 100 · picks +60 · Adrenal Serum ×2 ▼ −20 | — |
| Attack speed | `Attack speed +30%` | — | Adrenal Serum ×2 +30% | Sometimes: Overclock Serum +25% above 50% HP, −15% below |
| Mines | `Proximity Mine Layer · T2 · Auto` | `Cryo from Coolant Serum` | Mines drop behind you and burst on contact. | — |
| TORSO, empty | `TORSO · empty` | — | The next torso implant goes here without replacing one. | — |

**4P quadrant table** (P1; add 608 to x for P2 and P4, 400 to y for P3 and P4). Modal x 46–626, y 67–330; three pages on LB / RB. The title names the page and the focused thing, so the detail line doesn't repeat it.

| Page | Rects at 100% |
|---|---|
| BODY | slot cards 140 × 58, ring beside the short name: ARMS x 62, y 134 · LEGS x 62, y 200 · HEAD x 298, y 118 · TORSO x 298, y 188 · figure x 214–286, y 118–250 · medallions 48 px, 3 columns × 2 rows, x 454–610, y 118–258 |
| WEAPONS | tiles 2 × 2 of 270 × 50, one row each (mode, short name, pips, element): x 62 / 340, y 118 / 176 · chips y 230–258 |
| STATS | tiles 3 × 2 of 177 × 66: x 62 / 247 / 433, y 118 / 192; name on top, value (`type.label`) and bar side by side under it |
| all: detail | 1 px rule y 262; two `type.min` lines, y 268–320 |

- **First focus per page:** the same order, within that page. When a linked thing is on another page, that page's dot gets a tick under it.
- **Sample text:** P1 `BODY · ★ Cryo 2 of 3` / the two Cryo lines · P2 `STATS · Armor 7` / "Bulwark +3 · Myo 2-set +4" · P3 `WEAPONS · Swarm Hive T3` / "Its own Toxic." · P4 `BODY · HEAD empty` / "Your next head implant goes here." · P3 `:2` `STATS` / "Everything is at base." (no tiles) · P4 `:2` `WEAPONS · Tesla Coil T2` / "Its own Shock."
- **At 115%:** body y 128–314. The parts keep their size (y 128–274: weapon tiles 46 tall, stat tiles 68), and the detail drops to **one line** at y 282: the next set step if there is one, else what it does. Ⓨ More shows the other line.
- **2P** (`pause-builds`): a half panel is tall enough to stack the three pages, 16 px apart, over one two-line detail, so there's no paging. If that fails the fit probe at 130%, use the 3 pages.
- **1P at 130%:** detail y 580–708 · chips y 534–570 · medallions y 452–524 · weapons 4 × 59 from y 180, names at `type.min` · stats 3 rows of 107 (6, then `+n`), long stat names use a short form ("Freeze") · slot cards use short names.

**Fixture for the Breakdown** (`mockups.json`). Links only work if the parts add up, and today they don't: P1's strains count 10 pieces from 7 mutations, and Attack speed +18% doesn't match Adrenal ×2 at +15%.
- `implants.0.LEGS` → **Spring Tendons**. `strains.0` → Myo 3 ★ (Spring Tendons, Adrenal ×2) · Cryo 2 ★ (Cryo-Lattice, Coolant Serum) · Volt 2 ★ (Synapse Relay, Overclock Serum) · Neural 1 (Focus Serum). Graft and Synth go, so the BUILD and Results pages show 4 rings for P1. Strains match `content/base/mutations`.
- `serums` and `items` become per player, as `{ name, short, count, strain, does }`. P1: Coolant Serum `Coolant` · Adrenal Serum `Adrenal` ×2 · Overclock Serum `Overclock`, "+25% attack speed above 50% HP, −15% below." · Focus Serum `Focus`, "Aimed weapons gain +8% crit chance while you aim them." · items `Reservoir`, `Chip` ×2, `Lockbox`. Drop Myostatin Block. P3 keeps Reservoir and `Chip` ×2; P2 and P4 have none.
- `breakdown.stats` becomes per player, as `{ name, value, sources: [{ kind, name, amount, sometimes }] }`. P1: Max HP 140 (base 100, picks +60, Adrenal ×2 −20) · Armor 4 (Myo 2-set) · Attack speed +30% (Adrenal ×2; sometimes Overclock) · Crit chance 9% (base 5%, picks +4%; sometimes Focus +8%) · Freeze duration +30% (Cryo 2-set) · Chain jumps 1 (Volt 2-set) · Chain reach +1.5 (Synapse Relay) · Move speed +6% (picks). P2 as now. P3 and P4: none.
- `implants` entries gain `short` (Relay, Lattice, Tendons, Graft, Coil, Ribcage, Mesh) and `strain`. Weapons gain `filledBy` (Mines: Coolant Serum). `breakdown.sets` gains Neural's next step only, as now.

**Redesign delta:** the cutting pass (S.4): the Breakdown has one way in (View), recipe hints and element sources are behind Ⓨ, no rail, the body row keeps its figure and loses its words. The Breakdown is now a character sheet with links instead of text lists. Kit port: `Tile`, `ListRow`, `Modal` pages, `HoldButton` irreversible (hazard-stripe edge on the fuse preview: new, per design-system §4).

**Risks:** the Breakdown's rects are worked out on paper, not probed: watch the slot-card names at 130% and the chip row. Medallions have no names (S-e). Dimmed text must still pass contrast on the greyscale sheet. A late-run build has far more chips than the fixture: probe with 8 strains, 14 stats and 20 chips. With no body row to press, View is the only way to the Breakdown, so its hint must never be dropped on BUILD at 3–4P (drop LB RB first). A hollow striped hex at 16 px in greyscale (U6): check it on the greyscale sheet.

### 5.3 Exchange / TRADE (`mockup/break-trade`; 2P+ only, Exchange breaks)
**Purpose:** gift money, pool a buy, pass a weapon; taxed, and nothing moves until the receiver says yes.
**Mock state:** P1 in the **Pass a weapon** composer (`Modal`: Weapon `Stepper` ◀ Proximity Mine Layer T2 ▶ · To `Stepper` ◀ ■ P3 ▶ · "Fee ◎9 · ◎1,284 → ◎1,275" · "■ P3 has to say yes · weapons 2 → 3"). P2: an outgoing pool row "POOL Marksman Carbine · ◎30 + ● ◎11 ✔ + ■ ☐ + ◆ ✕ = ◎41 / 62" with expiry `Meter`. **P3: request banner** "✉ ● P1 passes you ⟳ Proximity Mine Layer T2 · Ⓐ Take Ⓧ No" (1 of 2). P4: action cards with the blocked reason "◎ 12: too low to gift".

| Region (4P quadrant) | Rect (quadrant-relative) | Component |
|---|---|---|
| Request banner | y 32–64, w 580 | **GAP: Banner with inline actions + expiry bar + "1 of n"** (today's `Banner` has none) |
| Tabs | y 68–96 | `Tabs` with TRADE ✉1 |
| Action cards | y 104–200 | 3 × **GAP: Card(Action)** 185 × 96: GIFT ◎ · POOL A BUY · PASS A WEAPON, one line under each name ("10% tax" · "chip in for a card" · "fee ◎9"; blocked = the reason instead) |
| Outgoing row · strip · hints | y 208 · above the hints · 320 | `ListRow` (Ⓧ Cancel) · 4 weapons · `HintBar` Ⓐ Open · Ⓨ Details · View |
- 2P: the same with 36 px banners. 1P: never shows. Composer amounts: `Stepper` (hold to repeat; Ⓧ all ↔ minimum).

**Redesign delta:** **no change** to the flow (§22.3 as built); the summary and tip lines go (S.4). Kit port: `Stepper` replaces the drawn ◀ ▶ pickers; banner and action card become components (gaps).

**Risks:** the banner text must fit 22 px in 580 px at 4P / 115% and in a 2P half at 130% (fallback order §22.5; never "…"). 4 tabs (Choice C3). The receiver picker with a greyed "◆ P4 left" needs the reason in words, not just grey.

### 5.4 READY and the 2P+ nudge (`mockup/break-ready`)
**Purpose:** say you're done, with the warnings seen before the press. Never forced (Q-051).
**Mock state:** P1, P2, P4 ✔ READY (P1 still shopping on SHOP, G05). **P3 last: nudged** (`PlayerFrame(Nudged)` pulse, banner "Everyone else is ready"), strip "Waiting on ■ P3 · 0:12". P3 has the header READY focused, with the checklist (Choice C2) in the body: "◎ 96 unspent → SHOP" · "1 request waiting on you → TRADE". P2 and P4: the same page with a ✓ READY header. **1P:** "◎ 1,284 unspent → SHOP" · "4 picks waiting (carry over) → PICKS".

| Region (1P) | Rect | Component |
|---|---|---|
| READY button | header, x 1110–1242, y 30–66 (focused) | the only READY (S-a): plain press, no hold. "☐ READY" / "✓ READY" |
| Next wave (1P) | x 38, y 128–172 | "Next: W4 · ⬡ HOLD" `type.title`; at 2P+ the strip has it |
| Checklist (C2 option b) | x 38–1242, y 188–388 | ≤ 4 `ListRow` warnings, each with a target tab ("→ SHOP"); A jumps there. None: "Nothing left to do." |
| Strip (2P/4P) | y 382–418 (4P) | `ReadyBar(ready[], nudge countdown)` + next wave |
- **Reach it:** RB past the last tab, or ↑ from the top row of any tab; the checklist shows while it's focused. ↓ enters the checklist; LB goes back to the tab you came from. **Hints:** Ⓐ Ready · ↓ Checklist · View Breakdown; when ready: Ⓑ Not ready · View Breakdown.

**Redesign delta:** the strip becomes `ReadyBar`. The checklist (C2) replaces the one-line summary. The READY tab and the big button merge into the header button (§19.4a), so READY is drawn once.

**Risks:** 4P nudge banner + request banner compete for the same slot (rule: the request takes it; the nudge keeps the pulse and strip line). The pulse must pass the flash lint (≤ 40% swing; 20% under flash reduction).

### 5.5 PREP (first break, before W1) (`mockup/break-prep`)
**Mock state:** 4P on the opaque `Backdrop` (no arena), top line "BIOME 1 · CELLBLOCK A · ◈ NORMAL" in the strip (1P: in the header). "STARTING IMPLANT · 1 of 2" where the tabs would be, 3 implant cards that say what they do, the slot as the value. No tabs, ◎ or strip: there's nothing to spend or build yet. **Hints:** Ⓐ Pick · Ⓨ Details.
**Redesign delta:** the backdrop grid and top line were left out of Issue 29 waiting for tokens. **Now buildable**: show them. The dimmed SHOP and BUILD tabs go (S.4). The flow is unchanged (§23).

## 6. Choice-point vote (`mockup/vote`, sub-page `:2` last call)
**Purpose:** the team picks the next wave (type + reward) on one shared board, then shops knowing where it's going.
**Mock state (break after W4, 4P):** 3 branches: ⊛ HUNT + ★◎ SPECIAL SHOP · ▦ LOCKDOWN + ⇄ EXCHANGE · ⧗ SURVIVE + — NORMAL ("plays if nobody votes"). P1 and P3 voted Hunt (leader, "▸ LEADING"). P2 is choosing (bracket on Lockdown). P4 chose later. Timer 0:14. `:2` (4P only) LAST CALL, timer 0:08, P4's row pulses with "waiting on you". **1P:** only P1's row, no timer, the 1P looked-at card with the white frame and "✔ YOUR VOTE".

| Region | Rect | Component |
|---|---|---|
| Top strip | x 38–1242, y 24–80 | title "CHOOSE THE NEXT WAVE" · timer `Meter` + digits (2P+) |
| Branch cards | 3 × 360 × 496, gaps 24, centred, y 104–600 (looked-at lifts 8 px) | **GAP: Card(Branch)** (wave glyph + type, goal, modifier chip if any, reward, what the reward does) + **GAP: VotesBand** (pips 32 px, "▸ LEADING" / "TIE") + `Bracket` × 4 (56 px arms) |
| Player row | 4 × 295 × 136 at the select column x, y 640–776 | `PlayerFrame` (no join prompt; empty slots blank) + state line + `HintBar` ≤ 2 |
- **Focus start:** each bracket on the default card. **Hints:** choosing "Ⓐ Vote · Ⓑ Later" · voted "Ⓐ Move vote · Ⓑ Clear".

**Redesign delta:** **no change** to the layout (§12 + §19.4b as built). The cards lose limits, prize rule and arena, and each player's state shows once (S.4). Pause › THIS WAVE has the limits once the wave starts. Kit port: `Bracket`, `PlayerFrame`, `HintBar`; the shared board frame gets corner ticks (shared surface, C1).

**Risks at 130% (1–2P; 115% at 3–4P):** the reward text goes to 2 lines (§12.7). 4 pips + "▸ LEADING" in a 336 px band. Wave and reward glyphs are not in the atlas yet (§13.3).

## 7. Pause, disconnect and the playtest cards (`mockup/pause`, `mockup/pause-builds`, `mockup/pause-confirm`, `mockup/disconnect`, `mockup/playtest-note`)
**Purpose:** stop the whole game for everyone. Anyone drives (Q-130). Read the wave, builds, help and settings; leave or restart on purpose.
**Mock state:** 4P in W3, opened by ▲ P2 (frame in amber, "by ▲ P2"). Playtest build, so NOTE shows: 9 rows today. Focus on RESUME with the ▲ shape at its corner. **1P:** 7 rows (no PLAYERS), "by ● P1".

| Region (proposed wide card, Choice C4 (b)) | Rect | Component |
|---|---|---|
| Scrim | full window | `scrim.modal` over the frozen world |
| Card | x 160–1120, y 64–736 | `Modal(centred)` with corner ticks, 3 px owner frame of the opener |
| Title row | y 88–136 | "PAUSED" `type.title` · "by ▲ P2" right · run line "Containment · W3 of 6 · ◈ NORMAL · 11:42" `type.min` |
| Rows | x 192–592, y 160 + 56·i (+16 px for the rule) | `ListRow` × 8: RESUME · BUILDS · NOTE (`Chip` TEMP) · HELP · SETTINGS · PLAYERS · *(1 px rule)* · RESTART RUN · ABANDON RUN; ends y 624 |
| THIS WAVE pane | x 624–1088, y 160–624 | `TextBlock`: objective in words, the limits ("◆ by 0:50 for ◎ +6 each · more enemies after 1:10 · ✗ fails at 1:40 · XP and ◎ are kept; ⇄ Exchange opens even if you fail"), the branch reward. Replaces the WAVE row (waves only; a break shows "THE BREAK": next wave + vote state) |
| Help · hints | y 640 · y 688 | help line on NOTE, RESTART and ABANDON only · `HintBar` Ⓐ Select · Ⓑ Resume · View Tips (last device) |
- **BUILDS:** each player's Breakdown (§5.2), each with their own focus: 1P the full sheet, x 38–1242 from y 24; 2P halves, no paging; 3–4P quadrants, paged with LB/RB. In a wave it opens on the same first focus. "LEFT" / "DISCONNECTED" quadrants greyed with words.
- **Confirm** (`pause-confirm`, ABANDON at 4P): `Modal` x 320–960, y 216–584 + `HoldButton(irreversible)` (hazard edge) + countdown status "▲ P2: abandoning in 2 · Ⓑ cancels".
- **Disconnect** (`disconnect`): `Modal(centred)` x 290–990, y 232–568, `Hazard` header band, the dropped player's shape 44 px, `HoldButton` "hold Ⓧ Continue without ▲ P2".
- **Playtest cards (light):** NOTE card and the after-wave pulse survey shown once each at 4P (pulse = one column per player). Dev only: kit port, no redesign.

**Redesign delta**
- **Wide card with a THIS WAVE pane** (C4): 9 → 8 rows, and the wave's goal and limits are readable at a glance with no extra page. A rule separates RESTART / ABANDON from the rest.
- NOTE gets a TEMP `Chip`, like the menu's PLAYTEST.
- The confirm card's destructive button gets the hazard-stripe edge (design-system §4).
- Cutting pass (S.4): fewer hints and help lines; Pause is now the one place in a wave for biome, difficulty, run time, reward and limits.
- Holds, countdowns, auto-pause reasons, View Tips: **no change**.

**Risks at 130% (1–2P runs; 3–4P runs pause at 115%):** today's narrow card can't hold 9 rows at 130% (pause-menu §9 planned 8 at a 66 px pitch = 528 px). The wide card fits 8 rows × 64 + the rule (528 px, y 152–680) if it grows to y 24–776 as pause-menu §9's 130% plan does; help line y 690, hints y 730. The pane text at 130% → 2 pages (Y More). Opener colour ▲ amber vs the gold pickup hue: the shape + "P2" carry it.

## 8. Results (`mockup/results`, `:2` 4P loss, `mockup/results-unlock`)
**Purpose:** close the run, show each build, start again fast. Retry · Character select · Menu (§19.3).
**Mock state, 1P win:** "CONTAINMENT CLEARED · 31:42 · ◈ NORMAL", run track "W1 ⧗✔ W2 ✕✔ ◇⇄ W3 ▦✔ W4 ⬡✗ ◇★◎ W5 ⊛✔ ♜✔ ♜✔" (run shape from data, illustrative). P1 build (Gravity Well E2, …). Research block +91, "Next: Overclocked · ready in the LAB" (the 5 breakdown lines and the total are behind Ⓧ). Challenge "Cold Storage ✔ COMPLETE". **`:2` 4P loss:** "RUN OVER · lost in W5 of Containment · 21:10", research band (2 rows), 4 columns with frozen builds, ◆ P4 "left at W4" (so RETRY is unavailable, "◆ P4 left"). **`results-unlock`:** the NEW UNLOCK card (Cryo Failure, "completed by ■ P3").

| Region | Rect | Component |
|---|---|---|
| Header | x 38–1242, y 24–112 | outcome `type.title` + **GAP: RunTrack** (wave glyph + ✔/✗/☠/·) |
| 1P body | build x 38–806, y 124–664 · research x 830–1242 | build: 4 `Tile` + StrainMarks (the rest: Ⓨ Build) · research: `Chip(Research)`, count-up `type.display`, next unlock, challenge `Meter` (the rest: Ⓧ Research) · RUN STATS: 3 rows |
| 2P+ body | band y 124–192 · columns 4 × 295, y 204–664 at select x | `PlayerFrame` (the "left" state greyed with words) + `Tile` 2 × 2 (empty slots draw nothing) + StrainMarks + `HintBar` "Ⓨ Build · Ⓧ Research" |
| Exit bar | y 688–744 | 3 × `ListRow` buttons 360 × 56 (shared focus with the last mover's shape) + hint line y 750 |
| Unlock card | x 340–940, y 250–550 | `Modal(centred)` + Portrait 128 + "Ⓐ OK" |
- **Focus start:** RETRY (CHARACTER SELECT after a subject unlock).

**Redesign delta:** kit port (`PlayerFrame`, `Tile`, `Modal`, buttons). **A RUN STATS block** (C5) on the 1P right column under research: damage dealt, kills, best weapon. **Ⓨ Build is the Breakdown sheet (§5.2)** with one more page, last, at every count: all six run stats as `StatTile`s without bars (+ HP healed, revives, ◎ spent; sample numbers). LB RB turns pages here at 1P too. At 2P+ it opens inside a 295 px column: the same three pages, with the slot cards under the figure, tiles 2 across and up to 3 detail lines. Not mocked, so N2 has to fit-check it. Build and research details move behind Ⓨ and Ⓧ at 1P, as they already are at 2P+ (S.4). Otherwise **no change** (§15, §19.3, §20.4).

**Risks:** a 4P column of 295 × 460 with 4 Evolved short names + 6 strain rings: strains collapse to the top 3 + "+3". The run track with 9 entries at 130% wraps to 2 rows (the header grows 24 px). That only happens at 1–2P; check the 4P column height at 115%.

## 9. The Lab (`mockup/menu-lab`, `:2` CHALLENGES tab)
**Purpose:** spend research data on unlocks (options, never power). Shared screen, any device (Q-105).
**Mock state:** {rd} 129. SUBJECTS tab: Overclocked affordable ({rd} 100, focused, 🔓) · Sightline challenge-locked · Triage short ("need 36") · Cryo Failure ✔ UNLOCKED + NEW. Pane: Overclocked, cost "You have 129 → 29", UNLOCK `HoldButton` at 60% fill. `:2` CHALLENGES: Cold Storage 1/2 (bar).

| Region | Rect | Component |
|---|---|---|
| Title row | y 24–72 | "THE LAB" · "{rd} 129 research data" `type.num` right |
| Tabs | x 38–758, y 100–144 | `Tabs`: SUBJECTS 1 · WEAPONS 1 · MUTATIONS 4 · ITEMS 2 · CHALLENGES 1 |
| Cards | 3 × 2 of 232 × 236 at x 38 / 282 / 526, y 160 / 408 | **GAP: Card(Subject)** (role badge + silhouette), **GAP: Card(Challenge)**; weapons/mutations/items use the existing `Card` kinds + `PageDots` "◀ 1 / 2 ▶" |
| Pane | x 782–1242, y 100–700 | name, kind, Portrait 128, `TextBlock` ≤ 6 lines, cost block, `HoldButton` 412 × 56 |
| Footer · hints | y 708 · 744 | "Every run earns research data, win or lose." · hold Ⓐ Unlock · ✥ Move · LB RB Tab · Ⓨ More · Ⓑ Back |

**Redesign delta:** grid `Backdrop`, corner ticks on the pane (shared surface). Cards use the kit's mode badge / serum pill / implant band. **No layout change** (§20.5 as built).

**Risks at 130%:** 232 px cards with 2-line names + price + state; the pane body at 130% → Y pages. 5 tabs at 130% in 720 px is OK (~140 px each).

## 10. Settings (`mockup/menu-settings`, `:2` ACCESSIBILITY with preview)
**Purpose:** global options, applied live, saved on leaving. Per-player controls are not here (select's Controls modal).
**Mock state:** ACCESSIBILITY tab. Rows: Screen shake 60% · Flash reduction On · Reduced motion Off · **Text size 130% (focused)**. Footer "Coming later: colour-blind modes · screen margin · damage numbers · character HP bars · hold or press twice". `:1` GENERAL: DISPLAY, SOUND, SCREEN & HUD, plus "Reset all settings" (hold).

| Region | Rect | Component |
|---|---|---|
| Title + tabs | y 24–72 | "SETTINGS" · `Tabs`: GENERAL · FILE · ACCESSIBILITY (x 300–760) |
| Rows | option (a) x 160–1120 · option (b) x 38–720, 48 px rows, pitch 56 | group labels (caps) + `Stepper` per row (focus, AtMin / AtMax ends) · percent rows add a 10-pip `Meter` · Reset = `HoldButton` |
| Preview (C7 option b) | x 752–1242, y 100–680 | sample `Card` + `HintBar` + a `type.body` line drawn at the focused text size; for flash and motion: a looping sample (the token twins) |
| Help · hints | y 664 · 744 | row help line · Ⓑ Back · ✥ Move · ◀▶ Change (+ hold Ⓐ Reset on that row) |

**Redesign delta:** rows become `Stepper` (today's drawn ◀ value ▶) and tabs become `Tabs`. **Option: a live preview pane** on ACCESSIBILITY (C7). The Coming-later footer lists every promised row that isn't built (Q-106 (a): hidden until supported).

**Risks at 130%:** rows grow to 64 px (`row.settings`). GENERAL has 7 rows + Reset + 3 group labels ≈ 690 px, so it **overflows at 130%** unless SCREEN & HUD moves to its own page or the rows page (Q-084 paging, never scrolling).

## 11. Help (`mockup/menu-help`, `:2` Controls page)
**Purpose:** learn the controls and the rules from data (`help.json`). No scrolling.
**Mock state:** topic "Combine & fusion", page 1 / 2, 4 blocks. `:2` "Controller › In a wave" with 9 glyph + word rows (Xbox glyphs) and the KBM topic below it in the list.

| Region | Rect | Component |
|---|---|---|
| Topic list | x 38–318, y 104–700 | group labels (caps `text.off`) + `ListRow` × 14 (focus = fill + white frame) |
| Pane | x 350–1242, y 104–700 | title `type.num` + "1 / 2" · ≤ 5 blocks (glyph 36 + heading `type.num` + 2 lines `type.label`) · controls rows: pad glyph 36 + word (**GAP: pad and key glyphs in the atlas**, Issue 20 not done) |
| Hints | y 744 | Ⓑ Back · ↑↓ Topic · ◀▶ Page |

**Redesign delta:** grid `Backdrop`, `ListRow`, pane via `TextBlock`. **No change** to topics or layout (§18.4, §21.6). Controls pages need atlas pad glyphs before they can drop the font glyphs.

**Risks at 130%:** the 14-topic list (596 px) overflows at 130% (34 → 44 px rows ≈ 770 px): the list needs pages or collapsible groups (TBD in §18.9 since M3). Blocks per page drop 5 → 3.

---

## 12. Choices (decided by the user 2026-12-21: all as recommended)
**Decided: C1 (a) · C2 (b) · C3 (a) · C4 (b) · C5 (b) · C6 (a) · C7 (b).** The table keeps the options for the record. The simplify pass keeps all seven, with two effects: C2's checklist opens from the header READY button (S-a), and C3 matters less, since the break has at most 4 tabs. Under (b) of S-a, both go back to how they read here.

| # | Choice | Options | Recommendation (= decision) |
|---|---|---|---|
| C1 | Lab-look corner ticks | (a) on shared surfaces only (menu, Lab, pause, modals, vote board); player frames keep the plain owner line · (b) on every frame, player panels included | **(a)**: at 4P, 16 ticks around four coloured frames add noise, and the owner colour + shape already says whose. design-system §4 is ambiguous here |
| C2 | READY section body | (a) today: one button + one summary line · (b) a checklist of warnings, each row jumping to the tab that fixes it ("◎ 96 unspent → SHOP") | **(b)**: it turns warnings into one-press fixes; same button, same RB RB RB A |
| C3 | 5 tabs in a tight quadrant (Exchange break; 4P at 115% since Q-182) | (a) non-current tabs show glyph + badge, the current tab glyph + word · (b) two tab rows (costs 28 px of a 352 px quadrant) · (c) hide the READY tab at 3–4P (the header chip readies) | **(a)**: keeps one row and stable positions; the tab glyphs already exist in `break-sections.json`. Applies only when the probe finds no room |
| C4 | Pause card | (a) today's narrow list (9 rows with NOTE at 2P+) · (b) wide card with a THIS WAVE pane that replaces the WAVE row · (c) two columns of rows | **(b)**: fewer rows, and the most-asked info is visible without a page |
| C5 | Results "fun stats" (user request, TBD §19.3) | (a) wait until the sim has `RunStats` · (b) reserve the space now: mock a RUN STATS block with sample numbers | **(b)**: a mock is the cheap way to decide whether it earns the space; the build waits for the sim query |
| C6 | Main menu right area (x 560–1242) | (a) empty grid backdrop · (b) a hero subject render (art) · (c) a last-run card | **(a) now, (b) once art exists**: (c) repeats results and grows stale |
| C7 | Settings preview pane | (a) rows only · (b) rows + live preview on ACCESSIBILITY (text size, flash, motion) | **(b) on ACCESSIBILITY only**: you see what 130% or reduced motion does before leaving the page (the text-size preview also says 130% shows as 115% at 3–4P, `ui-ux.md` §20.7.1) |

### 12.1 Fit findings after Q-182 (from the 2026-12-20 sheets, `sheets/index.md`)
- **No longer requirements:** the 4P-at-130% overflows (break tabs and quadrant cards/rows/tips overlapping, XP meter vs money in 4P headers, 4P TRADE cards over the tip line).
- **Still N2 fixes:** anything the probe reports at 4P / 115% (55 issues on 2026-12-20, mostly 3–4P break quadrants), plus those two non-text collisions if they also occur at 115% (N2 adds a non-text overlap check). The 3–4P quadrant budget (kit header and tabs ~30 px taller than spec, at 100%) stays an N2 fix.
- **Still 130% risks (1–2P and no-player menus):** Settings GENERAL (§10) and the Help topic list (§11) overflow; menu rows (§1); pause card (§7).

## 13. Build notes for the gallery builder
### 13.1 Pages (IDs, sub-pages, player counts)
| Page ID | Sub-pages | Counts rendered |
|---|---|---|
| `mockup/title`, `mockup/menu`, `mockup/menu-playtest` | — | 1 (device count 1 and 4 on `menu`) |
| `mockup/select` | `:2` 20-tile roster | 1, 4 |
| `mockup/hud` | `:2` boss sync · `:3` wave intro + recap chips | 1, 4 |
| `mockup/break-picks` | `:2` P2 replace confirm full size at 2P | 1, 2, 4 |
| `mockup/break-shop` | — | 1, 2, 3, 4 |
| `mockup/break-build` · `mockup/break-breakdown` | `breakdown:2` other focus and pages (§5.2) | 1, 4 |
| `mockup/break-trade` | — (`:2` removed) | 2, 4 |
| `mockup/break-ready` | — (`:2` removed) | 1, 4 |
| `mockup/break-prep` | — | 1, 4 |
| `mockup/vote` | `:2` last call | 1, 4 (`:2` 4 only) |
| `mockup/pause` | (`:2` removed) · `pause-builds` · `pause-confirm` · `disconnect` · `playtest-note` | 1, 4 (builds also 2) |
| `mockup/results` | `:2` 4P loss with a left slot · `results-unlock` | 1, 4 |
| `mockup/menu-lab` · `mockup/menu-settings` · `mockup/menu-help` | `:2` as in §9–§11 | 1 |
- Contact sheet per page: [1P 100%] [4P 100%] / [4P 115%] [4P greyscale] at 1280 × 800, through `ui-matrix` (fit probe on); 130% is probed at 1P and 2P (Q-182). Shared-screen pages (menu, Lab, Settings, Help) use [100%] [130%] / [deutan] [greyscale].

### 13.2 Fake data
- **New fixture** `game/fixtures/ui-mockups/mockups.json` (proposal), referencing `stress.json` for names, weapons, stats and strains, and adding: implants (slot, strain, own element), serums, items with counts, shop offers per player (price, ribbon, locked, can't-afford reason), pick offers (stat tier, serum or implant, trade-off line, replace losses), crafts (READY NOW / ONE STEP / HINTS with fee and refund), wallets and levels (◎ up to 4 digits), trade requests (kind, parties, amounts, expiry), vote branches (3, with registry fields), results (run track, research lines, challenge), Lab entries (6 + challenges), settings values, help topic page, the pause run line, and the cast and devices of §0. Strings are English literals until `strings/en.json` exists.
- **Arena backdrop:** one `--screenshot` of a real Cellblock wave at 1280 × 800 with the HUD off, committed as the HUD mock background (LFS), also used under `scrim.break` for later breaks.

### 13.3 Missing components and assets (gaps)
| Gap | Needed by | Today |
|---|---|---|
| **Full-screen page mode** in `Gallery` (a `PageDef` that paints the whole canvas at n players and hides gallery chrome for shots) | every mock-up | pages only flow cells into solver panels |
| HudPanel | HUD | `WaveHud.Corner` (screen code) |
| ObjectiveLine + LimitTrack, BossBlock, EdgePointer | HUD | `ObjectiveHud` (screen code) |
| World widgets drawn in 2D (HP bar, identity ring, revive marker + arc, aim laser / reticle, AUTO ring) | HUD | `WorldView`, `ReviveHud` (3D / screen code) |
| BuildStrip (weapons, or body + strains; every count; also the optional 1P in-wave strip). No BuildRail any more | break, HUD | `BreakScreen.Rail.cs`, `WaveHud.BuildStripDraw` |
| BodyFigure (Breakdown, with a lit state per part) and a kit BodySlot glyph | break, results | `Ui.BodySlot` helper, `BreakScreen.Breakdown.cs` |
| `Medallion`, `StatTile` + `SourceBar`, `SlotCard`, `DetailPanel`; a `Linked` state on `Tile` and `Chip`; `pips` on `Tile` (§5.2) | Breakdown, pause BUILDS, results Build | none; `Ui.Pips` draws the pips |
| ElementMark (solid / hollow striped hex), StrainMark (ring + pips), ReactionMark (two-colour diamond) | break, select, results | `BuildIcons` (screen code) |
| CraftBracket (joins two tiles, no label) | BUILD | `Tile(Target)` outlines one tile only |
| TipLine (only with Tips on) + Explain overlay (badges + legend) | break | `BreakScreen.Tips.cs` |
| Card kinds: Branch (vote), Subject and Challenge (Lab), Action (TRADE) | vote, Lab, TRADE | `CardKind` has weapon / serum / implant / item / stat only |
| VotesBand (pips + LEADING / TIE) | vote | `BreakScreen.Vote.cs` |
| RosterTile + Portrait (listed in design-system §7, not in `Kit.cs`) | select, Lab, results | `Portraits.cs` (screen code) |
| RunTrack | results | `ResultsScreen` |
| Banner with inline actions, expiry bar, "1 of n" | TRADE, charge buy | `Banner` is text only |
| DeviceChip (pad glyph + name) | menu home | — |
| Token `type.wordmark` (96 px) | title, menu | literal in `MainMenu` |
| **Glyphs not in `glyphs.json`:** pad and key glyphs (`pad.*`, `key.*`), wave types (⧗ ✕ ⊛ ⬡ ▦ ⇥ ♜), branch rewards (◎+ ⇧+ ▣ ★◎ ⇄), revive ⚕ / ⚕̸, role icons, body slots, ⇧ level, ⚠, ⛨, ⏸ | everywhere | drawn as font characters or screen code |
| Model-render icons for weapons and implants (`--render-icons`) | break, results, Lab | none yet: greybox (family pictogram + mode badge), so the mocks use the greybox |
- Where a gap's drawing already exists as a static routine (Breakdown figure, objective line), the builder may call it. On the pages the simplify pass changes, gaps are drawn solid and named in the sheet's header, not on the screen: the labels made the screens look busier than they will be. Unchanged pages keep their dashed "GAP" placeholders.

## Review notes
