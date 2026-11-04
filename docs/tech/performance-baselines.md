# Performance baselines

Status: Draft · Owner: tech-architect · Last updated: 2026-11-04

Bench results per milestone, from `pwsh game/tools/bench.ps1` (M0 Issue 13). The scene is the crowd scene: 4 bot players, about 300 crawlers and 2,000 projectiles with element cores and owner trails, burn tints, shadows on, and vsync off. Each run has a 5 s warm-up and 20 s of recording. Raw rows and per-frame CSVs go to `game/build/bench/` (not in git).

The integrated-GPU row is the pessimistic Steam Deck proxy (style guide §16 bar: ≥ 60 fps, 1% low ≥ 50, GPU ≤ 12 ms).

## M0 greybox (2026-11-03, commit after 12e03e1)

| Label | Adapter | Resolution | Enemies / proj | Avg FPS | 1% low | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | GPU avg / p99 ms | Sim ms/tick |
|---|---|---|---|---|---|---|---|---|---|
| m0-dgpu-1080p | Desktop GPU | 1920x1080 | 286 / 1925 | 1311 | 720 | 0.70 / 1.39 | 0.18 / 0.94 | 0.33 / 0.33 | 0.80 |
| **m0-igpu-800p** (baseline) | Integrated GPU | 1280x800 | 286 / 1925 | 165 | 160 | 6.06 / 6.25 | 0.51 / 1.50 | 5.31 / 5.54 | 0.89 |

- **GPU:** the integrated GPU has about 2.8× headroom over 60 fps with greybox art. M6 art and VFX have to fit inside that.
- **Sim:** 0.8–0.9 ms per tick here comes almost entirely from brute-force projectile-vs-enemy collision (about 600k checks per tick). The M1 combat world needs a spatial grid (the spike's sim had one). Without one, the cost grows with enemies × projectiles.
- **Bot waves (`evolve-runner run`):** about 0.01 ms per tick for the placeholder Survive wave with 4 players.

## M1 combat feel (2026-11-04, before the M1 playtest)
Same scene and settings (now with elites, statuses, hit feedback and sound cues active). Columns as in M0.

| Label | Adapter | Resolution | Enemies / proj | Avg FPS | 1% low | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | GPU avg / p99 ms | Sim ms/tick |
|---|---|---|---|---|---|---|---|---|---|
| m1-dgpu-1080p | Desktop GPU | 1920x1080 | 272 / 1902 | 658 | 360 | 1.39 / 2.78 | 0.35 / 0.99 | 0.33 / 0.33 | 0.44 |
| **m1-igpu-800p** | Integrated GPU | 1280x800 | 272 / 1902 | 162 | 150 | 6.15 / 6.67 | 0.57 / 1.36 | 5.43 / 5.70 | 0.47 |

- **vs M0 baseline (iGPU):** avg −2% (165 → 162), 1% low −6% (160 → 150), GPU +0.1 ms. Still ~2.7× headroom over the Deck-proxy bar.
- **dGPU:** average halved (1311 → 658 fps) from main-thread work (0.18 → 0.35 ms: feedback nodes, pools, cues). Harmless at these frame times, but worth a profile before M6 art (tech-architect).
- **Sim:** 0.8–0.9 → 0.44–0.47 ms per tick: the M1 spatial grid landed, despite far more systems per tick.

## M1 first models (2026-11-04, Issue 24)
`bench.ps1 -Art`: the same crowd with all four slots as the Bulwark (4,625 tris each) and 6 Brutes kept alive (1,500 tris each, the 4P per-type cap; each its own node with a material overlay). Same session, base run first.

| Label | Adapter | Resolution | Enemies / proj | Avg FPS | 1% low | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | GPU avg / p99 ms | Sim ms/tick |
|---|---|---|---|---|---|---|---|---|---|
| m1art-igpu-base | Integrated GPU | 1280x800 | 272 / 1902 | 162 | 160 | 6.16 / 6.25 | 0.56 / 1.21 | 5.42 / 5.55 | 0.465 |
| **m1art-igpu-art** | Integrated GPU | 1280x800 | 272 / 1900 | 157 | 150 | 6.35 / 6.67 | 0.58 / 1.22 | 5.62 / 5.79 | 0.464 |

- **Cost of the models:** avg −3% (162 → 157), 1% low −6%, GPU +0.2 ms. About 25k extra triangles and ~10 draw calls, far inside the §5 frame totals (≤ 1M visible triangles, ≤ 300 draw calls). The models still carry their generated textures (Q-073); palette-swatch cleanup should only make them cheaper.
- The Railgun (600 tris) isn't in the art scene (the Bulwark starts with the Bone Saw); it's one node per holder, so it's negligible.

## Minimalist toon look (2026-11-04, style-guide revision)
Toon shading on models, inverted-hull outlines on models, greybox players and the crowd (a `next_pass` on the crowd MultiMesh material sharing the walk cycle), smooth regenerated models. Same session, same scene.

| Label | Adapter | Resolution | Enemies / proj | Avg FPS | 1% low | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | GPU avg / p99 ms | Sim ms/tick |
|---|---|---|---|---|---|---|---|---|---|
| toon-igpu-base | Integrated GPU | 1280x800 | 272 / 1903 | 157 | 150 | 6.37 / 6.67 | 0.58 / 1.31 | 5.65 / 5.88 | 0.460 |
| **toon-igpu-art** | Integrated GPU | 1280x800 | 272 / 1900 | 152 | 135 | 6.55 / 7.41 | 0.61 / 1.36 | 5.82 / 6.16 | 0.477 |

- **Crowd outlines:** −3% avg (162 → 157), GPU +0.23 ms for ~270 crawlers: they stay (style guide §2's fallback, swarm enemies without outlines, isn't needed).
- **Everything together** (toon + outlines + models): 162 → 152 avg, 1% low 160 → 135; still ~2.5× the Deck-proxy bar.

## Review notes
