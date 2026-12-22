# 0006: UI on `UiCanvas` with tokens and a router

Status: Accepted (user approved the write-up 2026-12-21) · Owner: tech-architect (ui-ux-designer records it) · Date: 2026-12-11 · Decided: 2026-11-21 (user, Q-166 (a), no spike) · Supersedes: — · Superseded by: —

## Context
- N2 redesigns every screen against `docs/design/ui/design-system.md` (Approved 2026-12-11) and `ui-ux.md` §24. Its §1 "Boundaries" lists what this ADR records.
- **Today:** one code-drawn kit. `UiCanvas : Control` paints in a 1280×800 design space scaled by window height (`Ui.cs:623`). ~10,000 lines in `client/src/Ui/` (20 files) with ~159 inline colour constructions, an `Icon` enum plus a `Glyphs` map, `Page`/`Item`/`MenuAction`/`PauseAction`/`ResultsAction` enums, `Ui.MinPx = 18`, and a `SystemFont` (Bahnschrift) that the Deck doesn't have (assumption: SteamOS ships no Bahnschrift).
- **Forces:** the break, select, vote and results screens have **4 simultaneous cursors**; rule 9 (screens, sections and rows must grow without enum edits); agents verify by screenshot and the fit probe; the Deck at 1280×800 is the binding case.
- Related: Q-166 (a), Q-167 (a) (lab look, string keys, one OFL font), Q-169 (d) (vector glyphs + model renders), Q-178 (a) (Barlow for now), ADR-0002 (sim separate), ADR-0003 (packs, plug-ins by ID, §8 presentation, §9 strings), ADR-0005 (fonts in plain Git).

## Decision
**Keep the code-drawn `UiCanvas`.** Add tokens in data, a screen router, data registries for lists and break sections, and a pure C# UI model. No `Control` + Theme.

### 1. Boundaries
| Layer | Lives in | Pure C# (tested with `dotnet test`)? |
|---|---|---|
| Tokens, glyph index, string tables, `screens.json`, `break-sections.json`, settings, menu and pause rows: loaders + validators | **new `game/ui/Evolve.Ui`** (net10.0, **no Godot reference**; depends on `Evolve.Core`, never the reverse) | yes |
| Router state (base + overlay stack, scopes, cover-before-swap), focus graph and per-slot focus, hold/press-twice timers, quadrant solver, text reflow policy | `Evolve.Ui` | yes; text width comes through `ITextMeasure` (a fixed-advance fake in tests; Godot `Font` in the client) |
| Component drawing, glyph atlas rasterizing, font, screens' `Paint`, `MenuButtons.Read` (device polling) | client: `client/src/Ui/Kit/` and `client/src/Ui/Screens/` | no: verified by the gallery, `--selftest`, the fit probe and `ui-matrix` |
- `Evolve.Ui.Tests` joins `Evolve.slnx`. The client references `Evolve.Ui` with `AdditionalProperties="Configuration=Release"` (the export gotcha). `Evolve.Runner validate` calls its validators.
- Why not inside `Evolve.Core`: UI churn stays out of the sim, so the golden hash and `SimVersion` don't move for UI work. `Palette.cs` stays in Core (existing; Q-116 lint).
- The in-engine fit probe stays the authority on real text widths. The pure tests check logic, not glyph metrics.

### 2. Tokens
- **Source: `game/content/base/presentation/ui-theme.json`** (shape in design-system §2). Player and hostile colours stay in `presentation/palette.json`; the theme refers to them only by alias (`@players[n]`, `@hostile`, `@text.1`) and never copies them. Packs may override tokens (ADR-0003 `override`).
- Loaded once into a resolved, immutable `UiTheme`. Components read pre-resolved fields, never dictionary lookups per draw. Text size or reduced-motion changes rebuild it.
- `validate`: unknown token or alias = error; `lint.contrastPairs` ratios; `stripe`/`hud.*`/`delta.*` ΔE2000 ≥ 15 from hostile, gold and players in normal + 3 Machado views (reuses Core's colour maths).
- Source tests: no colour literal (`#hex`, `new Color(`) and no size literal for text under `client/src/Ui/` outside the token loader.

### 3. Font rendering
- One bundled OFL family (Barlow per Q-178 (a)) at `game/client/assets/fonts/` with its `OFL.txt`, plain Git (ADR-0005). Tabular figures and the slashed zero through `FontVariation` OpenType features.
- **Pick: oversampling at `DesignScale`** (glyphs rasterized at px × scale, drawn 1:1 under the canvas transform). It keeps hinting at the Deck's scale 1.0. **Fallback: MSDF** if the 4K shots blur or the glyph cache grows too much. MSDF drops hinting and mis-renders overlapping contours (facts below).

### 4. Strings
- **UI chrome:** `game/content/base/strings/en.json`, keys `ui.<screen>.<name>`, named placeholders (`{difficulty}`), plural helper `{n} wave|waves`. Per pack, so add-ons add strings.
- **Content text:** keys derived from the ID (`weapon/security-smg.name`, `.description`, `.short`). The English source stays in the content file, so **ADR-0003 §9 needs no migration now**. A second language adds `strings/<lang>.json` overlays.
- Sim-originated text (toasts, help) goes out as key + args, never English.
- Checks: a source test fails on a string literal passed to `Ui.Text`; every `T("…")` key resolves; unused keys warn.

### 5. Glyph atlas
- `presentation/glyphs.json` (name → SVG file, family, default size, layers) + `presentation/glyphs/*.svg`. Replaces `Icon` and `Glyphs`; content refers to glyphs by name.
- **Runtime rasterizing** (`Image.LoadSvgFromString`), because content loads from a filesystem pack root (`ContentPaths.ContentRoot()`), not Godot-imported `res://`. That keeps a new glyph a pack data edit. One atlas texture, rebuilt at start and on a resolution or text-size change, tinted per draw.
- Fallback if runtime SVG fails in the exported build: path data in JSON drawn as polygons.
- Model-render icons (weapons, implants) are pre-rendered PNGs (LFS), never tinted (design-system §6.2).

### 6. Router (replaces `Page`, `Item`, `MenuAction`, `PauseAction`, `ResultsAction` and the UI half of `Main.Mode`)
- **Screens are plug-ins by ID** (`screen/menu`, `screen/break`, …). Registration is explicit, with no reflection: `IUiModule.Register(UiRegistry)`, mirroring ADR-0003 §5. `presentation/screens.json` holds per-screen data: layer band, input scope, holds-sim, backdrop, ambience cue and transition tokens.
- **Model:** one base (title, menu, select, run) + an overlay stack. API: `Go(id, args)`, `Push`, `Pop`, `Top`, `Has`. Cover-before-swap: the outgoing base draws until the incoming one reports its first frame.
- **Rows as data:** main-menu, pause and settings rows are entries with an action ID (`action/resume`, `screen/help`). An unknown action ID is skipped and reported, never a crash. Saved settings are keyed by row ID, and unknown IDs are kept and reported.
- `Main.Mode` shrinks to launch modes (play, demo, replay, crowd, bench).
- **Agent flags:** `--screen <id>`, `--keys <screen>:<player>:<keys>` (the old `--menu-keys` / `--select-keys` / `--ui-keys` / `--results-keys` stay as aliases until the QA scripts move), `--gallery ui`, `--gallery-page <id>`.

### 7. Break section registry
- `presentation/break-sections.json` (`id`, `order`, `label` key, `glyph`, `shownWhen`, `enabledWhen`, `openFirst`), each with an `IBreakSection` plug-in of the same ID.
- Conditions are pure plug-ins by ID (`cond/always`, `cond/exchange-break`, `cond/not-prep-break`) that read a read-only run view. Tabs are built from the registry. The vote board stays a screen.

### 8. Four cursors and per-player focus
- Godot GUI focus is never used: `UiCanvas` keeps `MouseFilter = Ignore` and `FocusMode = None`, so the engine's single focus owner (facts below) can't steal pad input.
- **Per slot:** each screen holds a `FocusSet` (slot → focused element ID), plus per-slot modal, hold and toast state.
- **Focus graph:** each frame the components register focusable rects (ID, owner slot or shared, enabled). Moves go to geometric grid neighbours with wrap off (pure, unit-tested). Disabled elements are skipped, and a missing ID falls back to the screen's `openFirst`.
- **Input routing:** the router owns `SlotRouter`'s slot ↔ device map and hands each slot's `MenuButtons` edges to the top screen that takes input. Scopes: `any-device` (menu, Lab), `per-player` (select, break, vote, results), `joined-only` (pause). Mouse hits use the same rects and move only the keyboard-mouse player's focus (BUG-0009).

### 9. `ui-matrix`
`game/tools/ui-matrix.ps1`, one exit code. 1–4P × 1280×800 / 1280×720 / 1920×1080 / 3840×2160 (+ 21:9 and 4:3 smoke) × 100/115/130% text. The fit probe fails on overflow, overlap, "…", trimmed numbers, text < 22 px, icons < `icon.min` and safe-area breaks. Colour views are post-processed from the 1080p shots. It runs in `check.ps1` or nightly (qa-lead's call on time).

### 10. Accepted trade-off
- No built-in focus navigation and no AccessKit for menus: we write and maintain our own focus graph.
- A menu screen reader stays a **stretch item**. A possible later path: publish focused elements from our focus graph through Godot's `AccessibilityServer` (assumption, untested; experimental in Godot).

## Options considered
| Criterion (weight) | **A. `UiCanvas` + tokens + router** | B. Migrate to `Control` + Theme | C. Hybrid (menus on `Control`, HUD and break immediate) | D. Defer (today's kit, enums, literals) |
|---|---|---|---|---|
| Agent-friendliness (×3) | 5: pure tests, screenshots and the fit probe already work | 3: text `.tscn`/`.tres`, but the theme cascade and containers are harder to verify | 3: two systems to learn | 4 |
| 4-cursor co-op fit (×3) | 5: per-slot focus by design | 2: one focus owner; per-player focus needs custom code anyway | 3: the break stays custom | 4 |
| Accessibility built-ins (×2) | 2 | 4: AccessKit, though experimental | 3 | 1 |
| Rule 9 expandability (×2) | 5 | 4 | 4 | 1: enums |
| Migration risk and effort (×2) | 4: incremental; Issue 20 changes no layout | 1: rewrite ~10k lines | 2 | 5 |
| Iteration speed (×1) | 4 | 3 | 3 | 4 |
| **Weighted total (max 65)** | **56** | 36 | 39 | 42 |
- Cost and licensing are equal (all inside MIT Godot), so they aren't scored.
- Longevity: B rides engine maintenance; A is ours to maintain (see Consequences).

## Facts (with sources, checked 2026-12-11)
- **Repo** (branch `n1`): `UiCanvas` and `Ui` tokens in `client/src/Ui/Ui.cs`; enums in `MainMenu.cs:12,23`, `PauseMenu.cs:11,23`, `ResultsScreen.cs:11`; `Icon` in `Ui.cs:11`; `Glyphs` in `BuildIcons.cs:21`; `SlotRouter` in `sim/Evolve.Core/Input/`; presentation-only loader precedent `sim/Evolve.Core/Feedback/Palette.cs`; content root at runtime via `client/src/ContentPaths.cs`.
- **Godot `Control`:** "Only one Control node can be in focus"; it has accessibility properties (`accessibility_name`, …) and `FOCUS_ACCESSIBILITY` ([Control, stable docs = 4.8](https://docs.godotengine.org/en/stable/classes/class_control.html)).
- **AccessKit:** added in 4.5 for Control nodes, with bindings for any Node; "still in its experimental phase" ([Godot 4.5 release](https://godotengine.org/releases/4.5/)). The low-level API is `AccessibilityServer.create_sub_element` and related calls ([AccessibilityServer, latest](https://docs.godotengine.org/en/latest/classes/class_accessibilityserver.html)).
- **MSDF:** renders every size from one field and stays crisp when scaled; no hinting; overlapping shapes render incorrectly ([FontFile 4.4](https://docs.godotengine.org/en/4.4/classes/class_fontfile.html)).
- **Oversampling:** a font's `oversampling` overrides the viewport's factor, and `draw_*` methods take their own oversampling argument ([ResourceImporterDynamicFont 4.5](https://docs.godotengine.org/en/4.5/classes/class_resourceimporterdynamicfont.html); [FontFile 4.5](https://docs.godotengine.org/en/4.5/classes/class_fontfile.html)). There's a 4.7 forum report of blur with automatic oversampling under `canvas_items` stretch ([forum](https://forum.godotengine.org/t/font-rendering-looks-slightly-blurry-with-automatic-oversampling-is-this-a-known-issue/145362)), so we set it explicitly.
- **OpenType features:** `FontVariation.opentype_features` ([FontVariation 4.6](https://docs.godotengine.org/en/4.6/classes/class_fontvariation.html)).
- **Runtime SVG:** `Image.load_svg_from_string` rasterizes SVG at runtime with ThorVG, which doesn't support every SVG feature ([forum](https://forum.godotengine.org/t/svg-sprites-in-godot/82504); [DiceBear C# Godot example](https://www.dicebear.com/integrations/csharp/godot/)). That it works in our export templates is an **assumption** (Issue 20 checks it first).

## Recommendation
A, **high** confidence on the architecture and **medium** on the font-rendering pick. What would change it:
- AccessKit becomes stable and a screen reader becomes a launch requirement: revisit C for single-focus menus only.
- Our focus graph produces repeated navigation bugs in the `ui-matrix` and playtests.
- UI draw cost at 4P break on the Deck exceeds its budget.

## Validation (in Issue 20, not a separate spike)
| Check | Pass bar |
|---|---|
| Runtime SVG in an exported Windows build | the glyph atlas builds from `glyphs/*.svg`; else switch to the path-JSON fallback |
| Font crispness | the 3840×2160 type-specimen shot is as sharp as a native-size render (visual check by the user + agent); glyph cache logged |
| UI cost | 4P break at 1280×800: UI draw ≤ 1.0 ms CPU per frame (assumption, a budget to confirm) in the F3 overlay and bench |

## Plan impact
| Issue | Tech work from this ADR |
|---|---|
| 20 | Create `game/ui/Evolve.Ui` + tests (slnx, client reference, Runner `validate`, `game/README.md`). Theme loader, validator, contrast/ΔE lint and the no-literal source tests. `strings/en.json` + `T()`. `glyphs.json` + runtime atlas (export check first). Bundled font + oversampling check. Weapon `short`. Settings rows as data. Today's screens read tokens with no layout change |
| 21 | Router + `screens.json` + `IUiModule`; focus graph + `FocusSet`; quadrant solver; `break-sections.json` + `IBreakSection` + conditions; components in `Ui/Kit/`; gallery; `--screen`/`--keys`; `ui-matrix.ps1`; stress fixture. **Contract tests** for every screen and section (opens via `--screen`, draws a fit-clean frame at 1P/4P, no static state). **Add-on fixture:** a test pack adds a screen and a break section with zero core edits |
| 22 | No new tech: mock-ups are gallery pages that run through `ui-matrix` |
| N2 | Port the screens onto the router one by one; the enums and `Main.Mode`'s UI half are deleted as each screen moves |

- **Risks:** maintaining our own focus code (mitigated by pure tests plus `ui-matrix`); the accessibility gap; runtime SVG in the exported build; drift between the fake text measure and the real one (the fit probe stays the authority).
- **Performance (estimate):** tokens resolved once; one atlas texture (≤ 2048², assumption at 4K); immediate-mode redraw stays as today. Budget: see the validation table above.

## Consequences
- Every new screen, section, row, token, glyph or string is a data entry or one registered plug-in. No enum edits.
- We own the focus navigation, hold logic and (later) any screen-reader bridge. Godot UI nodes and Theme resources aren't used for game UI.
- `Evolve.Ui` adds a third assembly to the build and export.
- Colour-blind modes later become alternate token sets, and localization becomes extra string tables.

## Decision
(Filled in by the user.)

## Review notes
- **ui-ux-designer:** please record your note here (Issue 19: you "record" this ADR). Confirm that §6–§8 match design-system §8–§10 and flag any screen whose input scope or focus behaviour differs.
