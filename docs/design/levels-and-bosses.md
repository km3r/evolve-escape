# Levels and bosses

Status: Draft · Owner: level-boss-designer · Last updated: 2026-11-02

## Goal
"A tad more complexity" than Brotato's single flat arena, while keeping the quick, readable wave-arena feel. Arenas and bosses should create decisions, not just look different.

## Run structure (Q-009: decided 2026-11-03, ~30 min, 3 biomes + bosses; wave counts still to tune)
```
Biome 1 (waves 1–5) → Elite wave → BOSS 1 → Biome 2 … → BOSS 2 → Biome 3 … → BOSS 3 / Final
```
- Each biome has 2–3 hand-made arenas, a distinct enemy roster, and one hazard theme.
- Optional: choose between two next biomes (a light branching path, cost M).

## Arena feature menu (pick 1–2 per arena; don't stack them all)
| Feature | Creates the decision | Aimed-weapon angle | Risk |
|---|---|---|---|
| Destructible cover | Hide vs. push out | Cover blocks aimed shots; autos arc over? | Pathing |
| Cyclic hazards (vents, lasers) | Timing and positioning | — | Readability under VFX |
| Lure-able hazards | Kite enemies into them | Shoot to trigger (explosive barrels) | Balance with `area` builds |
| Spawn rifts players can close | Splitting up vs. grouping | Aimed shots close rifts from range | Co-op scaling |
| Shifting zones between waves | Re-plan each wave | — | Test-matrix size |
| Narrow lanes / chokepoints | Hold a line vs. get surrounded | Piercing aimed weapons shine | Safe corners |
| Darkness / fog modifier | Stay near light sources | Muzzle flash reveals | Readability |

## Boss principles (summary; see agent prompt)
- Phases with teach → test → twist; clear transition cues and a breather.
- Every attack has a wind-up in frames, a danger shape, counterplay, and an audio cue.
- At least one co-op mechanic per boss, each with a solo fallback.
- Weak points that reward aimed weapons; adds or zones that give auto builds a job.
- Build *checks*, not build *walls*.

## Boss concept seeds (not designed; for reaction only)
1. **The Hive Mother.** Spawns add waves and has armored weak points on her sacs that open briefly. Aimed players pop the sacs while auto players clear the adds. Phase 3: she burrows and the arena floor becomes the threat.
2. **Twin Wardens.** Two bosses linked by a beam that damages anyone crossing it. Kill them close together or the survivor enrages. In co-op the players split up; solo, the beam rotates and you juggle both.
3. **The Architect.** Rearranges the arena walls each phase, turning it into lanes, a maze, then an open floor. Tests how well a build handles each shape of space.

## Open / TBD
- Waves per biome (≈5–6) and wave length, with difficulty-designer.
- Low-poly 3D means arenas can have real height (ramps, ledges), but gameplay stays on one plane. Is height only visual, or does it matter (e.g. blocking aimed shots)?
- Arena size relative to the camera's zoom range (needs a tech + combat prototype).
- Does an arena layout change mid-wave, or only between waves?

## Review notes
