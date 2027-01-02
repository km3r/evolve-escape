"""Pictures of every weapon, character and implant for the review page, drawn by the game engine with the art review's
render_game.gd into .pictures/ (gitignored). Without them the page shows glyphs. The client must have been imported once.

    python tools/content-review/render_pictures.py          about a minute; EVOLVE_GODOT names the engine
"""
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path

from content import REPO
from pieces import PICTURES, Pieces

CLIENT = REPO / "game" / "client"
SIZE, LIGHT = 400, [-0.5, 1.0, 0.6]


def main():
    PICTURES.mkdir(exist_ok=True)
    shots = [{"model": m, "out": (PICTURES / f"{name}.png").as_posix()} for name, m in sorted(Pieces().models().items())]
    with tempfile.TemporaryDirectory() as tmp:
        jobs = Path(tmp) / "jobs.json"
        jobs.write_text(json.dumps({"size": SIZE, "light": LIGHT, "shots": shots}), encoding="utf-8")
        run = subprocess.run([os.environ.get("EVOLVE_GODOT", "godot"), "--path", str(CLIENT), "--script", str(REPO / "tools" / "art-review" / "render_game.gd"), "--", str(jobs)],
                             capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=300)
    done = {line.split(" ", 2)[2] for line in run.stdout.splitlines() if line.startswith("SHOT ")}
    missing = [s["model"] for s in shots if s["out"] not in done]
    print(f"{len(done)} of {len(shots)} pictures in {PICTURES}")
    for m in missing:
        print("not drawn, the page shows its glyph:", m)
    if missing:
        print(run.stderr[-1500:])
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
