"""Character motion review GIF (M6 character movement): the client's scripted motion demo (MotionDemo.cs) at a fixed
30 fps, every player cropped and centred each frame, characters side by side. Same timing in every run, so a
"--no-gait" (before) GIF and an after GIF line up frame for frame.

uv run --project tools/assetgen python tools/review/motion_gif.py <out.gif> <char> [<char> ...]
    [--camera-size 10] [--from 0] [--seconds 4.5] [--cols 3] [--label after] [--extra=--no-gait] [--player 0]

--player n: crop that player of each 4-player run (default: every character is all four players; player 0 shown).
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
LOOP_START = 0.55 + 0.4  # MotionDemo: spread + wait before player 1's loop


def run(chars, a, tmp):
    times = [LOOP_START + a.from_ + i / FPS for i in range(int(a.seconds * FPS))]
    cmd = [GODOT, "--resolution", "1920x1200", "--fixed-fps", str(FPS), "--path", os.path.join(ROOT, "game", "client"), "--",
           "--demo", "--demo-players", str(len(chars)), "--motion-demo", "--console", "god all on", "--camera-size", a.camera_size,
           "--screenshot", os.path.join(tmp, "f.png"), "--screenshot-series", ",".join(f"{t - 0.001:.4f}" for t in times),
           "--quit", "--mute"] + [x for x in a.extra.split() if x]
    for line in a.console:
        cmd += ["--console", line]
    for ch in chars:
        cmd += ["--character", "character/" + ch.replace("character/", "")]
    out = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace").stdout
    frames = {}
    for m in re.finditer(r"saved: (\S+) at [\d.]+ tick (\d+)", out):
        frames[int(re.search(r"_(\d+)\.png$", m.group(1)).group(1))] = [m.group(1), {}]
    for m in re.finditer(r"frame (\d+) player (\d) screen (-?\d+) (-?\d+)", out):
        frames[int(m.group(1))][1][int(m.group(2))] = (int(m.group(3)), int(m.group(4)))
    if not frames:
        sys.exit("no frames:\n" + out[-2000:])
    return frames


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("chars", nargs="+")
    ap.add_argument("--camera-size", default="10")
    ap.add_argument("--from", dest="from_", type=float, default=0.0, help="seconds into the loop")
    ap.add_argument("--seconds", type=float, default=6.6)
    ap.add_argument("--cols", type=int, default=3)
    ap.add_argument("--cell", type=int, default=180)
    ap.add_argument("--colors", type=int, default=64)
    ap.add_argument("--label", default="")
    ap.add_argument("--extra", default="")
    ap.add_argument("--console", action="append", default=[], help="a console line for the scene (repeatable), e.g. 'spawn crawler 5 -8 0'")
    ap.add_argument("--compare", action="store_true", help="rows = characters, columns = before (--no-gait) and after")
    a = ap.parse_args()
    tmp = os.path.splitext(a.out)[0] + "_frames"
    os.makedirs(tmp, exist_ok=True)
    box = int(250 * 10 / float(a.camera_size))
    cols = []  # per cell: (label, list of crops by frame)
    jobs = [(ch, extra, lab) for ch in a.chars for extra, lab in ((["--no-gait"], "before"), ([], "after"))] if a.compare         else [(ch, [], a.label) for ch in a.chars]
    if a.compare:
        a.cols = 2
    base_extra = a.extra
    for ch, extra, lab in jobs:
        sub = os.path.join(tmp, ch + "-" + lab)
        os.makedirs(sub, exist_ok=True)
        a.extra = base_extra + " " + " ".join(extra)
        frames = run([ch], a, sub)
        crops = []
        for i in sorted(frames):
            path, pos = frames[i]
            if 0 not in pos:
                continue
            x, y = pos[0]
            y -= int(box * 0.05)
            img = Image.open(path).convert("RGB")
            crops.append(img.crop((x - box // 2, y - box // 2, x + box // 2, y + box // 2)).resize((a.cell, a.cell), Image.LANCZOS))
        cols.append((f"{ch}  {lab}", crops))
    n = min(len(c[1]) for c in cols)
    rows = (len(cols) + a.cols - 1) // a.cols
    head = 22
    font = ImageFont.load_default(size=15)
    out = []
    for f in range(n):
        im = Image.new("RGB", (a.cols * a.cell, rows * (a.cell + head)), (30, 32, 36))
        d = ImageDraw.Draw(im)
        for k, (ch, crops) in enumerate(cols):
            cx, cy = (k % a.cols) * a.cell, (k // a.cols) * (a.cell + head)
            im.paste(crops[f], (cx, cy + head))
            d.text((cx + 6, cy + 3), ch, fill="white", font=font)
        t = a.from_ + f / FPS
        d.text((a.cols * a.cell - 60, rows * (a.cell + head) - 18), f"{t:4.2f}s", fill=(200, 200, 200), font=font)
        im.save(os.path.join(tmp, f"comp_{f:04d}.png"))
        out.append(im)
    # ffmpeg: one shared palette (much smaller than per-frame palettes) and an MP4 next to the GIF.
    pattern = os.path.join(tmp, "comp_%04d.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", pattern, "-vf",
                    f"split[a][b];[a]palettegen=max_colors={a.colors}:stats_mode=full[p];[b][p]paletteuse=dither=none",
                    "-loop", "0", a.out], check=True)
    mp4 = os.path.splitext(a.out)[0] + ".mp4"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", pattern, "-c:v", "libx264",
                    "-pix_fmt", "yuv420p", "-crf", "20", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", mp4], check=True)
    print("gif", a.out, out[0].size, n, "frames", os.path.getsize(a.out) // 1024, "KB; mp4", os.path.getsize(mp4) // 1024, "KB")


main()
