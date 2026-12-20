"""N1 Issue 22: compose the all-screens mock-up contact sheets from the gallery shots (game/tools/mockup-sheets.ps1 runs it).

One sheet per screen (docs/design/ui/mockups.md §1-§11; the break §5 as one sheet per sub-tab): a row per page / sub-page
with [smallest player count, 100%] [largest count, 100%] [largest count, 130%], plus a row for the 2P / 3P shots where the
spec lists them. Under each shot: page ID, players, text size, caption and the fit probe's result. Writes full-size PNGs
to <png dir>, compressed JPEGs (quality 85, at most 2560 px wide) to <jpg dir>, greyscale copies of the 4P 100% shots to
<png dir>/grey, the fit report to <png dir>/fit-report.txt and, with --index, the sheet index (Markdown).

Usage (Python 3 + Pillow):
  python game/tools/mockup-sheets.py <shots dir> <png dir> <jpg dir> [--index docs/design/ui/mockups/sheets/index.md]
"""
import json
import os
import sys
from collections import Counter, OrderedDict

from PIL import Image, ImageDraw, ImageFont, ImageOps

# (file stem, title, spec section, page IDs, redesign delta lines (from mockups.md), choices shown, gaps / legacy draws)
SHEETS = [
    ("01-title-menu", "Title and main menu", "§1", ["mockup/title", "mockup/menu", "mockup/menu-playtest"],
     ["Grid Backdrop replaces the vignette. Rows, badges and the hold ring come from ListRow, Chip and HoldButton. No change to layout or rows.",
      "The LAB row gets a Chip NEW plus a 🔓 count instead of today's drawn text. Everything else: no change (§18 as built)."],
     "C6 (a) empty right area", "GAP placeholders: DeviceChip, token type.wordmark"),
    ("02-select", "Character select", "§2", ["mockup/select"],
     ["Grid Backdrop replaces the vignette. Columns become PlayerFrame (Empty = join prompt, Ready = the ✔ frame). The strip's ready list becomes ReadyBar.",
      "Floor fixes: the Tips label and the unlock-goal line (20 px today) go to type.min 22. The Tips row becomes a Stepper (ON/OFF). Rows 2-6 and the modals: no change."],
     "C1 (a) plain owner line on player frames", "GAP placeholders: RosterTile, Portrait · legacy draw: StrainMark (BuildIcons), body silhouette (Ui.BodySlot)"),
    ("03-hud", "In-wave HUD", "§3", ["mockup/hud"],
     ["Floor fixes: corner shape 20 px and coin 16 px today go to icon.min 22; the HP number 22 → type.label 26 Bold; the panel grows 72 → 80 px tall.",
      "The corner panel becomes one kit component (HudPanel) with every state. Objective line, limit track and boss block move to kit components: no visual change. Revive marker, HP bar, aim cues: no change."],
     "—", "GAP placeholders: HudPanel, ObjectiveLine, BossBlock, EdgePointer, world widgets, BuildStrip (1P) · legacy draw: the limit rail (ObjectiveHud.Track) · backdrop: a real Cellblock frame (--no-hud)"),
    ("04-picks", "Level-up and PICKS", "§4", ["mockup/break-picks"],
     ["No change to structure or content (round 3 as built). Kit port only: Card serum pill / implant square + band, Tabs badges,",
      "HoldButton irreversible variant (hazard-stripe edge, new on the replace confirm)."],
     "C1 (a) · C3 (a) glyph tabs when the words don't fit (4P 130%)", "GAP placeholders: BuildRail, BuildStrip, TipLine · legacy draw: ElementMark, StrainMark, body map"),
    ("05a-break-shop", "The break: SHOP", "§5.1", ["mockup/break-shop"],
     ["No change (round 3: the 1P tile row went into the rail; 3-4P strip).",
      "Kit port: Card states (CantAfford reason chip, Locked, ribbon priority), Toast(per-player). 3P: the shared quadrant."],
     "C3 (a) when tight", "GAP placeholders: BuildRail, BuildStrip, TipLine · new kit behaviour: compact card bottom row at 3-4P"),
    ("05b-break-build", "The break: BUILD, fusion and the Breakdown", "§5.2", ["mockup/break-build", "mockup/break-breakdown"],
     ["No change (round 3 + U1-U17 just reviewed). Kit port: Tile, ListRow, Modal pages,",
      "HoldButton irreversible (hazard-stripe edge on the fuse preview: new, per design-system §4)."],
     "C3 (a) when tight", "GAP placeholders: CraftBracket, BuildRail, BuildStrip, TipLine · legacy draw: body figure (BreakScreen.Figure), ElementMark (hollow = filled), StrainMark"),
    ("05c-break-trade", "The break: Exchange / TRADE", "§5.3", ["mockup/break-trade"],
     ["No change to the flow (§22.3 as built). Kit port: Stepper replaces the drawn ◀ ▶ pickers;",
      "the request banner and the action card become components (gaps)."],
     "C3 (a) glyph + badge tabs (rec.) vs alt C3 (b) two tab rows", "GAP placeholders: Banner with inline actions + expiry + 1 of n, Card(Action), BuildStrip, TipLine"),
    ("05d-break-ready-prep", "The break: READY, the nudge and PREP", "§5.4-§5.5", ["mockup/break-ready", "mockup/break-prep"],
     ["READY: the strip becomes ReadyBar; the READY body gets the checklist (C2), replacing the one-line summary. The header chip (§19.4a) is unchanged.",
      "PREP: the backdrop grid and top line (left out of Issue 29 waiting for tokens) are now buildable: shown. Otherwise no change (§23)."],
     "C2 (b) checklist (rec.) vs C2 (a) today's summary line", "GAP placeholders: BuildRail, BuildStrip, TipLine"),
    ("06-vote", "Choice-point vote", "§6", ["mockup/vote"],
     ["No change to the layout (§12 + §19.4b as built). Kit port: Bracket, PlayerFrame, HintBar;",
      "the shared board frame gets corner ticks (shared surface, C1)."],
     "C1 (a) ticks on the shared board only", "GAP placeholders: Card(Branch), VotesBand"),
    ("07-pause", "Pause, disconnect and the playtest cards", "§7", ["mockup/pause", "mockup/pause-builds", "mockup/pause-confirm", "mockup/disconnect", "mockup/playtest-note"],
     ["Wide card with a THIS WAVE pane (C4): 9 → 8 rows, the wave's goal and limits readable with no extra page; a rule separates RESTART / ABANDON.",
      "NOTE gets a TEMP Chip. The confirm card's destructive button gets the hazard-stripe edge. Holds, countdowns, auto-pause reasons, View Tips: no change."],
     "C4 (b) wide card (rec.) vs alt C4 (a) today's narrow card", "BUILDS reuses the Breakdown pages (legacy draw: body figure)"),
    ("08-results", "Results", "§8", ["mockup/results", "mockup/results-unlock"],
     ["Kit port (PlayerFrame, Tile, Modal, buttons). Option: a RUN STATS block (C5) on the 1P right column under research",
      "(and page 2 of Build details at 2P+; sample numbers). Otherwise no change (§15, §19.3, §20.4)."],
     "C5 (b) RUN STATS mock (sample)", "GAP placeholders: RunTrack, Portrait · the 'left' frame state is the kit's Disconnected + words (no kit state yet)"),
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

# What building the mock-ups found (for the review and N2); written into the index.
FINDINGS = [
    "**3–4P quadrant budget.** The kit's PlayerFrame header (39 px) and Tabs (36 px) are taller than the spec's 30 / 28 px, so a 4P section is ~30 px short: "
    "cards shrink to ~115 px (spec 128) and Kit.Card gained a compact bottom row (price + ⊘ / NEW / ribbon on one row) so they still read. "
    "4P BUILD shows no craft rows (tiles + bracket + 3 rows + body row need ~212 px; ~150 are left) and the 4P READY checklist shows one row.",
    "**Kit Tile** needs 81 px at 100% (spec 62 at 3–4P); the mock-ups use 81.",
    "**Font glyphs.** ✔ ⚕ ✉ ⏭ fall back to colour emoji in the font; the mock text uses ✓, » and words. Confirms the §13.3 glyph gap (atlas glyphs for revive, request, later, pads).",
    "**Device glyphs.** Every pad shows Xbox-style buttons (P1 Deck and P4 PS included): `pad.*` atlas glyphs are a gap; P3 shows key caps.",
    "**Kit Bracket** draws the player's shape at 14 px, under `icon.min` 22 (the §2 `:2` 96 px roster risk).",
    "**Kit states missing:** no PlayerFrame 'left' state (results and BUILDS use Disconnected + words); Card(Stat) had no value slot (Kit.Card gained optional `value` / `detail`).",
    "**130% text:** the 3–4P break quadrants don't fit in any section (expected risk: C3 (a) glyph tabs kick in, but cards, rows and tips overlap); Settings GENERAL and the Help topic list "
    "overflow as the spec predicted; HUD, vote, pause, results, Lab and the shared menus hold. The probe counts text only: the 130% column also shows non-text collisions "
    "(XP meter vs money in 4P headers, 4P TRADE cards over the tip line) the probe misses.",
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
    shots_dir, png_dir, jpg_dir = args
    os.makedirs(png_dir, exist_ok=True)
    os.makedirs(jpg_dir, exist_ok=True)
    os.makedirs(os.path.join(png_dir, "grey"), exist_ok=True)
    with open(os.path.join(shots_dir, "manifest.json"), encoding="utf-8") as fh:
        manifest = json.load(fh)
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
            big = next((e for e in entries if e["text"] > 100), None)
            rows.append([get(lo, 100), get(hi, 100) if hi != lo else None, big])
            mids = [n for n in counts if n not in (lo, hi)]
            if mids: rows.append([get(n, 100) for n in mids] + [None] * (3 - len(mids)))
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
            text(d, (GAP, y), "Δ " + line, F_DELTA, INK)
            y += 34
        text(d, (GAP, y), "Choices shown: " + choices, F_DELTA, INK2)
        text(d, (GAP, y + 34), gaps, F_DELTA, INK2)
        y = head_h
        for i, label in enumerate(["smallest count · 100% text", "4P (largest count) · 100% text", "largest count · 130% text (readability risk)"]):
            text(d, (GAP + i * (cell_w + GAP), y + 6), label, F_COL, INK2)
        y += 48
        for row in rows:
            for col, e in enumerate(row):
                x = GAP + col * (cell_w + GAP)
                if e is None:
                    d.rectangle([x, y, x + cell_w, y + SHOT_H], outline=RULE, width=2)
                    text(d, (x + 24, y + SHOT_H // 2 - 16), "— not rendered at this count (spec §13.1)", F_CAPB, INK2)
                    continue
                img = Image.open(os.path.join(shots_dir, e["file"])).convert("RGB")
                if img.size != (SHOT_W, SHOT_H): img = img.resize((SHOT_W, SHOT_H))
                sheet.paste(img, (x, y))
                if e["players"] == 4 and e["text"] == 100:
                    ImageOps.grayscale(img).save(os.path.join(png_dir, "grey", e["file"]))
                pid = e["id"] + (f":{e['sub']}" if e["subs"] > 1 else "")
                text(d, (x, y + SHOT_H + 6), f"{pid} · {e['players']}P · {e['text']}%", F_CAPB, INK)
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
           "Status: Proposed (for the user's one review) · Owner: ui-ux-designer (spec) · built by the Issue 22 gallery builder · Last updated: 2026-12-20", "",
           "Spec: [`../../mockups.md`](../../mockups.md). Each sheet has a row per page / sub-page: **[smallest count 100%] [4P 100%] [4P 130%]** at 1280 × 800, "
           "then a row for the 2P / 3P shots where §13.1 lists them; under each shot the page ID, caption and the fit probe's result. "
           "Rebuild: `pwsh game/tools/mockup-sheets.ps1` (full-size PNGs, greyscale 4P copies and `fit-report.txt` in `game/build/mockups/`, gitignored). "
           "Open a page live: `--gallery mockups --gallery-page mockup/<id>[:sub] --gallery-players 4 --gallery-text 130`.", "",
           "Dashed `line.idle` frames named **GAP: …** are the components N2 must build (§13.3); chips captioned **legacy draw** are today's static routines called as they are.", "",
           "## Findings while building", "", *[f"- {f}" for f in FINDINGS], "",
           "## Sheets", "",
           "| Sheet | Spec | Pages | Redesign delta (from the spec) | Choices shown | Gaps and legacy draws |", "|---|---|---|---|---|---|"]
    for stem, title, section, pages, delta, choices, gaps in rows:
        out.append(f"| [{stem}]({stem}.jpg) {title} | {section} | {', '.join('`' + p + '`' for p in pages)} | {' '.join(delta)} | {choices} | {gaps} |")
    out += ["", "## Fit probe (1280 × 800)", "",
            "From the shots: 100% columns at every listed count, 130% at the largest. `pwsh game/tools/ui-matrix.ps1 -Gallery mockups -FitOnly` adds 115% and every count (2026-12-20: 0 issues at 100%, 55 at 115%, 111 at 130%).", "",
            "| Page | 100% shots with issues | 130% issues | 130% kinds |", "|---|---|---|---|"]
    pages = OrderedDict()
    for e in manifest:
        pages.setdefault(e["id"] + (f":{e['sub']}" if e["subs"] > 1 else ""), []).append(e)
    for pid, es in pages.items():
        n100 = [e for e in es if e["text"] == 100 and e["issues"]]
        big = [i for e in es if e["text"] > 100 for i in e["issues"]]
        k = kinds(big)
        out.append(f"| `{pid}` | {', '.join(f'{e['players']}P ({len(e['issues'])})' for e in n100) or '—'} | {len(big)} | {' · '.join(f'{a} {b}' for a, b in k.items()) or '—'} |")
    with open(path, "w", encoding="utf-8", newline="") as fh:
        fh.write("\n".join(out) + "\n")
    print(f"index -> {path}")


if __name__ == "__main__":
    main()
