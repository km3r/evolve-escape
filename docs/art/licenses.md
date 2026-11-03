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
