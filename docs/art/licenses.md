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
