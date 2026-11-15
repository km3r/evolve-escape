# Asset license and provenance ledger

Status: Draft · Owner: art-director · Last updated: 2026-11-03

Every shipped asset, and every concept, reference or add-on it was derived from, gets one row **before** it enters the game folder (`pipeline.md` §7). Audio assets can use the same table (coordinate with `audio-designer`).

## Asset ledger
| Asset | Source / tool | Prompt or URL | License | Date | Notes |
|---|---|---|---|---|---|
| | | | | | |

Notes column: tool version, seed, raw output path, who cleaned it up, attribution text (CC-BY), and which assets derive from this row.

## Tool and library terms
Re-check every row before any release, and log the date checked.

| Tool / library | Terms checked | Commercial use | Known restrictions | Status |
|---|---|---|---|---|
| Hyper3D / Rodin | TBD | TBD: free-tier rights unclear; paid plans grant broader rights | read the current ToS | TBD: check before shipping any output |
| Hunyuan3D (2.x community license) | 2026-11-03 (web summary, not the full text) | yes, inside its territory | **excludes the EU, UK and South Korea**; a separate license is needed above 1M MAU | **not used** (Q-068: only worldwide-licensed tools, even for blockouts) |
| Poly Haven | TBD | yes | CC0 | OK once confirmed |
| Sketchfab | per asset | depends on the asset | ship only CC0 / CC-BY; never NC, ND or Editorial | check every asset |
| 2D concept generator | TBD | TBD | TBD | tool not chosen |

## Steam AI-content disclosure (if the game is ever released)
- Steam's content survey asks developers to disclose AI-generated content. Since Valve's January 2026 update, it covers **content players consume** (art, audio, text). Behind-the-scenes efficiency tools such as code assistants are exempt.
- **Pre-generated** content (made during development, which is all of ours) is disclosed and held to the same rules as other content. **Live-generated** content (made at runtime) needs extra guardrail disclosures; none is planned.
- Our likely disclosure: "3D models and concept art were generated with AI tools (named) and then cleaned up and restyled by hand." This ledger is the evidence behind it.
- Valve still expects us to hold the rights to everything we ship. Re-read the current Steamworks wording before submitting.

## Review notes

- **2026-11-03 (main session, assetgen):** proposed rows for the tool table (terms checked 2026-11-03 from the Hugging Face model cards and LICENSE files; art-director to adopt):
  | Tool / library | Terms checked | Commercial use | Known restrictions | Status |
  |---|---|---|---|---|
  | FLUX 3 Image Klein (BFL) | 2026-11-03 | outputs yes while revenue < US$5M/yr | FLUX Kommunity v1.0: output review/filter clause; no training rival models on outputs; weights not redistributable commercially | accepted (Q-072) |
  | Pixal3D (Tencent ARC) | 2026-11-03 | yes | MIT; no regional exclusion (unlike Hunyuan3D) | OK |
  | DINOv3 (Meta, inside Pixal3D) | 2026-11-03 | yes, worldwide | "Built with DINOv3" only if we ship the weights (we don't); no military uses | OK |
  | MoGe-2, BiRefNet | 2026-11-03 | yes | MIT | OK |
  | MOSS-SoundEffect v2.0 (OpenMOSS) | 2026-11-03 | yes | Apache-2.0 | OK |
  | RMBG-2.0 (Bria) | 2026-11-03 | **no** | CC BY-NC 4.0 | not used (disabled in the Pixal3D workflow) |
- `uv run assetgen ledger <class>/<name>` prints an asset-ledger row from a run's `provenance.json`.
- **2026-11-04 (main session, M1 Issue 24):** proposed asset-ledger rows for the first three in-game models (art-director to move them into the Asset ledger table). All three are uncleaned AI blockouts that keep their generated textures (Q-073 open); the §2 stage-4 cleanup is still TBD. Shared tool chain and licenses: FLUX 3 Image Klein (distilled, 5.6B; FLUX Kommunity v1.0) with Qwen3-VL-4B-Instruct as its text encoder (Apache-2.0; not yet in the tool table), BiRefNet cutout (MIT), Pixal3D (MIT) with DINOv3 ViT-L/16 (DINOv3 License 2025-08-14) and MoGe-2 ViT-L (MIT), Blender decimate.
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | character/bulwark (`res://art/characters/chr_bulwark.glb`) | assetgen `model-3d` (chain above) | brief `art-src/character/bulwark/brief.json`: "Bulwark: a hunched, heavy escaped test subject in a grey lab jumpsuit with riot-plate shoulder armor and a welded blast-door chest plate…" | FLUX Kommunity v1.0 (outputs, < US$5M/yr), MIT, Apache-2.0, DINOv3 License | 2026-11-04 | run 20261104-125229, seed 1000 (variant 1 of 2), 4,625 tris (budget 5,000); raw: `art-src/character/bulwark/gen/20261104-125229/`; cleanup: TBD |
  | enemy/brute (`res://art/enemies/enm_brute.glb`) | assetgen `model-3d` (chain above) | brief `art-src/enemy-heavy/brute/brief.json`: "brute mutant: a hulking armored lab creature with one oversized clubbed arm and metal restraint cuffs…" | as above | 2026-11-04 | run 20261104-125740, seed 1001 (variant 2 of 2), decimated 4,823 → 1,500 tris; the clubbed arm didn't come through; raw: `art-src/enemy-heavy/brute/gen/20261104-125740/`; cleanup: TBD |
  | weapon/railgun (`res://art/weapons/wpn_railgun.glb`) | assetgen `model-3d` (chain above) | brief `art-src/weapon/railgun/brief.json`: "a long railgun rifle on its own, a weapon prop with no person and no hands, twin copper rails, a glowing blue capacitor bank…" (+ negative prompt) | as above | 2026-11-04 | run 20261104-130456, seed 2001 (variant 2 of 2), decimated 4,962 → 600 tris; the first run (20261104-130032) drew a person holding the gun, so the brief was reworded; raw: `art-src/weapon/railgun/gen/20261104-130456/`; cleanup: TBD |
- **2026-11-04 (main session):** suggestion for `tools/assetgen/data/classes.json` / `prompts.json` (art-director): the `concept` template's "full body in frame" plus the weapon class's "neutral pose" invites a person holding the weapon. A weapon-class `pose` like "the object alone, side view, no person" would avoid the reword above.
- **2026-11-04 (main session, minimalist toon regeneration):** the three rows above are **superseded** by these (same tool chain and licenses; new concept template and briefs after the user's style direction, style-guide.md revision 2026-11-04; Blender step now relaxes 2 iterations and shades smooth). Earlier runs stay on disk for provenance.
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | character/bulwark (`res://art/characters/chr_bulwark.glb`) | assetgen `model-3d` (chain above) | brief `art-src/character/bulwark/brief.json`: "Bulwark: a big, broad escaped test subject with a small head, huge rounded shoulder plates and a slab-like chest plate…" | FLUX Kommunity v1.0 (outputs, < US$5M/yr), MIT, Apache-2.0, DINOv3 License | 2026-11-04 | run 20261104-133952, seed 3001 (variant 2 of 2), 4,642 tris, smooth; cleanup: TBD |
  | enemy/brute (`res://art/enemies/enm_brute.glb`) | assetgen `model-3d` (chain above) | brief `art-src/enemy-heavy/brute/brief.json`: "brute mutant: a hulking hunched lab creature with one huge club-like arm…" | as above | 2026-11-04 | run 20261104-134353, seed 3000 (variant 1 of 2; carries a club), 4,881 → 1,500 tris, smooth; cleanup: TBD |
  | weapon/railgun (`res://art/weapons/wpn_railgun.glb`) | assetgen `model-3d` (chain above) | brief `art-src/weapon/railgun/brief.json`: "a long railgun rifle on its own, a weapon prop with no person and no hands, two thick copper rails, one glowing blue capacitor block…" | as above | 2026-11-04 | run 20261104-134632, seed 3001 (variant 2 of 2), 4,809 → 600 tris, smooth; cleanup: TBD |
- **2026-11-04 (main session, user feedback pass):** these rows **supersede** the minimalist-toon rows above. New flow: `--recipe concept-2d` previews 4 concepts per asset, one is picked, then `--recipe model-3d-from-image` meshes only that one (two runs per asset; the concept run holds the prompt and seed). Same tool chain and licenses.
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | character/bulwark (`res://art/characters/chr_bulwark.glb`) | assetgen `concept-2d` + `model-3d-from-image` | brief: "Bulwark: a big, broad escaped test subject with a small round head and a simple cartoon face (two small dot eyes under a heavy flat brow…)" | FLUX Kommunity v1.0 (outputs, < US$5M/yr), MIT, Apache-2.0, DINOv3 License | 2026-11-04 | concept run 20261104-140243 seed 4002 (1 of 4); mesh run 20261104-141114; 4,842 tris, smooth; cleanup: TBD |
  | enemy/brute (`res://art/enemies/enm_brute.glb`) | as above | brief: "brute mutant: a hulking hunched lab creature gripping a huge simple club in its right fist…" | as above | 2026-11-04 | concept run 20261104-140118 seed 4000 (1 of 4); mesh run 20261104-140345; 4,943 → 1,500 tris, smooth; cleanup: TBD |
  | weapon/railgun (`res://art/weapons/wpn_railgun.glb`) | as above | brief: "a very simple chunky railgun on its own, no person: one thick boxy body, two thick copper rails, one big glowing blue core…" | as above | 2026-11-04 | concept run 20261104-140214 seed 4001 (1 of 4); mesh run 20261104-140556; 4,991 → 600 tris, smooth; cleanup: TBD |
- **2026-11-14 (main session, M6 B0, accepted by the user):** proposed asset-ledger rows (art-director to move them into the Asset ledger table). Tool chain and licences as the 2026-11-04 rows: FLUX 3 Image Klein (FLUX Kommunity v1.0, outputs commercial while revenue < US$5M/yr) with Qwen3-VL-4B-Instruct (Apache-2.0), BiRefNet (MIT), Pixal3D (MIT) with DINOv3 ViT-L/16 (DINOv3 License 2025-08-14) and MoGe-2 (MIT). Cleanup is now automated in `tools/assetgen/blender/` (Blender 5.1, GPL, tool only): `decimate.py` (weld, relax, decimate, sRGB fix), `palette.py` (pal_master v1), `rig.py` (shared biped, clips). Raw outputs stay in the gitignored `art-src/<class>/<name>/gen/`.
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | character/baseline (`res://art/characters/chr_baseline.glb`) | assetgen `concept-2d` (b4, then b5 unlit with the b4 pick as `<ref_image_0>`) + `model-3d-from-image` + `decimate.py` (4,000 tris, soft) + `palette.py` texture mode (3 concept materials) + `rig.py` (head region = skin-light) | brief `art-src/character/baseline/brief.json` v7: "Baseline: an escaped lab test subject … big round shaved head in a pale skin tone, one dark stripe across the top of the head …" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-14 | concept runs 20261114-190825 seed 6031 (design pick) and 20261114-201522 seed 6041 (unlit, meshed); mesh run 20261114-201700; 3,999 tris, 13-bone rig, 6 clips; cleaned up by the pipeline (no hand edits) |
  | enemy/crawler (`res://art/enemies/enm_crawler.glb`) | assetgen `concept-2d` + `model-3d-from-image` + `decimate.py` (300 tris) + `palette.py` flat mode | brief `art-src/enemy-swarm/crawler/brief.json` v2: "crawler mutant: a small low hunched six-legged lab creature, one big rounded body shaped like an upturned bowl …" | as above | 2026-11-14 | concept run 20261114-181633 seed 6103; mesh run 20261114-182701; 295 tris, pal_master v1, enemy value band |
  | weapon/security-smg (`res://art/weapons/wpn_security-smg.glb`) | assetgen `concept-2d` + `model-3d-from-image` + `decimate.py` (600 tris, budget raised) + `palette.py` flat mode | brief `art-src/weapon/security-smg/brief.json` v1: "a compact chunky security submachine gun on its own, no person and no hands …" | as above | 2026-11-14 | concept run 20261114-181703 seed 6202; mesh run 20261114-182941; 590 tris, pal_master v1 |
- **2026-11-15 (main session, M6 B0 r2, accepted by the user):** proposed rows; same tool chain and licences as the 2026-11-14 rows. These **supersede** the 2026-11-04 Bulwark and Railgun rows (the M1 models are replaced in the game folder; their runs stay on disk for provenance).
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | character/bulwark (`res://art/characters/chr_bulwark.glb`) | assetgen `concept-2d` + `character-3d-from-image` (decimate 4,000 soft, palette texture mode calibrated to the concept, 5 materials, rig) | brief `art-src/character/bulwark/brief.json` v2: "Bulwark: a big broad escaped test subject built like a tank … dark steel-blue armour plates over a light grey jumpsuit, one white stripe on each shoulder plate" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-15 | concept run 20261115-011003 seed 6301; mesh run 20261115-015245 (re-processed with the calibrated palette); 4,000 tris, 13-bone rig, 6 clips; pipeline cleanup only |
  | weapon/railgun (`res://art/weapons/wpn_railgun.glb`) | assetgen `concept-2d` + `prop-3d-from-image` (stray islands dropped, decimate 600, flat palette from the concept's materials) | brief `art-src/weapon/railgun/brief.json` v2: "a very simple chunky railgun on its own … two thick parallel rails … one small white glowing light" | as above | 2026-11-15 | concept run 20261115-011135 seed 6503; mesh run 20261115-015753; 598 tris; two loose islands (276 + 270 faces) dropped |
- **2026-11-15 (main session, M6 B0 r3, accepted by the user):** proposed row; same tool chain and licences. **Supersedes** the 2026-11-04 Brute rows.
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | enemy/brute (`res://art/enemies/enm_brute.glb`) | assetgen `concept-2d` + `creature-3d-from-image` (decimate 2,000 soft, flat pal_master v2 from the concept's materials, segmented then classified) | brief `art-src/enemy-heavy/brute/brief.json` v3: "brute mutant: a hulking hunched lab creature with enormous rounded shoulders … its right fist raising one huge simple club up over its shoulder …" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-15 | concept run 20261115-021056 seed 6413; mesh run 20261115-021946 (palette re-run with the final palette.py); 1,995 tris; eyes are presentation `accents`, not mesh |
- **2026-11-15 (main session, M6 B1a, accepted by the user):** proposed rows; same tool chain and licences as the 2026-11-14 rows.
  | Asset | Source / tool | Prompt or URL | License | Date | Notes |
  |---|---|---|---|---|---|
  | character/cryo-failure (`res://art/characters/chr_cryo-failure.glb`) | assetgen `concept-2d` + `character-3d-from-image` (4,000 tris, texture calibrated and snapped, 5 materials, rig) | brief `art-src/character/cryo-failure/brief.json` v1: "Cryo Failure: an escaped cryo-sleep test subject who never fully thawed … a big rounded cryo-pod canister strapped on the back …" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-15 | concept run 20261115-023205 seed 6601; mesh run 20261115-030455; 13-bone rig, 6 clips; re-rigged with the waist-based neck fit |
  | character/overclocked (`res://art/characters/chr_overclocked.glb`) | assetgen `concept-2d` + `character-3d-from-image` (4,000 tris, texture calibrated and snapped, 5 materials, rig) | brief `art-src/character/overclocked/brief.json` v1: "Overclocked: a jittery escaped test subject … a row of five big flat metal cooling fins standing up from the upper back …" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-15 | concept run 20261115-023319 seed 6703; mesh run 20261115-030820; 13-bone rig, 6 clips |
  | character/triage (`res://art/characters/chr_triage.glb`) | assetgen `concept-2d` + `character-3d-from-image` (4,000 tris, texture calibrated and snapped, 5 materials, rig) | brief `art-src/character/triage/brief.json` v1: "Triage: an escaped field-medicine test subject … a dark wine-coloured medical harness … two round clear IV bags …" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-15 | concept run 20261115-023349 seed 6803; mesh run 20261115-031047; 13-bone rig, 6 clips; region rule head-cap (charcoal → wine above 85% height) |
  | character/sightline (`res://art/characters/chr_sightline.glb`) | assetgen `concept-2d` + `character-3d-from-image` (4,000 tris, texture calibrated and snapped, 5 materials, rig) | brief `art-src/character/sightline/brief.json` v1: "Sightline: a lean escaped targeting-implant test subject in a crouched ready stance … one oversized round ocular implant lens …" | FLUX Kommunity v1.0 (outputs), Apache-2.0, MIT, DINOv3 License | 2026-11-15 | concept run 20261115-023421 seed 6903; mesh run 20261115-031624; 13-bone rig, 6 clips; palette re-run with the tightened shading-merge rule; lens glint is a presentation accent, not mesh |
