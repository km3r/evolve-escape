# Trailer

Status: Draft
Owner: main session (marketing)
Last updated: 2026-12-28

A 76-second gameplay trailer: `evolve-trailer.mp4` (720p, 9.4 MB). `edit.py` also makes a 1080p60 cut in `build/`, which is not in git. Every shot is real footage from the game in `game/client`: bots play every slot, and console lines set up each scene. Stills from the finished cut are in `stills/`.

> "Evolve" is a working title, and nothing here is cleared for publishing. The title appears only on the end card. To change it, edit `title` in `edit.json` and run `edit.py` again; there's no need to capture again.

## Cut (96 BPM, one bar = 2.5 s)

| Time | Shot | Caption |
|---|---|---|
| 0:00 | Main-menu live fight, close-up | THEY GREW YOU IN A LAB. / TIME TO LEAVE. |
| 0:05 | 4P Survive wave, late-game builds (the drive stem comes in) | UP TO 4 PLAYERS ON ONE SCREEN |
| 0:12.5 | 1P close-up | SURVIVE THE WAVE |
| 0:16.25 | 1P shop: browse and buy | SPEND WHAT YOU EARN |
| 0:21.25 | 1P picks: an implant, then a serum | MUTATE YOURSELF |
| 0:25 | 1P implant picks, the Volt strain's 2-set turning on | STACK SET BONUSES |
| 0:28.75 | 1P build tab: Railgun + Tesla Coil fuse into the Evolved Coilgun | FUSE YOUR WEAPONS |
| 0:33.75 | Freight Dock escape: gas and bulkheads | HAZARDS · THE LAB FIGHTS BACK |
| 0:37.5 | Biome 2 Hold: hatching nodes, sinking floor | 3 BIOMES · EVERY ARENA PLAYS DIFFERENTLY |
| 0:41.25 | Warden mini-boss, phases 1→2 (the drive drops out for a beat before) | MINI-BOSS · THE WARDEN |
| 0:48.75 | Lockdown AI, phases 2→3 | BIOME BOSS · LOCKDOWN AI |
| 0:56.25 | 4P: two players go down, teammates revive them on the marker | CO-OP · STAND ON THE MARKER TO REVIVE |
| 1:03.75 | 4P Hold wave, the shared camera opened wide | SPLIT UP. HOLD THE ZONES. |
| 1:06.25 | End card over the blurred menu fight | title · 1–4 PLAYERS · LOCAL CO-OP · NO ONE ESCAPES ALONE. |

Combat captions sit low and fade after 2.8 s (`caption_s` per segment), and menu captions use the free bottom-right corner of the panel, so neither covers what the shot is showing.

Music: the game's own Overgrown Labs stems (`game/client/audio/music`, made by `tools/musicgen/overgrown_labs.py`). The calm bed runs throughout, and the drive stem plays from the hook to the end card. The game's sound effects from each shot sit under the music at 30 %.

## Rebuild

Needs Python 3, ffmpeg on the PATH, Godot 4.7.2 .NET (`EVOLVE_GODOT` set to its console exe, or `godot` on the PATH), and an imported client (`<godot> --headless --path game/client --import`, after `git lfs pull` in a fresh checkout).

```powershell
python marketing/trailer/capture.py            # every shot -> marketing/trailer/build/clips/<shot>.mp4 (~8 min, three at a time)
python marketing/trailer/edit.py --stills      # the cut -> evolve-trailer.mp4 (720p), build/evolve-trailer-1080p.mp4 and stills/ (~1.5 min)
```

- `python marketing/trailer/capture.py --list` lists the shots. `capture.py hook warden` captures only those two.
- `python marketing/trailer/capture.py --preview hook` takes four quick stills of a shot (`build/preview/`), for framing.
- Captures open a 1920×1080 window on the desktop (one per job, three at a time by default; `--jobs 1` for one) and take over the GPU for a while.

## The player in the repo README

GitHub shows a video player only for files uploaded through its website, not for files in the repo. `evolve-trailer.mp4` fits the 10 MB upload limit for free accounts (`embed_mb` in `edit.json`). After a new cut:

1. On GitHub, open a new issue in this repo and drag `evolve-trailer.mp4` into the text box. Wait for the `https://github.com/user-attachments/assets/…` link; don't submit the issue.
2. Paste that link on a line of its own at the top of the root `README.md`, in place of the old one.

The upload has the repo's visibility: while the repo is private, only people with access can play it.

## How it works

| File | What |
|---|---|
| `shots.py` | The shots: run, characters, loadouts, console lines (`give`, `run goto`, `spawn`, `tune enemyHp`, `boss phase`, `out`), timed lines, scripted break presses, and which seconds to keep. Late-game builds come from `presentation/defaults.json` → `bench`. |
| `capture.py` | Runs the client once per shot with Godot's Movie Maker (`--write-movie`, fixed 60 fps, PNG frames plus a WAV), then encodes the frames to a near-lossless MP4 and deletes them. While a capture runs, it writes a temporary `game/client/override.cfg` (a 1920×1080 window; Movie Maker ignores `--resolution`) and removes it afterwards. |
| `edit.json` | The edit list: clip, in-point, duration, optional crop, captions, flashes, the music envelope, the end card, the title and the still times. |
| `edit.py` | Renders each segment with its captions (Barlow, the game's own fonts; kicker colours are the four player colours), joins them with hard cuts, then mixes in the music, fades it and normalises loudness to −14 LUFS. |

Client hooks (both off unless the flag is given; see `game/client/src/Main.Trailer.cs`):

- `--demo --trailer`: bots play every demo slot for real (moving, dodging, hand-aiming), the "DEMO" line goes away, and the wave HUD keeps only what sits in the arena (health bars, zones, revive markers). The corner panels, objective line and boss bars pinned to the screen are left out, because they covered the action (the Warden fights right under its bar). Without `--demo`, it shows the main menu's live backdrop without the menu.
- `--quit-at <s>`: ends the run at that game time, so Movie Maker closes its file.

Raw frames, clips, segments, the high-quality master (`build/evolve-trailer-master.mp4`, CRF 18, about 67 MB) and the 1080p60 cut (`build/evolve-trailer-1080p.mp4`, a two-pass encode that fits `max_mb`, 45 MB) live in `build/`, which is not in git. The committed `evolve-trailer.mp4` stays under the 10 MB file limit in ADR-0005, which `check.ps1` enforces, and is stored in Git LFS (`.gitattributes` here).
