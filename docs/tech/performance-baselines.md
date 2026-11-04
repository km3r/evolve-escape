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

## Review notes
