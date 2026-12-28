# Trailer

Status: Draft
Owner: main session (marketing)
Last updated: 2026-12-27

An 80-second gameplay trailer, 1920×1080 at 60 fps: `evolve-trailer.mp4`. Every shot is real footage from the game in `game/client`: bots play every slot, and console lines set up each scene. Stills from the finished cut are in `stills/`.

> "Evolve" is a working title, and nothing here is cleared for publishing. The title appears only on the end card. To change it, edit `title` in `edit.json` and run `edit.py` again; there's no need to capture again.

## Cut (96 BPM, one bar = 2.5 s, 32 bars)

| Time | Shot | Caption |
|---|---|---|
| 0:00 | Main-menu live fight, close-up | THEY GREW YOU IN A LAB. / TIME TO LEAVE. |
| 0:05 | 4P Survive wave, late-game builds (the drive stem comes in) | UP TO 4 PLAYERS ON ONE SCREEN |
| 0:12.5 | 1P, four auto weapons | AUTO WEAPONS · SOME FIRE ON THEIR OWN |
| 0:17.5 | 1P, four aimed weapons (the bots hand-aim) | AIMED WEAPONS · OTHERS YOU AIM WITH THE RIGHT STICK |
| 0:22.5 | 4P break, shop tab | BETWEEN WAVES · SHOP |
| 0:26.25 | 4P break, implant picks | SERUMS AND IMPLANTS · MUTATE |
| 0:30 | 1P implant picks, the Volt strain's 2-set turning on | STRAINS · STACK SET BONUSES |
| 0:32.5 | P1 fuses Railgun + Tesla Coil into the Evolved Coilgun (zoomed) | FUSION · EVOLVE YOUR WEAPONS |
| 0:37.5 | Freight Dock escape: gas and bulkheads | HAZARDS · THE LAB FIGHTS BACK |
| 0:41.25 | Biome 2 Hold: hatching nodes, sinking floor | 3 BIOMES · EVERY ARENA PLAYS DIFFERENTLY |
| 0:45 | Warden mini-boss, phases 1→2 (the drive drops out for a beat before) | MINI-BOSS · THE WARDEN |
| 0:52.5 | Lockdown AI, phases 2→3 | BIOME BOSS · LOCKDOWN AI |
| 1:00 | 4P: two players go down, teammates revive them on the marker | CO-OP · STAND ON THE MARKER TO REVIVE |
| 1:07.5 | 4P Hold wave, the shared camera opened wide | SPLIT UP. HOLD THE ZONES. |
| 1:10 | End card over the blurred menu fight | title · 1–4 PLAYERS · LOCAL CO-OP |

Music: the game's own Overgrown Labs stems (`game/client/audio/music`, made by `tools/musicgen/overgrown_labs.py`). The calm bed runs throughout, and the drive stem plays from the hook to the end card. The loop is 80 s, which sets the trailer's length. The game's sound effects from each shot sit under the music at 30 %.

## Rebuild

Needs Python 3, ffmpeg on the PATH, Godot 4.7.2 .NET at the path in `capture.py`, and an imported client (`<godot> --headless --path game/client --import`, after `git lfs pull` in a fresh checkout).

```powershell
python marketing/trailer/capture.py            # every shot -> marketing/trailer/build/clips/<shot>.mp4 (~25 min)
python marketing/trailer/edit.py --stills      # the cut -> marketing/trailer/evolve-trailer.mp4 and stills/ (~3 min)
```

- `python marketing/trailer/capture.py --list` lists the shots. `capture.py hook warden` captures only those two.
- `python marketing/trailer/capture.py --preview hook` takes four quick stills of a shot (`build/preview/`), for framing.
- Captures open a 1920×1080 window on the desktop and take over the GPU for a while. Movie Maker runs at about 25 % of real time.

## How it works

| File | What |
|---|---|
| `shots.py` | The shots: run, characters, loadouts, console lines (`give`, `run goto`, `spawn`, `tune enemyHp`, `boss phase`, `out`), timed lines, scripted break presses, and which seconds to keep. Late-game builds come from `presentation/defaults.json` → `bench`. |
| `capture.py` | Runs the client once per shot with Godot's Movie Maker (`--write-movie`, fixed 60 fps, PNG frames plus a WAV), then encodes the frames to a near-lossless MP4 and deletes them. While a capture runs, it writes a temporary `game/client/override.cfg` (a 1920×1080 window; Movie Maker ignores `--resolution`) and removes it afterwards. |
| `edit.json` | The edit list: clip, in-point, duration, optional crop (a zoom into one player's break panel), captions, flashes, the music envelope, the end card, the title and the still times. |
| `edit.py` | Renders each segment with its captions (Barlow, the game's own fonts; kicker colours are the four player colours), joins them with hard cuts, then mixes in the music, fades it and normalises loudness to −14 LUFS. |

Client hooks (both off unless the flag is given; see `game/client/src/Main.Trailer.cs`):

- `--demo --trailer`: bots play every demo slot for real (moving, dodging, hand-aiming), the "DEMO" line goes away, and the HUD drops the "GOD" debug tag, so god mode can hold a shot. Without `--demo`, it shows the main menu's live backdrop without the menu.
- `--quit-at <s>`: ends the run at that game time, so Movie Maker closes its file.

Raw frames, clips, segments and the high-quality master (`build/evolve-trailer-master.mp4`, CRF 18, about 67 MB) live in `build/`, which is not in git. The committed `evolve-trailer.mp4` is a two-pass encode that fits `max_mb` (45 MB) and is stored in Git LFS (`.gitattributes` here).
