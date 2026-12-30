# Build legibility round 3: UX review of the built screens

Status: Proposed · Owner: ui-ux-designer (spec) · Last updated: 2026-12-15

Scope: what was built in f7a0977 and bfc4a88 (BUILD tab, BUILD › Breakdown, build rail and 3–4P strip, Tips, Explain, the pause Tips toggle). Notes: `docs/design/ui-ux.md` › Review notes › "2026-12-12 build legibility round 3". Method: 24 fresh demo-break screenshots (1–4P × PICKS, SHOP, BUILD, Breakdown pages 1–2, Explain), plus select and pause, checked against the needs set during the three mockup rounds. Contact sheet: `2026-12-13-build-legibility-ux-review.jpg`.

**Verdict: mostly meets the needs at 1–2P. At 3–4P, two needs are not met yet:** the BUILD tab has no implant diagram, and nothing on screen leads to the Breakdown or to Explain. Those three fixes are small and local.

## Needs check
| Need (from the mockup rounds) | Result | Evidence |
|---|---|---|
| Less busy | **Partly** | 4P reads cleanly. 1P is dense: the rail, a CHANGES block that repeats the line under the cards, and the tip line |
| Strain must not look like an element | **Mostly** | Ring vs hex holds everywhere in the rail, strip and Breakdown. Gaps: reaction marks on shop weapon cards are hexes; "Cryo" is both a strain and an element, and select writes "Leans: Cryo" without "strain" |
| Implant's own element | **Met** | Breakdown page 1: "own Cryo hit" with the hex, or "no hit of its own" |
| Where an element comes from (serum → weapon) | **Partly** | Breakdown page 2: "Cryo ← Coolant Serum". The striped hex is hard to tell from a solid one at tile size (16 px). Focusing that weapon on BUILD doesn't say where its element came from |
| Weapons always visible, incl. the 4P shop | **Met** | 1P rail, 2P tile row, 3–4P strip on PICKS, SHOP and READY |
| Works for new and returning players without detecting who is new | **Partly** | Tips per device and the select/pause toggles work. Explain (hold View) is never mentioned on screen, so only people who already know about it will find it |
| Implant diagram on the 4P build screen | **Not met** | The 4P BUILD tab shows tiles and crafts only. The strip is hidden on BUILD, and the body figure is only in the Breakdown |
| Fusing/combining visible | **Met** | Bracket over the tiles, READY NOW group, "BUILD ⛓1" chip, rail line, card ribbons |
| Called BUILD, weapons on top, a detailed Breakdown subscreen | **Met** at 1–2P | At 3–4P, see U2 |
| Tips option on character select | **Met** | Select Tips ON/OFF row, plus the pause card (View) |

## Findings
Priority: **P1** = a stated need isn't met · **P2** = confusing or breaks a rule we set · **P3** = polish.

| # | P | Finding | Proposed fix |
|---|---|---|---|
| U1 | P1 | The 4P BUILD tab has no implant diagram (`StripH` is 0 on BUILD, and the figure is only in the Breakdown) | On BUILD at 3–4P, add a one-row body line under the tiles: mini figure + 4 slot words with the implant short name or "empty" (the 2P strip row, plus empty slots). The 4P BUILD tab has room for one row above the tip |
| U2 | P1 | The Breakdown can't be found at 3–4P: no "View Breakdown" hint (`!small`), no "▸ Breakdown" row (1–2P only), and the `breakdown` tip only shows when that row is focused | Add a short "View Body" (or "View Build") hint at 3–4P (the hint row has room after the blank LB), and add the Breakdown row to BUILD at 3–4P if it fits |
| U3 | P1 | Explain (hold View) is never mentioned on screen: not in hints, tips, the select Tips row or the pause card | Teach it where Tips are chosen: the select Tips row adds "hold View: Explain". Add one tip text ("Hold View to label this screen") shown on the first break of a run |
| U4 | P2 | The Explain legend covers what it labels: at 1P the rail (badge 4), at 4P the cards (badge 2) | Put the legend over the area with no badge (1P: the space under the cards; 3–4P: the card row only when no badge points there), or draw each legend line beside its badge |
| U5 | P2 | Reaction marks on shop weapon cards are hexes with two-colour outlines, which breaks "a hex is an element". Explain doesn't cover these marks | Give reactions their own shape (e.g. two small hexes joined, or a split disc) and add it to the Explain legend and the `element` tip |
| U6 | P2 | A filled element (striped) is barely different from the weapon's own (solid) at 16 px | Wider, higher-contrast stripes, or a small "+" notch on filled hexes. Check at TV distance and in greyscale |
| U7 | P2 | Focusing a weapon on BUILD says "Security SMG T1 · sell for 8", not where its element came from | Add the source: "Cryo ← Coolant Serum" (already worked out by `FillSourceOf`) |
| U8 | P2 | "Cryo" names both a strain and an element. Select writes "Leans: Cryo" / "Leans: Volt · Neural" without "strain", breaking the "X strain" rule | Now: select writes "Leans: Cryo strain" with the ring. Later: Q for systems-designer: rename strains that share an element name? |
| U9 | P3 | Wrapped Breakdown lines repeat the icon on every line (serums on page 2 at 2P) | `DrawLinePage`: draw the icon/tag only on a line's first wrapped part |
| U10 | P3 | 1P Breakdown page 1: Ionized and Focus Serum lose their description (shown only if it fits on one line) | Wrap to 2 lines, or move serums to page 2 when they don't fit |
| U11 | P3 | 1P page 2 subtitle says "strains · weapons · items", but strains are on page 1. The page is ~70% empty while stats wait on page 3 | Build the subtitle from what's on the page. Let stats start on page 2 |
| U12 | P3 | 4P Breakdown runs to 7 pages | Hide stats that are at base with no source, or add a "changed only" view |
| U13 | P3 | KEY STATS shows "Damage 0%" for no bonus, which reads as zero damage | Write "+0%", or "base" when nothing modifies it |
| U14 | P3 | Strain counts are written four ways: 1P pips + words, 2P "3★★", 2P Breakdown "Cryo strain 3", 4P "3" | One form per size: pips at 1–2P, a number + filled dot per set on at 3–4P |
| U15 | P3 | The 2P implant row leaves out empty slots, so "4 body slots" is lost (1P shows "TORSO empty") | Show empty slots dimmed |
| U16 | P3 | At 1P the focused card's change appears twice (line under the cards and rail CHANGES) | Keep it in the rail, and use the under-card line for the description only |
| U17 | P3 | Not new: "LEVEL 1 · STAT · 4 waiting" next to "Lv 4" reads as a contradiction. LB shows a blank label | "Pick 1 of 4 · Lv 1 stat". Label the pair "LB/RB Section" |

## Fixes (2026-12-14, user: "fix those": U1–U8)
After-fix contact sheet: `2026-12-13-build-legibility-ux-review-fixes.jpg`.

| # | What changed |
|---|---|
| U1 | The 3–4P strip now shows on BUILD too, as a **body row**: each slot's figure icon, then the implant's name or "empty", with strain rings on the right. When the row runs short, the longest name drops to its longest word ("Cryo-Lattice" stays, "Synapse Relay" → "Synapse"). The craft list gives up one row for it; when no line is left for "+n more", the count goes at the end of the last row ("+1 · Y") |
| U2 | At 3–4P the body row is a focus item (below the crafts): A opens the Breakdown, with hint "A Breakdown" and the `breakdown` tip. "View Breakdown" is now in the hints at every player count (it's still the first hint dropped when a row is full) |
| U3 | New tip `explain`: "Hold View to label every part of this screen; let go to return." Each break opens on it until the player presses anything, until the session's first hold of View. The select Tips row says "help lines · hold View in a break for labels" where it fits |
| U4 | The Explain legend moves: 1P under the cards (left of the rail); 2–4P right of the first card or tile, whose badge stays visible. Short forms keep every line readable in narrow panels. SHOP adds a "card marks" line (badge on the first weapon card's marks, only when it isn't covered) |
| U5 | Reactions are drawn as a **two-colour diamond** around the reaction's pictogram (was a hex frame). A hex now only ever means one element |
| U6 | A filled element is now a **hollow hex**: dark inside, coloured stripes, a bold coloured rim, white glyph. The weapon's own element stays a solid hex with an ink glyph |
| U7 | Focusing a weapon on BUILD (1–2P) says "Security SMG T1 · Cryo ← Coolant Serum", then the sell line. The tip for a filled weapon names its source ("Striped hex: Cryo ← Coolant Serum…"). Weapon Details say "Element: Cryo ← Coolant Serum (striped hex)" instead of "is a fill (from your character or a serum)" |
| U8 | Select: "Leans: ◯ Cryo strain" with the ring; two strains fall back to "Strains: ◯ Volt · ◯ Neural". The Info page says "Leans: Volt, Neural strains". Renaming strains that share an element's name remains an open question for systems-designer |

Checks: sim 913/913; golden unchanged (C766077BF9DEC4C4); self-test: text fit 416 states, 0/0/0 issues at 100/115/130%; 0 trims; break 336 checks. The only failure is the presentation models check (this worktree's .glb files are Git LFS stubs; unrelated to this work). U9–U17 are still open.

## Polish fixes (2026-12-15, user: "fix the remaining polish items too": U9–U17)
Contact sheet: `2026-12-13-build-legibility-ux-review-polish.jpg`.

| # | What changed |
|---|---|
| U9 | A wrapped Breakdown line draws its icon or strain ring on its first row only |
| U10 | 1P page 1: a serum's description goes beside its name, or wraps under it (2 lines). If any serum still can't fit, all serums move to page 2 instead of losing text |
| U11 | The page subtitle lists the sections actually on the page ("weapons · items · stats"). Stats no longer force a new page; a section header keeps its first line with it, and a stat keeps its source lines together. 1P: 3 pages → 2 |
| U12 | A stat with one source is one line ("Firearm damage +10% ← Ballistics Chip"; "Damage +0% · +15% from Ionized Serum (Shock weapons)" when the source only applies sometimes). Key stats with no source share one "At base: …" line. 4P: 7 pages → 6 (what's left is real content; a "changed only" view would be the next step) |
| U13 | Percent bonuses that start at 0 are signed: "Damage +0%" (rail KEY STATS and the Breakdown) |
| U14 | Strain counts are ring + pips toward the biggest set everywhere: 1P rail, 2P strip (was "3★★"), 3–4P strip (was "3"), Breakdown line pages (was "Cryo strain 3") |
| U15 | The 2P implant row shows every slot; empty ones read "empty", dimmed |
| U16 | 1P: the under-card summary no longer repeats the stat change the rail's CHANGES already shows (picks and shop items) |
| U17 | "LEVEL 1 · STAT · 4 waiting" → "STAT for Lv 1 · 4 waiting". LB is drawn tight against RB as one control; 3–4P label it "Tabs" (the label goes first when the row is short) |

Checks: sim 913/913; self-test text fit 416 states, 0/0/0 issues at 100/115/130%, 0 trims, break 336 checks. The only failure is the presentation models check (LFS stubs in this worktree). All findings U1–U17 are now addressed.

## Not covered by this review
- Real pads and the hold/tap timing for View (scripted presses only); keyboard and mouse.
- TV distance, colourblind simulation (U6 above), and 115/130% text beyond the automatic fit check (which passes with no issues).
- Playtesting with new players: the "new player" findings are inferred from the screens alone.

## Review notes
