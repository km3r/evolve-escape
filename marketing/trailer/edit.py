"""Assemble the trailer from the captured clips (build/clips/*.mp4) and the game's music, per edit.json.

    python marketing/trailer/edit.py                 # -> marketing/trailer/evolve-trailer.mp4 (720p) and build/evolve-trailer-1080p.mp4
    python marketing/trailer/edit.py --stills        # also save stills from the finished video (stills/)
    python marketing/trailer/edit.py --out x.mp4     # the 1080p cut somewhere else

Each segment becomes one 1920x1080 / 60 fps piece (trimmed, optionally cropped and scaled, with its captions and the
game's own sound effects), the pieces are joined with hard cuts, and the two music stems (the calm bed and the drive)
are laid under them on the same clock, so the cuts land on the music's bars. Needs ffmpeg on the PATH. Captions use the
game's own fonts (Barlow, game/client/assets/fonts). The title lives in edit.json only.
"""
import argparse
import json
import shutil
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BUILD = HERE / "build"
FONTS = ROOT / "game/client/assets/fonts"
# The four player colours (content/base/presentation/palette.json, ui-ux §20.7.5): one per caption kicker, in turn.
ACCENTS = ["0x5B8CFF", "0xFFB020", "0x6CF5B8", "0xB98AFF"]
INK = "0x0B0F14"


def ff(args, cwd=BUILD):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", *args], check=True, cwd=cwd)


def text_file(name, text):
    p = BUILD / "text" / f"{name}.txt"
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(text, encoding="utf-8")
    return f"text/{name}.txt"


def fade(a, b, d=0.25):
    """drawtext alpha: in at a, out at b, d-second ramps."""
    return f"alpha='if(lt(t,{a}),0,if(lt(t,{a + d}),(t-{a})/{d},if(lt(t,{b - d}),1,if(lt(t,{b}),({b}-t)/{d},0))))'"


def draw(textfile, font, size, color, x, y, alpha, box=False, extra=""):
    s = (f"drawtext=fontfile=fonts/{font}:textfile={textfile}:fontsize={size}:fontcolor={color}:x={x}:y={y}:{alpha}"
         f":shadowcolor={INK}@0.8:shadowx=0:shadowy=4")
    if box:
        s += f":box=1:boxcolor={INK}@0.62:boxborderw=16|30"
    return s + extra


def segment_filter(i, seg, cfg, accent):
    w, h = cfg["size"]
    d = seg["dur"]
    f = []
    if "crop" in seg:
        cx, cy, cw, ch = seg["crop"]
        f.append(f"crop={cw}:{ch}:{cx}:{cy}")
    f += [f"scale={w}:{h}:flags=lanczos", "setsar=1", f"fps={cfg['fps']}"]
    if seg.get("end_card"):
        return f + end_card(i, seg, cfg)
    if seg.get("style") == "center":
        f.append("eq=brightness=-0.06")
        for k in ("text", "text2"):
            if seg.get(k):
                a, b = seg[f"{k}_at"]
                f.append(draw(text_file(f"{i:02d}-{k}", seg[k]), "BarlowSemiCondensed-Bold.ttf", 96, "white",
                              "(w-text_w)/2", "(h-text_h)/2+250", fade(a, b, 0.3)))
    elif seg.get("style") == "menu":  # one line in the break panel's free bottom-right corner, clear of its text
        f.append(draw(text_file(f"{i:02d}-text", seg["text"]), "BarlowSemiCondensed-Bold.ttf", 60, accent,
                      "w-text_w-150", "h-98", fade(0.2, d + 1)))
    else:
        a, b = 0.2, min(d - 0.25, seg.get("caption_s", 2.8))  # low, and gone early: the action stays clear
        if seg.get("kicker"):
            f.append(draw(text_file(f"{i:02d}-kicker", seg["kicker"]), "BarlowSemiCondensed-SemiBold.ttf", 36, accent,
                          "(w-text_w)/2", "h-192", fade(a, b), box=True))
        if seg.get("text"):
            f.append(draw(text_file(f"{i:02d}-text", seg["text"]), "BarlowSemiCondensed-Bold.ttf", 66, "white",
                          "(w-text_w)/2", "h-130", fade(a + 0.08, b), box=True))
    if seg.get("fade_in"):
        f.append(f"fade=t=in:st=0:d={seg['fade_in']}")
    if seg.get("flash"):
        f.append("fade=t=in:st=0:d=0.3:color=white")
    return f


def end_card(i, seg, cfg):
    d = seg["dur"]
    f = ["gblur=sigma=7", "eq=brightness=-0.22:saturation=0.75", "fade=t=in:st=0:d=0.5:color=white"]
    f.append(draw(text_file(f"{i:02d}-title", cfg["title"]), "BarlowSemiCondensed-Bold.ttf", 230, "white",
                  "(w-text_w)/2", "(h-text_h)/2-90", fade(0.5, d + 1, 0.6)))
    f.append(f"drawbox=x=(iw-520)/2:y=ih/2+60:w=520:h=6:color={ACCENTS[2]}@1:t=fill:enable='gte(t,1.0)'")
    if cfg.get("title_note"):
        f.append(draw(text_file(f"{i:02d}-note", cfg["title_note"]), "BarlowSemiCondensed-SemiBold.ttf", 30, "white@0.7",
                      "(w-text_w)/2", "(h)/2-250", fade(1.0, d + 1, 0.5)))
    f.append(draw(text_file(f"{i:02d}-tagline", cfg["tagline"]), "BarlowSemiCondensed-SemiBold.ttf", 58, "white",
                  "(w-text_w)/2", "h/2+100", fade(1.4, d + 1, 0.5)))
    if cfg.get("end_line"):
        f.append(draw(text_file(f"{i:02d}-endline", cfg["end_line"]), "BarlowSemiCondensed-Regular.ttf", 40, "white@0.85",
                      "(w-text_w)/2", "h/2+190", fade(2.4, d + 1, 0.5)))
    f.append(f"fade=t=out:st={d - 1.6}:d=1.5")
    return f


def render_segment(i, seg, cfg, out):
    clip = BUILD / "clips" / f"{seg['clip']}.mp4"
    vf = ",".join(segment_filter(i, seg, cfg, ACCENTS[i % 4]))
    vol = cfg["music"]["game_sfx_volume"]
    has_audio = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a", "-show_entries", "stream=index", "-of", "csv=p=0",
                                str(clip)], capture_output=True, text=True).stdout.strip() != ""
    game = f"[0:a]aresample=48000,volume={vol}[g];[g][1:a]" if has_audio else "[1:a]anull[g];[g][1:a]"
    ff(["-ss", f"{seg['in']}", "-t", f"{seg['dur']}", "-i", str(clip),
        "-f", "lavfi", "-t", f"{seg['dur']}", "-i", "anullsrc=r=48000:cl=stereo",
        "-filter_complex", f"[0:v]{vf}[v];{game}amix=inputs=2:duration=longest:normalize=0[a]",
        "-map", "[v]", "-map", "[a]", "-t", f"{seg['dur']}",
        "-c:v", "libx264", "-preset", "medium", "-crf", "14", "-pix_fmt", "yuv420p", "-c:a", "pcm_s16le", str(out)])


def embed_copy(master, seconds, cfg):
    """The committed copy, 720p30: under the repo's 10 MB file limit (ADR-0005), which is also GitHub's upload limit for its README player."""
    out = HERE / "evolve-trailer.mp4"
    kbps = int(cfg.get("embed_mb", 9.5) * 8000 / seconds) - 115
    common = ["-i", str(master), "-vf", "fps=30,scale=1280:720:flags=lanczos", "-c:v", "libx264", "-preset", "slower",
              "-b:v", f"{kbps}k", "-maxrate", f"{kbps * 3}k", "-bufsize", f"{kbps * 6}k", "-pix_fmt", "yuv420p",
              "-profile:v", "high", "-passlogfile", "x264embed"]
    ff([*common, "-pass", "1", "-an", "-f", "mp4", "NUL"])
    ff([*common, "-pass", "2", "-c:a", "aac", "-b:a", "96k", "-movflags", "+faststart", str(out)])
    print(f"committed copy: {out} ({out.stat().st_size / 1e6:.1f} MB, video {kbps} kb/s)")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(BUILD / "evolve-trailer-1080p.mp4"))
    ap.add_argument("--stills", action="store_true")
    ap.add_argument("--embed-only", action="store_true", help="only remake the small committed copy from the last master")
    a = ap.parse_args()
    cfg = json.loads((HERE / "edit.json").read_text(encoding="utf-8"))
    if a.embed_only:
        return embed_copy(BUILD / "evolve-trailer-master.mp4", sum(x["dur"] for x in cfg["segments"]), cfg)
    (BUILD / "fonts").mkdir(parents=True, exist_ok=True)
    for ttf in FONTS.rglob("*.ttf"):
        shutil.copy(ttf, BUILD / "fonts" / ttf.name)
    seg_dir = BUILD / "segments"
    shutil.rmtree(seg_dir, ignore_errors=True)
    seg_dir.mkdir(parents=True)
    starts, t = [], 0.0
    for i, seg in enumerate(cfg["segments"]):
        starts.append(t)
        t += seg["dur"]
        print(f"{i:02d} {seg['clip']:9} {starts[-1]:6.2f}-{t:6.2f}  {seg.get('kicker', '')} {seg.get('text', '')}")
    total = t
    with ThreadPoolExecutor(3) as pool:
        list(pool.map(lambda x: render_segment(x[0], x[1], cfg, seg_dir / f"{x[0]:02d}.mkv"), enumerate(cfg["segments"])))
    (seg_dir / "list.txt").write_text("".join(f"file '{i:02d}.mkv'\n" for i in range(len(cfg["segments"]))), encoding="utf-8")

    m = cfg["music"]
    gaps = "+".join(f"between(t,{g0},{g1})" for g0, g1 in m.get("drive_gaps", [])) or "0"
    out0, outd = m["drive_out"]
    drive = (f"[2:a]aresample=48000,volume='if(lt(t,{m['drive_in']}),0,if({gaps},0,1))':eval=frame,"
             f"afade=t=out:st={out0}:d={outd}[dr]")
    fo0, fod = m["fade_out"]
    audio = (f"[1:a]aresample=48000[bed];{drive};[bed][dr]amix=inputs=2:normalize=0,volume=1.6[mu];"
             f"[0:a][mu]amix=inputs=2:normalize=0,afade=t=out:st={fo0}:d={fod},"
             f"loudnorm=I=-14:TP=-1.5:LRA=11,aresample=48000[a]")
    master = BUILD / "evolve-trailer-master.mp4"  # high quality, out of git
    ff(["-f", "concat", "-safe", "0", "-i", str(seg_dir / "list.txt"),
        "-stream_loop", "-1", "-i", str(ROOT / m["bed"]), "-stream_loop", "-1", "-i", str(ROOT / m["drive"]),
        "-filter_complex", audio, "-map", "0:v", "-map", "[a]", "-t", f"{total}",
        "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-pix_fmt", "yuv420p", "-profile:v", "high",
        "-movflags", "+faststart", "-c:a", "aac", "-b:a", "320k", str(master)])
    # The 1080p cut, out of git: two-pass x264 at the bitrate that fits max_mb (edit.json), audio copied from the master.
    kbps = int(cfg.get("max_mb", 45) * 8000 / total) - 330
    common = ["-i", str(master), "-c:v", "libx264", "-preset", "slow", "-b:v", f"{kbps}k", "-maxrate", f"{kbps * 2}k",
              "-bufsize", f"{kbps * 4}k", "-pix_fmt", "yuv420p", "-profile:v", "high", "-passlogfile", "x264pass"]
    ff([*common, "-pass", "1", "-an", "-f", "mp4", "NUL"])
    ff([*common, "-pass", "2", "-c:a", "copy", "-movflags", "+faststart", a.out])
    mb = Path(a.out).stat().st_size / 1e6
    print(f"master: {master}\n1080p: {a.out} ({total:.1f} s, {mb:.1f} MB, video {kbps} kb/s)")
    embed_copy(master, total, cfg)
    if a.stills:
        sd = HERE / "stills"
        sd.mkdir(exist_ok=True)
        for name, at in cfg.get("stills", {}).items():
            ff(["-ss", f"{at}", "-i", str(master), "-frames:v", "1", str(sd / f"{name}.png")])
            print(f"still: {sd / (name + '.png')}")


if __name__ == "__main__":
    main()
