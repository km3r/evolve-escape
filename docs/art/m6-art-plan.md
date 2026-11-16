# M6 art plan

Status: Proposed · Owner: art-director · Last updated: 2026-11-14

Plan for M6 items 1–5 (`docs/plan/milestones.md`). Principles: small batches, every round judged on **in-game screenshots**, the sim never changes, GPU only through gpushare, a `licenses.md` row for every asset. Rules come from `style-guide.md` (§0 look, §3 hierarchy, §4 edge rule, §5 colours), `pipeline.md` §5 budgets and `vfx-language.md`.

**Where we stand.** The pipeline (FLUX 3 Klein → BiRefNet → Pixal3D → Blender decimate) outputs a **static mesh with a generated texture**: no rig, no palette step. Only Bulwark, Brute and Railgun have models, and all three predate the minimalist revision. In the 4P Cellblock A screenshot, Bulwark reads small and muddy and the Brute reads as a dark lump. Greybox players are tinted fully in their player colour, which breaks §3. Those three questions get answered first, on screenshots.

**Slice counts (from `game/content/base/`, 2026-11-14).** There are 6 characters, not the 4 in milestones (Q-114 added two). There are 13 base weapons, not 12 (8 auto, 5 aimed), plus 6 Evolved; the hybrid sub-parts (`coilgun-arc`, `shatter-baton-jab`, `cryoflare-mines`) use their Evolved model. There are 8 enemies, 3 elite traits, 2 bosses (Warden Unit, Lockdown Core), 2 objectives (vent, terminal), 4 strains and 16 implant pieces. Only 11 of the 16 pieces are used by today's 12 implant items.

## 1. Batch order
| Batch | Contents | Rounds (≤ 3–4 assets each) | When |
|---|---|---|---|
| **B0 Style anchors** | **r1:** Baseline, Crawler and Security SMG, each in texture options A/B/C (§3a); Baseline also in the motion (§3b) and tint (§3c) options; `pal_master` v1 (~32 swatches). **r2:** Bulwark, Brute and Railgun redone with the r1 decisions, shown before/after | 2 | **this session:** r1 for sure, r2 if the verdicts come quickly |
| B1a Characters | Cryo Failure, Overclocked, Triage, Sightline (Baseline and Bulwark come from B0); 6 roster renders for character select | 2 + 1 (roster) | next session |
| B1b Implant kit | the 11 pieces in use first: Myo ×4 (the golden-set strain), Cryo arms/torso/legs, Neural head/arms, Volt head/torso. Then the 5 unused (Cryo head, Neural torso/legs, Volt arms/legs) | 3 + 1 | queued |
| B2 Weapons | 12 base (SMG is done in B0) + 6 Evolved; **Coilgun first** as the Evolved anchor. Hard surface, so a hand blockout from primitives is allowed (`pipeline.md` §2) | 5 | queued |
| B3 Enemies | Lunger, Bloater, Guard, Sentry, Sniper Drone, Shield Projector (Crawler and Brute come from B0); 3 elite overlays (shader only); Warden Unit; Lockdown Core (`asset-list.md` §2) | 4 | queued |
| B4 Arena kit | Containment, ~10–12 pieces (assumption): floor set, wall long/short, pillar 2×2, low cover, door, crate, spawn vent (4 stages), terminal | 3 | queued |
| B5 VFX pass | elements ×4, reactions, friendly/hostile edges, telegraph vs attack, enemy bullets, pickups. Shaders and client code, no GPU generation | 3 | **closed 2026-11-16** (r1–r4 + lock; §16 bench passes) |

- **The golden set fills in as we go** (`pipeline.md` §3): B0 gives the character, swarm, heavy and weapon anchors; B1b r1 gives one strain's 4 implants; B2 r1 gives one Evolved; B4 r1 gives the kit slice. Every later round is reviewed next to them.
- GPU cost is about 5–8 min per asset (4 concepts plus 1 mesh, warm; assumption). A 3-asset round is about 20–30 min of leases plus review time.

## 2. What "right" means per class (pass/fail before the user sees it)
**Every class must also pass:** the grayscale and squint test at 4P max zoom with a crowd (§3); 3–6 big shapes, the smallest ≥ 1/8 of the asset's height; 2–4 flat colours + 1 accent; no texture noise; smooth shading; outlines only where §2 calls for them; origin at the feet, +Z forward; **true size in the `.glb`** (no ×2 scale fixes in presentation JSON); the footprint matches the sim's radius or obstacle rectangle (art never misrepresents a hitbox); a ledger row.

| Class | Read test at gameplay size | L* (grayscale) | Tris | Colour rules | Also |
|---|---|---|---|---|---|
| Character | **silhouette lineup:** all 6 in black fill at 48 px, seen from 60°; a fresh viewer names each one. Duplicates are allowed, so the silhouette is the character's identity and the ring is the player's | body 60–80, ≤ 50% saturation | ≤ 2,000 | **no player colour on the body** (ring + rim only, §3c). The accent is never hostile red or pickup gold, and is not dominated by a player hue (check Bulwark's yellow stripe against P2 amber and Shock yellow) | socket points: head, torso, arm L/R, legs, hand, orbit 1–4 |
| Implant | worn by Baseline and Bulwark at 48 px: head and torso pieces change the silhouette, arms change its width, legs carry the motion cue (§11) | ≥ 15 L* from the host body (assumption) | ≤ 200 (arm pair 300) | strain accent (§11) on one emissive strip with off / 2-set / 3-set glow | fits all 6 characters through per-character socket scale |
| Base weapon | at 10–15 px it reads as one bold shape, held and orbiting; clean in the 256 px shop render | 50–75 (assumption) | ≤ 300 | the element core colour on one emissive part; neutral = white; never hostile red | readiness strip on the barrel (ui-ux note in §Review notes of the style guide) |
| Evolved | 1.25× a base weapon: one shape from each parent + one signature part | 50–75 | ≤ 600 | signature emissive in the element colour; dual element = second colour as a halo (§5) | its projectile signature arrives in B5 |
| Enemy (swarm / mid / heavy) | shape alone reads at ~29 px (swarm); black-fill lineup against the other enemies **and the 6 characters** (no enemy may read as a player) | 35–55, ≤ 40% saturation | ≤ 300 / ≤ 1,000 | ≥ 1 emissive **hostile-red accent** (eyes or lamp); dark outline | one mesh and one material (MultiMesh + vertex walk); one oversized signature part |
| Elite | the trait reads in grayscale by pattern or motion (armored bands, hasted smear, explosive pulse) | archetype's | +0 (shader) | 1.2× scale + notched hostile ring | stays in its archetype's MultiMesh |
| Boss | fits the max-zoom frame at its size class; wind-up pose lasts ≥ its telegraph | body never brighter than its attacks (except the Lockdown open core, by design) | ≤ 4,000 / ≤ 8,000 | hostile accent; state list from `asset-list.md` §2 or the spec | rigid parts allowed (no skinning needed in the slice) |
| Arena kit | the ground never competes: squint shows only floor vs walls | ground 15–35, ≤ 10% saturation; decoration within ±8 of the ground | ≤ 800 | hostile red only on enemy objectives and hazards; no outlines | props ≤ 1.2 u tall in play space; large-scale pattern only |
| VFX | element = colour + shape + motion (§5); hostile = hard bright edge + dark rim, friendly = soft feathered edge (§4); telegraph = outline, attack = solid (`vfx-language.md`) | attack core ≥ 90 | — | player VFX alpha-blended, ≤ 20% screen coverage, follow the opacity setting; enemy telegraphs draw on top | protan/deutan/tritan simulation of the same frames |

## 3. Decisions to settle in B0 (side-by-side screenshots; rows proposed for `open-questions.md`)
| # | Decision | Options shown | Recommendation |
|---|---|---|---|
| a | **Q-073: generated texture vs palette** | **A** generated texture as is · **B** texture snapped per texel to `pal_master` · **C** a new assetgen step `mesh.palette_snap` (Blender headless): sample the texture per face, snap to the nearest swatch (CIEDE2000), merge colour islands under N faces, write vertex colours or swatch UVs, drop the texture | **C by default for every class.** It is §0's "colours blocked per shape" and removes the mud. **B** only for characters and bosses, and only if B wins the side-by-side and stays inside the L* bands |
| b | **How characters move without a rig** | **A** static mesh + procedural client motion: run bob ~1 Hz, lean ~8° into the move, squash on dash, land and hit, recoil on held weapons, tip over when out · **B** auto-rig + a shared clip set now · **C** static body + separate rigid head and hands moved in code | **A for the slice:** no pipeline work, reads well at 48 px, and sockets are data (per-character offsets in `presentation/characters/<id>.json`). B after the slice, for §14's clip list. Shown as a 4-frame strip (4 runs with different `--screenshot-at` values) |
| c | **Player colour on the body** | **A** full tint (today) · **B** ring + rim only (§3) · **C** B plus one identity patch ≤ 10% of the body | **B.** Fall back to C if 4 identical Baselines fail "find yourself within 1 s". Greybox capsules keep the tint until their model lands |
| d | Q-116 player hexes against the art | P3 mint `#80FFD4` vs Cryo ice and heal teal; P4 lavender `#E7C2FF` vs white non-elemental hits | a check only, done on the r1 4P screenshot; findings reported, no change without ui-ux |

**Client and tool work these decisions need** (owners: tech-architect for assetgen code, main session for the client): the `mesh.palette_snap` step; procedural motion and socket offsets in `Presentation.cs`; dropping the body tint on modelled players; a review-kit script that writes a grayscale copy, a blurred (squint) copy and a before/after composite of a screenshot; a black-fill silhouette lineup render (Blender headless, ortho 60°).

## 4. The review loop (one round)
| Step | Output | Who |
|---|---|---|
| 1 Brief | `brief.json` at version N (subject, motif, references = the golden set) | art-director |
| 2 Concepts | 4 variants as a contact sheet: full size + a 48 px grayscale thumbnail of each | assetgen (`concept-2d`) |
| 3 Pick | the user picks one (or "none": back to step 1) | **user** |
| 4 Mesh | `model-3d-from-image` → decimate → (palette snap, per §3a) | assetgen |
| 5 Import | `.glb` under `game/client/art/<class>/` + `presentation/<kind>/<id>.json` | art-director / main session |
| 6 Screenshots | **1P close** (camera size 18) · **4P max zoom** with a crowd (`--demo --demo-players 4 --character <id> ×4 --arena arena/cellblock-a --console "spawn …"`) · **grayscale + squint** copies · before/after when replacing a model | agent |
| 7 Pre-check | the §2 checklist as pass/fail with the reason; anything that fails goes back before the user sees it | art-director |
| 8 Verdict | **Accept** · **Revise** (with notes) · **Reject** (new concept) | **user** |

- **At most 3 rounds per asset.** If round 3 still isn't accepted, escalate: offer the user a hand blockout from primitives, a rethought brief, or keeping the greybox and moving on. The choice is logged.
- Show one round at a time, ≤ 4 assets. Never start the next batch while a round is waiting for a verdict.

## 5. Revision tracking
- **`brief.json` gains one integer field, `"version"`**, bumped on every brief change. The history is git plus the review log; no history array.
- **Asset version label:** `<name> b<N> · c<concept run>#<variant> · m<mesh run>` (run IDs come from `provenance.json`), e.g. `baseline b2 · c20261114-101200#3 · m20261114-103000`. The shipped `.glb` keeps a stable name; the label goes into the presentation JSON `notes` and the ledger row.
- **Log:** one file per round in `docs/art/reviews/` (format in `reviews/README.md`).
- **Screenshots:** working shots go in `art-src/<class>/<name>/gen/review-r<n>/`, which is already gitignored by `art-src/**/gen/`. Only **one accepted 4P + grayscale pair per round** is committed, to `docs/art/reviews/img/<round-id>/`, as JPEG ≤ 1280 px and ≤ 250 KB each (assumption). LFS stays undecided (ask first).

## 6. Done criteria (per batch)
| # | Criterion |
|---|---|
| 1 | Every asset has an **Accept** verdict in the review log, or an escalation the user decided |
| 2 | Imported: `.glb` + presentation JSON per content ID; imports without warnings; triangle count ≤ the class budget |
| 3 | A `licenses.md` row per asset (and per concept it came from) |
| 4 | The 4P max-zoom grayscale + squint test passes, shown on the committed screenshot pair |
| 5 | `dotnet test` and `--selftest` pass; the sim is untouched (golden hashes unchanged) |
| 6 | Any rule a decision changed is updated in `style-guide.md` / `pipeline.md` / `classes.json` |
| 7 | Committed as one commit per batch (pushed only when the user asks) |

## Review notes
- **2026-11-14 (main session, end of B0; art-director to fold in):** B0 is accepted (Baseline, Crawler, Security SMG; review log `reviews/2026-11-14-b0-r1.md`, `-b0-r2.md`). Decisions that change this plan:
  - **Q-073 per class:** characters = generated texture snapped to `pal_master`, with the concept's flat colours as the materials; every other class = flat palette blocks (§3a).
  - **Q-120 (b) rig now:** shared 13-bone biped and clip set (`idle, run, dash, hit, down, revive`) from `tools/assetgen/blender/rig.py`; rigid body parts with blended joints; no clip frame below the floor. Recipe `character-3d-from-image`.
  - **Q-121 (b):** ring + rim + one player-colour patch per character (`patch` in presentation JSON).
  - **Budgets:** character 4,000 (user), base weapon 600.
  - **Concepts for 3D are unlit** (root cause of the "glitchy" blotches), and **characters use a high three-quarter view** (the camera mostly sees head tops, shoulders and backs); briefs can set body-part colours (`regions`).
- **Queue (next sessions), in order:**
  1. **B0 r2:** redo Bulwark, Brute and Railgun with the new chain (before/after). Bulwark: check its yellow stripe against P2 amber and Shock yellow; Brute: heavy value band and its held club; Railgun: 600 tris, flat.
  2. **B1a:** Cryo Failure, Overclocked, Triage, Sightline: high three-quarter unlit concepts, then `character-3d-from-image`, with a silhouette lineup of all 6 at 48 px. Then Q-123 (select portraits).
  3. **B1b** implants (Myo first), **B2** weapons + Evolved (Coilgun first), **B3** enemies + elites + bosses (bosses need their own rigs; the rig fit assumes a biped), **B4** Containment kit, **B5** VFX (after the iGPU bench).
  - Known pipeline gaps: `rig.py` fits bipeds only; the identity patch doesn't follow the bones yet (it is parented to the rig root); `palette.py` texture mode with concept materials needs `max_colours` set per character (3 for Baseline).
- **2026-11-15 (main session): B0 closed.** All six anchors accepted: Baseline, Bulwark (characters, rigged), Crawler, Brute (enemies), Security SMG, Railgun (weapons). New since the 2026-11-14 note: heavy enemy budget 2,000; flat mode segments the mesh, then takes the concept's materials; pal_master v2 (`mutant-deep`, `umber`); enemies' hostile features can be presentation `accents`. **Next: B1a** (Cryo Failure, Overclocked, Triage, Sightline, high three-quarter unlit concepts, `character-3d-from-image`, a 48 px silhouette lineup of all 6). Queue otherwise unchanged.
- **2026-11-15 (main session): B1a closed** (all 6 characters modelled, rigged and accepted; lineup in `reviews/2026-11-15-b1a-r1.md`). Next: Q-123 (select portraits) and **B1b implants** (Myo first); then B2 weapons, B3 enemies, B4 kit, B5 VFX.
- **2026-11-15 (main session): B1b direction set.** Implants are **built from 2–3 primitives** (`blender/kit.py`, one JSON spec per strain), with the AI concepts only as design reference (user: "drastically simplify them so it is less noisy"). Bulwark redone (v3) to fit the cast so kit pieces sit right. Q-123 decided: live 3D model in character select. Next: Cryo, Neural, Volt kits (no GPU), then the 3D select portraits, then B2.
- **2026-11-15 (main session): B1b closed** (16 implant pieces, primitives, mount rules as data). Next: the live 3D character-select models (Q-123), then **B2** weapons + Evolved.
- **2026-11-15 (main session): B2 closed** (13 base + 6 Evolved weapons, all primitives; held weapons sit in the hands with an aim pose). Q-123 implemented. Next: **B3** enemies + elites + bosses, then B4 arena kit, then B5 VFX.
- **2026-11-15 (main session): B3 r1** (user: "Ai pipeline, continue on b3"): Lunger, Guard and Shield Projector accepted (`reviews/2026-11-15-b3-r1.md`). New class enemy-mid (2,000 tris; `pipeline.md` review note). Pipeline: voxel remesh cleanup for creatures, `skin` solid fill for hollow shells, raised glow bands, colour-edge smoothing. Open: Bloater verdict, Sentry and Sniper Drone v2 meshes, elites, bosses.
- **2026-11-15 (main session): B3 mid enemies done**: all six accepted (Lunger, Guard, Shield Projector via the AI pipeline; Sentry, Sniper Drone, Bloater from primitives after AI attempts; `reviews/2026-11-15-b3-r1.md`). Next in B3: elite overlays (shader), then the bosses (Warden Unit, Lockdown Core).
- **2026-11-15 (main session): B3 elites and bosses accepted** ("Accept them all"): elite overlays (shader, data-driven styles), notched elite ring; Warden Unit and Lockdown Core from primitives (static). Next: boss motion (Warden) and the Core's sealed/open states from the sim, then B4.
- **2026-11-15 (main session): B3 boss motion**: Lockdown Core iris states and Warden Unit mech poses from sim state (presentation behaviours `iris` and `mech`, data in the bosses' presentation entries). Some states still unseen in screenshots (review log r5). B3 done pending the user's look at the motion; next B4.
- **2026-11-15 (main session): B3 closed** (boss motion: "Accept"). Next: **B4** Containment arena kit, then B5 VFX (after the iGPU bench).
- **2026-11-15 (main session): B4 r1**: the Containment kit as primitives designed from AI concepts (user's pick after a primitives-vs-AI proposal), cream a little darker (Q-124), wired into the 5 Containment arenas from presentation data; vent damage stages and the lit terminal. Open in B4: vent shut remnant, dark terminal sites, boundary walls, floor texture.
- **2026-11-15 (main session): B4 r3**: panel floor and boundary walls from the kit, the vent's shutter remnant, dark terminal sites (all presentation data). B4 is complete pending the user's look; a door waits for arena data that uses one. Next: B5 VFX (after the iGPU bench).
- **2026-11-15 (main session): B4 r4**: thicker boundary walls (user: side walls looked wrong at 4P), vent stage-break and shut effects, terminal lit swap checked, door piece built (unplaced). Left for B5: the vent's spawn-charge glow and stage flicker/smoke.
- **2026-11-15 (main session): B4 closed** ("Accept B4"). Next: B5 VFX after the iGPU bench; the branch goes to the main session for the playtest.
- **2026-11-15 (main session): B5 r1** (elements): element projectile cores (shape + motion) with a dual-element halo, enemy bullets (orb / pill / large orb, dark rim), element status looks on model enemies, a `--vfx-lineup` review flag. iGPU bench before B5: 148 fps / 1% low 132 / GPU 5.98 ms; after r1: 146 / 140 / 6.04 (bar ≥ 60 / 50 / ≤ 12). Next: r2 reactions, r3 friendly areas and pickups, r4 attack volumes and vent effects, then the §16 VFX bench and lock. Log: `reviews/2026-11-15-b5-r1.md`.
- **2026-11-15 (main session): B5 r1 accepted** (cores, status looks; bullet rim 3.5 px) and **r1b Crawler v2** accepted (primitives after the B0 concept, 296 tris; the client merges flat-colour surfaces to cut draw calls). Next: r2 reactions.
- **2026-11-15 (main session): B5 r2 accepted** (reaction bursts: shards, hex ring, blast, crack, chain, bloom; data in `presentation/reactions/`). Next: r3 friendly areas, heal / buff / crit markers, pickups. Log: `reviews/2026-11-15-b5-r2.md`.
- **2026-11-16 (main session): B5 r3** heal pickup states (spawn pop, 2P+ shared-radius ring, rising + motes) and the level-up ring burst; friendly-area element glyphs dropped (user: "element glyph unneeded"). Crit stars and buff chevrons wait on a sim event flag (tech-architect). Next: r4 attack volumes and the vent effects, then the §16 VFX bench and lock. Log: `reviews/2026-11-15-b5-r3.md`.
- **2026-11-16 (main session): B5 r4 accepted** (attack bars with a wavy core and running pulses, slam shock wall + debris, vent spawn charge, flicker / stutter, crack, smoke). Deferred to a sim signal (tech-architect): the expanding ring band, crit stars, buff chevrons. Next: the B5 lock (§16 VFX-heavy iGPU bench, grayscale + squint check). Log: `reviews/2026-11-16-b5-r4.md`.
- **2026-11-16 (main session): B5 closed** ("Cap rim, close B5"). The §16 VFX bench passes on the iGPU at 1280×800 in all three variants (base / power cut / boss: 133–134 fps, 1% low 128–132, GPU 6.64 ms; `bench.ps1 -Vfx`); the squint and colour-blind checks pass after capping the enemy bullet rim at 25% of its radius. Open for tech-architect: a presentation-only sim signal for the expanding ring band, crit stars and buff chevrons; player-VFX coverage and overdraw tooling. Log: `reviews/2026-11-16-b5-lock.md`.
