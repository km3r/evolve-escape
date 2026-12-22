"""Bigger renders of every asset in the review rounds, for the app (the round's own tiles are about 130 px wide).

Same renderer, camera, light and colours as the tiles (`assetgen review sheet`), transparent background, written to
tools/art-review/.large/ (gitignored). CPU only, a few seconds. The app falls back to the tiles without them.

    uv run --frozen --project tools/assetgen python tools/art-review/render_large.py [round folder ...]
"""
import json
import shutil
import sys

from assetgen.lint.core import Context
from assetgen.review import core, render
from store import GEN, LARGE, Store

LONG_SIDE = 1000


def main(only):
    ctx = Context()
    st = core.settings(ctx.data_dir)["sheet"]
    files = {f.stem: f for f in ctx.shipped_files() if f.suffix == ".glb"}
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
        index = {}
        for stem in Store._stems(m):
            if stem not in files:
                print(f"{folder}: {stem} is not a shipped model, the app shows its tile")
                continue
            asset = ctx.make_asset(files[stem])
            if stem in reviewed and core._git_version(ctx.repo, asset.rel) != reviewed[stem]:
                print(f"{folder}: {stem} changed since the sheet was made, the app shows its tile")
                continue
            probe = render.render_model(asset, ctx, m["pxPerU"], st)
            scale = m["pxPerU"] * LONG_SIDE / max(probe.size)
            img = render.render_model(asset, ctx, scale, st)
            img.save(out / f"{stem}.png", optimize=True)
            index[stem] = {"w": img.width, "h": img.height, "pxPerU": scale}
        with open(out / "index.json", "w", encoding="utf-8", newline="") as f:
            json.dump(index, f, indent=1)
        print(f"{folder}: {len(index)} renders")


if __name__ == "__main__":
    main(set(sys.argv[1:]))
