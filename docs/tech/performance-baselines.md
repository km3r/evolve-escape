# Performance baselines

Status: Draft · Owner: tech-architect · Last updated: 2026-11-20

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

## M6 step 7: the real game on the integrated GPU (2026-11-20)

The first numbers since the B5 VFX bench (2026-11-16), taken with everything that landed after it: the bosses' final looks, stage dirt, the custom weapon shots, rigged enemy creatures, M5 co-op. **integrated GPU, 1280x800, shadows on, vsync off, 5 s warm-up + 20 s recorded, 3 runs per scene; the row shown is the median run by average fps** (1% low also shows the range over the 3 runs). The bench process now runs at High priority (without it other apps' stalls cost the 1% low 15-20 fps; the machine always has launchers and a music player running).

New real-game scenes (`bench.ps1 -Run <scene>`, `Main.BenchRun.cs`): a real Biome 1 run with four bots, god mode so the scene holds, and a late-game build on every slot (4 weapons, 4 implants, 8 serums, items; the builds the break screens below show). `w3-survive` and `w5-hold` top crawlers up to the 4P enemy cap (240). The boss scenes use the characters' own starting weapons so the boss survives the whole recording. `escape` is the Freight Dock (gas steps, 3 bulkheads). The break scenes are the break after slot 6 with 11 picks waiting per player, on the PICKS, SHOP and LOADOUT tabs of all four panels.

Bar (style guide section 16): avg >= 60 fps, 1% low >= 50, GPU <= 12 ms.

| Label | Enemies / proj | Avg FPS | 1% low (3 runs) | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | GPU avg / p99 ms | Sim ms/tick | Alloc KiB/frame | Bar |
|---|---|---|---|---|---|---|---|---|---|
| crowd (the old MultiMesh crowd) | 272 / 1902 | 136 | 120 (105-131) | 7.14 / 8.33 | 4.52 / 5.60 | 6.36 / 6.58 | 0.532 | 44 | pass |
| vfx-base (section 16 scene) | 271 / 1902 | 122 | 110 (90-110) | 7.93 / 9.09 | 5.01 / 6.78 | 7.01 / 7.27 | 0.566 | 68 | pass |
| vfx-powercut | 271 / 1902 | 122 | 92 (92-113) | 7.97 / 10.82 | 5.05 / 6.52 | 7.07 / 7.42 | 0.608 | 68 | pass |
| vfx-boss | 271 / 1900 | 122 | 100 (69-120) | 7.97 / 10.00 | 5.03 / 6.36 | 7.06 / 7.33 | 0.538 | 68 | pass |
| **w3-survive** (4P, late build, 240 enemies) | 239 / 5 | 100 | **60** (60-80) | 10.00 / 16.56 | 5.50 / 8.07 | 7.51 / 7.86 | 0.457 | 28 | pass (thinnest margin) |
| **w5-hold** (4P, late Biome 1, 240 enemies) | 239 / 4 | 115 | 85 (79-104) | 8.33 / 11.75 | 5.09 / 7.14 | 6.18 / 6.50 | 0.524 | 27 | pass |
| warden (mini-boss, 4P) | 17 / 0 | 174 | 165 (120-165) | 5.69 / 6.06 | 0.91 / 1.42 | 4.94 / 5.47 | 0.086 | 13 | pass |
| escape (Freight Dock, gas + bulkheads, 4P) | 8 / 11 | 178 | 163 (150-163) | 5.56 / 6.15 | 1.11 / 1.89 | 4.78 / 5.38 | 0.225 | 19 | pass |
| lockdown-ai (boss, 4P) | 6 / 3 | 188 | 157 (120-157) | 5.17 / 6.39 | 0.71 / 1.57 | 4.55 / 5.57 | 0.168 | 12 | pass |
| break, PICKS tab (4P, 11 picks each) | 0 / 0 | 169 | 165 (165-165) | 5.88 / 6.06 | 0.69 / 0.88 | 4.21 / 4.32 | 0.004 | 171 | pass |
| break, SHOP tab | 0 / 0 | 143 | 140 (135-144) | 6.94 / 7.14 | 0.75 / 0.93 | 4.28 / 4.75 | 0.003 | 253 | pass |
| break, LOADOUT tab | 0 / 0 | 183 | 165 (165-180) | 5.43 / 6.06 | 0.80 / 1.02 | 4.15 / 4.26 | 0.004 | 361 | pass |

- **Every scene meets the fps, 1% low and GPU bars on the iGPU**, with 1.7x headroom on the slowest (w3-survive: 100 fps, GPU 7.5 ms of 12). The sim is not a factor: 0.46-0.57 ms per tick at the cap, 0.09-0.23 ms in the boss fights.
- **vs B5 (2026-11-16):** vfx-base 133 -> 122 fps (GPU 6.64 -> 7.01 ms), the plain crowd 148 -> 136 (GPU 5.98 -> 6.36). That is about +0.4 ms of GPU from stage dirt, the custom shots and the boss looks.
- **The real late wave costs more than the MultiMesh crowd** (100-115 vs 136 fps), because every crawler is now its own rigged creature node (the crowd scene still draws them as one MultiMesh). For the enemy alive cap (style guide section 16, for difficulty-designer): 240 creatures at 4P still run at 100+ fps, so the cap is not fps-bound there either.
- **Frame spikes (found and fixed):** the first late-wave runs had 1% lows of 60 and stalls of 90 ms. One cause was the .NET GC: the world view allocated 177 KiB per frame. `LockBrackets` built a list and a closure per enemy per aimed weapon every frame (about 100 KiB with 240 enemies), and the player rig rebuilt clip-name strings, bone lookups, the body-slot list and implant kit ids every frame. After the fix: 28 KiB per frame in w3-survive and one GC pause per run instead of seven. Presentation only; the golden hash is unchanged. The slow frames that remain come in 0.5 s clusters after a single stall that no timer in the process sees (CPU about 3 ms and GPU 7.5 ms inside those frames, so it is outside our code: the OS or the driver). The 1% low of 60-80 in w3-survive is the thinnest margin in the table; watch it at the next bench.
- **Break screens** allocate 170-360 KiB per frame (UI redraw strings; `ui` alone is 84 KiB on the loadout tab). Harmless today (13 ms of GC pause per 20 s) and a cheap clean-up for whoever next touches `BreakScreen`.

### Draw calls, triangles and overdraw (12 s runs, same scenes)

`bench.ps1 -Overdraw -Census` (new). Budgets: pipeline.md section 5 (**<= 300 draw calls, <= 1M visible triangles**) and style guide section 16 (**no region over 8 layers in more than 10% of frames**). Draw calls include the shadow pass and the 2D canvas; "main" is the 3D scene pass.

| Scene | Draw calls (main / shadow / canvas) | Triangles avg / max | Pixels over 8 layers (mean / max) | Deepest pixel |
|---|---|---|---|---|
| crowd | 1214 (495 / 658 / 61) | 551k / 609k | 0.1% / 0.1% | 16 |
| vfx-base | 1314 (580 / 673 / 61) | 569k / 618k | 0.3% / 0.3% | 20 |
| vfx-boss | 1389 (611 / 717 / 61) | 583k / 628k | 0.5% / 0.9% | 25+ |
| w3-survive | 2964 (**1870** / 1020 / 74) | 705k / 730k | **5.4% / 6.2%** | 25+ |
| w5-hold | 2744 (**1620** / 1015 / 109) | 648k / 666k | **5.0% / 5.6%** | 25+ |
| warden | 352 (192 / 78 / 81) | 148k / 174k | 0.8% / 0.9% | 25+ |
| escape | 712 (397 / 166 / 150) | 174k / 211k | 0.7% / 0.8% | 25+ |
| lockdown-ai | 292 (134 / 57 / 101) | 106k / 134k | 0.8% / 0.9% | 21 |
| break (picks / shop / loadout) | 903 / 989 / 933 (195 / 87 / 620-707) | 163-169k | 0.4% | 25+ |

- **Triangles pass** everywhere (max 730k of 1M).
- **Draw calls miss the 300 budget on the late waves** (main pass 1.6-1.9k) and on the crowd scenes (500-600). The late waves are the creature nodes: 239 rigged crawlers, each a skinned body plus its outline pass and parts, about 8 calls each (`-Census` shows 239 `body_mesh` nodes). The fps and GPU bars hold with margin, so this is a budget to re-set, not a bug. **Decided 2026-11-20 (user: follow the recommendation): option (a), re-baselined** (also written into pipeline.md section 5). Options were: either (a) re-baseline the budget to what the game now is (main pass <= 2,000 draw calls and <= 750k triangles at the 4P enemy cap, measured with `-Census`), or (b) a crowd LOD: past about 100 on-screen creatures the far ones draw as the existing MultiMesh crowd instance. Recommended: (a), unless a run on a real Steam Deck (not measured yet) says otherwise.
- **Overdraw:** the bar's wording ("no region over 8 layers in more than 10% of frames") needs a definition. Measured here as the share of screen pixels over 8 layers (Godot's overdraw view, 6 samples a run, 2D off; calibrated on a Hold frame: one layer reads as 0.0395 linear, so red values 56, 80, 97, 111, 123 for 1 to 5 layers). The crowd scenes sit at 0.1-0.5%; the 240-creature late waves at 5-6% of the screen, in the middle of the crowd where outlines, bodies, shots and dirt decals stack, and every sample had some pixel at 25+ layers. By "no more than 10% of the screen over 8 layers" it passes; by "no deep pixels at all" the two late waves fail. Open: pick the reading (tech-architect, art-director).
- **Player-VFX coverage (<= 20% at p95): still not measured, open.** It needs the player-owned effects (auras, beams, sprays, muzzle flashes, shots, trails, reaction fx; about 13 `AddChild` sites across `WorldView.*.cs`) on their own render layer and a second capture of only that layer. That is not a small change and each effect's owner should tag theirs. Until then the fps and GPU bars carry it (they pass with 1.7x headroom).

### How to run
`pwsh game/tools/bench.ps1 -GpuIndex 1 -Resolution 1280x800 -Run <w3-survive|w5-hold|warden|escape|lockdown-ai|break|break-shop|break-loadout> -Label <x>`; add `-Overdraw` and `-Census` for the second table (don't time an overdraw run: the capture readback is a hitch). Each run also prints `BENCH GC` (collections, pause, KiB per frame by sim / view / ui) and `BENCH RENDER` (draw calls by pass, triangles). Run one bench at a time (two at once ruined an early batch).

## Cold start: first launch on a machine (2026-12-22, BUG-0012)

The tables above skip the first 5 s and reuse this machine's shader cache, so they never showed the freezes a new machine gets. `bench.ps1 -Cold` starts from an empty cache and counts frames over 25 ms after the first 5 s. integrated GPU, 1280x800, exported build, 18 to 22 s per run, 1 run per scene (boss: 2 before, 3 after).

| Scene | Before the warm-up | With the launch warm-up |
|---|---|---|
| Lockdown AI (~6 enemies) | 9 and 7 (up to 146 ms) | 0, 1 and 2 (up to 37 ms; 3 runs) |
| W3 Survive (240 enemies) | 8 (up to 129 ms) | 6 (one of 104 ms, the rest 26 to 40 ms) |
| Escape | 2, plus 7 in the first 5 s | 2 (up to 40 ms), 0 in the first 5 s of play |
| Warden | not measured | 0 |
| W5 Hold (240 enemies) | not measured | 2 (up to 122 ms) |

- **Cost:** 4.1 to 4.4 s of "Preparing..." on the first launch, 1.0 s on later ones.
- **Left over:** the 240-enemy waves still get about one 100 to 120 ms frame per run, on warm caches too. It isn't shaders (no pipeline is built then), our frame code (under 16 ms) or the GPU (under 11 ms). GC pauses total 56 to 70 ms per run there and may be part of it. Not traced.

## Review notes
