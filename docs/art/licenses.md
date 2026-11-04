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
  | FLUX 3 Image Klein (BFL) | 2026-11-03 | outputs yes while revenue < US$5M/yr | FLUX Kommunity v1.0: output review/filter clause; no training rival models on outputs; weights not redistributable commercially | accepted (Q-069) |
  | Pixal3D (Tencent ARC) | 2026-11-03 | yes | MIT; no regional exclusion (unlike Hunyuan3D) | OK |
  | DINOv3 (Meta, inside Pixal3D) | 2026-11-03 | yes, worldwide | "Built with DINOv3" only if we ship the weights (we don't); no military uses | OK |
  | MoGe-2, BiRefNet | 2026-11-03 | yes | MIT | OK |
  | MOSS-SoundEffect v2.0 (OpenMOSS) | 2026-11-03 | yes | Apache-2.0 | OK |
  | RMBG-2.0 (Bria) | 2026-11-03 | **no** | CC BY-NC 4.0 | not used (disabled in the Pixal3D workflow) |
- `uv run assetgen ledger <class>/<name>` prints an asset-ledger row from a run's `provenance.json`.
