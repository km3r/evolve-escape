# /// script
# requires-python = ">=3.11"
# dependencies = ["fonttools==4.60.1", "picosvg==0.22.3"]
# ///
"""Builds the symbol font from our own glyphs, so the symbols inside a line of text match the icon set.

    uv run game/tools/symbol-font.py

Reads "symbols" in content/base/presentation/glyphs.json (character -> glyph name) and those glyphs' SVGs, and writes
client/assets/fonts/symbols/EvolveSymbols.ttf. A glyph with "@token" layers keeps its own colours (ui-theme.json); every
other one takes the text's colour. The font's version string holds a hash of what it was built from: SymbolFontTests
fails when a symbol or its SVG changed and the font didn't.
"""
import hashlib
import json
from pathlib import Path

from fontTools.colorLib.builder import buildCOLR, buildCPAL
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import RecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.svgLib.path import parse_path
from picosvg.svg import SVG

GAME = Path(__file__).resolve().parents[1]
DATA = GAME / "content/base/presentation"
OUT = GAME / "client/assets/fonts/symbols/EvolveSymbols.ttf"
# Barlow's own measures, and where the 24-unit glyph square sits: centred on the capitals, a little taller than them.
EM, ASCENT, DESCENT, CAPS = 1000, 1000, -200, 700
SIZE, SIDE = 900, 50


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8").replace("\r", "")


def outline(svg: str) -> RecordingPen:
    """One SVG as filled outlines in font units (strokes become shapes)."""
    k = SIZE / 24
    pen = RecordingPen()
    move = TransformPen(pen, (k, 0, 0, -k, 0, CAPS / 2 + SIZE / 2))
    for shape in SVG.fromstring(svg).topicosvg().shapes():
        parse_path(shape.as_path().d, move)
    return pen


def glyph(pens: list[RecordingPen], dx: float):
    pen = TTGlyphPen(None)
    for p in pens:
        p.replay(TransformPen(Cu2QuPen(pen, 1.0, reverse_direction=True), (1, 0, 0, 1, dx, 0)))
    return pen.glyph()


def main() -> None:
    index = json.loads(read(DATA / "glyphs.json"))
    colors = json.loads(read(DATA / "ui-theme.json"))["color"]
    symbols: dict[str, str] = index["symbols"]
    order, cmap, glyphs, widths, layered = [".notdef", "space"], {0x20: "space"}, {}, {}, {}
    empty = TTGlyphPen(None).glyph()
    glyphs[".notdef"] = glyphs["space"] = empty
    widths[".notdef"] = widths["space"] = (250, 0)
    palette: list[tuple[float, float, float, float]] = []
    stamp = hashlib.sha256()
    for char, name in sorted(symbols.items()):
        g = index["glyphs"][name]
        layers = g.get("layers") or [{"file": g["file"], "tint": "main"}]
        texts = [read(DATA / l["file"]) for l in layers]
        stamp.update("\n".join([char, name, *(l["tint"] + t + (colors[l["tint"][1:]] if l["tint"][0] == "@" else "") for l, t in zip(layers, texts))]).encode())
        pens = [outline(t) for t in texts]
        box = BoundsPen(None)
        for p in pens:
            p.replay(box)
        x0, _, x1, _ = box.bounds
        dx, width = SIDE - x0, round(x1 - x0 + 2 * SIDE)
        key = f"u{ord(char):04X}"
        cmap[ord(char)] = key
        order.append(key)
        glyphs[key] = glyph(pens, dx)
        widths[key] = (width, 0)
        if any(l["tint"][0] == "@" for l in layers):
            parts = []
            for i, (l, p) in enumerate(zip(layers, pens)):
                part = f"{key}.{i}"
                order.append(part)
                glyphs[part] = glyph([p], dx)
                widths[part] = (width, 0)
                h = colors[l["tint"][1:]].lstrip("#")
                palette.append(tuple(int(h[k:k + 2], 16) / 255 for k in (0, 2, 4)) + (1.0,))
                parts.append((part, len(palette) - 1))
            layered[key] = parts
    fb = FontBuilder(EM, isTTF=True)
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics({k: (w, glyphs[k].xMin if glyphs[k].numberOfContours else 0) for k, (w, _) in widths.items()})
    fb.setupHorizontalHeader(ascent=ASCENT, descent=DESCENT)
    fb.setupNameTable({"familyName": "Evolve Symbols", "styleName": "Regular", "uniqueFontIdentifier": "EvolveSymbols", "fullName": "Evolve Symbols", "version": f"Version 1.000;{stamp.hexdigest()[:16]}", "psName": "EvolveSymbols-Regular"})
    fb.setupOS2(sTypoAscender=ASCENT, sTypoDescender=DESCENT, usWinAscent=ASCENT, usWinDescent=-DESCENT, sCapHeight=CAPS)
    fb.setupPost()
    if layered:
        fb.font["COLR"] = buildCOLR(layered, version=0)
        fb.font["CPAL"] = buildCPAL([palette])
    fb.font["head"].created = fb.font["head"].modified = 0  # the same input gives the same file
    fb.font.recalcTimestamp = False
    OUT.parent.mkdir(parents=True, exist_ok=True)
    fb.save(OUT)
    print(f"{OUT.relative_to(GAME)}: {len(symbols)} symbols, {OUT.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
