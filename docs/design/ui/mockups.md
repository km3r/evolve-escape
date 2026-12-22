# All-screens redesign mock-ups (N1 Issue 22)

Status: Approved · Owner: ui-ux-designer · Last updated: 2026-12-21

**Approved by the user 2026-12-21 with one change: no 130% text at 3–4P (Q-182).** C1–C7 are decided as recommended (§12). This set is the N2 build spec.

Part 1 of Issue 22: what every gallery mock-up shows. A builder then composes each one from the Issue 21 kit as a gallery page and renders contact sheets. The user reviews them all once, and the approved set becomes the N2 build spec. Rules come from `design-system.md` (Approved), `ui-ux.md` §1–§24, `pause-menu.md` and ADR-0006. **The break starts from build legibility round 3** (`docs/reviews/2026-12-13-build-legibility-ux-review.md`, U1–U17 all fixed). That work was reviewed four days ago, so these mock-ups port it to the kit and don't redesign it.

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
| Wordmark | x 80, y 136 | "EVOLVE" 96 px (**GAP: token `type.wordmark`**; display is 48) + `Chip(Status) "WORKING TITLE"` y 252 |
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
**Mock state, 4P:** ● P1 (Deck) ready as Baseline · ▲ P2 (Xbox) browsing Bulwark · ■ P3 (KBM) hovering a locked Sightline (challenge-locked, progress 1/2) · ◆ P4 (PS) in the Details modal on page 2 of Cryo Failure. Top strip: "waiting on ▲ P2 ■ P3 ◆ P4". **1P:** P1 browsing Triage, Tips ON, 3 join columns (only the first one invites). **`:2`:** 20 dummy roster tiles in two rows of 96 px.

| Region | Rect | Component (state) |
|---|---|---|
| Top strip | x 38–1242, y 24–72 | title "SELECT SUBJECTS" `type.title` · `ReadyBar(4 joined, 1 ready)` centre · run bar `Chip(Difficulty) "◈ NORMAL"` + "≡ Run setup" right |
| Roster | centred, y 112–312 | 6 subjects + Random = 7 × **GAP: RosterTile** (Portrait + role icon) 120 px; `Bracket` per slot at a fixed corner (P1 TL, P2 TR, P3 BL, P4 BR). Locked = silhouette + `lock` glyph |
| Columns | 4 × 295 × 456 at x 38 / 341 / 644 / 947, y 320–776 | `PlayerFrame`: P1 Ready · P2 Active · P3 Active (locked card) · P4 Active + `Modal(in-panel, page 2/3)`. 1P: P1 Active + 3 × `PlayerFrame(Empty)` |
| Column body | inside each frame | header (shape, "P1", device glyph, ready chip) · Portrait 128 · name `type.num` + role · stat mods `StatDelta(Inline)` ≤ 3 · rule `TextBlock` · Tips row `Stepper("Tips", ON)` · weapon line (mode badge + **GAP: ElementMark**) · "Leans: ◯ Cryo strain" (**GAP: StrainMark**) · `HintBar` |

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

**Mock state, `:1` (4P, W3 Lockdown):** row 0 "W3 · CONTAINMENT · ⇄ Exchange" · row 1 "▦ LOCKDOWN · VENTS 2 / 5 SHUT" + 5 pips · row 2 limit track past ◆, chip "◎ +4 ▼ · 0:03" · "⚕ ×1". P1: HP 84/120, ◎ 312, ⇧2. P2: OUT, being revived by P3 (arc at 60%, "REVIVING"). P3: HP 18/90, low pulse. P4: H1 contextual hint in its panel ("Cryo + Shock = Shatter"). One edge pointer to an open vent at the right edge. Damage numbers on Own only (the 3–4P default). Aim cues: P1 live laser + tip reticle, P4 idle AUTO ring + lock brackets.
**1P:** P1 only, top-left panel + build strip (Auto = on), second-wind pip ready, no ⚕ counter.

| Region | Rect (`safe.hud`) | Component (state) |
|---|---|---|
| Corner panels | 236 × 80, at x 64 / 980, y 40 / 680 (1P: top-left only) | **GAP: HudPanel**: plate `surface.panel` 78%, 4 px owner bar, shape + name, `Meter` HP + number, coin + ◎, ⇧n, 3 px XP line · states normal · low (pulse; hatched with reduced motion) · OUT · REVIVING (mini bar) · LEFT |
| Under a panel | panel x, +8 px | 1P build strip (**GAP: BuildStrip**: `{body}` 36 px + **StrainMark**s) · recap `Chip` (`:3` only) · H1 hint `TextBlock` + element glyph |
| Objective line | centred, ≤ 512 × 112, y 40 | **GAP: ObjectiveLine + LimitTrack** (◆, fade ticks, ┊, ✗; bonus or fail chip) + `Chip(Count) "⚕ ×1"` right of row 1 |
| Boss block (`:2`) | centred, ≤ 590 × 120, y 40 | **GAP: BossBlock**: Lockdown AI, phase 2/3, "SYNC 1 / 2 · 0:02", zone map, limit track, fail chip "✗ WITHDRAWS IN 0:18" |
| In world | at each character | identity/dash ring, in-world HP bar 42 × 8 (P1, P3; P3 pulsing), revive marker + channel arc (P2) with P3's shape on the ring, aim laser and reticle (P1), AUTO ring (P4): all **GAP: world widgets drawn in 2D** |
| Edge pointer | right edge inside `safe.hud` | **GAP: EdgePointer** (vent glyph + ▶ notch, hostile frame) |
- **Focus / hints:** no focus, no hints in waves (§3). `:3` intro: "WAVE 3 · LOCKDOWN · Shoot vents until they shut" `type.title` centred, plus one recap `Chip` per player ("★ Myo 3", "☆̸ Cryo 2", "▣ Coilgun").

**Redesign delta**
- **Floor fixes:** the corner shape is 20 px and the coin glyph 16 px today; both go to `icon.min` 22. The HP number goes 22 → `type.label` 26 Bold (priority 1). The panel grows 72 → 80 px tall.
- The corner panel becomes one kit component (HudPanel) with every state in the gallery. Its look is unchanged (plate, owner bar, XP line).
- Objective line, limit track and boss block: move to kit components. **No visual change** (§11, §13 as built).
- Revive marker, HP bar, aim cues: **no change**.

**Risks (4P at 115%, 1–2P at 130%):** the corner panel is 22% × 11% at 130% (≈ 282 × 92). It must clear the 512 px objective box: 64 + 282 = 346 < 384 = 640 − 256, OK. The boss block (590 px) at 130%: 640 − 295 = 345 < 346, a **1 px collision with the top-left panel at 1–2P**, so the boss block caps at 576 px at 130%. At 3–4P the panel stops at 115% (20% × 10% ≈ 256 × 80): 64 + 256 = 320 < 345, clear. An H1 hint under a bottom panel grows upward into the play area: cap it at 2 lines. Own-only damage numbers at 4P: check the P2 revive scene for clutter.

## 4. Level-up and PICKS (`mockup/break-picks`)
**Purpose:** spend level-ups (stat / mutation, alternating) knowing what each card does to your build. The in-wave side is the corner panel's ⇧n only (no popup: pillar 1). **No in-wave change.**
**Mock state (break after W3, stress worst case):** see §5.0 for the cast. P1: STAT for Lv 21 · 4 waiting, card 1 focused ("+12% Support power", tier II), rail CHANGES shows the delta. **P2: implant replace confirm** (Synapse Relay → Spring Tendons, "You lose: Synapse Relay · Volt 2 → 1 · Volt 2-set OFF", `HoldConfirm` at 40%). P3: MUTATION, serum card focused with a trade-off ▼ line. P4: "No picks waiting" (empty state) + Reroll disabled.

| Region (1P) | Rect | Component (state) |
|---|---|---|
| Panel | x 26–1254, y 14–786 (content 38–1242 × 24–776) | `PlayerFrame(Active)` |
| Header | y 30–66 | shape, "P1 Baseline Subject 07", Lv 23 + XP `Meter` · right "next: W4 · ⬡ HOLD · ◈ NORMAL" · ◎ 1,284 · ready chip 132 × 36 at x 1110 (`ListRow` as a compact button, unfocused) |
| Tabs | x 38–838, y 80–112 | `Tabs`: PICKS ⇧4 (current) · SHOP · BUILD ⛓2 · TRADE ✉1 · READY |
| Cards | x 38–838, y 128–388 | 3 × `Card(Stat)` 252 × 260 (focus on card 1) |
| Reroll · summary | y 404–444 · y 460–520 | `ListRow` "↻ Reroll ◎4 · then ◎6" · section label "STAT for Lv 21 · 4 waiting" + 1 description line (round 3 U16: the stat change stays in the rail) |
| Rail | x 862–1242, y 112–716 | **GAP: BuildRail** (body + implants, weapons with ElementMarks, ready-craft line, strains, CHANGES via `StatDelta(Row)`, items, "View Breakdown") |
| Tip · hints | y 696–720 · y 735–768 | **GAP: TipLine** · `HintBar`: Ⓐ Pick · Ⓨ Details · View Breakdown · LB RB Section |
- **4P quadrant** (596 × 352 at x 38 / 646, y 24 / 424; shared strip y 382–418): header 30 · tabs 28 · 3 × `Card` 185 × 128 · Reroll + 1 summary line · tip · strip (**GAP: BuildStrip** 3–4P: mini figure, 4 weapons, strain rings) · `HintBar` (≤ 4 actions, LB RB "Tabs"). P2's replace confirm = `Modal(in-panel)` 580 × 272 at quadrant + (8, 42) with `HoldButton(irreversible)`: hazard edge, losses on page 1.
- **Focus start:** PICKS card 1 (an offer waits).

**Redesign delta:** **no change** to structure or content (round 3 as built). Kit port only: `Card` serum pill / implant square + band, `Tabs` badges, `HoldButton` irreversible variant (hazard-stripe edge, new on the replace confirm).

**Risks at 4P / 115%:** 5 tabs in 572 px (C3 (a) glyph tabs only if the probe finds no room). Implant card names ("Synapse Relay") take 2 lines at 185 px. If the replace modal pages (1–2P at 130%, or 4P at 115%), losses stay on page 1 (rule).

## 5. The break: SHOP, BUILD + fusion, Breakdown, TRADE, READY, PREP
### 5.0 Shared fake data (stress fixture worst case)
Built from `game/fixtures/ui-stress/stress.json` (names, 30 weapons, 18 stats, 8 strains) plus the break additions in §13.2. All four players are on the same tab in each page, each in a different state, so one sheet compares the states.
| | P1 ● "Baseline Subject 07" (Deck) | P2 ▲ "Overclocked Bulwark" (Xbox) | P3 ■ "Triage Medic" (KBM) | P4 ◆ "Sightline Marksman" (PS) |
|---|---|---|---|---|
| ◎ · Lv · picks | 1,284 · 23 · ⇧4 | 412 · 22 · ⇧1 | 96 · 22 · ✓ | 12 · 21 · ✓ |
| Weapons | Gravity Well Projector E2 (hybrid, Evolved) · Cryo Grenade Launcher T3 (aimed, own Cryo) · Proximity Mine Layer T1 (auto, filled Cryo ← Coolant Serum) · Overclocked Minigun E1 | Bioluminescent Spitter T1 · Acid Sprayer T2 · Thermite Gauntlet T2 · Marksman Carbine T3 | Swarm Hive T3 · Leech Tendril T2 · — · — | Railgun T2 · Tesla Coil T2 · Security SMG T1 · Flare Pistol T1 |
| Implants | HEAD Synapse Relay · ARMS Cryo-Lattice · TORSO empty · LEGS Frost Treads | 4 / 4 | 1 / 4 | 0 / 4 |
| Strains | Myo 3 · Cryo 2 · Volt 2 · Neural 1 · Graft 1 · Synth 1 (6 rings) | 3 rings | 1 | none |
| Crafts | READY NOW: ⛓ fuse Cryo GL T3 + Mines T2 → Cryo Minefield (fee ◎96); FEED Minigun E1→E2 · ONE STEP: … needs T2+ Mines · HINTS ×3 | COMBINE Acid Sprayer ×2 → T3 | hints only | none |

### 5.1 SHOP (`mockup/break-shop`; also renders 2P and 3P)
**Purpose:** buy weapons and items with your build in view; compare an offer with what you own without leaving it.
**Mock state:** P1 focus on Bioluminescent Spitter T1 (aimed, Toxic, ◎38, ribbon "★3"). The rail outlines the weapons it touches. Offers 2–4: Proximity Mine Layer T1 "→ combines to T2" · ITEM Coolant Reservoir ◎55 permanent · ITEM Riot Vest 🔒. P2 in a weapon detail `Modal` page 1/2 (◀▶ neighbours). P3 can't afford 3 of 4 cards ("⊘ need 41"). P4 "Loadout full · sell first" + `Toast`. Revive-charge button "⚕ +1 CHARGE · ◎20 each" next to Reroll. **2P:** halves 596 × 708, 36 px top strip, 2P tile row. **3P:** shared BR quadrant = `ReadyBar` large + next wave + team glance (★ sets, Evolved per player) + ✉ pending.

| Region (1P) | Rect | Component |
|---|---|---|
| Cards | x 38–838, y 128–358 | 4 × `Card` 188 × 230 (Aimed notched, Auto rounded, Item ×2; Locked; ribbon) |
| Buttons | y 374–414 | `ListRow` Reroll + `ListRow` charge buy |
| Summary | y 430–490 | 2 lines: behaviour + "≈ 33 DPS (est.)" · "vs your Cryo Grenade Launcher T3" |
| Rail · tip · hints | as §4 | BuildRail · TipLine · `HintBar`: Ⓐ Buy · Ⓧ Lock · Ⓨ Details · View Breakdown · LB RB Section |
- 4P: 4 × `Card` 137 × 128 (short names, 1 name line), Reroll + charge on one row, 1 summary line, strip with change labels on the weapons the focus touches.

**Redesign delta:** **no change** (round 3: the 1P tile row went into the rail; 3–4P strip). Kit port: `Card` states (CantAfford reason chip, Locked, ribbon priority), `Toast(per-player)`.

**Risks:** "Bioluminescent Spitter" at 137 px → short "Spitter" (data `short`); a price of 4 digits plus a ribbon on a 128 px card; 3P team glance with 4 Evolved names → glyph + short name only.

### 5.2 BUILD, fusion and the Breakdown (`mockup/break-build`, `mockup/break-breakdown`)
**Purpose:** see the build, do crafts (combine, fuse, feed, sell), and open the detailed Breakdown.
**Mock state, BUILD:** P1 focus on the Cryo GL tile. The `CraftBracket` joins Cryo GL + Mines, "⛓ FUSE READY · Cryo Minefield". The craft list shows READY NOW / ONE STEP AWAY / HINTS. Focus line "Cryo Grenade Launcher T3 · own Cryo", sell line. **P2 in the fusion craft preview** (`Modal` + `HoldButton(irreversible, 50%)`: "→ ⟳ AUTO · CRYO MINEFIELD · EVOLVED", by-hand and idle lines, "Weapons 4/4 → 3/4 · Fee ◎96 · refund ◎0 · ◎412 → ◎316", "Irreversible · Evolved weapons never fuse again; feed a parent to tier up"). P3 focus on the 3–4P body row ("A Breakdown"). P4 "No combines or fusions yet" (empty state).
**Mock state, Breakdown:** P1 page 1/2 (body figure + callouts, strains with set text, serums). P2 page 3/6 (stats with sources). P3 page 2 (weapons with element source, items). P4 page 6/6 ("At base: …").

| Region (1P BUILD) | Rect | Component |
|---|---|---|
| Tiles | x 38–838, y 160–246 | 4 × `Tile` 194 × 86 (Evolved double frame, mode badge, tier, ElementMark solid/hollow) + **GAP: CraftBracket** above |
| Craft list | y 262–560 | group labels (caps) + `ListRow` × ≤ 7 (READY NOW 2 · ONE STEP 1 · HINTS 3 + "+1 more") + "▸ Breakdown" `ListRow` |
| Focus lines | y 576–616 | 2 lines (name · element source; sell value) |
| Rail | as §4 | BuildRail (no weapons block on BUILD: the tiles are the weapons) |
| Breakdown | x 38–838, y 120–716 (section body; the rail stays) | `Modal(in-panel, pages)` "BUILD › Breakdown" + `PageDots`; page 1 = **GAP: BodyFigure** with 4 callouts; later pages `TextBlock` + `StatDelta(Row)` lines with sources |
- 4P: tiles 4 × 137 × 62 · crafts ≤ 3 rows · body row (`ListRow`, focusable, "A Breakdown") · Breakdown = `Modal` 580 × 272 per quadrant, LB/RB pages.
- **Hints:** BUILD "hold Ⓧ Sell · Ⓐ Preview · Ⓨ Details · View Breakdown · LB RB" · preview "hold Ⓐ Fuse · Ⓑ Back" · Breakdown "Ⓑ Back · LB RB Page".

**Redesign delta:** **no change** (round 3 + U1–U17 just reviewed). Kit port: `Tile`, `ListRow`, `Modal` pages, `HoldButton` irreversible (hazard-stripe edge on the fuse preview: new, per design-system §4).

**Risks:** P1's 4P Breakdown runs to 6 pages (U12: real content). The 3–4P body row with 4 long implant names already drops to the longest word (U1). A hollow striped hex at 16 px in greyscale (U6): check it on the greyscale sheet.

### 5.3 Exchange / TRADE (`mockup/break-trade`; 2P+ only, Exchange breaks)
**Purpose:** gift money, pool a buy, pass a weapon; taxed, and nothing moves until the receiver says yes.
**Mock state:** P1 in the **Pass a weapon** composer (`Modal`: Weapon `Stepper` ◀ Proximity Mine Layer T1 ▶ · To `Stepper` ◀ ■ P3 ▶ · "Fee ◎9 · ◎1,284 → ◎1,275" · "■ P3: Weapons 2/4 → 3/4"). P2: an outgoing pool row "POOL Marksman Carbine · ◎30 + ● ◎11 ✔ + ■ ☐ + ◆ ✕ = ◎41 / 62" with expiry `Meter`. **P3: request banner** "✉ ● P1 passes you ⌖ Proximity Mine Layer T1 · Ⓐ Take Ⓧ No" (1 of 2). P4: action cards with the blocked reason "◎ 12: too low to gift".

| Region (4P quadrant) | Rect (quadrant-relative) | Component |
|---|---|---|
| Request banner | y 32–64, w 580 | **GAP: Banner with inline actions + expiry bar + "1 of n"** (today's `Banner` has none) |
| Tabs | y 68–96 | `Tabs` with TRADE ✉1 |
| Action cards | y 104–200 | 3 × **GAP: Card(Action)** 185 × 96: GIFT ◎ · POOL A BUY · PASS A WEAPON (blocked = reason as last line) |
| Outgoing row · summary · hints | y 208 · 240 · 320 | `ListRow` (Ⓧ Cancel) · 1 line · `HintBar` Ⓐ Open · Ⓨ Details · View |
- 2P: the same with 2 summary lines and 36 px banners. 1P: never shows. Composer amounts: `Stepper` (hold to repeat; Ⓧ all ↔ minimum).

**Redesign delta:** **no change** to the flow (§22.3 as built). Kit port: `Stepper` replaces the drawn ◀ ▶ pickers; banner and action card become components (gaps).

**Risks:** the banner text must fit 22 px in 580 px at 4P / 115% and in a 2P half at 130% (fallback order §22.5; never "…"). 5 tabs (Choice C3). The receiver picker with a greyed "◆ P4 left" needs the reason in words, not just grey.

### 5.4 READY and the 2P+ nudge (`mockup/break-ready`)
**Purpose:** say you're done, with the warnings seen before the press. Never forced (Q-051).
**Mock state:** P1, P2, P4 ✔ READY (P1 still shopping on SHOP, G05). **P3 last: nudged** (`PlayerFrame(Nudged)` pulse, banner "Everyone else is ready · 0:12"), strip "waiting on ■ P3 · 0:12". P3 is on READY with the checklist (Choice C2): "◎ 96 unspent → SHOP" · "1 pick waiting (carries over) → PICKS" · "1 request waiting on you → TRADE".

| Region (1P) | Rect | Component |
|---|---|---|
| Ready button | x 38–838, y 140–236 | `ListRow` as a large button (plain press, no hold) "READY" / "✔ READY · Ⓑ not ready" |
| Checklist (C2 option b) | y 252–452 | ≤ 4 `ListRow` warnings, each with a target tab ("→ SHOP"); A jumps there. Option (a) = today's one summary line |
| Strip (2P/4P) | y 382–418 (4P) | `ReadyBar(ready[], nudge countdown)` + next wave + ◈ |
- **Focus start:** the READY button. **Hints:** Ⓐ Ready · ↓ Checklist · Ⓨ Breakdown · LB RB.

**Redesign delta:** the strip becomes `ReadyBar`. The READY body gets the checklist (C2), replacing the one-line summary. The header chip (§19.4a) is **unchanged**.

**Risks:** 4P nudge banner + request banner compete for the same slot (rule: the request takes it; the nudge keeps the pulse and strip line). The pulse must pass the flash lint (≤ 40% swing; 20% under flash reduction).

### 5.5 PREP (first break, before W1) (`mockup/break-prep`)
**Mock state:** 4P on the opaque `Backdrop` (no arena), top line "BIOME 1 · CELLBLOCK A · ◈ NORMAL" in the strip. PICKS: START · IMPLANT · 1 of 2. SHOP and BUILD dimmed (`Tabs(Disabled)`).
**Redesign delta:** the backdrop grid and top line were left out of Issue 29 waiting for tokens. **Now buildable**: show them. Otherwise **no change** (§23).

## 6. Choice-point vote (`mockup/vote`, sub-page `:2` last call)
**Purpose:** the team picks the next wave (type + reward) on one shared board, then shops knowing where it's going.
**Mock state (break after W4, 4P):** 3 branches: ⊛ HUNT + ★◎ SPECIAL SHOP · ▦ LOCKDOWN + ⇄ EXCHANGE · ⧗ SURVIVE + — NORMAL ("plays if nobody votes"). P1 and P3 voted Hunt (leader, "▸ LEADING"). P2 is choosing (bracket on Lockdown). P4 chose later. Timer 0:14. `:2` LAST CALL · 0:08 · waiting on ◆ P4 (P4's row pulses). **1P:** only P1's row, no timer, the 1P looked-at card with the white frame and "✔ YOUR VOTE".

| Region | Rect | Component |
|---|---|---|
| Top strip | x 38–1242, y 24–80 | title "CHOOSE THE NEXT WAVE · W5 of Containment" · `ReadyBar`-style per-player states (✔ / … / ⏭) · timer `Meter` + digits |
| Branch cards | 3 × 360 × 496, gaps 24, centred, y 104–600 (looked-at lifts 8 px) | **GAP: Card(Branch)** (wave glyph + type, goal, modifier chip, limits, reward, card text, prize rule, arena) + **GAP: VotesBand** (pips 32 px, "▸ LEADING" / "TIE") + `Bracket` × 4 (56 px arms) |
| Player row | 4 × 295 × 136 at the select column x, y 640–776 | `PlayerFrame` (no join prompt; empty slots blank) + state line + `HintBar` ≤ 2 |
- **Focus start:** each bracket on the default card. **Hints:** choosing "Ⓐ Vote · Ⓑ Later" · voted "Ⓐ Move vote · Ⓑ Clear".

**Redesign delta:** **no change** to the layout (§12 + §19.4b as built). Kit port: `Bracket`, `PlayerFrame`, `HintBar`; the shared board frame gets corner ticks (shared surface, C1).

**Risks at 130% (1–2P; 115% at 3–4P):** the card's `howTo` line and arena line drop first, then the card text goes to 2 lines (§12.7). 4 pips + "▸ LEADING" in a 336 px band. Wave and reward glyphs are not in the atlas yet (§13.3).

## 7. Pause, disconnect and the playtest cards (`mockup/pause`, `:2` today's card for comparison, `mockup/pause-builds`, `mockup/pause-confirm`, `mockup/disconnect`, `mockup/playtest-note`)
**Purpose:** stop the whole game for everyone. Anyone drives (Q-130). Read the wave, builds, help and settings; leave or restart on purpose.
**Mock state:** 4P in W3, opened by ▲ P2 (frame in amber, "by ▲ P2"). Playtest build, so NOTE shows: 9 rows today. Focus on RESUME with the ▲ shape at its corner. **1P:** 7 rows (no PLAYERS), "by ● P1".

| Region (proposed wide card, Choice C4 (b)) | Rect | Component |
|---|---|---|
| Scrim | full window | `scrim.modal` over the frozen world |
| Card | x 160–1120, y 64–736 | `Modal(centred)` with corner ticks, 3 px owner frame of the opener |
| Title row | y 88–136 | "PAUSED" `type.title` · "by ▲ P2" right · run line "Containment · W3 of 6 · ◈ NORMAL · 11:42" `type.min` |
| Rows | x 192–592, y 160 + 56·i (+16 px for the rule) | `ListRow` × 8: RESUME · BUILDS · NOTE (`Chip` TEMP) · HELP · SETTINGS · PLAYERS · *(1 px rule)* · RESTART RUN · ABANDON RUN; ends y 624 |
| THIS WAVE pane | x 624–1088, y 160–624 | `TextBlock`: objective in words, the limits ("◆ by 0:50 for ◎ +6 each · more enemies after 1:10 · ✗ fails at 1:40 · XP and ◎ are kept; ⇄ Exchange opens even if you fail"), the branch reward. Replaces the WAVE row (waves only; a break shows "THE BREAK": next wave + vote state) |
| Help · hints | y 640 · y 688 | help line · `HintBar` Ⓐ Select · Ⓑ Resume · ↑↓ Move · View Tips (last device) |
- **BUILDS:** each player's Breakdown in their quadrant (1P centred, 2P halves), each pages their own with LB/RB. "LEFT" / "DISCONNECTED" quadrants greyed with words.
- **Confirm** (`pause-confirm`, ABANDON at 4P): `Modal` x 320–960, y 216–584 + `HoldButton(irreversible)` (hazard edge) + countdown status "▲ P2: abandoning in 2 · Ⓑ cancels".
- **Disconnect** (`disconnect`): `Modal(centred)` x 290–990, y 232–568, `Hazard` header band, the dropped player's shape 44 px, `HoldButton` "hold Ⓧ Continue without ▲ P2".
- **Playtest cards (light):** NOTE card and the after-wave pulse survey shown once each at 4P (pulse = one column per player). Dev only: kit port, no redesign.

**Redesign delta**
- **Wide card with a THIS WAVE pane** (C4): 9 → 8 rows, and the wave's goal and limits are readable at a glance with no extra page. A rule separates RESTART / ABANDON from the rest.
- NOTE gets a TEMP `Chip`, like the menu's PLAYTEST.
- The confirm card's destructive button gets the hazard-stripe edge (design-system §4).
- Holds, countdowns, auto-pause reasons, View Tips: **no change**.

**Risks at 130% (1–2P runs; 3–4P runs pause at 115%):** today's narrow card can't hold 9 rows at 130% (pause-menu §9 planned 8 at a 66 px pitch = 528 px). The wide card fits 8 rows × 64 + the rule (528 px, y 152–680) if it grows to y 24–776 as pause-menu §9's 130% plan does; help line y 690, hints y 730. The pane text at 130% → 2 pages (Y More). Opener colour ▲ amber vs the gold pickup hue: the shape + "P2" carry it.

## 8. Results (`mockup/results`, `:2` 4P loss, `mockup/results-unlock`)
**Purpose:** close the run, show each build, start again fast. Retry · Character select · Menu (§19.3).
**Mock state, 1P win:** "CONTAINMENT CLEARED · 31:42 · ◈ NORMAL", run track "W1 ⧗✔ W2 ✕✔ ◇⇄ W3 ▦✔ W4 ⬡✗ ◇★◎ W5 ⊛✔ ♜✔ ♜✔" ("waves 6 / 7 · 1 failed"; run shape from data, illustrative). P1 build (Gravity Well E2, …). Research block +91 with 5 breakdown lines, "Total 64 → 155", "Next: Overclocked · ready in the LAB 🔓". Challenge "Cold Storage ✔ COMPLETE". **`:2` 4P loss:** "RUN OVER · lost in W5 of Containment · 21:10", research band (2 rows), 4 columns with frozen builds, ◆ P4 "left at W4" (so RETRY is unavailable, "◆ P4 left"). **`results-unlock`:** the NEW UNLOCK card (Cryo Failure, "completed by ■ P3").

| Region | Rect | Component |
|---|---|---|
| Header | x 38–1242, y 24–112 | outcome `type.title` + **GAP: RunTrack** (wave glyph + ✔/✗/☠/·) |
| 1P body | build x 38–806, y 124–664 · research x 830–1242 | build: 4 `Tile` + 4 implant rows (`{slot}` + name) + StrainMarks + serum and item lines · research: `Chip(Research)`, count-up `type.display`, breakdown `ListRow`s, challenge `Meter` |
| 2P+ body | band y 124–192 · columns 4 × 295, y 204–664 at select x | `PlayerFrame` (the "left" state greyed with words) + `Tile` 2 × 2 + `{body}` + StrainMarks + counts + `HintBar` "Ⓨ Build · Ⓧ Research" |
| Exit bar | y 688–744 | 3 × `ListRow` buttons 360 × 56 (shared focus with the last mover's shape) + hint line y 750 |
| Unlock card | x 340–940, y 250–550 | `Modal(centred)` + Portrait 128 + "Ⓐ OK" |
- **Focus start:** RETRY (CHARACTER SELECT after a subject unlock).

**Redesign delta:** kit port (`PlayerFrame`, `Tile`, `Modal`, buttons). **Option: a RUN STATS block** (C5) on the 1P right column under research, and as page 2 of Build details at 2P+ (fake: damage dealt, kills, best weapon, HP healed, revives, ◎ spent; marked "sample"). Otherwise **no change** (§15, §19.3, §20.4).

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
**Decided: C1 (a) · C2 (b) · C3 (a) · C4 (b) · C5 (b) · C6 (a) · C7 (b).** The table keeps the options for the record.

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
| `mockup/break-build` · `mockup/break-breakdown` | `breakdown:2` page 2 | 1, 4 |
| `mockup/break-trade` | — | 2, 4 |
| `mockup/break-ready` | `:2` checklist option (a) vs (b) | 1, 4 |
| `mockup/break-prep` | — | 1, 4 |
| `mockup/vote` | `:2` last call | 1, 4 |
| `mockup/pause` | `:2` today's narrow card · `pause-builds` · `pause-confirm` · `disconnect` · `playtest-note` | 1, 4 (builds also 2) |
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
| BuildRail (1P) and BuildStrip (2P row, 3–4P strip, 1P in-wave strip) | break, HUD | `BreakScreen.Rail.cs`, `WaveHud.BuildStripDraw` |
| BodyFigure (Breakdown page 1) and a kit BodySlot glyph | break, results | `Ui.BodySlot` helper, `BreakScreen.Breakdown.cs` |
| ElementMark (solid / hollow striped hex), StrainMark (ring + pips), ReactionMark (two-colour diamond) | break, select, results | `BuildIcons` (screen code) |
| CraftBracket (joins two tiles + label) | BUILD | `Tile(Target)` outlines one tile only |
| TipLine + Explain overlay (badges + legend) | break | `BreakScreen.Tips.cs` |
| Card kinds: Branch (vote), Subject and Challenge (Lab), Action (TRADE) | vote, Lab, TRADE | `CardKind` has weapon / serum / implant / item / stat only |
| VotesBand (pips + LEADING / TIE) | vote | `BreakScreen.Vote.cs` |
| RosterTile + Portrait (listed in design-system §7, not in `Kit.cs`) | select, Lab, results | `Portraits.cs` (screen code) |
| RunTrack | results | `ResultsScreen` |
| Banner with inline actions, expiry bar, "1 of n" | TRADE, charge buy | `Banner` is text only |
| DeviceChip (pad glyph + name) | menu home | — |
| Token `type.wordmark` (96 px) | title, menu | literal in `MainMenu` |
| **Glyphs not in `glyphs.json`:** pad and key glyphs (`pad.*`, `key.*`), wave types (⧗ ✕ ⊛ ⬡ ▦ ⇥ ♜), branch rewards (◎+ ⇧+ ▣ ★◎ ⇄), revive ⚕ / ⚕̸, role icons, body slots, ⇧ level, ⚠, ⛨, ⏸ | everywhere | drawn as font characters or screen code |
| Model-render icons for weapons and implants (`--render-icons`) | break, results, Lab | none yet: greybox (family pictogram + mode badge), so the mocks use the greybox |
- Where a gap's drawing already exists as a static routine (Rail, Breakdown figure, objective line), the builder may call it and caption the cell "legacy draw". Otherwise draw a dashed `line.idle` placeholder with the gap name in `type.min`, so the sheet shows what N2 must build.

## Review notes
