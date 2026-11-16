"""Character motion review sheet (M6 character movement): runs the client's scripted motion demo
(game/client/src/MotionDemo.cs; every player loops run, stop, backpedal, strafe, dash, idle) and crops every player at
chosen moments of the loop. Columns = characters (4 per client run; more characters = more runs), rows = moments.

uv run --project tools/assetgen python tools/review/motion_sheet.py <out.png> <char> [<char> ...]
    [--camera-size 10] [--label before] [--phases all|run]

Needs a windowed client (screenshots). The client must be built (dotnet build game/client).
"""
import argparse
import os
import re
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFont

GODOT = r"~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TICK = 60
SPREAD, LEAD, OFFSET = 0.55, 0.4, 1.65  # MotionDemo: spread, wait, per-player offset
PHASES = {
    # name: [(seconds into the loop, label)]
    "all": [(0.08, "start"), (0.25, "run"), (0.33, "run"), (0.41, "run"), (0.49, "run"), (0.74, "stop"), (0.85, "settle"),
            (1.70, "backpedal"), (1.80, "backpedal"), (1.90, "backpedal"), (3.05, "strafe"), (3.15, "strafe"),
            (3.25, "strafe"), (3.50, "dash"), (3.56, "dash"), (3.70, "recover"), (4.2, "idle"), (4.55, "down"), (5.2, "down"), (5.75, "revive"), (6.3, "up")],
    "run": [(0.30 + i * 0.033, f"run +{i * 33}ms") for i in range(10)],
}


def capture(chars, phases, camera_size, tmp, pitch=None):
    """One client run with these characters (1-4); returns {(player, row): crop}."""
    want = {}  # tick -> [(player, row)]
    for p in range(len(chars)):
        for r, (ph, _) in enumerate(phases):
            want.setdefault(round((SPREAD + LEAD + p * OFFSET + ph) * TICK), []).append((p, r))
    # Screenshots go by wall-clock time: take frames a little either side and keep the one whose sim tick is nearest.
    dense = sorted({round(t / TICK + d, 3) for t in want for d in (-0.017, 0.0, 0.017)})
    cmd = [GODOT, "--resolution", "1920x1200", "--path", os.path.join(ROOT, "game", "client"), "--", "--demo",
           "--demo-players", str(len(chars)), "--motion-demo", "--console", "god all on", "--camera-size", camera_size,
           "--screenshot", os.path.join(tmp, "f.png"), "--screenshot-series", ",".join(f"{x:.3f}" for x in dense),
           "--quit", "--mute"] + (["--camera-pitch", pitch] if pitch else [])
    for ch in chars:
        cmd += ["--character", ch if ch.startswith("character/") else "character/" + ch]
    out = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace").stdout
    frames = {}
    for m in re.finditer(r"saved: (\S+) at [\d.]+ tick (\d+)", out):
        frames[int(re.search(r"_(\d+)\.png$", m.group(1)).group(1))] = [int(m.group(2)), m.group(1), {}]
    for m in re.finditer(r"frame (\d+) player (\d) screen (-?\d+) (-?\d+)", out):
        frames[int(m.group(1))][2][int(m.group(2))] = (int(m.group(3)), int(m.group(4)))
    if not frames:
        sys.exit("no frames:\n" + out[-2000:])
    box = int(330 * 10 / float(camera_size))
    crops = {}
    for tick, cells in want.items():
        best = min(frames.values(), key=lambda f: abs(f[0] - tick))
        img = Image.open(best[1]).convert("RGB")
        for p, r in cells:
            if p in best[2]:
                x, y = best[2][p]
                y -= int(box * (0.18 if not pitch else 0.3))  # the model stands above the body pivot's screen point
                crops[(p, r)] = (img.crop((x - box // 2, y - box // 2, x + box // 2, y + box // 2)), best[0] - tick)
    return crops


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("chars", nargs="+")
    ap.add_argument("--camera-size", default="10")
    ap.add_argument("--label", default="")
    ap.add_argument("--phases", default="all")
    ap.add_argument("--pitch", default=None, help="camera pitch override in degrees (diagnostic side views)")
    ap.add_argument("--solo", action="store_true", help="one character per client run (close-up cameras)")
    a = ap.parse_args()
    phases = PHASES[a.phases]
    tmp = os.path.splitext(a.out)[0] + "_frames"
    os.makedirs(tmp, exist_ok=True)
    cols = []  # (name, {row: (crop, tick error)})
    step = 1 if a.solo else 4
    for i in range(0, len(a.chars), step):
        batch = a.chars[i:i + step]
        run = batch if a.solo else (batch * 4)[:4]
        crops = capture(run, phases, a.camera_size, tmp, a.pitch)
        for p, ch in enumerate(batch):
            cols.append((ch.replace("character/", ""), {r: crops[(p, r)] for r in range(len(phases)) if (p, r) in crops}))
    cell, head_h, label_w = 220, 52, 110
    sheet = Image.new("RGB", (label_w + cell * len(cols), head_h + cell * len(phases)), (30, 32, 36))
    d = ImageDraw.Draw(sheet)
    font, small = ImageFont.load_default(size=18), ImageFont.load_default(size=14)
    d.text((6, 4), f"{a.label}  (camera {a.camera_size}; run right, stop, backpedal, strafe, dash, idle)", fill="white", font=small)
    for c, (name, rows) in enumerate(cols):
        d.text((label_w + c * cell + 8, 26), name, fill="white", font=font)
        for r, (crop, err) in rows.items():
            sheet.paste(crop.resize((cell, cell), Image.LANCZOS), (label_w + c * cell, head_h + r * cell))
            if abs(err) > 2:
                d.text((label_w + c * cell + 4, head_h + r * cell + cell - 18), f"{err * 1000 // TICK:+}ms", fill=(255, 120, 120), font=small)
    for r, (ph, lab) in enumerate(phases):
        d.text((6, head_h + r * cell + cell // 2 - 18), lab, fill="white", font=small)
        d.text((6, head_h + r * cell + cell // 2), f"{ph:.2f}s", fill=(170, 170, 170), font=small)
    for c in range(len(cols) + 1):
        d.line([(label_w + c * cell, head_h), (label_w + c * cell, sheet.height)], fill=(15, 15, 18), width=2)
    sheet.save(a.out)
    print("sheet", a.out, sheet.size)


main()
