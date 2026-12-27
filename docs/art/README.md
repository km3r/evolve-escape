# Art direction

Owner: art-director · Status: Draft · Last updated: 2026-11-03

## Decided direction
- **Look:** low-poly 3D, top-down camera (Q-004), in a sci-fi lab-escape setting (Q-021).
- **Camera:** one shared camera with a **hard wall at max zoom-out** (Q-059).
- **Implants:** one kit piece per strain per body slot, about 32 in all. **Evolved weapons:** unique models, about 35–45 (Q-057).
- **Assets:** mostly AI-generated, made consistent by a style guide, tracked in a license/provenance ledger, and disclosed to Steam if the game is released (Q-058).
- **Crowds:** MultiMesh instancing with vertex-shader animation (proven in the spike). Only players and bosses use skinned meshes.

## Files
| File | What it holds | Status |
|---|---|---|
| `style-guide.md` | camera proposal, shading, the readability hierarchy in 3D, the hostile/friendly edge rule, colors, elements, the projectile rule, enemies and elites, implants, Evolved weapons, biome palettes, animation, per-instance crowd data, the VFX budget and bench | Draft |
| `pipeline.md` | the AI-assisted pipeline, style consistency, naming, budgets per class, content-volume estimate | Draft |
| `licenses.md` | the provenance and license ledger, tool terms, the Steam AI disclosure | Draft |
| `warehouse-look.md` | Biome 3: abandoned industrial warehouse (user, Q-199): palette, floors, kit, shaft and landings, what is left | Proposed |
| `vfx-language.md` | telegraph vs attack (an outline warns, solid light hurts): fill, edge, motion, timing, 4-player rules, greybox vs model plan (M3 playtest F19) | Proposed |
| `asset-list.md` | asset specs with greybox stand-ins: spawn vent damage stages, Lockdown core sealed/open, heal vs currency pickups (M3 playtest F06, F22, F11) | Proposed |
| `m6-art-plan.md` | M6 art batches (B0 style anchors → B5 VFX), per-class acceptance checklist, B0 decisions, the review loop, revision tracking, done criteria; log in `reviews/` | Proposed |

## Decide before any modeling
- [ ] **Camera** (`style-guide.md` §1): orthographic, 60° pitch, max zoom set by a 48 px minimum player height at 1280×800. Needs the user's OK and a camera test in the spike.
- [ ] **Scale and size classes:** 1 u = 1 m, a standard character of 1.7 u, and enemy size classes.
- [ ] **Shared player rig:** implant sockets, weapon orbit sockets, and the weapon display (decided, Q-067: autos orbit, aimed/hybrid held).
- [ ] **Shading model:** the toon ramp, rim and outline rules, and one master material per class.
- [ ] **Reserved colors:** hostile red, player colors, element colors and shapes. Needs a colorblind simulation pass, and player colors agreed with ui-ux.
- [ ] **Budgets** per class, plus draw-call and overdraw totals, agreed with tech-architect.
- [ ] **Crowd animation:** the VAT clip list and the per-instance data layout, with tech-architect.
- [ ] **Pipeline basics:** naming, folders, export settings and the lint script.
- [ ] **Licenses:** the ledger is live and each tool's terms are checked; only worldwide-licensed tools (Q-068: no Hunyuan3D); Rodin plan rights confirmed.
- [ ] **Golden set:** made and approved by the user as the style anchor.
- [ ] *(Before locking VFX, not modeling)* the iGPU VFX/overdraw bench.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Set camera pitch, projection and max zoom-out (minimum on-screen player height at 1280×800) before any modeling (Q-059).
- VFX rule so friendly ground effects never look like enemy hazards (shape/edge, not only hue); telegraphs and bullets emissive through fog and power cuts.
- Content volume and sourcing (Q-057, Q-058); license ledger from day one; iGPU overdraw bench before locking VFX.

**Revision 2026-11-03:** resolved: camera proposal (orthographic, 60°, 48 px minimum → max frame ≈ 46 × 33 u), hostile/friendly edge rule, element color + shape + motion coding, projectile rule (element core, owner trail), emissive `fog_disabled` telegraphs and bullets, Director-copy and elite palettes, implant visibility by slot, Evolved readability rules, per-instance crowd data, VFX budget and bench spec, AI pipeline, budgets, content estimate, ledger + Steam note. Still open: the user's OK on the camera and weapon display; whether Hunyuan3D outputs may ship; colorblind checks on the palette; the bench hasn't run; the golden set hasn't been made.
- **2026-11-17 (build-legibility session, Q-141 decided (a)):** each base weapon gets **2 fusion partners** at launch, so recipes ≈ base weapons: **~30 Evolved** with Q-049's ~30 base weapons (up to ~40 if the base pool grows; TBD in `progression.md` Content math), not ~35–45. The Evolved model count (Q-057 scope) changes. Owner to update the body.
