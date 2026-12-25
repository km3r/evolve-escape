"""N1 Issue 9: paste boss-port-shots.ps1's frames side by side (a | b per frame), one sheet per phase, and print each pair's
mean per-pixel difference (0-255). Usage (Python 3 + Pillow):
  python game/tools/boss-port-sheet.py <shots dir> <phases> <out prefix> [a=legacy] [b=pattern]
  e.g. python game/tools/boss-port-sheet.py game/build/lockdown-ai-shots 4 docs/tech/img/2026-12-lockdown-port"""
import os, sys
from PIL import Image, ImageChops, ImageDraw, ImageStat

d, phases, out = sys.argv[1], int(sys.argv[2]), sys.argv[3]
a_arm = sys.argv[4] if len(sys.argv) > 4 else "legacy"
b_arm = sys.argv[5] if len(sys.argv) > 5 else "pattern"
W, H, COLS = 640, 400, 2  # each frame at half size; one pair per row half -> 2 pairs per row
for ph in range(1, phases + 1):
    pairs = []
    k = 0
    while os.path.exists(os.path.join(d, f"{a_arm}-p{ph}_{k:02d}.png")):
        pairs.append((os.path.join(d, f"{a_arm}-p{ph}_{k:02d}.png"), os.path.join(d, f"{b_arm}-p{ph}_{k:02d}.png")))
        k += 1
    if not pairs: continue
    rows = (len(pairs) + COLS - 1) // COLS
    sheet = Image.new("RGB", (COLS * (2 * W + 16), rows * (H + 24)), (20, 20, 24))
    draw = ImageDraw.Draw(sheet)
    diffs = []
    for i, (pa, pb) in enumerate(pairs):
        ia, ib = Image.open(pa).convert("RGB"), Image.open(pb).convert("RGB") if os.path.exists(pb) else None
        diff = sum(ImageStat.Stat(ImageChops.difference(ia, ib)).mean) / 3 if ib and ib.size == ia.size else float("nan")
        diffs.append(diff)
        x, y = (i % COLS) * (2 * W + 16), (i // COLS) * (H + 24)
        sheet.paste(ia.resize((W, H)), (x, y + 20))
        if ib: sheet.paste(ib.resize((W, H)), (x + W, y + 20))
        draw.text((x + 4, y + 4), f"#{i:02d} {a_arm} | {b_arm}   mean diff {diff:.2f}", fill=(230, 230, 230))
    path = f"{out}-p{ph}.png"
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    sheet.save(path, optimize=True)
    print(f"phase {ph}: {len(pairs)} pairs, mean diff per pair {min(diffs):.2f}-{max(diffs):.2f} -> {path}")
