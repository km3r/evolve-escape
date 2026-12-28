"""Capture the trailer's gameplay clips from the real game (Godot Movie Maker, bots in every slot).

    python marketing/trailer/capture.py                  # every shot -> build/clips/<shot>.mp4
    python marketing/trailer/capture.py hook warden      # only these shots
    python marketing/trailer/capture.py --preview hook   # quick stills instead (build/preview/<shot>_NN.png), to frame a shot
    python marketing/trailer/capture.py --jobs 1         # one at a time (default 3)
    python marketing/trailer/capture.py --list           # shot names

Each shot is one run of the client with `--demo --trailer` (bots play every slot for real, see
game/client/src/Main.Trailer.cs) and console lines that set up the scene. Movie Maker writes a PNG per frame plus a WAV
of the game's sound effects at a fixed 60 fps, whatever the machine's speed; the frames are encoded to a near-lossless
MP4 and deleted. Everything in build/ is out of git. Shot definitions: shots.py.
"""
import argparse
import json
import shutil
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager, nullcontext
from pathlib import Path

import shots

HERE = Path(__file__).resolve().parent
BUILD = HERE / "build"
GODOT = Path(r"~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe")
FPS = 60


def profile_path():
    """A scratch profile: windowed 1920x1080, game music off (the trailer lays its own), everything else default."""
    p = BUILD / "profile.json"
    BUILD.mkdir(parents=True, exist_ok=True)
    if not p.exists():
        p.write_text(json.dumps({"settings": {"video.fullscreen": "false", "video.windowSize": "1920x1080",
                                              "audio.music": "0"}}, indent=2), encoding="utf-8")
    return p


def game_args(shot):
    if shot.get("menu"):  # the main menu's live backdrop, the menu itself hidden (--trailer without --demo)
        return ["--trailer", "--profile", str(profile_path())] + shot.get("extra", [])
    a = ["--demo", "--trailer", "--demo-players", str(shot.get("players", 4)), "--no-hints",
         "--profile", str(profile_path())]
    if shot.get("run"):
        a += ["--run", shot["run"]]
    for key in ("wave", "arena", "boss", "phase", "camera-size", "camera-pitch", "difficulty"):
        if key in shot:
            a += [f"--{key}", str(shot[key])]
    for c in shot.get("characters", shots.BENCH["characters"][: shot.get("players", 4)]):
        a += ["--character", c]
    for w in shot.get("weapons", []):
        a += ["--weapon", w]
    for line in shot.get("console", []):
        a += ["--console", line]
    for at, line in shot.get("console_at", []):
        a += ["--console-at", f"{at}:{line}"]
    for keys in shot.get("ui_keys", []):
        a += ["--ui-keys", keys]
    if shot.get("no_hud"):
        a.append("--no-hud")
    a += shot.get("extra", [])
    return a


def run_godot(engine_args, user_args, log):
    cmd = [str(GODOT), "--disable-vsync", "--path", str(shots.GAME / "client"), "--resolution", "1920x1080",
           *engine_args, "--", *user_args]
    with open(log, "w", encoding="utf-8") as f:
        r = subprocess.run(cmd, stdout=f, stderr=subprocess.STDOUT, timeout=1800)
    return r.returncode


def preview(name, shot):
    out = BUILD / "preview"
    out.mkdir(parents=True, exist_ok=True)
    times = shot.get("preview", [shot["start"] + i * shot["seconds"] / 3 for i in range(4)])
    args = game_args(shot) + ["--mute", "--screenshot", str(out / f"{name}.png"),
                              "--screenshot-series", ",".join(f"{t:g}" for t in times), "--quit"]
    code = run_godot([], args, out / f"{name}.log")
    print(f"{name}: preview exit {code}, {len(times)} stills in {out}")


@contextmanager
def movie_window():
    """Movie Maker records at the project's window size, not --resolution: a temporary override.cfg (read by Godot from the
    project folder) asks for a 1920x1080 window while the captures run, and is removed straight after."""
    override = shots.GAME / "client" / "override.cfg"
    if override.exists():
        sys.exit(f"{override} exists already; not touching it")
    override.write_text("[display]\n\nwindow/size/window_width_override=1920\nwindow/size/window_height_override=1080\n",
                        encoding="utf-8")
    try:
        yield
    finally:
        override.unlink()


def capture(name, shot):
    frames = BUILD / "frames" / name
    clips = BUILD / "clips"
    shutil.rmtree(frames, ignore_errors=True)
    frames.mkdir(parents=True)
    clips.mkdir(parents=True, exist_ok=True)
    end = shot["start"] + shot["seconds"]
    args = game_args(shot) + ["--quit-at", f"{end:g}"]
    code = run_godot(["--write-movie", str(frames / "f.png"), "--fixed-fps", str(FPS)], args, clips / f"{name}.log")
    pngs = sorted(frames.glob("f*.png"))
    if not pngs:
        raise RuntimeError(f"{name}: no frames (godot exit {code}); see {clips / (name + '.log')}")
    # The movie starts at the first frame of the launch; the game clock (--console-at, --quit-at) starts once the run
    # is up. Keep the last `seconds` of frames: they end where --quit-at stopped the run.
    keep = int(shot["seconds"] * FPS)
    first = max(0, len(pngs) - keep)
    wav = frames / "f.wav"
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS), "-start_number", str(first),
           "-i", str(frames / "f%08d.png")]
    if wav.exists():
        cmd += ["-ss", f"{first / FPS:.4f}", "-i", str(wav), "-map", "0:v", "-map", "1:a", "-c:a", "aac", "-b:a", "256k"]
    cmd += ["-c:v", "libx264", "-preset", "medium", "-crf", "12", "-pix_fmt", "yuv420p", "-shortest",
            str(clips / f"{name}.mp4")]
    subprocess.run(cmd, check=True)
    shutil.rmtree(frames, ignore_errors=True)
    print(f"{name}: {len(pngs)} frames, kept {len(pngs) - first} -> {clips / (name + '.mp4')}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("names", nargs="*")
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--jobs", type=int, default=3, help="shots at once (the clock is fixed, so a slow machine changes nothing)")
    a = ap.parse_args()
    if a.list:
        for n, s in shots.SHOTS.items():
            print(f"{n:12} {s['seconds']:>4}s  {s.get('note', '')}")
        return
    names = a.names or list(shots.SHOTS)
    for n in names:
        if n not in shots.SHOTS:
            sys.exit(f"unknown shot {n} (one of {', '.join(shots.SHOTS)})")
    subprocess.run(["dotnet", "build", str(shots.GAME / "client/Evolve.Client.csproj"), "-nologo", "-v", "q"], check=True)
    profile_path()  # written once, before the shots share it
    with movie_window() if not a.preview else nullcontext(), ThreadPoolExecutor(a.jobs) as pool:
        list(pool.map(lambda n: (preview if a.preview else capture)(n, shots.SHOTS[n]), names))


if __name__ == "__main__":
    main()
