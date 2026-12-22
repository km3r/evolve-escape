# All-screens mock-up contact sheets (N1 Issue 22)

Status: Approved (user, 2026-12-21; no 130% text at 3–4P, so the 4P 130% column is over-stress, not a target: Q-182) · Owner: ui-ux-designer (spec) · built by the Issue 22 gallery builder · Last updated: 2026-12-20

Spec: [`../../mockups.md`](../../mockups.md). Each sheet has a row per page / sub-page: **[smallest count 100%] [4P 100%] [4P 130%]** at 1280 × 800, then a row for the 2P / 3P shots where §13.1 lists them; under each shot the page ID, caption and the fit probe's result. Rebuild: `pwsh game/tools/mockup-sheets.ps1` (full-size PNGs, greyscale 4P copies and `fit-report.txt` in `game/build/mockups/`, gitignored). Open a page live: `--gallery mockups --gallery-page mockup/<id>[:sub] --gallery-players 4 --gallery-text 130`.

Dashed `line.idle` frames named **GAP: …** are the components N2 must build (§13.3); chips captioned **legacy draw** are today's static routines called as they are.

## Findings while building

- **3–4P quadrant budget.** The kit's PlayerFrame header (39 px) and Tabs (36 px) are taller than the spec's 30 / 28 px, so a 4P section is ~30 px short: cards shrink to ~115 px (spec 128) and Kit.Card gained a compact bottom row (price + ⊘ / NEW / ribbon on one row) so they still read. 4P BUILD shows no craft rows (tiles + bracket + 3 rows + body row need ~212 px; ~150 are left) and the 4P READY checklist shows one row.
- **Kit Tile** needs 81 px at 100% (spec 62 at 3–4P); the mock-ups use 81.
- **Font glyphs.** ✔ ⚕ ✉ ⏭ fall back to colour emoji in the font; the mock text uses ✓, » and words. Confirms the §13.3 glyph gap (atlas glyphs for revive, request, later, pads).
- **Device glyphs.** Every pad shows Xbox-style buttons (P1 Deck and P4 PS included): `pad.*` atlas glyphs are a gap; P3 shows key caps.
- **Kit Bracket** draws the player's shape at 14 px, under `icon.min` 22 (the §2 `:2` 96 px roster risk).
- **Kit states missing:** no PlayerFrame 'left' state (results and BUILDS use Disconnected + words); Card(Stat) had no value slot (Kit.Card gained optional `value` / `detail`).
- **130% text:** the 3–4P break quadrants don't fit in any section (expected risk: C3 (a) glyph tabs kick in, but cards, rows and tips overlap); Settings GENERAL and the Help topic list overflow as the spec predicted; HUD, vote, pause, results, Lab and the shared menus hold. The probe counts text only: the 130% column also shows non-text collisions (XP meter vs money in 4P headers, 4P TRADE cards over the tip line) the probe misses.

## Sheets

| Sheet | Spec | Pages | Redesign delta (from the spec) | Choices shown | Gaps and legacy draws |
|---|---|---|---|---|---|
| [01-title-menu](01-title-menu.jpg) Title and main menu | §1 | `mockup/title`, `mockup/menu`, `mockup/menu-playtest` | Grid Backdrop replaces the vignette. Rows, badges and the hold ring come from ListRow, Chip and HoldButton. No change to layout or rows. The LAB row gets a Chip NEW plus a 🔓 count instead of today's drawn text. Everything else: no change (§18 as built). | C6 (a) empty right area | GAP placeholders: DeviceChip, token type.wordmark |
| [02-select](02-select.jpg) Character select | §2 | `mockup/select` | Grid Backdrop replaces the vignette. Columns become PlayerFrame (Empty = join prompt, Ready = the ✔ frame). The strip's ready list becomes ReadyBar. Floor fixes: the Tips label and the unlock-goal line (20 px today) go to type.min 22. The Tips row becomes a Stepper (ON/OFF). Rows 2-6 and the modals: no change. | C1 (a) plain owner line on player frames | GAP placeholders: RosterTile, Portrait · legacy draw: StrainMark (BuildIcons), body silhouette (Ui.BodySlot) |
| [03-hud](03-hud.jpg) In-wave HUD | §3 | `mockup/hud` | Floor fixes: corner shape 20 px and coin 16 px today go to icon.min 22; the HP number 22 → type.label 26 Bold; the panel grows 72 → 80 px tall. The corner panel becomes one kit component (HudPanel) with every state. Objective line, limit track and boss block move to kit components: no visual change. Revive marker, HP bar, aim cues: no change. | — | GAP placeholders: HudPanel, ObjectiveLine, BossBlock, EdgePointer, world widgets, BuildStrip (1P) · legacy draw: the limit rail (ObjectiveHud.Track) · backdrop: a real Cellblock frame (--no-hud) |
| [04-picks](04-picks.jpg) Level-up and PICKS | §4 | `mockup/break-picks` | No change to structure or content (round 3 as built). Kit port only: Card serum pill / implant square + band, Tabs badges, HoldButton irreversible variant (hazard-stripe edge, new on the replace confirm). | C1 (a) · C3 (a) glyph tabs when the words don't fit (4P 130%) | GAP placeholders: BuildRail, BuildStrip, TipLine · legacy draw: ElementMark, StrainMark, body map |
| [05a-break-shop](05a-break-shop.jpg) The break: SHOP | §5.1 | `mockup/break-shop` | No change (round 3: the 1P tile row went into the rail; 3-4P strip). Kit port: Card states (CantAfford reason chip, Locked, ribbon priority), Toast(per-player). 3P: the shared quadrant. | C3 (a) when tight | GAP placeholders: BuildRail, BuildStrip, TipLine · new kit behaviour: compact card bottom row at 3-4P |
| [05b-break-build](05b-break-build.jpg) The break: BUILD, fusion and the Breakdown | §5.2 | `mockup/break-build`, `mockup/break-breakdown` | No change (round 3 + U1-U17 just reviewed). Kit port: Tile, ListRow, Modal pages, HoldButton irreversible (hazard-stripe edge on the fuse preview: new, per design-system §4). | C3 (a) when tight | GAP placeholders: CraftBracket, BuildRail, BuildStrip, TipLine · legacy draw: body figure (BreakScreen.Figure), ElementMark (hollow = filled), StrainMark |
| [05c-break-trade](05c-break-trade.jpg) The break: Exchange / TRADE | §5.3 | `mockup/break-trade` | No change to the flow (§22.3 as built). Kit port: Stepper replaces the drawn ◀ ▶ pickers; the request banner and the action card become components (gaps). | C3 (a) glyph + badge tabs (rec.) vs alt C3 (b) two tab rows | GAP placeholders: Banner with inline actions + expiry + 1 of n, Card(Action), BuildStrip, TipLine |
| [05d-break-ready-prep](05d-break-ready-prep.jpg) The break: READY, the nudge and PREP | §5.4-§5.5 | `mockup/break-ready`, `mockup/break-prep` | READY: the strip becomes ReadyBar; the READY body gets the checklist (C2), replacing the one-line summary. The header chip (§19.4a) is unchanged. PREP: the backdrop grid and top line (left out of Issue 29 waiting for tokens) are now buildable: shown. Otherwise no change (§23). | C2 (b) checklist (rec.) vs C2 (a) today's summary line | GAP placeholders: BuildRail, BuildStrip, TipLine |
| [06-vote](06-vote.jpg) Choice-point vote | §6 | `mockup/vote` | No change to the layout (§12 + §19.4b as built). Kit port: Bracket, PlayerFrame, HintBar; the shared board frame gets corner ticks (shared surface, C1). | C1 (a) ticks on the shared board only | GAP placeholders: Card(Branch), VotesBand |
| [07-pause](07-pause.jpg) Pause, disconnect and the playtest cards | §7 | `mockup/pause`, `mockup/pause-builds`, `mockup/pause-confirm`, `mockup/disconnect`, `mockup/playtest-note` | Wide card with a THIS WAVE pane (C4): 9 → 8 rows, the wave's goal and limits readable with no extra page; a rule separates RESTART / ABANDON. NOTE gets a TEMP Chip. The confirm card's destructive button gets the hazard-stripe edge. Holds, countdowns, auto-pause reasons, View Tips: no change. | C4 (b) wide card (rec.) vs alt C4 (a) today's narrow card | BUILDS reuses the Breakdown pages (legacy draw: body figure) |
| [08-results](08-results.jpg) Results | §8 | `mockup/results`, `mockup/results-unlock` | Kit port (PlayerFrame, Tile, Modal, buttons). Option: a RUN STATS block (C5) on the 1P right column under research (and page 2 of Build details at 2P+; sample numbers). Otherwise no change (§15, §19.3, §20.4). | C5 (b) RUN STATS mock (sample) | GAP placeholders: RunTrack, Portrait · the 'left' frame state is the kit's Disconnected + words (no kit state yet) |
| [09-lab](09-lab.jpg) The Lab | §9 | `mockup/menu-lab` | Grid Backdrop, corner ticks on the pane (shared surface). Cards use the kit's mode badge / serum pill / implant band. No layout change (§20.5 as built). | C1 (a) | GAP placeholders: Card(Subject), Card(Challenge), Portrait |
| [10-settings](10-settings.jpg) Settings | §10 | `mockup/menu-settings` | Rows become Stepper (today's drawn ◀ value ▶) and tabs become Tabs. Option: a live preview pane on ACCESSIBILITY (C7). The Coming-later footer lists every promised row that isn't built (Q-106 (a): hidden until supported). | C7 (b) preview on ACCESSIBILITY only | expected 130% overflow on GENERAL (spec §10 risk) |
| [11-help](11-help.jpg) Help | §11 | `mockup/menu-help` | Grid Backdrop, ListRow, pane via TextBlock. No change to topics or layout (§18.4, §21.6). Controls pages need atlas pad glyphs before they can drop the font glyphs. | — | legacy draw: font pad glyphs (Ui.Button) · GAP: pad.* / key.* atlas glyphs · expected 130% overflow of the topic list (spec §11 risk) |

## Fit probe (1280 × 800)

From the shots: 100% columns at every listed count, 130% at the largest. `pwsh game/tools/ui-matrix.ps1 -Gallery mockups -FitOnly` adds 115% and every count (2026-12-20: 0 issues at 100%, 55 at 115%, 111 at 130%).

| Page | 100% shots with issues | 130% issues | 130% kinds |
|---|---|---|---|
| `mockup/title` | — | 0 | — |
| `mockup/menu` | — | 0 | — |
| `mockup/menu-playtest` | — | 0 | — |
| `mockup/select:1` | — | 1 | '…' 1 |
| `mockup/select:2` | — | 1 | '…' 1 |
| `mockup/hud:1` | — | 0 | — |
| `mockup/hud:2` | — | 0 | — |
| `mockup/hud:3` | — | 0 | — |
| `mockup/break-picks:1` | — | 9 | overlap 6 · '…' 3 |
| `mockup/break-picks:2` | — | 1 | '…' 1 |
| `mockup/break-shop` | — | 12 | overlap 11 · '…' 1 |
| `mockup/break-build` | — | 12 | overlap 12 |
| `mockup/break-breakdown:1` | — | 0 | — |
| `mockup/break-breakdown:2` | — | 0 | — |
| `mockup/break-trade:1` | — | 0 | — |
| `mockup/break-trade:2` | — | 3 | overlap 3 |
| `mockup/break-ready:1` | — | 9 | overlap 9 |
| `mockup/break-ready:2` | — | 11 | overlap 11 |
| `mockup/break-prep` | — | 20 | overlap 16 · '…' 4 |
| `mockup/vote:1` | — | 0 | — |
| `mockup/vote:2` | — | 0 | — |
| `mockup/pause:1` | — | 0 | — |
| `mockup/pause:2` | — | 0 | — |
| `mockup/pause-builds` | — | 0 | — |
| `mockup/pause-confirm` | — | 0 | — |
| `mockup/disconnect` | — | 0 | — |
| `mockup/playtest-note:1` | — | 0 | — |
| `mockup/playtest-note:2` | — | 0 | — |
| `mockup/results:1` | — | 0 | — |
| `mockup/results:2` | — | 0 | — |
| `mockup/results-unlock` | — | 0 | — |
| `mockup/menu-lab:1` | — | 1 | overlap 1 |
| `mockup/menu-lab:2` | — | 0 | — |
| `mockup/menu-settings:1` | — | 9 | overlap 9 |
| `mockup/menu-settings:2` | — | 0 | — |
| `mockup/menu-help:1` | — | 4 | off screen 1 · overlap 3 |
| `mockup/menu-help:2` | — | 4 | off screen 1 · overlap 3 |
