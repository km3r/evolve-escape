# Art direction

Owner: art-director · Status: not started. Direction decided: **low-poly 3D, top-down camera** (Q-004).

Progression adds art work: **implants are visible** on the character (a low-poly attachment per body slot: Head, Arms, Torso, Legs), and **every Evolved weapon** needs its own model and VFX (`docs/design/progression.md`).

First tasks: a reference board, camera angle and projection (perspective vs. orthographic), the readability hierarchy in 3D (outlines, rim lighting, ground decals for telegraphs), and a crowd animation approach (vertex-animation textures vs. skinned meshes, with tech-architect).

Planned files: `style-guide.md` (readability hierarchy, palette, silhouettes), `vfx-language.md`, `asset-list.md`, `pipeline.md`, `licenses.md`.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Set camera pitch, projection and max zoom-out (minimum on-screen player height at 1280×800) before any modeling (Q-059).
- VFX rule so friendly ground effects never look like enemy hazards (shape/edge, not only hue); telegraphs and bullets emissive through fog and power cuts.
- Content volume and sourcing (Q-057, Q-058); license ledger from day one; iGPU overdraw bench before locking VFX.
