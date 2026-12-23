"""N1 Issue 22: compose the all-screens mock-up contact sheets from the gallery shots (game/tools/mockup-sheets.ps1 runs it).

One sheet per screen (docs/design/ui/mockups.md §1-§11; the break §5 as one sheet per sub-tab): a row per page / sub-page
with [smallest player count, 100%] [largest count, 100%] [largest count at its largest text size]: 115% at 3-4P, 130% at
1-2P and on the menus (Q-182). Pages the Simplify pass changed (CHANGED) get a second row: the 2P / 3P shots where the spec
lists them, 1P at 130% and the 4P shot in greyscale. Under each shot: page ID, players, text size, caption and the fit
probe's result. The header says what was cut and lists the gaps (nothing says GAP in the changed shots). Writes full-size
PNGs to <png dir>, compressed JPEGs (quality 85, at most 2560 px wide) to <jpg dir>, greyscale copies of the 4P 100% shots
to <png dir>/grey, the fit report to <png dir>/fit-report.txt and, with --index, the sheet index (Markdown).

Usage (Python 3 + Pillow):
  python game/tools/mockup-sheets.py <shots dir> <130% shots dir> <png dir> <jpg dir> [--index docs/design/ui/mockups/sheets/index.md]
"""
import json
import os
import sys
from collections import Counter, OrderedDict

from PIL import Image, ImageDraw, ImageFont, ImageOps

# (file stem, title, spec section, page IDs, delta lines (from mockups.md; "Cut: ..." = the Simplify pass, S.4), choices shown, gaps)
SHEETS = [
    ("01-title-menu", "Title and main menu", "§1", ["mockup/title", "mockup/menu", "mockup/menu-playtest"],
     ["Grid Backdrop replaces the vignette. Rows, badges and the hold ring come from ListRow, Chip and HoldButton. No change to layout or rows.",
      "The LAB row gets a Chip NEW plus a 🔓 count instead of today's drawn text. Everything else: no change (§18 as built)."],
     "C6 (a) empty right area", "GAP placeholders: DeviceChip, token type.wordmark"),
    ("02-select", "Character select", "§2", ["mockup/select"],
     ["Changed: Tips starts OFF for everyone. Portraits and roster tiles are drawn solid (silhouettes stand in for the art). Nothing else moved.",
      "From before: PlayerFrame columns (Empty = join prompt), ReadyBar strip, Tips as an ON/OFF Stepper."],
     "S-b (a) Tips off by default · C1 (a) plain owner line on player frames", "Gaps, drawn solid: RosterTile, Portrait, StrainMark"),
    ("03-hud", "In-wave HUD", "§3", ["mockup/hud"],
     ["Cut: the wave / biome / reward line and the five pips (Pause has them), character names in the corners, the word REVIVING in the world, the 1P build strip.",
      "The objective box is one line and the limit track, 512 x 80. The first-element hint is 360 px wide with one icon, 2 lines."],
     "S-c (a) 1P build strip off by default", "Gaps, drawn solid: HudPanel, ObjectiveLine, LimitTrack, BossBlock, EdgePointer, world widgets · backdrop: a real Cellblock frame"),
    ("04-picks", "Level-up and PICKS", "§4", ["mockup/break-picks"],
     ["Cut: the 1P side rail, name / level / XP / next wave / difficulty in the header, the READY tab, the tip line, 'STAT for Lv 21 · 4 waiting', 'then ◎6', the second empty-state line.",
      "Cards say what a pick does. A stat pick shows no build; a mutation pick shows the body and strain rings only."],
     "S-a (a) one READY · S-b (a) no tip line · S-d (a) no weapons on PICKS", "Gaps, drawn solid: BuildStrip, StrainMark, ElementMark · glyphs: ⇧ and ⛓ are still font glyphs"),
    ("05a-break-shop", "The break: SHOP", "§5.1", ["mockup/break-shop"],
     ["Cut: the 1P side rail (33 texts), header name / level / XP / next wave / difficulty, the READY tab, the tip line, 'permanent', the shared quadrant's extra lines (3P). 1P: 68 texts → 35.",
      "Items say what they do. Nothing is drawn through or against a price; a price you can't pay is grey with ⊘ need n. Your weapons sit under the cards, the one an offer touches outlined."],
     "S-a (a) one READY · S-b (a) no tip line", "Gaps, drawn solid: BuildStrip, ElementMark · kit: Card takes an element icon, wrapped text and the missing amount"),
    ("05b-break-build", "The break: BUILD, fusion and the Breakdown", "§5.2", ["mockup/break-build", "mockup/break-breakdown"],
     ["Cut: the rail, the bracket's label, the HINTS rows, the focus lines, the '▸ Breakdown' row, the body row's words, half the fusion preview. 1P BUILD: 63 texts → 25.",
      "The Breakdown (View) is a character sheet, not a text list: the figure with its implants, weapons, stats with a bar of what they're made of, strain rings. The focused thing lights up what feeds it. 1P one page; 3-4P three."],
     "S-a (a) one READY · S-b (a) no tip line · S-e (a) strain rings without names", "Gaps, drawn solid: CraftBracket, BuildStrip, ElementMark (hollow = given by a mutation) · new kit parts: BodyFigure, SlotCard, Medallion, StatTile + SourceBar, BuildChip, DetailPanel"),
    ("05c-break-trade", "The break: Exchange / TRADE", "§5.3", ["mockup/break-trade"],
     ["Cut: the tax summary line, the second line on each card, the tip line, the header extras, the READY tab, the two-tab-row comparison page.",
      "Each card has its name and one fact (tax, fee, or why it's blocked). The rule 'P3 has to say yes' is the composer's last line."],
     "C3 (a) tabs · S-a (a) one READY", "Gaps, drawn solid: Banner with inline actions and expiry, Card(Action), BuildStrip"),
    ("05d-break-ready-prep", "The break: READY, the nudge and PREP", "§5.4-§5.5", ["mockup/break-ready", "mockup/break-prep"],
     ["Cut: the big READY button and 'Waiting on the team...' (the header button is the one READY), the second countdown, the one-line summary comparison page. PREP: money, tabs, the strip, the sentence under the cards.",
      "READY opens a checklist of your own loose ends, each with the tab that fixes it. PREP cards say what the implant does and its slot once."],
     "S-a (a) one READY · C2 (b) checklist", "Gaps: none new"),
    ("06-vote", "Choice-point vote", "§6", ["mockup/vote"],
     ["Cut: the word REWARD, limits, prize rule and arena on the cards, the empty modifier chip, each player's state in the top strip, the wave name in the player row, the 1P last-call page.",
      "Each fact shows once: who voted for what is on the cards, who we wait for is in the player row."],
     "C1 (a) ticks on the shared board only", "Gaps, drawn solid: Card(Branch), VotesBand · wave and reward glyphs are still font glyphs"),
    ("07-pause", "Pause, disconnect and the playtest cards", "§7", ["mockup/pause", "mockup/pause-builds", "mockup/pause-confirm", "mockup/disconnect", "mockup/playtest-note"],
     ["Cut: the help line (only on NOTE, RESTART and ABANDON now), the 'Move' hint, the long BUILDS strip, the second 'disconnected' line, the narrow-card comparison page.",
      "BUILDS shows the Breakdown sheet: whole at 1P and 2P (2P at 130%: stats on a second page), one of three pages per quadrant at 3-4P. Confirm, disconnect and the playtest cards are unchanged."],
     "C4 (b) wide card with THIS WAVE", "Gaps, drawn solid: ElementMark · the sheet's parts are in the kit now (05b)"),
    ("08-results", "Results", "§8", ["mockup/results", "mockup/results-unlock"],
     ["Cut: 'waves 6 / 7 · 1 failed', the research breakdown and total (Ⓧ), implants / serums / items (Ⓨ), three of the six run stats, the 4P body figures and 'Lv · implants', empty slots, the repeated Ⓨ Ⓧ hints.",
      "Left: outcome, wave track, weapons with strain rings, research earned and the next unlock."],
     "C5 (b) RUN STATS (sample numbers)", "Gaps, drawn solid: RunTrack, StrainMark, ElementMark · the 'left' frame state is the kit's Disconnected + words · Portrait on the unlock card"),
    ("09-lab", "The Lab", "§9", ["mockup/menu-lab"],
     ["Grid Backdrop, corner ticks on the pane (shared surface). Cards use the kit's mode badge / serum pill / implant band.",
      "No layout change (§20.5 as built)."],
     "C1 (a)", "GAP placeholders: Card(Subject), Card(Challenge), Portrait"),
    ("10-settings", "Settings", "§10", ["mockup/menu-settings"],
     ["Rows become Stepper (today's drawn ◀ value ▶) and tabs become Tabs. Option: a live preview pane on ACCESSIBILITY (C7).",
      "The Coming-later footer lists every promised row that isn't built (Q-106 (a): hidden until supported)."],
     "C7 (b) preview on ACCESSIBILITY only", "expected 130% overflow on GENERAL (spec §10 risk)"),
    ("11-help", "Help", "§11", ["mockup/menu-help"],
     ["Grid Backdrop, ListRow, pane via TextBlock. No change to topics or layout (§18.4, §21.6).",
      "Controls pages need atlas pad glyphs before they can drop the font glyphs."],
     "—", "legacy draw: font pad glyphs (Ui.Button) · GAP: pad.* / key.* atlas glyphs · expected 130% overflow of the topic list (spec §11 risk)"),
]

# The pages the Simplify pass (2026-12-22, mockups.md S.4) changed: they get the extra row, and their shots carry no GAP labels.
CHANGED = {"mockup/select", "mockup/hud", "mockup/break-picks", "mockup/break-shop", "mockup/break-build", "mockup/break-breakdown", "mockup/break-trade",
           "mockup/break-ready", "mockup/break-prep", "mockup/vote", "mockup/pause", "mockup/pause-builds", "mockup/results"}

# What building the mock-ups found (for the review and N2); written into the index.
FINDINGS = [
    "**3–4P quadrant budget.** A 4P shop card is 137 × ~145 px at 100%: kind, name, one line (what an item does, `FULL`, `→ T3` or `⊘ need n`), price. At 115% it is ~120 px and that line has no row: "
    "`FULL` and `→ T3` take the kind word's place (its glyph stays), a price you can't pay keeps ⊘ + grey, and an item's text is on the focus line only.",
    "**4P BUILD** draws the weapons as one-line cells (`Cryo GL T3` + element), not tiles: the kit Tile needs 81 px and the three craft rows wouldn't fit under it.",
    "**4P PICKS:** a serum with a trade-off doesn't fit a 185 px card, so the focus line carries its text; at 115% every serum and implant does this.",
    "**Breakdown, a late build:** tried with 8 strains, 14 stats and 20 chips: nothing overlaps, but at 1P 7 stats and 12 chips end up behind `+n`, so the focus has to scroll those windows.",
    "**Breakdown at 2P 130%:** figure, weapons and stats don't fit one half; the stats get a second page.",
    "**Font glyphs.** ✔ ⚕ ✉ ⏭ ⛓ fall back to other fonts; the mock text uses ✓, » and words. Confirms the §13.3 glyph gap (atlas glyphs for revive, request, later, pads).",
    "**Device glyphs.** Every pad shows Xbox-style buttons (P1 Deck and P4 PS included): `pad.*` atlas glyphs are a gap; P3 shows key caps.",
    "**Kit Bracket** draws the player's shape at 14 px, under `icon.min` 22 (the §2 `:2` 96 px roster risk).",
    "**130% text (1–2P and menus):** Settings GENERAL, the Help topic list and one Lab card overflow, as the spec predicted; those pages are unchanged.",
]

BG, PANEL, INK, INK2, RULE, WARN = (13, 17, 23), (24, 28, 36), (236, 238, 242), (168, 173, 184), (60, 66, 78), (255, 196, 92)
SHOT_W, SHOT_H, GAP = 1280, 800, 24
FONT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "client", "assets", "fonts", "barlow")


def font(bold, size):
    try:
        return ImageFont.truetype(os.path.join(FONT_DIR, "Barlow-Bold.ttf" if bold else "Barlow-Regular.ttf"), size)
    except OSError:
        return ImageFont.load_default()


F_TITLE, F_DELTA, F_COL, F_CAP, F_CAPB = font(True, 44), font(False, 26), font(True, 30), font(False, 24), font(True, 26)
# Barlow has no arrows or symbols (the game gets them from the system fallback): draw those characters with Segoe UI Symbol.
SYMBOL_FONT = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "seguisym.ttf")
_missing, _symbol = {}, {}


def _has(f, ch):
    key = (id(f), ch)
    if key not in _missing:
        def render(c):
            im = Image.new("L", (64, 48))
            ImageDraw.Draw(im).text((4, 4), c, font=f, fill=255)
            return im.tobytes()
        _missing[key] = render(ch) != render("\uffff") or ch == " "
    return _missing[key]


def text(d, xy, s, f, fill):
    """Draw s at xy, characters Barlow lacks in Segoe UI Symbol at the same size."""
    x, y = xy
    if not os.path.exists(SYMBOL_FONT):
        d.text(xy, s, font=f, fill=fill)
        return
    sym = _symbol.setdefault(f.size, ImageFont.truetype(SYMBOL_FONT, f.size))
    run, run_f = "", f
    for ch in s + "\0":
        cf = f if ch == "\0" or _has(f, ch) else sym
        if ch == "\0" or cf is not run_f:
            if run:
                d.text((x, y), run, font=run_f, fill=fill)
                x += d.textlength(run, font=run_f)
            run, run_f = "", cf
        if ch != "\0": run += ch


def kinds(issues):
    c = Counter()
    for i in issues:
        if "overlaps" in i: c["overlap"] += 1
        elif "ends in" in i: c["'…'"] += 1
        elif "runs off" in i: c["off screen"] += 1
        elif "floor" in i: c["under floor"] += 1
        elif "trimmed" in i: c["number trimmed"] += 1
        else: c["other"] += 1
    return c


def fit_text(issues):
    if not issues: return "fit probe: OK"
    return f"fit probe: {len(issues)} issue{'s' if len(issues) != 1 else ''} (" + " · ".join(f"{k} {v}" for k, v in kinds(issues).items()) + ")"


def wrap(draw, text, f, width):
    words, lines, line = text.split(" "), [], ""
    for w in words:
        t = (line + " " + w).strip()
        if draw.textlength(t, font=f) <= width: line = t
        else:
            if line: lines.append(line)
            line = w
    if line: lines.append(line)
    return lines


def main():
    args = sys.argv[1:]
    index = None
    if "--index" in args:
        i = args.index("--index")
        index = args[i + 1]
        del args[i:i + 2]
    shots_dir, big_dir, png_dir, jpg_dir = args
    os.makedirs(png_dir, exist_ok=True)
    os.makedirs(jpg_dir, exist_ok=True)
    os.makedirs(os.path.join(png_dir, "grey"), exist_ok=True)
    with open(os.path.join(shots_dir, "manifest.json"), encoding="utf-8") as fh:
        manifest = json.load(fh)
    # The second run renders every count at 130%; it applies at 1-2P only (Q-182).
    with open(os.path.join(big_dir, "manifest.json"), encoding="utf-8") as fh:
        manifest += [dict(e, dir=big_dir) for e in json.load(fh) if e["players"] <= 2]
    by_page = OrderedDict()
    for e in manifest:
        by_page.setdefault((e["id"], e["sub"]), []).append(e)
    report, index_rows = [], []
    for stem, title, section, pages, delta, choices, gaps in SHEETS:
        rows = []  # each row: (label, [entry or None] * 3)
        for (pid, sub), entries in by_page.items():
            if pid not in pages: continue
            counts = sorted({e["players"] for e in entries if e["text"] == 100})
            lo, hi = counts[0], counts[-1]
            get = lambda n, t: next((e for e in entries if e["players"] == n and e["text"] == t), None)
            rows.append([get(lo, 100), get(hi, 100) if hi != lo else None, get(hi, 130 if hi <= 2 else 115)])
            if pid not in CHANGED: continue
            extra = [get(n, 100) for n in counts if n not in (lo, hi)]
            if hi > 2:
                if lo <= 2: extra.append(get(lo, 130))
                extra.append(dict(get(hi, 100), grey=True))
            for i in range(0, len(extra), 3): rows.append((extra[i:i + 3] + [None] * 3)[:3])
        if not rows:
            print(f"{stem}: no shots (run the gallery shots first)")
            continue
        rows.sort(key=lambda r: pages.index(next(e for e in r if e)["id"]))
        cell_w, cap_h = SHOT_W, 3 * 32 + 12
        head_h = 70 + len(delta) * 34 + 2 * 34 + 20
        width = 3 * cell_w + 4 * GAP
        height = head_h + 48 + len(rows) * (SHOT_H + cap_h + GAP) + GAP
        sheet = Image.new("RGB", (width, height), BG)
        d = ImageDraw.Draw(sheet)
        d.text((GAP, 20), f"{section} {title} · " + ", ".join(pages), font=F_TITLE, fill=INK)
        y = 80
        for line in delta:
            text(d, (GAP, y), line if line.startswith(("Cut:", "Changed:")) else "Δ " + line, F_DELTA, INK)
            y += 34
        text(d, (GAP, y), "Choices shown: " + choices, F_DELTA, INK2)
        text(d, (GAP, y + 34), gaps, F_DELTA, INK2)
        y = head_h
        for i, label in enumerate(["smallest count · 100% text", "largest count · 100% text", "largest count · largest text (115% at 3-4P, 130% at 1-2P and menus)"]):
            text(d, (GAP + i * (cell_w + GAP), y + 6), label, F_COL, INK2)
        y += 48
        for row in rows:
            for col, e in enumerate(row):
                x = GAP + col * (cell_w + GAP)
                if e is None: continue
                img = Image.open(os.path.join(e.get("dir", shots_dir), e["file"])).convert("RGB")
                if img.size != (SHOT_W, SHOT_H): img = img.resize((SHOT_W, SHOT_H))
                grey = e.get("grey", False)
                sheet.paste(ImageOps.grayscale(img).convert("RGB") if grey else img, (x, y))
                if e["players"] == 4 and e["text"] == 100:
                    ImageOps.grayscale(img).save(os.path.join(png_dir, "grey", e["file"]))
                pid = e["id"] + (f":{e['sub']}" if e["subs"] > 1 else "")
                text(d, (x, y + SHOT_H + 6), f"{pid} · {e['players']}P · {e['text']}%{' · greyscale' if grey else ''}", F_CAPB, INK)
                cap = wrap(d, e["caption"], F_CAP, cell_w)[:1]
                text(d, (x, y + SHOT_H + 38), cap[0] if cap else "", F_CAP, INK2)
                text(d, (x, y + SHOT_H + 70), fit_text(e["issues"]), F_CAP, WARN if e["issues"] else INK2)
            y += SHOT_H + cap_h + GAP
        png = os.path.join(png_dir, stem + ".png")
        sheet.save(png)
        jpg = os.path.join(jpg_dir, stem + ".jpg")
        small = sheet.resize((2560, round(height * 2560 / width)), Image.LANCZOS) if width > 2560 else sheet
        small.save(jpg, quality=85, optimize=True)
        print(f"{stem}: {len(rows)} rows -> {png} ({width}x{height}), {jpg} ({os.path.getsize(jpg) // 1024} KB)")
        index_rows.append((stem, title, section, pages, delta, choices, gaps))
    # Fit report: every shot with issues.
    for e in manifest:
        if e["issues"]:
            report.append(f"{e['file']}: {fit_text(e['issues'])}")
            report.extend("    " + i for i in e["issues"])
    with open(os.path.join(png_dir, "fit-report.txt"), "w", encoding="utf-8", newline="") as fh:
        fh.write(f"{len(manifest)} shots, {sum(1 for e in manifest if e['issues'])} with fit issues\n" + "\n".join(report) + "\n")
    if index:
        write_index(index, index_rows, manifest)


def write_index(path, rows, manifest):
    out = ["# All-screens mock-up contact sheets (N1 Issue 22)", "",
           "Status: Proposed: the Simplify pass (2026-12-22) waits for the user's review; the sheets before it were approved 2026-12-21 · Owner: ui-ux-designer (spec) · built by the gallery builder · Last updated: 2026-12-22", "",
           "Spec: [`../../mockups.md`](../../mockups.md) (the cuts: S.4). Each sheet has a row per page / sub-page at 1280 × 800: **[smallest count 100%] [largest count 100%] [largest count at its largest text size]**, "
           "which is 115% at 3–4P and 130% at 1–2P and on the menus (Q-182). Changed pages have a second row: 2P / 3P where §13.1 lists them, 1P at 130% and 4P in greyscale. Under each shot: page ID, caption and the fit probe's result. "
           "Rebuild: `pwsh game/tools/mockup-sheets.ps1` (full-size PNGs, greyscale 4P copies and `fit-report.txt` in `game/build/mockups/`, gitignored). "
           "Open a page live: `--gallery mockups --gallery-page mockup/<id>[:sub] --gallery-players 4 --gallery-text 115`.", "",
           "Changed: 02 to 08. Their shots draw every gap solid; the sheet header and the table below list what N2 must build (§13.3). The unchanged pages (title, menus, Lab, Settings, Help, the playtest and unlock cards) still show **GAP: …** frames and **legacy draw** chips.", "",
           "## Findings while building", "", *[f"- {f}" for f in FINDINGS], "",
           "## Sheets", "",
           "| Sheet | Spec | Pages | What changed | Choices shown | Gaps (N2 builds) |", "|---|---|---|---|---|---|"]
    for stem, title, section, pages, delta, choices, gaps in rows:
        out.append(f"| [{stem}]({stem}.jpg) {title} | {section} | {', '.join('`' + p + '`' for p in pages)} | {' '.join(delta)} | {choices} | {gaps} |")
    out += ["", "## Fit probe (1280 × 800)", "",
            "From the shots: every listed count at 100%, the largest at 115%, 1–2P at 130%. `pwsh game/tools/ui-matrix.ps1 -Gallery mockups -FitOnly` checks every count at every text size it allows.", "",
            "| Page | 100% issues | 115% issues | 130% issues (1–2P) |", "|---|---|---|---|"]
    pages = OrderedDict()
    for e in manifest:
        pages.setdefault(e["id"] + (f":{e['sub']}" if e["subs"] > 1 else ""), []).append(e)
    for pid, es in pages.items():
        cells = []
        for t in (100, 115, 130):
            shots = [e for e in es if e["text"] == t]
            bad = [e for e in shots if e["issues"]]
            cells.append("not rendered" if not shots else " · ".join(f"{e['players']}P: " + ", ".join(f"{a} {b}" for a, b in kinds(e["issues"]).items()) for e in bad) or "0")
        out.append(f"| `{pid}` | {' | '.join(cells)} |")
    with open(path, "w", encoding="utf-8", newline="") as fh:
        fh.write("\n".join(out) + "\n")
    print(f"index -> {path}")


if __name__ == "__main__":
    main()
