"""Bigger pictures of every asset in the review rounds, for the app (the round's own tiles are about 130 px wide).

Drawn by the game engine with render_game.gd, from the game camera's angle, on a transparent background, and written to
tools/art-review/.large/ (gitignored). The review tool's own renderer draws overlapping parts in the wrong order, which
looks like ragged or clipping models, so it isn't used here. The client must be built and imported once (game/README.md).
Assets whose model changed since the sheet was made fall back to their tile.

    uv run --frozen --project tools/assetgen python tools/art-review/render_large.py [round folder ...]
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from assetgen.lint.core import Context
from assetgen.review import core
from PIL import Image
from store import GEN, HERE, LARGE, REPO, Store

SIZE = 1000
CLIENT = REPO / "game" / "client"
GODOT = os.environ.get("EVOLVE_GODOT") or \
    r"~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"


def main(only):
    ctx = Context()
    light = core.settings(ctx.data_dir)["sheet"]["light"]
    files = {f.stem: f for f in ctx.shipped_files() if f.suffix == ".glb"}
    rounds, shots = {}, []
    for manifest in sorted(GEN.glob("*/manifest.json")):
        folder = manifest.parent.name
        if only and folder not in only:
            continue
        with open(manifest, encoding="utf-8") as f:
            m = json.load(f)
        reviewed = {i["asset"]: i.get("version") for i in m["items"] if i["kind"] == "asset"}
        out = LARGE / folder
        shutil.rmtree(out, ignore_errors=True)
        out.mkdir(parents=True)
        rounds[folder] = {}
        for stem in Store._stems(m):
            if stem not in files:
                print(f"{folder}: {stem} is not a shipped model, the app shows its tile")
            elif stem in reviewed and core._git_version(ctx.repo, ctx.make_asset(files[stem]).rel) != reviewed[stem]:
                print(f"{folder}: {stem} changed since the sheet was made, the app shows its tile")
            else:
                model = "res://" + Path(files[stem]).resolve().relative_to(CLIENT.resolve()).as_posix()
                shots.append({"model": model, "out": (out / f"{stem}.png").as_posix()})
    scales = {}
    with tempfile.TemporaryDirectory() as tmp:
        jobs = Path(tmp) / "jobs.json"
        with open(jobs, "w", encoding="utf-8", newline="") as f:
            json.dump({"size": SIZE, "light": light, "shots": shots}, f)
        run = subprocess.run([GODOT, "--path", str(CLIENT), "--script", str(HERE / "render_game.gd"), "--", str(jobs)],
                             capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=300)
        for line in run.stdout.splitlines():
            if line.startswith("SHOT "):
                _, scale, path = line.split(" ", 2)
                scales[path] = float(scale)
    for shot in shots:
        path = Path(shot["out"])
        if shot["out"] not in scales:
            print(f"{path.parent.name}: {path.stem} did not render, the app shows its tile")
            continue
        img = Image.open(path).convert("RGBA")
        img = img.crop(img.getchannel("A").getbbox())
        img.save(path, optimize=True)
        rounds[path.parent.name][path.stem] = {"w": img.width, "h": img.height, "pxPerU": scales[shot["out"]]}
    for folder, index in rounds.items():
        with open(LARGE / folder / "index.json", "w", encoding="utf-8", newline="") as f:
            json.dump(index, f, indent=1)
        print(f"{folder}: {len(index)} renders")
    if len(scales) < len(shots):
        print(run.stderr[-2000:])
        sys.exit(1)


if __name__ == "__main__":
    main(set(sys.argv[1:]))
