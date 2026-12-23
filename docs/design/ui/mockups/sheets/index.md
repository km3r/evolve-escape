# All-screens mock-up contact sheets (N1 Issue 22)

Status: Proposed: the Simplify pass (2026-12-22) waits for the user's review; the sheets before it were approved 2026-12-21 · Owner: ui-ux-designer (spec) · built by the gallery builder · Last updated: 2026-12-22

Spec: [`../../mockups.md`](../../mockups.md) (the cuts: S.4). Each sheet has a row per page / sub-page at 1280 × 800: **[smallest count 100%] [largest count 100%] [largest count at its largest text size]**, which is 115% at 3–4P and 130% at 1–2P and on the menus (Q-182). Changed pages have a second row: 2P / 3P where §13.1 lists them, 1P at 130% and 4P in greyscale. Under each shot: page ID, caption and the fit probe's result. Rebuild: `pwsh game/tools/mockup-sheets.ps1` (full-size PNGs, greyscale 4P copies and `fit-report.txt` in `game/build/mockups/`, gitignored). Open a page live: `--gallery mockups --gallery-page mockup/<id>[:sub] --gallery-players 4 --gallery-text 115`.

Changed: 02 to 08. Their shots draw every gap solid; the sheet header and the table below list what N2 must build (§13.3). The unchanged pages (title, menus, Lab, Settings, Help, the playtest and unlock cards) still show **GAP: …** frames and **legacy draw** chips.

## Findings while building

- **3–4P quadrant budget.** A 4P shop card is 137 × ~145 px at 100%: kind, name, one line (what an item does, `FULL`, `→ T3` or `⊘ need n`), price. At 115% it is ~120 px and that line has no row: `FULL` and `→ T3` take the kind word's place (its glyph stays), a price you can't pay keeps ⊘ + grey, and an item's text is on the focus line only.
- **4P BUILD** draws the weapons as one-line cells (`Cryo GL T3` + element), not tiles: the kit Tile needs 81 px and the three craft rows wouldn't fit under it.
- **4P PICKS:** a serum with a trade-off doesn't fit a 185 px card, so the focus line carries its text; at 115% every serum and implant does this.
- **Breakdown, a late build:** tried with 8 strains, 14 stats and 20 chips: nothing overlaps, but at 1P 7 stats and 12 chips end up behind `+n`, so the focus has to scroll those windows.
- **Breakdown at 2P 130%:** figure, weapons and stats don't fit one half; the stats get a second page.
- **Font glyphs.** ✔ ⚕ ✉ ⏭ ⛓ fall back to other fonts; the mock text uses ✓, » and words. Confirms the §13.3 glyph gap (atlas glyphs for revive, request, later, pads).
- **Device glyphs.** Every pad shows Xbox-style buttons (P1 Deck and P4 PS included): `pad.*` atlas glyphs are a gap; P3 shows key caps.
- **Kit Bracket** draws the player's shape at 14 px, under `icon.min` 22 (the §2 `:2` 96 px roster risk).
- **130% text (1–2P and menus):** Settings GENERAL, the Help topic list and one Lab card overflow, as the spec predicted; those pages are unchanged.

## Sheets

| Sheet | Spec | Pages | What changed | Choices shown | Gaps (N2 builds) |
|---|---|---|---|---|---|
| [01-title-menu](01-title-menu.jpg) Title and main menu | §1 | `mockup/title`, `mockup/menu`, `mockup/menu-playtest` | Grid Backdrop replaces the vignette. Rows, badges and the hold ring come from ListRow, Chip and HoldButton. No change to layout or rows. The LAB row gets a Chip NEW plus a 🔓 count instead of today's drawn text. Everything else: no change (§18 as built). | C6 (a) empty right area | GAP placeholders: DeviceChip, token type.wordmark |
| [02-select](02-select.jpg) Character select | §2 | `mockup/select` | Changed: Tips starts OFF for everyone. Portraits and roster tiles are drawn solid (silhouettes stand in for the art). Nothing else moved. From before: PlayerFrame columns (Empty = join prompt), ReadyBar strip, Tips as an ON/OFF Stepper. | S-b (a) Tips off by default · C1 (a) plain owner line on player frames | Gaps, drawn solid: RosterTile, Portrait, StrainMark |
| [03-hud](03-hud.jpg) In-wave HUD | §3 | `mockup/hud` | Cut: the wave / biome / reward line and the five pips (Pause has them), character names in the corners, the word REVIVING in the world, the 1P build strip. The objective box is one line and the limit track, 512 x 80. The first-element hint is 360 px wide with one icon, 2 lines. | S-c (a) 1P build strip off by default | Gaps, drawn solid: HudPanel, ObjectiveLine, LimitTrack, BossBlock, EdgePointer, world widgets · backdrop: a real Cellblock frame |
| [04-picks](04-picks.jpg) Level-up and PICKS | §4 | `mockup/break-picks` | Cut: the 1P side rail, name / level / XP / next wave / difficulty in the header, the READY tab, the tip line, 'STAT for Lv 21 · 4 waiting', 'then ◎6', the second empty-state line. Cards say what a pick does. A stat pick shows no build; a mutation pick shows the body and strain rings only. | S-a (a) one READY · S-b (a) no tip line · S-d (a) no weapons on PICKS | Gaps, drawn solid: BuildStrip, StrainMark, ElementMark · glyphs: ⇧ and ⛓ are still font glyphs |
| [05a-break-shop](05a-break-shop.jpg) The break: SHOP | §5.1 | `mockup/break-shop` | Cut: the 1P side rail (33 texts), header name / level / XP / next wave / difficulty, the READY tab, the tip line, 'permanent', the shared quadrant's extra lines (3P). 1P: 68 texts → 35. Items say what they do. Nothing is drawn through or against a price; a price you can't pay is grey with ⊘ need n. Your weapons sit under the cards, the one an offer touches outlined. | S-a (a) one READY · S-b (a) no tip line | Gaps, drawn solid: BuildStrip, ElementMark · kit: Card takes an element icon, wrapped text and the missing amount |
| [05b-break-build](05b-break-build.jpg) The break: BUILD, fusion and the Breakdown | §5.2 | `mockup/break-build`, `mockup/break-breakdown` | Cut: the rail, the bracket's label, the HINTS rows, the focus lines, the '▸ Breakdown' row, the body row's words, half the fusion preview. 1P BUILD: 63 texts → 25. The Breakdown (View) is a character sheet, not a text list: the figure with its implants, weapons, stats with a bar of what they're made of, strain rings. The focused thing lights up what feeds it. 1P one page; 3-4P three. | S-a (a) one READY · S-b (a) no tip line · S-e (a) strain rings without names | Gaps, drawn solid: CraftBracket, BuildStrip, ElementMark (hollow = given by a mutation) · new kit parts: BodyFigure, SlotCard, Medallion, StatTile + SourceBar, BuildChip, DetailPanel |
| [05c-break-trade](05c-break-trade.jpg) The break: Exchange / TRADE | §5.3 | `mockup/break-trade` | Cut: the tax summary line, the second line on each card, the tip line, the header extras, the READY tab, the two-tab-row comparison page. Each card has its name and one fact (tax, fee, or why it's blocked). The rule 'P3 has to say yes' is the composer's last line. | C3 (a) tabs · S-a (a) one READY | Gaps, drawn solid: Banner with inline actions and expiry, Card(Action), BuildStrip |
| [05d-break-ready-prep](05d-break-ready-prep.jpg) The break: READY, the nudge and PREP | §5.4-§5.5 | `mockup/break-ready`, `mockup/break-prep` | Cut: the big READY button and 'Waiting on the team...' (the header button is the one READY), the second countdown, the one-line summary comparison page. PREP: money, tabs, the strip, the sentence under the cards. READY opens a checklist of your own loose ends, each with the tab that fixes it. PREP cards say what the implant does and its slot once. | S-a (a) one READY · C2 (b) checklist | Gaps: none new |
| [06-vote](06-vote.jpg) Choice-point vote | §6 | `mockup/vote` | Cut: the word REWARD, limits, prize rule and arena on the cards, the empty modifier chip, each player's state in the top strip, the wave name in the player row, the 1P last-call page. Each fact shows once: who voted for what is on the cards, who we wait for is in the player row. | C1 (a) ticks on the shared board only | Gaps, drawn solid: Card(Branch), VotesBand · wave and reward glyphs are still font glyphs |
| [07-pause](07-pause.jpg) Pause, disconnect and the playtest cards | §7 | `mockup/pause`, `mockup/pause-builds`, `mockup/pause-confirm`, `mockup/disconnect`, `mockup/playtest-note` | Cut: the help line (only on NOTE, RESTART and ABANDON now), the 'Move' hint, the long BUILDS strip, the second 'disconnected' line, the narrow-card comparison page. BUILDS shows the Breakdown sheet: whole at 1P and 2P (2P at 130%: stats on a second page), one of three pages per quadrant at 3-4P. Confirm, disconnect and the playtest cards are unchanged. | C4 (b) wide card with THIS WAVE | Gaps, drawn solid: ElementMark · the sheet's parts are in the kit now (05b) |
| [08-results](08-results.jpg) Results | §8 | `mockup/results`, `mockup/results-unlock` | Cut: 'waves 6 / 7 · 1 failed', the research breakdown and total (Ⓧ), implants / serums / items (Ⓨ), three of the six run stats, the 4P body figures and 'Lv · implants', empty slots, the repeated Ⓨ Ⓧ hints. Left: outcome, wave track, weapons with strain rings, research earned and the next unlock. | C5 (b) RUN STATS (sample numbers) | Gaps, drawn solid: RunTrack, StrainMark, ElementMark · the 'left' frame state is the kit's Disconnected + words · Portrait on the unlock card |
| [09-lab](09-lab.jpg) The Lab | §9 | `mockup/menu-lab` | Grid Backdrop, corner ticks on the pane (shared surface). Cards use the kit's mode badge / serum pill / implant band. No layout change (§20.5 as built). | C1 (a) | GAP placeholders: Card(Subject), Card(Challenge), Portrait |
| [10-settings](10-settings.jpg) Settings | §10 | `mockup/menu-settings` | Rows become Stepper (today's drawn ◀ value ▶) and tabs become Tabs. Option: a live preview pane on ACCESSIBILITY (C7). The Coming-later footer lists every promised row that isn't built (Q-106 (a): hidden until supported). | C7 (b) preview on ACCESSIBILITY only | expected 130% overflow on GENERAL (spec §10 risk) |
| [11-help](11-help.jpg) Help | §11 | `mockup/menu-help` | Grid Backdrop, ListRow, pane via TextBlock. No change to topics or layout (§18.4, §21.6). Controls pages need atlas pad glyphs before they can drop the font glyphs. | — | legacy draw: font pad glyphs (Ui.Button) · GAP: pad.* / key.* atlas glyphs · expected 130% overflow of the topic list (spec §11 risk) |

## Fit probe (1280 × 800)

From the shots: every listed count at 100%, the largest at 115%, 1–2P at 130%. `pwsh game/tools/ui-matrix.ps1 -Gallery mockups -FitOnly` checks every count at every text size it allows.

| Page | 100% issues | 115% issues | 130% issues (1–2P) |
|---|---|---|---|
| `mockup/title` | 0 | 0 | 0 |
| `mockup/menu` | 0 | 0 | 0 |
| `mockup/menu-playtest` | 0 | 0 | 0 |
| `mockup/select:1` | 0 | 0 | 0 |
| `mockup/select:2` | 0 | 0 | 0 |
| `mockup/hud:1` | 0 | 0 | 0 |
| `mockup/hud:2` | 0 | 0 | 0 |
| `mockup/hud:3` | 0 | 0 | 0 |
| `mockup/break-picks:1` | 0 | 0 | 0 |
| `mockup/break-picks:2` | 0 | 0 | 0 |
| `mockup/break-shop` | 0 | 0 | 0 |
| `mockup/break-build` | 0 | 0 | 0 |
| `mockup/break-breakdown:1` | 0 | 0 | 0 |
| `mockup/break-breakdown:2` | 0 | 0 | 0 |
| `mockup/break-breakdown:3` | 0 | 0 | 0 |
| `mockup/break-trade` | 0 | 0 | 0 |
| `mockup/break-ready` | 0 | 0 | 0 |
| `mockup/break-prep` | 0 | 0 | 0 |
| `mockup/vote:1` | 0 | 0 | 0 |
| `mockup/vote:2` | 0 | 0 | not rendered |
| `mockup/pause` | 0 | 0 | 0 |
| `mockup/pause-builds` | 0 | 0 | 0 |
| `mockup/pause-confirm` | 0 | 0 | 0 |
| `mockup/disconnect` | 0 | 0 | 0 |
| `mockup/playtest-note:1` | 0 | 0 | 0 |
| `mockup/playtest-note:2` | 0 | 0 | 0 |
| `mockup/results:1` | 0 | 0 | 0 |
| `mockup/results:2` | 0 | 0 | not rendered |
| `mockup/results-unlock` | 0 | 0 | 0 |
| `mockup/menu-lab:1` | 0 | 0 | 1P: overlap 1 |
| `mockup/menu-lab:2` | 0 | 0 | 0 |
| `mockup/menu-settings:1` | 0 | 0 | 1P: overlap 9 |
| `mockup/menu-settings:2` | 0 | 0 | 0 |
| `mockup/menu-help:1` | 0 | 0 | 1P: off screen 1, overlap 3 |
| `mockup/menu-help:2` | 0 | 0 | 1P: off screen 1, overlap 3 |
