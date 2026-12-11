# assetgen: local AI asset pipelines

Status: Draft · Owner: tech-architect (pipeline code) / art-director (prompts, classes, budgets) · Last updated: 2026-11-03

Turns a short **brief** into raw assets on this PC's desktop GPU (16 GB): 3D models (characters, enemies, weapons, stage and shop kit), 2D images (icons, backgrounds), tileable textures and sound effects. Every GPU job runs under the **gpushare** governor (`~\Documents\code\gpushare`), so assetgen takes turns with another project and another project, and your games and manual pauses always win.

Outputs are **starting points**: they land in `art-src/<class>/<name>/gen/` for the cleanup pass in `docs/art/pipeline.md` §2, with a provenance record for the `licenses.md` ledger.

## Models (checked 2026-11-03)

| Job | Model | Released | License (weights) | Runs as |
|---|---|---|---|---|
| Images, icons, backgrounds, textures, 3D concepts | **FLUX 3 Image Klein** 5.6B, distilled, INT8 | 2026-10-15 | **FLUX Kommunity v1.0**: outputs commercial while revenue < US$5M/yr (accepted, Q-072) | ComfyUI ≥ 0.41 (native) |
| Image → textured 3D mesh (PBR texture baked) | **Pixal3D** (TRELLIS.2-based) + DINOv3 + MoGe-2 | 2026-05 | MIT · DINOv3 License · MIT | ComfyUI + `Pixal3D-ComfyUI` node, 1024 cascade, low-VRAM mode |
| Sound effects (48 kHz, ≤ 30 s) | **MOSS-SoundEffect v2.0** 1.3B | 2026-05 | Apache-2.0 | our `servers/moss_server.py` |
| Background removal | BiRefNet (lite) via rembg | 2024 | MIT | CPU, no GPU lease |
| Decimation, feet origin, flat shading | Blender 5.1 headless | — | GPL (tool only) | CPU |

**Rejected for licensing (Q-068: worldwide commercial use only):** Hunyuan3D (excludes EU/UK/KR), Qwen-Image-2.1 (research license), Ideogram 4 and FLUX.2 klein 9B weights (non-commercial), RMBG-2.0 (CC BY-NC: Pixal3D's default background remover, so it's switched off), Sony Woosh, MMAudio, AudioGen and TangoFlux (non-commercial).
**Fully permissive fallback for images:** FLUX.2 [klein] 4B (Apache-2.0, Jan 2026, older and weaker). Swapping models is a config change (`config.json` → `flux3`).

## How the governor is used

- One gpushare tenant per process: `evolve-assetgen`. Each unit of work (one image, one mesh, one sound) is a `Gate.step()` declared at its kind's VRAM (`governor.vram_mb`: image 11 GB, mesh 14 GB, audio 10.5 GB) and tier (`batch` by default; `--tier idle` for overnight queues that run only while you're away).
- ComfyUI and the MOSS server are `ManagedProcess`es: started only after the broker grants the GPU, with their pids reported, and **killed when the GPU is handed back**. Only one backend runs at a time.
- **Preemption:** when the broker wants the GPU back mid-job, assetgen interrupts ComfyUI (or stops the MOSS server), kills it if it hasn't stopped within 20 s, gives the GPU back, and **redoes that unit** once the GPU is granted again. This is tested end to end against a private broker (`tests/test_governor.py`).
- Broker unreachable → nothing new starts (gpushare's fail-static rule). `assetgen status` shows the broker's view.

## Setup (once, per stage)

Disk: about **17 GB** (image) + **16 GB** (audio) + **27 GB** (mesh). Weights go to `~/ComfyUI-Shared/models`, shared with ComfyUI Desktop. The runtime (a separate pinned ComfyUI, so your Desktop install is never touched) goes to `~/tools/evolve-assetgen`. Override either path in `config.local.json`.

```powershell
cd tools/assetgen
./setup.ps1 -Stage image -Plan          # what it does + disk check; drop -Plan to run
./setup.ps1 -Stage audio
./setup.ps1 -Stage mesh -AllowThirdPartyWheels   # Pixal3D's CUDA extensions are community-built Windows wheels
uv run assetgen doctor --live           # starts ComfyUI under the lease and checks every workflow against its nodes
```

Before `-Stage image`, accept the FLUX 3 Klein license on its Hugging Face page and log in (`hf auth login`); the download is gated.

## Use

```powershell
uv run assetgen list                                    # recipes, classes, steps
uv run assetgen new enemy-swarm/lunger --recipe model-3d --subject "lunger mutant: lean, long-limbed..." --motif "failed experiment"
uv run assetgen gen enemy-swarm/crawler icon/cryo-serum sfx/coin-pickup
uv run assetgen gen texture/lab-floor-tiles --tier idle # overnight: only while nobody is at the PC
uv run assetgen gen weapon/rail-pistol --dry-run        # no GPU: placeholder images, real CPU steps
uv run assetgen gen enemy-heavy/brute --recipe concept-2d --variants 4   # concepts only; then mesh the one you pick:
uv run assetgen gen enemy-heavy/brute --recipe model-3d-from-image --source-image art-src/enemy-heavy/brute/gen/<run>/02_image.cutout/<file>.png --variants 1
uv run assetgen ledger enemy-swarm/crawler              # a licenses.md row from the latest run
uv run assetgen lint                                    # the asset gate (below); non-zero exit on any unwaived failure
uv run pytest                                           # unit tests + governor end-to-end test
```

## Lint: the asset gate (`docs/art/style-guide.md` section 18, N1 Issue 16)

```powershell
uv run assetgen lint                       # every shipped file under game/client/art + the master palette
uv run assetgen lint weapon                # one class; or a .glb / .png / folder; 'palette'; 'reviews' (review JPEG sizes)
uv run assetgen lint enemy-mid --only silhouette,size --json out.json
```

CPU only (a glTF reader, numpy and Pillow; no Blender, no GPU, nothing leased from gpushare), ~5 s for the whole set. Prints one row per asset (`.` pass, `w` warn, `F` fail, `v` waived) and a line per warning or failure; exits 1 if any failure has no waiver. Thresholds come from their data homes: `data/classes.json` (budgets, materials, size range, rig names), `data/palettes/master.json` (swatches, `use`, `lint_value_bands`), the content pack's `presentation/palette.json` and `registries/elements.json`, presentation entries (scale, yaw, accents, rig maps, kit obstacles) and `data/lint.json` (everything else). A failure ships only with a row in `data/lint-waivers.json` (asset or pattern, lint, reason, approvedBy, date). Each lint is a plug-in (`@lint(...)` in `src/assetgen/lint/checks.py`); `tests/test_lint.py` has a failing procedural fixture for each.

| Measured exactly | Approximated |
|---|---|
| triangles, materials and textures, size P, pivot, footprint vs sim radius, palette dE2000 (flat colours; texels of textured bodies), reserved hues, rig names and presentation rig maps, biome-accent dE, dHash, file size, name, ledger row | **value band**: median L* of an *unlit albedo* render from the game camera (not the toon lineup render); **silhouette IoU / smallest shape**: CPU raster of the rest pose; **UV overlap / density**: islands from shared vertices, same-winding overlap on a 512 grid; **icon stroke**: 2 px morphological opening/closing at 22 px; **provenance run**: only warns, since `gen/` is gitignored |

Not here: #14 build-icon colours stay in `evolve-runner validate` (`PaletteLint`); vector icons (code-drawn) have no files to lint until the Issue 20 glyph atlas.

A brief is `art-src/<class>/<name>/brief.json`:

```json
{ "recipe": "model-3d", "subject": "crawler mutant: a small hunched six-legged lab creature...",
  "motif": "failed experiment, sickly green bioluminescence", "variants": 4, "seed": 1000,
  "references": ["art-src/ref/golden-crawler.png"] }
```

`references` (optional) are style anchors from the golden set (`pipeline.md` §3). FLUX 3 Klein takes up to 10; refer to them in the subject as `<ref_image_0>` and so on. `negative`, `seconds` (SFX), `palette` (textures), `source_image` (recipe `model-3d-from-image`) are optional too.

## Expanding it (CLAUDE.md rule 9)

| Add | Where |
|---|---|
| an asset class or budget | `data/classes.json` (budgets mirror `docs/art/pipeline.md` §5) |
| a prompt style | `data/prompts.json` |
| a pipeline | `data/recipes.json` (a list of step IDs) |
| a new kind of step | a function with `@step("id", gpu=...)` in `src/assetgen/steps/`; GPU steps call `job.rt.run(kind, backend, fn)` |
| a ComfyUI workflow | `workflows/*.json` (API format, `{{placeholders}}`); `doctor --live` validates it |
| a model download | `data/downloads.json` |

## Output layout

```
art-src/<class>/<name>/
  brief.json                       committed
  gen/<run-id>/                    gitignored until LFS is decided
    01_image.generate/ ...         one folder per step
    final/                         chr_/enm_/wpn_/env_/shp_/ico_/bg_/tex_/sfx_<name>[_v<n>]...
    provenance.json                prompts, seeds, models + licenses, workflow hashes, governor tier
```

## Known gaps

- 2026-11-03, first real runs (all under gpushare, including real preemptions handled mid-job):
  - `icon/cryo-serum`: clean cut-out icon; ~155 s cold start, seconds once warm.
  - `weapon/rail-pistol`: good FLUX concept; Pixal3D mesh in 180 s (4,879 tris), decimated to the 600-tri weapon budget, which roughs up hard-surface detail. Treat weapons as blockouts (pipeline.md already says hand-blockouts are often faster for hard surface).
  - SFX (rail-pistol fire, coin pickup, crawler death): 10-16 s each, 9.6 GB peak. MOSS needs its full 30 s canvas: shorter canvases gave saturated noise or late, undecaying sound. Its DiT loads in float32 upstream; our server stores it in bf16 (parameters only; its rotary buffers are complex) and passes `seed=` explicitly (upstream ignores torch.manual_seed).
  - All three workflows pass `doctor --live`. Not yet tried: characters, enemies, kit pieces, backgrounds, textures.
- Pixal3D runs on the 16 GB card in `hybrid_low_vram` mode with the 1024 cascade (verified 2026-11-03); peak VRAM not yet measured.
- Generated textures vs. the palette-swatch rule: see Q-073.
- Not built yet: rigging, animation, VAT baking, palette UVs and sockets (manual cleanup stages), music.
