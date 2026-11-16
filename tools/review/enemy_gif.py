"""Enemy movement review GIF (M6 enemy movement): the client's enemy demo (--enemy-demo: P1, unarmed and in god mode,
walks a slow circle and stands, so the enemy walks, turns, stops and attacks) at a fixed 30 fps, the first enemy cropped
and centred each frame. Rows = enemies, columns = before (--no-creature) and after. Same seed and timing in both runs.

uv run --project tools/assetgen python tools/review/enemy_gif.py <out.gif> <enemy> [<enemy> ...]
    [--camera-size 10] [--from 1] [--seconds 6.5] [--cell 220] [--box 360] [--cols 2] [--only after]
"""
import argparse
import os
import re
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFont

GODOT = r"~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FPS = 30


def run(enemy, extra, a, tmp):
    times = [a.from_ + i / FPS for i in range(int(a.seconds * FPS))]
    cmd = [GODOT, "--resolution", "1920x1200", "--fixed-fps", str(FPS), "--path", os.path.join(ROOT, "game", "client"), "--",
           "--demo", "--demo-players", "1", "--enemy-demo", "--camera-enemy", "--character", "character/baseline", "--camera-size", a.camera_size,
           "--console", "drop weapon 1", "--console", f"spawn {enemy} {a.count} {a.at}".strip(),
           "--screenshot", os.path.join(tmp, "f.png"), "--screenshot-series", ",".join(f"{t - 0.001:.4f}" for t in times),
           "--quit", "--mute"] + extra
    out = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace").stdout
    frames = {}
    for m in re.finditer(r"saved: (\S+) at [\d.]+ tick (\d+)", out):
        frames[int(re.search(r"_(\d+)\.png$", m.group(1)).group(1))] = [m.group(1), None]
    for m in re.finditer(r"frame (\d+) enemy screen (-?\d+) (-?\d+)", out):
        frames[int(m.group(1))][1] = (int(m.group(2)), int(m.group(3)))
    if not frames:
        sys.exit("no frames:\n" + out[-2000:])
    return frames


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("enemies", nargs="+")
    ap.add_argument("--camera-size", default="10")
    ap.add_argument("--from", dest="from_", type=float, default=1.0)
    ap.add_argument("--seconds", type=float, default=6.5)
    ap.add_argument("--cell", type=int, default=220)
    ap.add_argument("--box", type=int, default=360, help="crop size in pixels at camera size 10")
    ap.add_argument("--cols", type=int, default=2)
    ap.add_argument("--colors", type=int, default=64)
    ap.add_argument("--at", default="", help="spawn point 'x y' (default: 6 u from P1)")
    ap.add_argument("--count", type=int, default=1, help="how many to spawn (a ring); the crop follows the first")
    ap.add_argument("--label", default="", help="label for --only runs (default: before/after)")
    ap.add_argument("--keep", action="store_true", help="keep the composed frames dir for side-by-side rounds")
    ap.add_argument("--only", default="", help="'after' or 'before': one column per enemy")
    a = ap.parse_args()
    tmp = os.path.splitext(a.out)[0] + "_frames"
    os.makedirs(tmp, exist_ok=True)
    box = int(a.box * 10 / float(a.camera_size))
    kinds = [(["--no-creature"], "before"), ([], "after")]
    if a.only:
        kinds = [k for k in kinds if k[1] == a.only]
        a.cols = max(a.cols, 1)
    else:
        a.cols = 2 * max(1, a.cols // 2)
    cells = []
    for en in a.enemies:
        for extra, lab in kinds:
            sub = os.path.join(tmp, en + "-" + lab)
            os.makedirs(sub, exist_ok=True)
            frames = run(en, extra, a, sub)
            crops, last = [], None
            for i in sorted(frames):
                path, pos = frames[i]
                pos = pos or last
                if pos is None:
                    continue
                last = pos
                x, y = pos
                img = Image.open(path).convert("RGB")
                crops.append(img.crop((x - box // 2, y - box // 2, x + box // 2, y + box // 2)).resize((a.cell, a.cell), Image.LANCZOS))
            cells.append((f"{en}  {a.label or lab}", crops))
            print(en, lab, len(crops), "frames", flush=True)
    n = min(len(c[1]) for c in cells)
    rows = (len(cells) + a.cols - 1) // a.cols
    head = 22
    font = ImageFont.load_default(size=15)
    first = None
    for f in range(n):
        im = Image.new("RGB", (a.cols * a.cell, rows * (a.cell + head)), (30, 32, 36))
        d = ImageDraw.Draw(im)
        for k, (lab, crops) in enumerate(cells):
            cx, cy = (k % a.cols) * a.cell, (k // a.cols) * (a.cell + head)
            im.paste(crops[f], (cx, cy + head))
            d.text((cx + 6, cy + 3), lab, fill="white", font=font)
        d.text((a.cols * a.cell - 60, rows * (a.cell + head) - 18), f"{a.from_ + f / FPS:4.2f}s", fill=(200, 200, 200), font=font)
        im.save(os.path.join(tmp, f"comp_{f:04d}.png"))
        first = first or im.size
    pattern = os.path.join(tmp, "comp_%04d.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", pattern, "-vf",
                    f"split[a][b];[a]palettegen=max_colors={a.colors}:stats_mode=full[p];[b][p]paletteuse=dither=none",
                    "-loop", "0", a.out], check=True)
    mp4 = os.path.splitext(a.out)[0] + ".mp4"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", pattern, "-c:v", "libx264",
                    "-pix_fmt", "yuv420p", "-crf", "20", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", mp4], check=True)
    print("gif", a.out, first, n, "frames", os.path.getsize(a.out) // 1024, "KB; mp4", os.path.getsize(mp4) // 1024, "KB")


main()
