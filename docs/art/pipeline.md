# Art pipeline and budgets

Status: Draft · Owner: art-director · Last updated: 2026-11-04

> **Revision 2026-11-04:** the look moved to minimalist cartoon (user's direction; `style-guide.md` §0). Cleanup now uses smooth shading instead of planar facets, and the live prompt templates are `tools/assetgen/data/prompts.json` (§3).
> **Revision 2026-11-04 (M1 playtest, C3):** the user: "make the models more minimal, less polygons (can redo the already created ones when we do a larger batch)". §5 triangle budgets cut ~40–65% to fit "a few big shapes" (the reasoning is under the §5 table); `classes.json` and the `concept` prompt follow. Bulwark, Brute and Railgun are regenerated in the next larger batch, not now.

Q-058 decided an **AI-generated-heavy** pipeline. AI makes the *starting points*; the Blender cleanup pass makes the *look*. Every shipped asset passes the same gates and gets a ledger row in `licenses.md` before it enters the game folder. Budgets are `(proposal)` until the iGPU bench (`style-guide.md` §16) and `tech-architect` confirm them.

## 1. Tools
The Blender MCP server gives this environment AI generators, asset libraries and Blender Python. Check that it is connected at the start of each session.

| Tool | Use it for | Ship its output? | License notes (log the terms date in `licenses.md`) |
|---|---|---|---|
| **Hyper3D / Rodin** (text or image → 3D) | organic hero shapes: characters, mutants, bosses, organic props | **yes**, if the plan's terms allow commercial use | free-tier commercial rights are unclear; check the current ToS. A paid plan is likely needed for shipping |
| ~~Hunyuan3D~~ (image → 3D) | **not used** (decided, Q-068) | **no** | the community license excludes the EU, UK and South Korea; only tools licensed for worldwide commercial use are allowed, even for blockouts |
| **Poly Haven** | HDRIs for lookdev, texture bases for the ground | yes | CC0; its realistic style means repainting to the palette |
| **Sketchfab** | references; occasional CC kit pieces | references always; ship only **CC0 or CC-BY** (with attribution) | never NC, ND, "Editorial" or unclear licenses; check per asset |
| 2D concept generator | turnaround sheets for image → 3D | concepts only (not shipped) | TBD: which tool; log it in the ledger anyway |
| Blender + Python (via MCP, or headless) | cleanup, palette UVs, sockets, VAT baking, lint, export | — | add-ons (VAT baker, auto-rig) go in the ledger too |

**Hard rules:** no prompts naming living artists, studios or other games' IP. Image-to-3D inputs must be our own concepts or CC0 images. Keep the raw outputs, prompt, seed, tool and version for every asset.

## 2. Stages
| # | Stage | Output | Gate (pass/fail) |
|---|---|---|---|
| 1 | **Brief**: a row in the asset list (class, budget, size class, palette, silhouette note) | spec row | budget and class set |
| 2 | **Concept**: front/side/top turnaround from the prompt template (§3) | `concept.png` | silhouette reads at 48 px in a grayscale thumbnail; matches the style sheet |
| 3 | **Generate**: Rodin (Hyper3D), 3–6 seeds, pick one | `gen/*.glb` + prompt | the shape is worth cleaning up; otherwise model it by hand |
| 4 | **Cleanup in Blender**: decimate or retopologize to budget, remove small parts and lumps, fix normals, **smooth shading** (hard edges only on real corners), **discard the generated textures**, UV each face to a **palette swatch**, origin at the feet, scale, sockets | `<name>.blend` | lint (§5) passes |
| 5 | **Rig/animate**: players on the shared rig; crowds baked to VAT; bosses get their own rigs | clips / VAT textures | the clip list (`style-guide.md` §14) is complete |
| 6 | **Export** glTF 2.0 `.glb` → Godot; a post-import script swaps `pal_*` materials for the master shaders (runs headless during `--import`) | `.glb` + `.import` | imports without warnings |
| 7 | **In-game check**: screenshot at max zoom with 4 players and a full crowd | screenshot | the grayscale + squint test passes |
| 8 | **Ledger** row | `licenses.md` | no row = not merged |

Honest note: for **hard-surface** assets (weapons, implants, props), a hand blockout from primitives is often faster than cleaning up an AI mesh. Use AI there only for ideation.

## 3. Style consistency
- **Golden set:** before volume production, make one player character, one swarm enemy, one heavy enemy, one base weapon, one Evolved weapon, one strain's 4 implants and a 10-piece slice of the biome 1 kit. **The user approves them as style anchors.** Every later asset is reviewed side by side with them at gameplay zoom.
- **Reference sheet:** `docs/art/ref/` (TBD) holds the golden set renders, palette swatches, size-class lineup and silhouette do/don't examples.
- **One palette:** `pal_master.png` is a 256×256 grid of 32 px swatches. Rows are biome or character groups; one column is reserved for emissive swatches, so emission needs no extra textures. Biome enemy variants are palette rows, not new meshes.
- **Master materials:** one toon shader per class (character, crowd, prop, ground, decal, bullet). Assets never ship their own shaders.
- **Prompt templates:** the source of truth is `tools/assetgen/data/prompts.json` (`concept`, `icon`, `background`, `texture`); fill the `{}` fields and keep the rest fixed. The view and pose come from the class's `pose` in `classes.json`.
  > Avoid: realistic, high detail, thin parts, small parts, surface texture, fur, hair strands, transparent parts, text.
- **Lint script** (Blender headless): triangle count ≤ class budget; only `pal_*` materials; no image textures except allowed ones; bounds within the size class; required sockets present; +Z-forward / feet-origin check.

## 4. Formats, naming, units
| Item | Standard |
|---|---|
| Format | glTF 2.0 binary `.glb` (Godot imports it natively) |
| Units and axes | 1 u = 1 m; Y up; models face Blender −Y (glTF/Godot +Z, Godot's `MODEL_FRONT`); pivot at the feet, ground at y = 0 |
| Standard character | 1.7 u ±0.15 tall, ~1.0 u wide (this sets the camera rule) |
| Names | `<prefix>_<name>[_<variant>].glb`, names in kebab-case. Prefixes: `chr_` character · `imp_<strain>_<slot>` implant · `wpn_` base weapon · `evo_` Evolved weapon · `enm_` enemy · `bos_` boss · `env_<biome>_` kit piece · `pik_` pickup · `fx_` VFX · `pal_` palette · `tex_` texture · `vat_` VAT texture |
| Rig sockets | `sock_head`, `sock_torso_back`, `sock_arm_l`, `sock_arm_r`, `sock_legs`, `sock_orbit_1..4` (weapons) |
| Folders | TBD with tech-architect when the game project starts. Proposal: `art-src/<class>/<name>/` (`.blend`, `concept.png`, `prompt.md`, `gen/`) and `<game>/assets/<class>/` (`.glb`). Large binaries need LFS once a repo exists (ask first) |

## 5. Budgets per entity class (Steam Deck is the floor)
| Asset | Purpose | Triangles | Bones | Textures | Draws | Frames / states | Priority |
|---|---|---|---|---|---|---|---|
| Player character | 4 on screen | 1,200–2,000 | ≤ 45 (shared rig) | palette + optional 512² emission | body + outline | ~10 shared clips | P1 |
| Implant piece | 32 kit pieces | ≤ 200 (arms pair ≤ 300) | rigid on a socket | palette | 1 each (≤ 16 on screen) | off / 2-set / 3-set glow | P1 |
| Base weapon | ~30 | 100–300 | 0–2 moving parts | palette | 1 each (≤ 16+) | idle, fire (code) | P1 |
| Evolved weapon | ~35–45 | 300–600 | ≤ 4 | palette + emission | 1 | signature motion | P2 |
| Swarm enemy | MultiMesh + VAT | 100–300 | VAT | palette + VAT | 1 per archetype (+ shadow) | 3–4 clips ≤ 24 frames | P1 |
| Mid/heavy enemy | MultiMesh + VAT | 300–1,000 | VAT | palette + VAT | 1 per archetype | 4 clips | P1 |
| Elite trait | shader overlay | +0 | — | — | 0 extra | 6 traits | P2 |
| Mini-boss | skinned | 2,500–4,000 | ≤ 80 | palette + 1024² emission | ≤ 4 | 8–12 clips | P2 |
| Biome boss | skinned | 5,000–8,000 | ≤ 120 | same | ≤ 6 | 10–16 clips | P2 |
| Enemy bullet | procedural quad | 2 | — | none | 1 per shape | — | P0 |
| Telegraph decal | procedural quad | 2 | — | none | 1 per shape type | fill progress | P0 |
| Player projectile | quad or tiny mesh | 2–40 | — | none | 1 per element × type | — | P1 |
| Pickup | MultiMesh | 30–100 | — | palette | 1 per type | bob/spin | P1 |
| Biome kit / shop kit piece | static | 20–800 | — | palette + one 1024² trim sheet per biome | merged or MultiMesh | doors/hazards 2–4 states | P1 (biome 1) |

**Why these numbers (revised 2026-11-04, minimal look):** the upper number is the `classes.json` decimation target and the lint maximum. A budget = shapes × triangles per shape. §0 of `style-guide.md` allows 3–6 big shapes. The largest view is the 256 px inspect/shop render, where a smooth-shaded rounded shape needs ~12–16 segments around its silhouette to look round (≈ 120–250 triangles; smooth normals and the toon ramp hide facets inside the outline). In play the camera shows far less: player ≈ 48–65 px tall, swarm ≈ 29 px, a weapon ≈ 10–15 px, so 8–12 segments are enough there.
- **Character 2,000:** ~6 rounded shapes plus hands and a flat face at 256 px. Skinned on the shared rig, so a few extra loops at the joints. Was 5,000.
- **Heavy enemy 1,000** (swarm 300): 4–6 shapes / 3–4 shapes, seen only in play. VAT texture width = vertex count, so fewer triangles also means smaller VAT textures. Was 1,500 / 400.
- **Weapon 300** (Evolved 600): 3–4 mostly hard-surface parts (a 12-sided cylinder is 48 triangles). Evolved = two parent shapes + one signature part. Was 600 / 1,200; the Railgun is the reason.
- **Bosses 4,000 / 8,000:** big on screen (3–5× the player) and with more parts, but the same rule. Was 10,000 / 20,000.
- Lower is fine: the budget is a cap, not a target. If a shape can't reach the budget without its silhouette going lumpy, simplify the shape. Don't raise the budget.

**Frame totals (agree with tech-architect):** ≤ 150k static triangles per arena · ≤ 750k visible triangles · **≤ 2,000 main-pass draw calls at the 4P enemy cap** (re-baselined 2026-11-20 by the user, from ≤ 300 / ~1M: every enemy is now a rigged creature node; measured with `bench.ps1 -Census`, see `docs/tech/performance-baselines.md`) · ≤ 8 dynamic lights · shadows only from players, enemies and large props · overdraw and player VFX coverage per `style-guide.md` §16.

## 6. Content volume: an honest estimate
Hours are for one hobbyist-level artist `(assumption)` and cover mesh, cleanup, rig or VAT, and in-game checks. VFX and animation are included where noted.

| Content | Count | Notes | Hand-made (h) | AI-assisted (h) |
|---|---|---|---|---|
| Characters | ~20 | shared rig, so no per-character animation | 240–400 | 120–240 |
| Shared player animation set | 1 × ~10 clips | done once | 30–60 | 30–60 |
| Base weapons | ~30 | hard-surface | 60–120 | 45–90 |
| Evolved weapons | ~35–45 | kitbash + signature VFX (the VFX dominates) | 160–320 | 120–240 |
| Enemy archetypes | 14 | mesh + VAT clips | 140–224 | 84–168 |
| Biome enemy variants | ~20 | palette rows + small kitbash | 40–80 | 30–60 |
| Bosses | 6 (3 mini + 3 biome) | own rigs, arena-changer states | 180–360 | 120–270 |
| Implant kit pieces | 32 | hard-surface + organic | 48–96 | 32–80 |
| Biome kits | 3 × ~35 pieces | floors, walls, props, hazards, doors | 120–240 | 90–180 |
| VFX set | ~50 effects | telegraphs, bullets, elements, reactions, feedback | 100–250 | 100–250 |
| Pickups, markers, misc | ~10–20 | | 20–40 | 15–30 |
| **Total** | **~280 models, ~150 clips, ~50 effects** | | **~1,140–2,190** | **~790–1,670** |

**What AI generation saves (~25–30% overall):** organic blockouts (mutants, bosses, creatures, organic props); concept and variant volume (many options fast); reference gathering.
**What it doesn't save:** cleanup to low-poly (AI meshes are dense and lumpy, and flat facets expose that); rigging, skinning and **animation** (the biggest cost after Evolved VFX); palette materials (we throw away generated textures for consistency); sockets and standard proportions; hard-surface precision; **all VFX and shaders**; readability tuning after playtests; and the ledger work.
**Levers that save more than AI does:** the shared player rig and animation set · shader-only elites and statuses · biome variants as palette rows · mirrored arm implants · Evolved = kitbash of the parents · procedural telegraphs and bullets (no textures).

**First playable slice (proposal):** 4 starter characters, the biome 1 kit, 6 archetypes, 8 base weapons + 3 Evolved, 8 implants (2 strains × 4 slots), 1 mini-boss, the core VFX set (telegraph shapes, enemy bullets, 4 elements, 2 reactions) and 3 pickups. That's ≈ 15–20% of the total.

## 7. Provenance and licenses (required)
- Every asset that ships, plus every concept or reference it was derived from, gets a row in `licenses.md` **before** it enters the game folder. Later, a content lint can fail the build when a `.glb` has no row (tech-architect).
- Record the tool, version, prompt or URL, seed, license, date and who cleaned it up. Keep the raw outputs in `art-src/<class>/<name>/gen/`.
- Snapshot each tool's terms (the date checked) in the `licenses.md` tool table. Re-check before any release.

## Review notes

- **2026-11-03 (main session, assetgen):** local generation pipelines now exist in `tools/assetgen` (README there), all under the gpushare GPU governor. Proposed tools for §1: FLUX 3 Image Klein (2D concepts, icons, backgrounds, textures; accepted by the user, Q-072), Pixal3D (image → textured mesh, MIT; replaces Rodin for local use), MOSS-SoundEffect v2.0 (SFX, Apache-2.0), BiRefNet on the CPU for cutouts (RMBG-2.0 is non-commercial and is switched off). §2 stage 4's "discard the generated textures" conflicts with the new ask for AI textures; see Q-073. Proposed additions to §4: prefixes `shp_` (shop kit), `ico_` (UI icon), `bg_` (background), `sfx_` (sound effect), and the `art-src/<class>/<name>/{brief.json, gen/<run>/}` layout. `tools/assetgen/data/classes.json` copies the §5 budgets; please keep the two in step.
- **2026-11-14 (main session, M6 B0, user direction):** budget changes for art-director to fold into §5: **character 2,000 → 4,000** (user: "up the budget a bit, right now it's so low poly that it won't scale right without looking jagged") and **base weapon 300 → 600** (B0 r1: Pixal3D hard-surface meshes tear apart below ~600; the user accepted the SMG at 600). `tools/assetgen/data/classes.json` already has both.
- **2026-11-15 (main session, M6 B0 r3, user direction):** **heavy enemy 1,000 → 2,000** (user picked the new Brute "at 2,000 tris"); `classes.json` has it. Fold into §5 with the 2026-11-14 changes.

- **2026-11-15 (main session, M6 B3):** new class **enemy-mid, 2,000 tris, 1,024 texture** (started at 1,200; raised after the user found the first meshes "too jagged and noisy") for the six mid enemies (Lunger, Bloater, Guard, Sentry, Sniper Drone, Shield Projector; style guide §8 mid size 1.0–1.3×), between swarm 300 and heavy 2,000 (assumption; the user chose the AI pipeline for B3). `classes.json` has it. Fold into §5 with the other changes.
- **2026-11-17 (build-legibility session, Q-141 decided (a)):** each base weapon gets **2 fusion partners** at launch, so recipes ≈ base weapons: **~30 Evolved** with Q-049's ~30 base weapons (up to ~40 if the base pool grows; TBD in `progression.md` Content math), not ~35–45. Both Evolved rows (~35–45) change. Owner to update the body.
- **2026-12-25 (main session, menu scene):** new class **hero model** for close cameras (menu scene only, never in play): `tools/assetgen/blender/hero.py` rebuilds a shipped rigged GLB's surface at 27k–67k triangles (closed solid, smoothed, clean colour borders as vertex colours, no textures) and copies its skeleton, bind poses and clips, so the in-game gait and creature code drives it. Specs: `art-src/hero/<name>.json`; models: `client/art/hero/`; opt-in per entry with `"hero"` in `presentation/*/*.json`. Made for Baseline, Crawler and Brute (Lunger and Guard: next note). No change to the §5 in-game budgets. Bench (integrated GPU, 1280×800): 11–12 ms GPU for the whole scene; SSAO is off (3 ms).
- **2026-12-25 (main session, Lunger and Guard v2; user: "the lunger and the guard both need model updates and better rigging"; proposed, awaiting the user's verdict):** new route for creatures whose generated mesh can't be rigged (the Lunger's hind feet hung off the floor; the Guard's arms and rifle were fused to the chest): `tools/assetgen/blender/sculpt.py` models the accepted concept from smooth solids (`art-src/enemy-mid/<name>/sculpt.json`), each part on a named bone, and writes the game model (2,000 tris, the enemy-mid budget) and the hero model (34–36k) on one skeleton. No AI, no textures, deterministic. Rig: `creature.limbs` in `presentation/enemies/*.json` (planted feet with bending knees, hands that hold a bone), solved in `WorldView.Creatures.cs`; the self-test fails if planted feet slide or a hand leaves its grip. `smoothNormals` lets the hostile rim use the model's own normals. Bench (iGPU, 1280×800, w3-survive, 239 enemies): 99 → 95 fps, main thread +0.5 ms, GPU unchanged. The old `creature-rig.json` files describe the v1 models only. Attacks are `creature.tracks`: timed poses joined by one smooth curve (coil, push off, stretch, land, absorb), replacing separate wind-up, strike and recovery poses that snapped; the self-test fails if a body part jumps between two frames.
