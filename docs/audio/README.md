# Audio direction

Owner: audio-designer · Status: in progress

| File | What | Status |
|---|---|---|
| `direction.md` | Sound palette, event classes, mix tiers, voice limits, 1–4P rules, sources (Biome 1 slice) | Proposed |
| `music-candidates.md` | CC0 music shortlist for the Overgrown Labs loop, licences checked, nothing downloaded | Draft |

Data: `game/content/base/presentation/feedback.json` (cues, groups, synth recipes). Audition: `evolve-runner sfx --out <dir>`. Music: `game/content/base/presentation/music.json` says which track plays where (biome, wave / boss / break / results), fades and ducking; files in `game/client/audio/music/`. The Overgrown Labs stand-in is our own, written by `python tools/musicgen/overgrown_labs.py` (numpy + ffmpeg), which also checks level, loop point and the telegraph band (`--check-only`). Final source: Q-171.
