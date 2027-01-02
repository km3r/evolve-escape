# UI design system

Status: Approved (user, 2026-12-11; font per Q-178 (a): Barlow + Barlow Semi Condensed for now, final pick from the Issue 20 type specimen) · Owner: ui-ux-designer · Last updated: 2026-12-21

Source: N1 Issue 1 (UI design-system spec); built by Issues 19 (ADR-0006), 20 (tokens, font, glyph atlas), 21 (components, gallery, router, break sections, `ui-matrix`) and 22 (all-screens mock-ups). Decisions it follows: **Q-162 (b)** (system in N1; every screen redesigned together in N2, the break against a launch-size stress fixture), **Q-166 (a)** (keep the code-drawn `UiCanvas`; tokens in data and a screen router; no `Control` + Theme), **Q-167 (a)** (lab-terminal look, string keys for all text, one bundled OFL font, hazard stripes never in the reserved hostile hue), **Q-169 (d)** (vector glyphs for items, serums, strains and reactions; model renders for weapons and implants). `ui-ux.md` §1–§2 (sizes, identity) and §20.7 (accessibility) still hold; this doc says how the system enforces them.

Numbers here are starting points and ranges. The values live in data (§2). Positions are in the 1280×800 design space, which `UiCanvas` scales by window height.

**The rules in force today (names, symbols, numbers, button order) are on one page: `rules.md`.**

## 1. Boundaries (what ADR-0006 records)
| Layer | Lives in | Rule |
|---|---|---|
| Tokens (colour, spacing, radius, stroke, motion, type, sizes) | data: `presentation/ui-theme.json` | no colour or size literal in `client/src/Ui/` (lint) |
| Glyphs (vector pictograms) | data: `presentation/glyphs.json` + `presentation/glyphs/*.svg` | a new strain, element, reaction or item glyph is a data edit |
| Text | data: string tables (§5) | no user-visible literal in code |
| Settings rows, menu items, pause items, break sections | data (registries by ID) | a new row or section needs no enum edit (rule 9) |
| Components and layout solvers | code (`client/src/Ui/Kit/`, assumption) | pure layout maths testable without Godot where possible |
| Screens | code plug-ins registered by ID (§9) | the router, not a `Mode`/`Page` enum, decides what's on screen |
- Accepted trade-off (Q-166): no built-in focus navigation or AccessKit. The kit does its own focus per player, so four cursors can act at once (the break, select, vote, results). A menu screen reader stays a stretch item.

## 2. Tokens
**Data home: `game/content/base/presentation/ui-theme.json`** (the name Issue 20 and PRD story 24 use). Player and hostile colours stay in `presentation/palette.json` (Q-116 lint); the theme refers to them by alias (`@players[n]`, `@hostile`) and never copies them. Add-on packs may override tokens (ADR-0003 `override`).

File shape (structure only; values are data):
```
{ "color":   { "surface.0": "#…", "surface.panel": "#…", …, "focus": "@text.1", "owner": "@players" },
  "space":   { "1": 4, "2": 8, … },
  "radius":  { "sm": 4, … },  "stroke": { "hair": 1, … },
  "type":    { "floor": 22, "body": { "px": 24, "weight": 400 }, "num": { "px": 30, "features": ["tnum", "zero"] }, … },
  "motion":  { "base": { "s": 0.3, "ease": "out-cubic", "reduced": "fade:0.15" }, … },
  "size":    { "safe.hud": 0.05, "safe.menu": 0.03, "icon.wave": 36, … },
  "lint":    { "contrastPairs": [["text.2", "surface.card", 4.5], …] } }
```

### 2.1 Colour (semantic names; starting values = today's `Ui.cs` constants, so Issue 20 changes no pixels)
| Token | Starting value | Used for |
|---|---|---|
| `surface.0` | `#0D1117` opaque | full-screen backdrops (PREP §23, sheets) |
| `surface.panel` / `surface.strip` | `#0E0F14` at 92% | player panels, shared strip |
| `surface.modal` | `#11151B` at 96% | modals |
| `surface.card` / `surface.cardItem` / `surface.tile` / `surface.button` | `#1B2029` / `#1E1F27` / `#161B23` / `#20262F` | cards, item cards, weapon tiles, buttons |
| `line.card` / `line.rule` / `line.frame` / `line.idle` | `#2E3644` / `#2C333E` / `#333A46` / `#3A4250` | card edges, rules, panel frames, unfocused control frames (folds today's 6 near-identical greys into 4) |
| `text.1` / `text.2` / `text.off` | `#F2F2F2` / `#A8ADB8` / `#6B7080` | primary, secondary, disabled (disabled only; a reason always shows in `text.2`) |
| `ink` | `#10141A` | text and pictograms on light fills (chips, key caps; merges `#0E0F14` and `#10141A`) |
| `scrim.break` / `scrim.modal` | black 70% / black 55% | frozen arena behind later breaks; behind a modal |
| `focus` | `text.1` | the 3 px focus frame (white = focus, everywhere) |
| `owner` | `@players[n]` | thin lines, frames, brackets, shape marks (never fills, `ui-ux.md` §2) |
| `stripe` | `text.2` at ~30% (assumption) | hazard stripes (§4); **never** hostile, a player hue, pickup gold or an element hue |
| `delta.gain` / `delta.loss` | TBD (Issue 20 audit) | stat changes; ▲ / ▼ carry the meaning, colour is the second cue; loss is never the hostile hue |
| `hud.limit` / `hud.place` | `#FF4D6D` / `#7FE3FF` (art owns) | the limit track, placement cues (`ObjectiveHud`) |
| `pad.a/b/x/y` | today's Xbox colours | device glyph fills (§6.3) |
**Colour lint (Issue 20, extends `PaletteLint`):** every `contrastPairs` entry meets its ratio (text ≥ 4.5:1, focus and owner lines ≥ 3:1 against every surface they sit on); `stripe`, `hud.*` and `delta.*` stay ≥ ΔE2000 15 from hostile, gold and each player colour in normal vision and the three Machado 2009 views; an unknown token reference fails `validate`.

### 2.2 Spacing, radius, stroke
| Group | Tokens (design px at 800p) | Rule |
|---|---|---|
| Space | 4 · 8 · 12 · 16 · 24 · 32 · 48 | a 4 px grid; gaps between focusable items ≥ 8 |
| Radius | sm 4 · md 6 · lg 8 · pill = height/2 | rounded is the default. **Chamfered (notched) corners are reserved for `mode:aimed` cards** (`ui-ux.md` §2), so the lab look never uses them |
| Stroke | hair 1 · frame 2 · focus 3 · glyph ≥ 2 at 22 px (scales with size) | player-owned frames use `frame`; only focus uses 3 |

### 2.3 Sizes and layout
| Token | Value | Source |
|---|---|---|
| Design space | 1280 × 800; scale = window height / 800 | `UiCanvas` |
| `safe.hud` / `safe.menu` | 5% / 3% inset; the *Screen margin* setting moves both (0–5%) | `ui-ux.md` §1 |
| `icon.wave` / `icon.card` / `icon.min` | 36 / 26 / 22 | §1 |
| `row.menu` / `row.settings` | 48 / 48 (64 at 130% text) | §18, §20.7.4 |
| `target.mouse` | ≥ 32 × 32 hit area | mouse never required, but must be easy |

### 2.4 Motion (every animated token has a `reduced` twin)
| Token | Default | Reduced motion | Flash reduction |
|---|---|---|---|
| `fast` / `base` / `slow` | 0.15 / 0.3 / 0.4 s, ease-out | cut, or a 0.15 s fade | — |
| `hold.confirm` / `hold.leave` | 0.5 / 0.6 s | unchanged (input timing, not decoration); the press-twice option replaces holds (§8) | — |
| `pulse` | 1 Hz, opacity swing ≤ 40% | static (3 px frame or hatching) | swing ≤ 20% |
| `blink.max` | ≤ 3 Hz (`A11y.Blink` 2.5) | static | static |
| `toast` | 2.5 s on screen (assumption) | fade only | — |
All motion goes through the `A11y` gate (`client/src/Accessibility.cs`), so the flash log still sees it.

## 3. Type
### 3.1 Scale (design px at 800p × the text-size setting 100 / 115 / 130%, Q-117)
| Token | px | % of height | Use |
|---|---|---|---|
| `type.min` | **20** | 2.5 | hints, sub-lines, chips, hint-bar labels |
| `type.body` | 22 | 2.75 | body, summaries, modal text |
| `type.label` | 24 | 3.0 | card names, menu rows, buttons |
| `type.num` | 28 | 3.5 | numbers, prices, timers, headings (tabular numerals) |
| `type.title` | 34 | 4.25 | screen titles |
| `type.display` | 48 | 6.0 | wave intro, results headline (assumption) |
- **3–4P cap (Q-182, 2026-12-21):** with 3 or 4 players joined, the effective text scale is min(setting, 115%). 130% applies at 1–2P and on screens with no players joined (title, menu, Lab, Settings, Help from the menu). The setting itself is kept and returns when the count drops to 1–2 (`ui-ux.md` §20.7.4). The kit reads one effective scale; no screen checks the player count itself.
- **The floor is 20 px at every text size and player count.** Today the build steps text down to 18 px (`Ui.MinPx`, the 2026-11-16 text-fit pass); the floor token replaces it. Reflow order when text doesn't fit: (1) wrap onto the lines the box has, (2) step down, but never below 20, (3) the short form (weapon `short` field, Issue 20, replacing `Ui.ShortName`), (4) move it to a modal or a new page. Never "…", and numbers, prices, button verbs and losses are never moved (§20.7.4).
- Line pitch 1.18 × px. Weights: Regular 400 and Bold 700 (SemiBold 600 if the chosen font has it).
- **Numerals:** every number style turns on tabular figures (`tnum`) and, if the font has it, the slashed zero (`zero`) through `FontVariation` OpenType features. Columns of prices, HP and timers stop jittering. This is the "monospace numerals" of Q-167 without a second font.
- **Crisp at every resolution:** text drawn under the canvas scale must stay sharp at 4K (×2.7). Use MSDF font rendering or oversampling set from `DesignScale` (assumption; tech-architect picks in ADR-0006, and the `ui-matrix` 4K shots check it).

### 3.2 Font candidates (one bundled OFL family, Q-167)
Needs: SIL OFL 1.1; Latin; Regular + Bold; tabular figures; legible at 22 px on a 7" Deck at 1280×800 and at 2.5 m from a TV; narrow enough for 4P quadrants. Shipped unmodified next to its `OFL.txt` (no subsetting, which matters for fonts with Reserved Font Names). Fonts stay plain Git, not LFS (Issue 28).
| Candidate | Why | Watch |
|---|---|---|
| **Barlow** + Barlow Semi Condensed | DIN-like signage grotesk, the closest match to today's Bahnschrift, so metrics and the fit probe move least; the semi-condensed cut eases 4P quadrants; wide weight range | the "terminal" voice comes from tabular numerals, caps labels and frames rather than the letterforms. Verify `tnum` in the files |
| **IBM Plex Sans** (+ Plex Sans Condensed) | the strongest lab / instrument voice; tabular figures and slashed zero; clear Il1 and 0O | wider than Bahnschrift, so more step-downs and wraps at 4P |
| **Atkinson Hyperlegible Next** | designed for low-vision legibility; tabular figures in the family | the least "lab"; Reserved Font Names, so it must ship unmodified |
- Ruled out: monospace-only faces as the only font (JetBrains Mono, Space Mono, Share Tech Mono): too wide for 4P cards. Display "sci-fi" faces (Orbitron and similar): weak at 22 px.
- Symbols that carry meaning (▲ ▼ ✔ ⚠ ◈ ★ 🔒, device buttons) come from our own icons, never from the computer's fonts. In a sentence they are characters of `EvolveSymbols.ttf`, built from the same SVGs (`game/tools/symbol-font.py`; `rules.md` §3).
- The gallery's type specimen sheet (§12) shows all three at every `type.*` size, at 800p and 1080p, so the user can choose from one screen.

## 4. The lab-terminal look (Q-167 (a))
**Menus and shared screens now use tank glass (Q-265 (b), 2027-01-01; `rules.md` §7).** The frames and ticks below still hold in a player's own panels.
On the current neutral dark base. Each item is a token or a component variant, so the look can be retuned in data.
| Element | Rule |
|---|---|
| Numerals | tabular everywhere (§3.1) |
| Section labels | caps, Bold, `type.min`, `text.2`, tracking +6% (assumption); for example `PICKS · 1 OF 2` |
| Panel frames | 1 px `line.frame` with 8 px corner ticks (instrument registration marks) drawn **outside** the rounded corner, so they never read as the aimed notch |
| Backdrop motif | `surface.0` with a faint 1 px grid (≤ 6% lightness over the surface; assumption), used only on full-screen backdrops (PREP, menu, Lab, gallery) |
| Hazard stripes | 45° bands, 6–10 px, in `stripe` on a transparent ground. **Only** on the edge band of caution chrome: irreversible HoldConfirm cards (fuse, abandon, restart, sell), the disconnect overlay header. Never as a fill behind text, never in world space (in the world, stripes mean live hostile floor), never in the hostile hue, a player hue, gold or an element hue |
| Not used | scanlines, CRT curvature, flicker, a blinking caret, chamfered corners (aimed only) |

## 5. String keys (Q-167: English only, localization-ready)
**Not built (2027-01-01).** Text lives in code and in content files; tests check its words and symbols there (`rules.md` §2–§3).
- Every visible string comes from a key: `T("ui.break.ready")`, with named placeholders (`"Starting on {difficulty} in {n}"`). UI chrome text: `game/content/base/strings/en.json` (assumption: the path is tech-architect's call in ADR-0006).
- Content text (names, descriptions) already lives in content files. Its key is derived from the ID (`weapon/security-smg.name`), and the English source stays in the content file, so no content file has to change (assumption; ADR-0006 confirms).
- Lint: no string literal reaches `Ui.Text` (an analyzer or source test); every key resolves; unused keys warn.
- Plurals and number formats: one helper (`{n} wave|waves`); TBD the format when a second language is real.

## 6. Icons: glyph atlas and model renders (Q-169 (d))
### 6.1 Vector glyphs (items, serums, strains, reactions, elements, UI symbols)
- **Source:** one SVG per glyph in `game/content/base/presentation/glyphs/<name>.svg` (white, on a 24-unit square, strokes ≥ 2 units), indexed by `presentation/glyphs.json`: name → file, family (`player`, `element`, `reaction`, `strain`, `family`, `mode`, `slot`, `ui`, `pad`), default size, two-tone layers if any. Content refers to glyphs by name (`elements.json` `glyph`, strains, reactions, items). This replaces the `Icon` enum and the `Glyphs` map; today's ~35 code-drawn pictograms are ported once (Issue 20).
- **Frames stay components:** the reaction hex frame, the strain pill, the family tag outline, the mode badge and the evolved double frame are drawn by the kit around the glyph, so the shape families (`ui-ux.md` §2, style guide) can't drift per glyph.
- **Atlas:** at startup and on a resolution or text-size change, each glyph is rasterized at the sizes in use × `DesignScale` (Godot loads SVG at runtime; assumption: confirm it's in the export templates) into one atlas texture, then tinted by the draw call. Path-data JSON drawn with polygons is the fallback if runtime SVG isn't available.
- **Lints (Issue 16):** stroke ≥ 2 px at 22 px; content inside the safe circle; dHash distinct within a family; no glyph shared across families; legible in greyscale.
### 6.2 Model renders (weapons, Evolved weapons, implants)
- A client command (`--render-icons <kind|id>`, assumption; with Issue 13's gallery) renders each model with a fixed orthographic 3/4 camera, the toon light rig and the dark outline, on transparent, at 256 px, into `game/client/assets/icons/<kind>/<id>.png` (LFS). Re-run when a model changes; the art review tool (Issue 17) shows them on its sheet.
- Drawn at 26–48 px on cards and tiles, **never tinted**. Implants add the body-slot badge (`ui-ux.md` §2) in a corner, because the slot is the decision.
- **Greybox fallback:** a weapon with no model shows its family pictogram in the tag outline plus the mode badge, and `validate` reports the missing icon (Issue 11 coverage).
### 6.3 Device glyphs
Button glyphs per device family (Xbox, PlayStation, Deck, keyboard key caps) are atlas glyphs keyed `pad.<family>.<button>` and `key.<name>`. Each player's hints use their own device (`ui-ux.md` §1).

## 7. Components (Issue 21)
Each one draws from tokens only, reports text and boxes to the fit probe, has every state below in the gallery, and takes a player owner (P1–P4) where relevant.
| Component | Purpose | States and variants |
|---|---|---|
| **PlayerFrame** | a player's panel, column or quadrant: owner line, shape + "Pn", header slot | active · ready ✔ · nudged (pulse; reduced: static 3 px) · disconnected (⚠ + words) · out / spectating · empty (join prompt) |
| **Card** | offers: picks, shop, Lab, vote, select tiles | kind: weapon auto (rounded) / aimed (notched) / hybrid, serum (pill), implant (square + band), item, stat · normal · focus · hovered by other players' brackets · can't afford (reason chip) · locked 🔒 / 🔓 · NEW · chosen · dimmed under a modal · one ribbon (priority `ui-ux.md` §19.8) |
| **Tile** | owned weapon or slot | filled (tier or E-tier, element, mode badge) · empty · outlined as a pairing or craft target · focus |
| **Chip** | small labels | strain (fill + ink glyph) · family tag · status (NEW, ★ SET, ⊘ cost) · difficulty ◈ · research {rd} · count |
| **StatDelta** | before → after | row · inline · compact (▲ +3); ▲/▼ always shown; losses are never hidden; numbers aligned by tabular figures |
| **HintBar** | button hints for one device | per-device glyphs; "hold Ⓐ"; the drop order when short of room (View, then the LB/RB pair, then trailing) |
| **Stepper** | ◀ value ▶ | settings rows, amount pickers, fuse-partner choice · ends disabled or wrapping · hold to repeat |
| **Tabs** | sections on LB/RB | current · available · disabled (skipped by LB/RB) · count badge; built from the break section registry (§10) |
| **Modal** | detail, confirm and pages | in-panel (never over another player's panel) or centred (shared screens); pages with dots, never scrolling; ◀▶ neighbours |
| **Toast** | short notices | per-player or shared; queued; always words |
| **HoldConfirm** | irreversible actions | hold fill · press-twice alternative (§8) · irreversible variant with hazard-stripe edge (§4) · cancelled by moving focus |
| **ReadyBar** | team readiness | shape + ✔ / hollow box per player · countdown that names the difficulty · nudge |
| **Quadrant solver** | 1–4P layout | §8 |
| Supporting | Button/ListRow, Meter (HP, XP, progress; hatched variants), Banner, Bracket (per-player cursor on shared boards), Glyph, TextBlock (wrap and step-down to the floor), Backdrop/Scrim, PageDots, Portrait |

## 8. Layout solver and focus
- **Quadrant solver** (a pure function, unit-tested outside Godot): (player count, canvas design size incl. 16:9 width, safe inset, text scale) → panel rects, the shared strip or quadrant, and each panel's size class (S/M/L → card counts per `ui-ux.md` §5.2). The extra 16:9 width widens cards; it never adds cards. Select keeps its 4 fixed columns (§6.2) through the same solver.
- **Focus:** each screen keeps focus per player slot. D-pad and stick move by grid neighbours (geometry-based, wrap off). The mouse moves only the keyboard-mouse player's focus (BUG-0009 rules). Every component is reachable with a d-pad; no mouse needed.
- **Holds:** a global accessibility setting `input.holdMode` = hold / press twice (assumption: a new row in the settings data) turns every HoldConfirm into press-twice; held gameplay inputs follow the combat-designer's toggle options.

## 9. Screen router
- **Screens are IDs** (`screen/title`, `screen/menu`, `screen/help`, `screen/settings`, `screen/lab`, `screen/playtest`, `screen/select`, `screen/run`, `screen/prep`, `screen/break`, `screen/vote`, `screen/pause`, `screen/results`, `screen/disconnect`, `screen/gallery`). Each is a code plug-in registered by ID (rule 9); optional per-screen data in `presentation/screens.json`: layer band, input scope, whether it holds the sim, backdrop token, ambience cue, transition token.
- **Model:** one base screen (title, menu, select or run) and a stack of overlays (prep or break, vote, results, pause, pause pages, disconnect). The run's HUD layers belong to `screen/run`. API: `Go(id, args)` (replace the base), `Push`, `Pop`, `Top`, `Has`.
- **Cover before swap:** when the base changes, the outgoing screen stays drawn until the incoming one draws its first frame, or a backdrop covers both. No frame shows neither. This is `ui-ux.md` §23's rule made general.
- **Input scopes:** `any-device` (menu, Lab: Q-105), `per-player` (select, break, vote, results), `joined-only` (pause and its pages). The router owns the slot ↔ device map (`SlotRouter`) and hands each slot's buttons to the top screen that takes input; toasts and banners never take input.
- **Lists as data:** main-menu items, pause items and settings rows are data entries with an action ID (`action/resume`, `screen/help`, …), replacing the `Page`, `Item` and `MenuAction` enums and the `ComingLater` list.
- **Agents:** `--screen <id>` opens any screen directly; one `--keys <screen>:<player>:<keys>` replaces `--menu-keys`, `--select-keys`, `--ui-keys` and `--results-keys` (proposal; the old flags stay as aliases until the QA scripts move).

## 10. Break section registry
`presentation/break-sections.json`, one entry per section, each with a code plug-in of the same ID:
| Field | Example |
|---|---|
| `id` | `section/picks`, `section/shop`, `section/loadout`, `section/trade`, `section/ready` |
| `order`, `label` (string key), `glyph` | tab order, tab text, tab glyph |
| `shownWhen` | condition ID: `cond/always`, `cond/exchange-break` (TRADE) |
| `enabledWhen` | `cond/not-prep-break` (SHOP and LOADOUT are dimmed and skipped before W1, §19.7) |
| `openFirst` | priority for opening focus: picks if an offer waits, else shop; in the prep break, ready |
- The vote board stays a screen (`screen/vote`, §12 of `ui-ux.md`), not a section. A new section (codex peek, a mode's extra tab) is a data entry plus one plug-in.

## 11. `ui-matrix`
`game/tools/ui-matrix.ps1` (PowerShell; runs from Git Bash through `pwsh`), one exit code, part of `check.ps1` once it's fast enough (assumption: nightly until then).
| Axis | Values |
|---|---|
| Players | 1 · 2 · 3 · 4 |
| Resolution | **1280×800 (Steam Deck, the binding case)** · 1280×720 · 1920×1080 · 3840×2160; smoke only (fit probe, 4P, 100%): 2560×1080 (21:9), 1024×768 (4:3) |
| Text size | 100 · 115 · 130% at 1–2P and no-player screens; 100 · 115% at 3–4P (130% is capped to 115%, so it isn't a separate run; Q-182, 2026-12-21) |
| Colour view | normal · deuteranopia · protanopia · tritanopia · greyscale |
| Screens | every gallery page; from Issue 22, every screen mock-up |
- **Fit pass:** players × resolutions × text sizes for every screen state, with the fit probe on. Fails on overflow, overlap, any "…", trimmed numbers, any text below 22 design px, any icon below `icon.min`, focusable content outside `safe.menu`, HUD outside `safe.hud`.
- **Colour pass:** the colour views are post-processed from the 1080p / 100% shots at 1P and 4P (the same Machado 2009 matrices as `PaletteLint`), so they cost no extra renders. Output: one contact sheet per screen (normal + the four views side by side) for the user's review.
- Shots go to a gitignored folder; one accepted contact sheet per screen is committed (as Q-122).

## 12. Gallery
`screen/gallery`, opened with `--gallery ui` (beside Issue 13's content galleries) or a dev-only main-menu entry (hidden in release builds).
| Page | Shows |
|---|---|
| Tokens | colour swatches with contrast ratios, spacing, radii, strokes, motion samples (default and reduced) |
| Type | the specimen: every `type.*` size at 100/115/130%, numerals in a price column; the font candidates side by side (§3.2) |
| Glyphs | every atlas glyph at 22 / 26 / 36 / 48 px on panel and card fills, plus the model-render icons and their greybox fallbacks |
| Components | each component in every state, owned by P1–P4 |
| Layouts | the quadrant solver at 1–4P with dummy content; the launch-size stress fixture break (~30 weapons, 15+ stats, 8 strains; Issue 21) |
| Screens (Issue 22) | every screen composed from components at 1P and 4P: the N2 build spec once approved |
- Input: LB/RB page, d-pad item, Ⓨ cycles the text size (at 3–4P it applies the game's 115% cap and captions "130% → 115% at 3–4P"; Q-182, 2026-12-21), Ⓧ cycles the colour view live (a full-screen CVD shader), Ⓑ back. `--gallery-page <id> --screenshot <png>` for agents.

## 13. By player count
The system itself is count-agnostic; the solver and `ui-matrix` make every screen prove 1, 2, 3 and 4P. Per-player state (focus, modals, holds, toasts, device glyphs) is always per slot; shared state (vote board, ready bar, countdowns) uses the Bracket and ReadyBar components with shape + colour per player.

## 14. Accessibility (system level)
- Text floor 22 px and the 100/115/130% steps, checked by `ui-matrix` at every resolution, Deck included. At 3–4P the scale caps at 115% (Q-182, 2026-12-21): four quadrants can't hold 130%, and the user judged it not needed there. The Text size row's help line says so.
- No colour alone: components carry a shape, glyph or word for every state (focus = white frame, owner = shape + line, locked = 🔒, can't afford = reason chip).
- CVD and greyscale lints on tokens, and the gallery's live colour views. Colour-blind *modes* stay "coming later" (Q-106); with tokens they become alternate token sets.
- Reduced motion and flash reduction are token twins, not per-screen code.
- Hold or press-twice for every HoldConfirm (§8).
- Remapping and subtitles are outside the UI kit; their settings rows are data rows here.

## 15. Build order and needs
| Issue | Delivers |
|---|---|
| 19 | ADR-0006: §1 boundaries, token source, router (§9), the 4-cursor focus model, the font rendering pick (§3.1), the string-key paths (§5) |
| 20 | `ui-theme.json`, the colour and size lint, the font (after the user's pick), the glyph atlas and `glyphs.json`, weapon `short`, settings rows as data. Today's screens read tokens with no layout change; the 22 px floor ships here, so the probe finds the 18–20 px places (narrow 3P/4P cards, 20 px caps headings in `BreakScreen`), which reflow by §3.1 |
| 21 | components, quadrant solver, router, break section registry, gallery, `ui-matrix`, stress fixture |
| 22 | every screen mocked on the gallery at 1P and 4P for one review |

## Open / TBD
- TBD (art-director): `delta.gain` / `delta.loss`, `stripe` and grid values; the icon camera angle and light rig; the ported glyph set.
- TBD (tech-architect, ADR-0006): MSDF vs oversampling; runtime SVG in exports; string-table path and content-key derivation.
- TBD (qa-lead): whether `ui-matrix` runs in every `check.ps1` or nightly (time budget).
- The font pick is the user's: raised to the main session for an `open-questions.md` entry (Barlow / IBM Plex Sans / Atkinson Hyperlegible Next).

## Review notes
- **2026-12-29 (user: "shrink the font a tad"), changes §3.1:** the type scale is one step smaller (min 20 · body 22 · label 24 · num 28 · title 34 · display 48) and the floor is 20 px. `ui-theme.json`, the lint and the tests have it; §3.1's table and the other "22 px" mentions here still show the old values. Details: `ui-ux.md`, last note.
