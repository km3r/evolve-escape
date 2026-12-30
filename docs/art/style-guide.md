# Style guide

Status: Approved (user, 2026-12-11) · Owner: art-director · Last updated: 2026-12-30

> **Revision 2026-12-21 (N1 Issue 18; the user's notes in [`reviews/2026-12-21-enemies-r1.md`](reviews/2026-12-21-enemies-r1.md)):** four-legged leg names (Lunger) and a machine rig row (Sentry) in §14; mini-bosses and bosses up to 8 flat colours (Warden) in §18 #6 and §0; §18 #11 follows §14.

> **Revision 2026-11-24 (N1 Issue 1 gap fill; approved with the whole doc by the user 2026-12-11):** player hexes synced to `palette.json` (Q-116); four new strain hexes and pictograms (§5, §11); Biome 1–3 palette rows with hexes and lint limits (§13); rig standards for players, creatures and boss part rigs (§14); the overdraw reading (§16); the icon standard (§17); **the lint thresholds for `assetgen lint`, each with its data home (§18)**. Budgets per class: `pipeline.md` §5. Death/spawn grammar and `vfx_` naming: `vfx-language.md` §7–§8. Folded in: outline width 0.05 u (§2) and the Q-124 obstacle exception (§3).

> **Revision 2026-11-13 (M3 playtest F19, F06, F22, F11; C2, C7, C11 approved):** telegraph vs attack is now its own rule in [`vfx-language.md`](vfx-language.md) (Proposed): an outline warns, solid light hurts. It **replaces §7's "last 6 frames flash white"** with an edge-only final beat. Vent damage stages, the Lockdown core's sealed/open states and the heal pickup are in [`asset-list.md`](asset-list.md) (Proposed). §3, §5, §7 and §9 below point to them.

> **Revision 2026-11-04 (user's direction, after the first three AI blockouts):** "Let's make the style more minimalist, with a more animated look." Read as an animated-film / cartoon look, not more literal animation. The faceted low-poly look is replaced by **minimalist cartoon** (§0). The camera, the readability hierarchy and the reserved colors are unchanged. The Bulwark, Brute and Railgun blockouts predate this revision and don't match it (busy textures, many small parts, muddy on the dark floor); regenerate them before they can join the golden set.
> **Revision 2026-11-04 (M1 playtest, C3; user's direction):** "make the models more minimal, less polygons (can redo the already created ones when we do a larger batch)". Even fewer shapes and much lower triangle budgets (character 2,000, heavy enemy 1,000, weapon 300; `pipeline.md` §5, `classes.json`), and a tighter `concept` prompt. **Bulwark, Brute and Railgun are regenerated in the next larger asset batch, not now**; until then they stay as placeholders and can't join the golden set.

Low-poly 3D, top-down camera (Q-004). Art follows pillar 1, **chaos you can read**: on one shared screen with four players and a full crowd, everyone can tell *me / my friends / enemies / enemy bullets / my bullets / pickups / hazards / ground* at a glance. Hex values and numbers here are `(proposal)` until a camera test and the iGPU bench (§16) confirm them.

**Look in one line:** minimalist 3D cartoon: a few big, smooth, exaggerated shapes in flat colors with a toon ramp and dark outlines; clean institutional lab environments; one reserved hostile color.

---

## 0. Look: minimalist cartoon (revised 2026-11-04)
Low-poly in budget (§5 of `pipeline.md`, cut again 2026-11-04 for a more minimal look), but the polygons should not show: the target is a stylized animated-film look, not a faceted one.

| Rule | Do | Don't |
|---|---|---|
| Shapes | 3–6 large primary shapes per asset; the smallest shape ≥ ~1/8 of the asset's height (≈ 6 px at max zoom) `(assumption)` | straps, buckles, panel lines, greebles, thin parts |
| Proportions | exaggerate what reads from 60° above: big heads, shoulders and hands on characters; one oversized signature part per enemy archetype (e.g. the Brute's club arm ≥ 1.5× its torso width) | realistic proportions; detail placed on the front only (the camera mostly sees tops and backs) |
| Color | **2–4 flat colors per asset + 1 accent** (enemies: the hostile accent; characters and implants: the strain or character accent); mini-bosses and bosses up to 8 in total (§18 #6). Colors are blocked per shape, not painted | gradients, noise, stone/fabric/metal texture, baked AO or highlights |
| Value | each asset has one clear light/dark split in grayscale, and its silhouette clears the floor by the §3 L* ranges | mid-gray on mid-gray (the first blockouts were muddy on the dark floor) |
| Surface | smooth normals, rounded forms; hard edges only where a prop or weapon really has a corner | visible facets, flat-shaded triangles |
| Shading | smooth toon ramp (§2): 2–3 bands, soft band edge, rim light | specular, realism, PBR textures |
| Outlines | dark outline on **players, enemies, bosses and held/orbiting weapons** (§2) | outlines on ground, props, projectiles or VFX |
| Faces | simple flat shapes (dot or slit eyes, a mouth only if it reads); enemy eyes are the hostile accent | modeled detail, teeth, wrinkles |

---

## 1. Camera (proposal; needs the user's OK before any modeling)

| | **A: Orthographic, 60° pitch** (recommended) | B: Narrow perspective, FOV ≤ 20°, 60° pitch | C: Wide perspective, FOV 45° (the spike's camera) |
|---|---|---|---|
| Size at the top vs. the bottom of the frame | identical | top ~19% smaller | top ~39% smaller |
| Minimum-height rule (below) | one number, true everywhere | measured at the top edge | measured at the top edge, so bottom-edge players are drawn ~1.6× larger than needed and the frame shows less arena |
| Telegraph shapes (circles, cones) | true shape everywhere | slightly skewed | visibly skewed, so cones get misread |
| Depth and height feel | flatter, so it relies on shadows, rim light and parallax-free height cues | a little parallax | the most parallax |
| Zoom control | `Camera3D.size` | distance | distance |

Recommendation: **A**. B is the fallback if A looks too flat in a side-by-side camera test (it's one property in the spike).

| Setting | Value (proposal) |
|---|---|
| Projection | Orthographic, `keep_aspect = KEEP_HEIGHT`, so `size` = the visible vertical extent in world units |
| Pitch | **60°** down from horizontal (test 55–65°). 90° hides silhouettes; 45° lets props and enemies hide the ground and its telegraphs |
| Yaw | Fixed; screen-up = world −Z. It never rotates, so stick directions always match the screen |
| Framing | Fits the bounding box of every player plus revive markers, with a 4 u margin, eased over ~0.3 s |
| Closest zoom | `size` 18 u (player ≈ 76 px tall at 800p) |
| **Max zoom-out** | `size` **28.6 u**, set by the **minimum on-screen player height: 48 px at 1280×800** |
| Hard wall (Q-059) | At max zoom, players can't move past a frame inset of 5% per side (assumption; keeps them out from under the HUD corner panels). The wall moves with the camera |

**How the minimum height is defined.** It is the projected screen height of the standard character (1.7 u tall, 1.0 u wide), which is `1.7·cos60° + 1.0·sin60° ≈ 1.72 u`. Then `size = 1.72 × 800 / min_px`.

| Min player height at 800p | `size` (u) | Visible ground at 16:10, W × D (u) | Same player at 1080p |
|---|---|---|---|
| 56 px | 24.5 | 39 × 28 | 76 px |
| **48 px** (decided, Q-066) | **28.6** | **46 × 33** | **65 px** |
| 40 px (absolute floor) | 34.3 | 55 × 40 | 54 px |

- At 48 px, the smallest swarm enemy is about 29 px, an enemy bullet is ≥ 10 px (≥ 0.4 u across), and a telegraph edge is ≥ 3 px (≥ 0.11 u).
- **Arenas that must fit one frame are at most ~46 × 33 u** (16:10 is the binding aspect; 16:9 screens show extra floor at the sides). The spike's 64 × 40 arena doesn't fit; see the report to `level-boss-designer`.

## 2. Shading

| | A: Flat Lambert + palette (the spike) | **B: Smooth toon ramp + in-shader rim + hull outlines** (recommended) | C: toon + a screen-space outline post-pass |
|---|---|---|---|
| Look | plain, a bit "programmer art" | cartoon, readable, consistent | best edges |
| Cost on the iGPU | lowest | rim is a fresnel term in the same pass; the outline is a second (inverted-hull) pass per mesh | a full-screen pass; bench it first |
| Separation from the ground | value only | value + a bright rim + a dark line | value + rim + a dark line |

- **B everywhere.** Smooth vertex normals, 2–3 light bands from one shared ramp with a slightly soft band edge, color from the palette atlas (`pipeline.md`), no specular. No faceted/flat-shaded look (revised 2026-11-04).
- **Outlines (revised 2026-11-04):** inverted-hull dark outlines on **players, enemies (crowds included), mini-bosses, bosses and held/orbiting weapons**. Color near-black, tinted cool (`#14121A`, proposal), never the hostile red or a player color. Width is **0.05 u in world units** (user, 2026-11-04; constant at any model scale, ≈ 2–3 px at max zoom; `outline.gdshader`, `enemy_outline.gdshader`, presentation `outline`). For crowds the hull is a `next_pass` on the archetype's MultiMesh material: +0 MultiMesh nodes, +1 draw and ~2× vertices per archetype; the iGPU bench (§16) confirms it. Fallback if it fails: swarm-class enemies drop the outline and keep the rim. Ground, props, projectiles and VFX never get outlines (the dark rim belongs to hostile shapes, §4).
- **Lights:** one directional light with shadows (players, enemies, large props). Projectiles and VFX don't cast shadows. Dynamic point lights ≤ 8 (muzzle flashes, power-cut lamps). Airborne things (hovering drones, lobs, leaping Slammers) get a **blob shadow** right underneath, which is the main height cue.
- **No bloom dependency:** glow is off by default (iGPU), so emissive colors must read without it.
- **Occlusion:** in playable space, props are ≤ 1.2 u tall; walls on the camera side (screen-bottom) are low or fade out. A player behind geometry shows an X-ray silhouette in their player color.

## 3. Readability hierarchy in 3D
Value is CIE L* (0–100), measured on a grayscale screenshot.

| # | Layer | Value (L*) | Saturation and color | Lighting | Edge | Draw order | Height cue |
|---|---|---|---|---|---|---|---|
| 1 | **Enemy attacks and hazards** | core 85–100, rim 10–20 | high; **reserved hostile red** | `unshaded`, emissive, `fog_disabled` | hard bright edge + dark rim | **on top of everything**; telegraph edges draw over characters | landing marker + blob shadow for lobs |
| 2 | **Players** | 60–80 | body ≤ 50% saturation; the player color shows only on ring, rim and outline | toon + player-color rim | dark outline + ground ring | above all player VFX; X-ray when occluded | ground ring |
| 3 | **Enemies** | 35–55 | ≤ 40%, plus one emissive hostile accent (eyes or lights) | toon + rim | silhouette + dark outline | normal | blob shadow when hovering |
| 4 | **Player projectiles and VFX** | 50–75 at 80% default opacity | element color in the core, owner color in the trail | `unshaded`, alpha blend (not additive: four players' additive stacks blow out to white) | **never a dark rim** | below enemy bullets and telegraphs | — |
| 5 | **Pickups** | 70–85 (heal ~97) | reserved pickup gold; white (heal: white + soft teal accent, `asset-list.md` §3) | lit + emissive accent | unique silhouette | above the ground | bob 0.15 u at 1 Hz; currency spins, heal doesn't (it breathes) |
| 6 | **Ground and decoration** | ground 15–35; decoration within ±8 of the ground; **solid obstacles (walls, pillars, cover) 55–85** (Q-124: Containment cream `#C9C0AE`, L* ~78) | ≤ 25% | toon, no specular, flat colors; large-scale tile or panel pattern only, no high-frequency texture | none | bottom | — |

- **Obstacle exception (Q-124, decided 2026-11-15):** solid obstacles may be light so walls read as solid. They are props, not floor: no outlines, no emissive, and at max zoom with a full 4P crowd the squint test must still find players, enemies and attacks first. Floor-level decoration keeps the ±8 band.

**Grayscale and squint test** (every new asset and every VFX; pass/fail): run at max zoom with 4 players, the maximum enemy count and a full VFX load. **Pass** = in grayscale and blurred (squinting), a fresh viewer can point to (a) every enemy attack, (b) their own character, (c) the enemy mass, and (d) pickups, each within ~1 s. Any failure blocks the asset.

## 4. Hostile vs. friendly ground effects (the edge rule)
Friend and foe are told apart by **edge and shape first**, hue second, so it still works in grayscale and for colorblind players.

| | **Hostile** (anything that can hurt a player) | **Friendly** (player-made areas, auras, patches) |
|---|---|---|
| Edge | **hard, crisp, bright line ≥ 3 px at max zoom with a dark outer rim** | **soft feathered edge**, no line (optionally a thin dashed line in the owner color, ≤ 1.5 px) |
| Fill | hostile red, translucent; a telegraph fill grows toward the impact (≤ 0.28, no stripes); live hazards have diagonal stripes; the hit itself is solid (`vfx-language.md`) | ≤ 35% opacity element tint (no glyphs: user, M6 B5 r3 "element glyph unneeded") |
| Shape | angular allowed, with tick marks or notches | rounded, blobby only |
| Motion | telegraph: the fill shows the time to impact; persistent hazard: stripes crawl slowly inward | slow drift or swirl outward |
| Draw order | on top; never covered by anything | under enemies and players; never over a hostile shape |
| In grayscale | a bright line with a dark rim | a soft gray smudge |

- The rule follows **who gets hurt**, not who made it. Arena floods, gas-tank blasts, laser grids and live floors are hostile. Spitter pools are hostile. Player acid, spores, Frostbite patches and heal zones are friendly.
- Mid-fight arena changers (floods, live floors) sit at ground level, so telegraphs always draw above them.

## 5. Color system
### Reserved colors
| Use | Color (proposal) | Rule |
|---|---|---|
| **Hostile** | hot red-magenta `#FF2D55`, white-hot center, dark rim `#1A0A10` | only enemy attacks, hazards, enemy accent lights, elite rings. Never on players, elements, pickups or biome lighting |
| Pickups | gold `#FFC83D` (currency), white (heal `#F4FFFA` with teal `#5FD6C0` accent; reroll) | only pickups. Heal is never red (reserved; a red cross is also a protected emblem) |
| Non-elemental player hits | white `#F2F2F2` | — |

### Player colors (input for `ui-ux-designer`, who owns player identity)
| Slot | Color (Q-116 (a), decided 2026-11-14; data: `presentation/palette.json` `players`) | Shape on the ring (ui-ux's markers) |
|---|---|---|
| P1 | blue `#4D88FF` | ● |
| P2 | amber `#FFB020` | ▲ |
| P3 | mint `#80FFD4` | ■ |
| P4 | lavender `#E7C2FF` | ◆ |

The ring is a soft circle under the character with the shape marker at its front, pointing the aim direction. Shape carries identity when hues collide (duplicate characters are allowed, and the player color carries identity). The colour-blind check is the `palette.json` `lint` (ΔE2000 ≥ 15 per pair in normal and simulated deutan/protan/tritan vision, a luminance ladder ≥ 0.10 apart); the old proposal hexes failed it.

### Elements: color + shape + motion
| Element | Core color (proposal) | Shape (projectiles, glyphs) | Motion | Status look on an enemy (shader, §10) |
|---|---|---|---|---|
| Thermal | orange `#FF7A1A` | teardrop / flame | flickers, embers rise | orange glow climbing from the feet, flicker |
| Cryo | ice `#9FE8FF` | hexagonal shard | still, sparkles | frost on the top surfaces; **freeze = pale ice shell + animation stops** |
| Shock | yellow-white `#FFF05A` | zigzag / bolt | jitters, strobes ~8 Hz | yellow strobe + small vertex jitter |
| Toxic | acid green `#9BE03A` | droplet cluster / bubbles | slow drip, bubbles fall | darkened body, slow green spot pulse |

- Luminance steps (Shock > Cryo > Toxic > Thermal) and distinct **motion** keep the elements apart in grayscale and for colorblind players. Colorblind modes (global, Q-043) remap the hues; shape and motion never change.
- **Dual-element Evolved weapons:** the core takes the first element's color and shape, with a halo in the second element's color.

### UI build icons: strain chips and shape families (art-owned; ui-ux §21, 2026-11-16)
| Strain | Chip fill | Pictogram (ink `#10141A` on the fill) |
|---|---|---|
| Cryo | `#9FE8FF` | shard |
| Volt | `#FFF05A` | coil |
| Myo | `#FF8FA3` | fibre |
| Neural | `#C49BFF` | neuron (soma + branching dendrites; never a plain X) |
| **Pyro** | `#FF7A1A` | **vent**: a rounded grille, 3 horizontal slats, one wavy heat line above (never a flame: that is the Thermal element glyph) |
| **Toxin** | `#9BE03A` | **canister**: an upright capsule with one drop falling from its base (never bubbles: Toxic's glyph) |
| **Hive** | honey brown `#B98B57` | **drone**: an oval body with two round wings and a short sting (no hexagons: hexes mean Cryo and the reaction frame) |
| **Cardio** | plum wine `#B86A9A` | **pump**: a two-chamber heart shape with one tube out of its top (never a cross, never red) |
- Confirmed 2026-11-16 (first four). Cryo/Volt share the Cryo/Shock element hues on purpose; the filled chip vs the bare glyph separates them. **Pyro and Toxin follow the same rule** (Thermal and Toxic hues). Values live in `game/content/base/strains/*.json`; `palette.json` `buildLint` gates them (ΔE2000 ≥ 12 normal, ≥ 5 deutan/protan/tritan, ≥ 4.5:1 vs ink).
- **New hexes, hand-checked (assumption until `validate` runs on the data):** Hive is a low-chroma brown, L* ~61, so it stays ΔE ≥ 15 from P2 amber and pickup gold (a lighter tan measured ~12 vs P2). Cardio is a plum, hue ~340°, L* ~55, so it stays ~20 from hostile `#FF2D55` and ~18 from Myo pink; it is the darkest chip (contrast ~4.9:1 with ink, the floor is 4.5). Closest strain pairs: Toxin–Volt ~17 (normal; lightness carries it under CVD), Hive–Pyro ~16. If `buildLint` fails one, move its L* first, not its hue.
- **Shape families never overlap:** element = bare pictogram in element colour · reaction = pictogram in a hex frame · strain = solid filled pill + ink pictogram · family = white pictogram in a white price-tag outline (firearm bullet, melee blade, bio leaf, tech gear) · mode = badge + word · serum/implant/item = white icons · pairing "fits" = two hollow rings joined by a bar. ★ = strain set only; solid circles stay reserved for P1.
- Pictograms are drawn vector shapes (`game/client/src/Ui/BuildIcons.cs`), never font glyphs; minimum 2 px stroke at 22 px.
- TBD: Neural chip vs P4 violet once Q-116 settles; the "feeds" ▲ vs P2 ▲ collision (ui-ux §21.8).

**Reaction pictograms** (inside the two-colour hex frame; 22–26 px; unit square, centre 0.5,0.5; keep inside r ≤ 0.32; strokes ≥ 2 px, gaps ≥ 0.08 so they survive at 22 px). Data: `glyph` per reaction in `reactions.json`; an unknown name falls back to the current spark.

| Reaction | `glyph` | Geometry | Colour |
|---|---|---|---|
| Shatter | `shards` | filled rhombus (0.5,0.2)(0.7,0.5)(0.5,0.8)(0.3,0.5) cut into 3 pieces by two 2 px card-colour (`#1b2029`) cracks from (0.5,0.5) to (0.36,0.34) and to (0.62,0.7) | white |
| Combust | `burst` | 8 rays, 2 px, from r 0.1 out to r 0.32 (N/E/S/W) and r 0.22 (diagonals); hollow centre, no fill (never a ★) | long white, short thermal |
| Conduct | `hops` | 3 filled diamonds (half 0.07) at (0.22,0.66)(0.5,0.66)(0.78,0.66), joined by two 2 px arches peaking at y 0.34; no ovals (never ⛓) | diamonds white, arches shock |
| Thermal shock | `split-shield` | shield (0.28,0.24)(0.72,0.24)(0.72,0.5)(0.5,0.8)(0.28,0.5) split at x 0.5 by a zigzag; halves pulled ±0.05 apart, both filled | left thermal, right cryo |
| Overload | `pulse` | filled diamond core (half 0.08) + arcs r 0.18 and r 0.3, each ±40° around left and right: "((◆))"; never full rings | core and inner arcs white, outer shock |
| Frostbite | `frost-drop` | filled drop: tip (0.5,0.2), widest x 0.34–0.66 at y 0.52, bottom = 3 icicle teeth (0.36,0.62)(0.42,0.8)(0.5,0.64)(0.58,0.8)(0.64,0.62) | toxic body, white teeth band ≥ 2 px |

## 6. Projectile rule (settles the review's projectile-color disagreement)
- **Element = core color + core shape. Owner = a thin trail or outline in the player color** (≤ 25% of the projectile's screen area). Non-elemental cores are white. A per-player tint alone would hide the element, which makes reactions and cross-player combos unreadable.
- **Player projectiles:** ≤ 0.7× the smallest enemy bullet, no dark rim, alpha blend.
- **Enemy bullets:** camera-facing quads with a white-hot center, hostile red body and a ~3.5 px dark rim (user, B5 r1: "up the black trim a little"; was 2 px), never more than 25% of the bullet's radius on screen (B5 lock: at max zoom the rim thins so the red body stays readable). Shapes are **orb** (standard), **pill** (fast) and **large orb** (heavy), and only enemies use them. Enemy beams: a thin hostile sight line during the telegraph, then a thick hard beam.
- **Setting: "Player VFX opacity"** 25–100%, default 80% (global, Q-043). It applies to player projectiles, areas and auras. It never applies to telegraphs, enemy bullets or player rings.

## 7. Telegraphs, bullets and wave modifiers
- Telegraph decals and enemy bullets use `render_mode unshaded, fog_disabled` and are emissive, so **fog and power-cut modifiers never dim them**. Telegraph edges use `depth_test_disabled` with the top render priority.
- **Telegraph shapes:** circle (slam), cone/arc (sweep), line/rect (lunge, sniper), expanding ring (shockwave), landing marker (lob: a circle with a shrinking inner ring). The edge appears at full strength on frame 0 and a progress front shows the time to impact. Timing follows the brief (Normal ≈ 30 frames, floor 24).
- **Telegraph vs attack (revised 2026-11-13):** see [`vfx-language.md`](vfx-language.md). An outline on the floor warns; solid white-hot light with some height is the hit. The last 6 frames now brighten and widen **only the edge** (the old whole-area white flash made the warning brighter than the hit). Stripes mean live floor only.
- **Power cut:** dims the lit layers (ground, props, enemy bodies). Enemy accent lights, player rings, player rims, telegraphs and bullets stay emissive. Enemies are harder to see, but their attacks never are.
- **Fog:** affects the ground, props and enemy bodies. Its density is capped so enemy silhouettes keep ≥ 15 L* contrast against the ground within 12 u of any player. It never affects layers 1–2.
- **Alarm modifier:** a white/amber rotating light, never a hostile-red flood.

## 8. Enemies, elites and the Director's copies
- **Size classes** (relative to the player's height): swarm 0.6–0.8× · mid 1.0–1.3× · heavy 1.5–2× · mini-boss 3–4× · boss ≥ 5×, and it must fit the max-zoom frame. Each archetype gets a silhouette from above that reads by shape alone at 30 px.
- **The hostile accent:** every enemy has at least one emissive hostile-red feature (eyes, visor, lamp). In grayscale, friend vs. foe reads by silhouette and size; in color, by that accent.
- **Elites:** 1.2× scale, a notched hostile ground ring, and a trait shown by a **shader overlay only** (so elites stay in their archetype's MultiMesh):

| Trait | Overlay |
|---|---|
| armored | dark plated bands, metallic rim |
| hasted | stretched speed smear behind it, faster animation |
| regenerating | white "+" motes rising, slow pulse |
| splitting | glowing seam lines |
| shielded | smooth fresnel bubble (not hexagonal; hexes mean Cryo) |
| explosive | pulsing hostile-red core, faster near death |

- **The Director's copies of player builds:** player silhouettes in the **enemy material** (dark desaturated body, hostile-red emissive seams, glitch flicker), a notched hostile ring instead of a player ring, and **enemy bullet shapes and colors**. An element may show only as a small inner tint. They never use a player color.
- **Enemy Turret vs. player turret:** the enemy version is angular, dark, with a hostile-red emitter on a notched ring. The player version is rounded, sits on a soft owner-color base ring and glows in friendly colors. They need different names too (combat-designer).

## 9. VFX language (summary; `vfx-language.md` later)
| Meaning | Shape | Color | Motion |
|---|---|---|---|
| Danger: telegraph | hard rimmed outline, see-through fill (≤ 0.28) | hostile red, hot edge | progress front; the edge widens in the last 6 frames (`vfx-language.md`) |
| Danger: attack | solid shape with height; stripes only for live floor | white-hot core, hostile-red sheath | 10-frame strike, or a shimmering beam / band while it lasts |
| Cancelled attack | the outline only | gray | fades and shrinks over 8 frames |
| Heal | "+" crosses, soft motes | white + soft teal | rising, slow |
| Buff | upward chevrons, ring around the feet | owner color | spins once, ≤ 0.5 s |
| Debuff (on a player) | downward chevrons | desaturated gray-purple | sinks |
| Shield | smooth bubble | pale white-blue fresnel | still |
| Crit | 4-point star burst, bigger number | white-gold | 2-frame pop |
| Level up (in wave) | ring burst at the feet | owner color | ≤ 0.5 s; never covers the character |
| Spawn / death | rises out of the floor, lights come on last / lights die first, sinks to ground value | see `vfx-language.md` §7 | — |
| Reactions | Shatter: angular shards outward · Combust: round blast + ring · Conduct: chain lines between targets · Thermal shock: crack decal + falling plates · Overload: expanding hex EMP ring · Frostbite: a friendly-style patch | the pair's element colors | ≤ 0.5 s except Frostbite's patch |

## 10. Statuses on crowds
No status icons on crowd enemies (100+ icons are unreadable). Statuses are **shader states** driven by per-instance data (§15), each with a motion cue (§5). Pips and icons appear only on elites, bosses and players.

## 11. Implants (Q-057: one kit piece per strain per body slot, 8 × 4 = 32)
- **Arms** pieces are one mirrored pair. Pieces mount on standard sockets of the shared player rig (`pipeline.md`), with a per-character socket scale, so one piece fits all ~20 characters.

| Slot | Mounts at | Reads from 60° at 48 px? | Rule |
|---|---|---|---|
| **Head** | crown / face | **yes**: the top of the head faces the camera | may grow the silhouette up to +20% (horns, domes, visors); emissive eye or lens |
| **Torso** | back and shoulders | **yes**: the back is the biggest surface seen from above | the largest piece (tanks, spines, vents); carries the set-bonus glow |
| **Arms** | shoulders and forearms | partly, as width | must change the silhouette width (pauldrons, bulk); no wrist-sized detail |
| **Legs** | hips and thighs | **weakly**: hidden by the torso and crowds | a hip-level silhouette, plus a motion cue: a strain-tinted dash trail and footstep decal |

| Strain | Motif | Accent strip (never hostile red; emissive `pal_master` swatch) | UI chip (§5) |
|---|---|---|---|
| cryo | frosted glass tubes, coolant tanks | ice blue `cryo` `#9FE8FF` | `#9FE8FF` |
| pyro | heat vents, glowing grilles | orange `thermal` `#FF7A1A` | `#FF7A1A` |
| neural | cranial wiring, lenses | white-cyan `neural` `#CFF6FF` | `#C49BFF` |
| myo | muscle bulk, armor plates | flesh tan (body); accent as built in B1b (`art-src/` kit spec) | `#FF8FA3` |
| hive | rounded cells, chitin, drone ports (no hex pattern: hexes mean Cryo) | honey `#B98B57` body, accent `ochre` `#B08A4E` lit | `#B98B57` |
| cardio | pumps, blood bags, tubes | plum wine `#B86A9A`, **never emissive** (a glowing wine-red reads as hostile); the 2/3-set glow uses white `light` on the tubes instead | `#B86A9A` |
| toxin | canisters, drip hoses | acid green `toxic` `#9BE03A` | `#9BE03A` |
| volt | coils, capacitors | yellow `shock` `#FFF05A` | `#FFF05A` |

- New `pal_master` swatches for these (add as a new row, v3; existing UVs never move): `honey` `#B98B57`, `plum` `#B86A9A` (both non-emissive). Data home: `tools/assetgen/data/palettes/master.json`.

- **Set bonus visuals:** the 2-set makes the accent strips glow; the 3-set adds a slow pulse. It reads as "this build is complete".

## 12. Weapons and Evolved weapons (Q-057: unique models)
- **Weapon display (decided, Q-067: mixed):** **auto weapons orbit** the character at fixed orbit sockets (Brotato-style); **aimed and hybrid weapons are held** and point where the player aims. With more than two aimed weapons, extras mount on shoulder/back sockets that also rotate to the aim direction (proposal). Orbiting handles slot counts other than 4.
- A weapon is ~10–15 px at max zoom, so **model detail is invisible in play.** Keeping an Evolved weapon readable when tiny:
  1. **Silhouette:** 1.25× a base weapon, with one bold unique outline shape.
  2. **Kitbash grammar:** keep one recognizable shape from each parent and add one new signature part.
  3. **A signature emissive part** in its element color(s).
  4. **Identity through VFX:** each one gets a unique projectile, beam or area signature, which carries the identity in play.
  5. **Full detail where it can be seen:** shop cards, the inspect view and recipe reveals render the model at 256 px.
- Melee swings, drones and deployables are bigger on screen, so they get the upper end of the triangle budget.

## 13. Biome palettes
Saturation is measured as CIE chroma C* (not HSV), so the lint can check it. Each biome is one `pal_master` row (8 swatches, tagged with the biome) in `tools/assetgen/data/palettes/master.json`; the floor colours go in `presentation/kits/<biome>.json` `floor` (as Containment's do). Enemy biome variants are palette rows too (§8). Biome 2–3 hexes are first picks: the user confirms them at each biome's golden-slice anchor review.

| Biome | Ground: hex, L*, C* max | Floor seam | Solid obstacles (§3 exception) | Props / trims | Accent (lighting tint, small emissive spots) | Avoid |
|---|---|---|---|---|---|---|
| Containment (built) | `#373E42` cool concrete panels, L* ~25, C* ≤ 8 | `#2B3134` | `cream` `#C9C0AE` (L* ~78) | `teal` `#4F807C`, `teal-dark`, `steel` | cold fluorescent white (light colour only; no emissive swatch) | red alarm floods |
| Overgrown Labs | `moss` `#2F3A2C`, L* ~23, C* ≤ 15 | `moss-seam` `#242D22` | `bone` `#B9B39A` pale growths (L* ~72) | `olive` `#55664A`, `umber`, `tile-grey` `#7E8378` (broken tile) | `spore-violet` `#7A6C9E` (L* ~49, C* ~30) | saturated green or acid yellow (Toxic must pop); enemy variants here avoid `mutant` `#7D6A8F` as a main body colour (too close to the accent) |
| Core | `core-steel` `#232D3A`, L* ~18, C* ≤ 12 | `#1A222C` | `steel-light` `#8FA6B8` (L* ~67) | `steel`, `steel-mid`, gunmetal `grey-dark` | `reactor` `#7FA8B8` (L* ~66, C* ~16) | bright cyan-white (reads as Cryo), orange/red reactor glow (surges are hazards, so they use hostile grammar) |

- **Accent guardrail (roadmap; lint §18 #13):** every biome accent and emissive swatch is ΔE2000 ≥ 15 from the 4 player colours, the 4 element colours and the reserved hostile and gold. Hand-checked on the two proposals (assumption): `reactor` vs Cryo ~16 and vs P1 ~18; `spore-violet` vs P1 is the closest pair (~14–19 depending on the blue-region term), so confirm it with the lint before the Biome 2 anchor and lower its chroma if it fails.
- Accent area: emissive spots ≤ 3% of the visible floor (assumption); the rest of the accent is light colour, which fog and power cuts may dim (layers 1–2 never dim, §7).

## 14. Animation and rig standard
| Class | Method (as built in M6) | Minimum states |
|---|---|---|
| Players | skinned on **one shared 13-bone biped** (`tools/assetgen/blender/rig.py`, Q-120 (b)) | built: idle, run, dash, hit, down, revive. Still to add: spawn-in, victory, shop idle. 30 fps; no clip frame below the floor |
| Enemies | a small **creature or machine skeleton** per archetype (`blender/rig_enemy.py`; a machine with no moving parts needs none), posed procedurally by presentation `creature` (walk, turn, lean, flinch, attack poses), one node per enemy. VAT + MultiMesh stays the fallback if a Deck bench needs it (`docs/tech/performance-baselines.md`) | walk, wind-up pose held for the telegraph, attack, flinch. Hit flash, spawn and death are shader effects (`vfx-language.md` §7) |
| Mini-bosses, bosses | **part rig** (ADR-0004): rigid named parts driven by channels; skinned only for organic bosses, then bones follow the creature grammar | per spec; every attack has a wind-up pose ≥ its telegraph; the states in the boss's asset-list entry |

**Node and bone names (the contract ADR-0004's part rig and the presentation data rely on).** Lowercase; the `assetgen lint` sockets check (§18 #10) fails a `.glb` whose names don't match its class.

| Rig | Names | Rules |
|---|---|---|
| Player biped (fixed) | `root`, `hips`, `spine`, `chest`, `head`, `thigh.L/R`, `shin.L/R`, `upperarm.L/R`, `forearm.L/R` (13) | exactly these; implants mount by bone (head → `head`, torso → `chest`, arms → `upperarm.*`, legs → `thigh.*`); per-character offsets and `implantScale` live in presentation data |
| Creature (enemies) | `root` + `<part>[_<side><index>]`: part ∈ `spine`, `head`, `jaw`, `tail`, `leg`, `arm`, `wing`, `sac`, `body`; side `L`/`R`; index 0 = front. Four-legged creatures may instead name their legs `leg_FL`, `leg_FR`, `leg_HL`, `leg_HR` (front/hind, left/right) | e.g. Crawler `leg_L0`…`leg_R2`, Lunger `leg_FL`…`leg_HR` (review enemies-r1, 2026-12-21), Brute `arm_L`, `spine`. Index may be dropped when a side has one. ≤ 16 bones swarm, ≤ 24 mid/heavy (assumption) |
| Machine (enemies) | `root` + `<part>[_<side><index>]`: part ∈ `base`, `body`, `mast`, `turret`, `barrel`, `dish`, `leg`, `lamp`; side `L`/`R`/`C` (centre, for tripods); index 0 = front. Plus `sock_<name>` (empty attach point, no side) | Turret and pylon robots (review enemies-r1, 2026-12-21): e.g. Sentry `base`, `turret`, `barrel`; Shield Projector `body`, `dish`, `leg_L`, `leg_R`, `leg_C`. Index may be dropped when a side has one. Bone limits as for creatures. A machine with no moving parts (e.g. Sniper Drone) may ship as a single rigid node with no skeleton |
| Boss part rig | `<role>[_<n>|_<name>]`, role from: `body` (the moving root part), `core`, `head`, `leg`, `arm`, `petal`, `shell`, `lamp` (hostile emissive accent), `eye`, `weak` (weak point lit in the vulnerable window), `sock_<name>` (empty attach point, e.g. `sock_muzzle_0`, `sock_beam`) | Built ones conform: Lockdown `core`, `petal_0..3`, `lamp_0..3`; Warden `body`, `leg_0/1`, `arm_ram`, `arm_baton`. Every part is its own node with **scale 1 applied, pivot at its hinge, and the rest pose = channel value 0** (closed, neutral, standing). Hostile glow sits on separate `lamp_*`/`eye_*` nodes so a channel can switch it off (lights die first, `vfx-language.md` §7). Names are unique; ≤ 24 rig nodes (assumption) |

- The **channel map** (which node moves on which channel, the property, axis and range) lives in the boss's presentation entry (ADR-0004), never in code; art guarantees only the names, pivots and rest pose above. A new boss brief lists its node names before modelling.
- Weapons: ranged weapons carry `sock_muzzle` (proposal; today the muzzle offset is presentation data, so the lint only warns until the client reads the socket).

## 15. Per-instance data for crowds (input for `tech-architect`)
A MultiMesh instance has COLOR + CUSTOM (8 floats) next to its transform. Proposed layout:

| Field | Range | Packing (proposal) | Drives |
|---|---|---|---|
| Animation time | 0–1 normalized | CUSTOM.r | VAT sampling; CPU-driven so freeze, haste and clip changes work (the spike uses global `TIME`, which can't freeze) |
| Clip index, elite trait (0–6), shielded, marked, palette/variant row (0–15) | small ints and flags | CUSTOM.g as an integer bitfield (< 2²⁴) | VAT row, trait overlay, bubble, "marked for allies", biome variant without a new mesh |
| Hit flash | 0–1 | CUSTOM.b | 2-frame flash |
| Dissolve (spawn/death) + wind-up glow | 0–1 each | CUSTOM.a (two 12-bit halves) | spawn-in, death, body glow synced to the telegraph |
| Burn, chill (1.0 = frozen), jolt, corrode | 0–1 each | COLOR.rgba | status shader states (§10) |

If more is needed, add a per-instance data texture indexed by `INSTANCE_ID`. The final layout belongs to tech-architect.

## 16. Player VFX budget and the iGPU bench (before locking VFX)
- **Player-VFX screen coverage ≤ 20%** of pixels (assumption to test). When over budget, the newest player effects spawn at reduced opacity, the oldest persistent ones fade, and repeated hits merge. Enemy telegraphs and bullets are exempt and always draw on top.
- **Bench before any VFX is locked** (integrated GPU, 1280×800, the spike's pessimistic Deck proxy). Scene: 4 players, each with 4 VFX-heavy weapons (2 auras, 1 beam, 1 spray), 300 enemies with statuses on half of them, 2,000 player projectiles, ~150 enemy bullets, 8 telegraphs, 20 friendly patches, ~30 reactions/s, fog on. A second variant uses a power cut; a third uses a boss arena.

| Bar | Pass |
|---|---|
| Frame rate | ≥ 60 fps, 1% low ≥ 50 (the spike's baseline is 185 fps) |
| GPU time | ≤ 12 ms |
| Player VFX coverage | ≤ 20% at p95 (mask-render pixel count) |
| Overdraw | **≤ 10% of screen pixels over 8 layers, at p95 of the samples** (Godot's overdraw view, `bench.ps1 -Overdraw`). Deep single pixels (25+) in the middle of a crowd are not a fail (art-director's reading, 2026-11-24; the late waves measure 5–6%) |
| Readability | the grayscale + squint test (§3) passes |

- **Output:** the bench also sets the **enemy alive cap**: the highest count where both the squint test and the fps bar pass. It goes to `difficulty-designer`.

## 17. Icon standard (Q-169 (d))
| Rule | Value |
|---|---|
| Sizes | designed at **26 px**, must pass at the **22 px floor** (ui-ux); 36 px in-wave body slots; card and inspect sizes use the 256 px master |
| Grid | unit square, centre (0.5, 0.5); bare icons keep inside r ≤ 0.40; icons inside a frame (strain pill, reaction hex, family tag) keep inside r ≤ 0.32 |
| Stroke and gaps | strokes ≥ 2 px at 22 px (≥ 0.09 of the unit); gaps ≥ 0.08; no detail smaller than a stroke |
| Colour | ≤ 3 colours; white or ink plus the owning element, strain or family colour. Never hostile red, never pickup gold (except currency itself), no player colour |
| Shapes reserved elsewhere | solid ● ▲ ■ ◆ = player markers; ★ = strain set only; hexagons = Cryo and the reaction frame; two joined hollow rings = "fits" (§5 shape families) |

**Two sources (Q-169 (d), decided):**

| | A: code vectors | B: model renders |
|---|---|---|
| For | items, serums, strains, reactions, elements, families, modes, roles, body slots | base weapons, Evolved weapons, implants |
| How | drawn shapes from data by name (`glyph` fields; the glyph atlas from N1 Issue 20, `BuildIcons.cs` today); never font glyphs, never AI images | the shipped `.glb` rendered headless with the game's toon shader and outline; transparent background; one key light from the top left, no cast shadow; emissive parts lit |
| View | flat, front | weapons: side view, yaw 90°, pitch 15° (they read by profile); implants: three-quarter front, yaw 35°, pitch 20° (as worn) |
| Framing | per the grid above | the bounds' long side fills 80% of the box, centred; master 256 px, area-downsampled to 52 and 26; outline 1.5–2 px **at 26 px** (thicker in the master) |
| Files | none (data only) | `ico_<wpn|evo|imp>_<id>.png` (the 256 master; smaller sizes generated at import) |
| Checks | stroke, dHash, CVD (§18) | dHash, silhouette fill ≥ 35% of the 26 px box, file size (§18) |

- An icon sheet joins the golden set (N1 Issue 18) and every icon batch is reviewed against it.

## 18. Lint thresholds for `assetgen lint` (N1 Issue 16)
One gate per `.glb`, icon or class. **Fail** blocks the asset; **warn** shows on the review sheet (Issue 17). A failure ships only with a waiver row in `tools/assetgen/data/lint-waivers.json` (asset, lint, reason, who approved, date; new file). Numbers marked (assumption) are calibrated on the golden set in Issue 16, and any change comes back here first.

**Data homes:** `tools/assetgen/data/classes.json` (per-class budgets, `pipeline.md` §5) · `tools/assetgen/data/palettes/master.json` (swatches, `use`, `value_bands`) · `game/content/base/presentation/palette.json` (player, hostile and build-icon colours and their existing lints) · **`tools/assetgen/data/lint.json`** (new: every other threshold below). The lint reads reserved colours from `palette.json` and `master.json`, never from its own copy.

| # | Lint | Applies to | Threshold | Level | Data home |
|---|---|---|---|---|---|
| 1 | Triangles | every `.glb` | ≤ class `triangles` | fail | `classes.json` |
| 2 | Materials and textures | every `.glb` | ≤ class `materials` (`pipeline.md` §5); only `pal_*` materials; image textures only where the class allows (character body, boss if textured), ≤ class `texture` px | fail | `classes.json` (`materials`, `texture`; `materials` is a new field) |
| 3 | Size class | every `.glb` | projected screen height `P = h·cos60° + d·sin60°` within the class range ±10% (§8 classes × 1.72 u; characters: true height 1.55–1.85 u); bosses ≤ 40% of the max-zoom frame (≤ 11.4 u) | fail | `classes.json` `size` (new: [min, max] u) |
| 4 | Pivot | every `.glb` | lowest vertex y = 0 ± 0.02 u; footprint centre within 0.1 u of the origin. Facing (+Z) is checked on the review sheet, not by the lint | fail | `lint.json` `pivot` |
| 5 | Footprint vs hitbox | enemies, bosses, objectives, kit | footprint radius within ±15% of the sim radius or obstacle rect | warn (fail once calibrated) | `lint.json` `footprintTolerance`; sim sizes from content |
| 6 | Palette ΔE | flat classes / characters | flat: every material colour ΔE2000 ≤ 2 from a `pal_master` swatch, ≤ 5 colours, or ≤ 8 for mini-bosses and bosses (their material budget in `pipeline.md` §5; the Warden has 7; review enemies-r1, 2026-12-21); characters: ≥ 98% of texels ≤ 3 from a swatch | fail | `lint.json` `palette`; swatches in `master.json` |
| 7 | Reserved hues | every asset, UI tokens | `hostile` swatch only on classes in its `use` (enemies, bosses, hazards); on other models every **emissive** colour is ΔE2000 ≥ 20 from `#FF2D55` and every other colour ≥ 15; UI chip and token colours ≥ 15 (Myo `#FF8FA3` ~18 passes); `gold` only on pickups, others ≥ 15 from `#FFC83D`; every enemy and boss has ≥ 1 hostile emissive (swatch or `accents`); UI hazard stripes ≥ 20 from hostile (Q-167; checked by the ui-theme lint, Issue 20) | fail | `master.json` `use`; `lint.json` `reserved` |
| 8 | Value band | every model | median L* of the asset's non-emissive pixels in the grayscale lineup render (toon shader, lineup light) within its band, ±5 included: character 55–85 · enemy and boss 30–60 · weapon and Evolved 45–80 · implant 25–90 and ≥ 15 from the Baseline and Bulwark body medians · pickup 65–100 · kit floor pieces ground ± 8 · solid obstacles 55–85. Plus one light/dark split: p80 − p20 ≥ 20 L* | band fail; split warn | `master.json` `value_bands` (extend to every class; today enemies only) |
| 9 | Silhouette IoU | characters, enemies, bosses, weapons | black-fill renders from the game camera (ortho, 60° pitch) at yaw 0/90/180/270, 64 px tall, centroid-aligned; IoU = the max over the four yaws. **≤ 0.80** vs every asset in the same size class (golden set included); **≤ 0.70** enemy vs character | fail | `lint.json` `silhouette` |
| 10 | Smallest shape | models | 64 px render opened with a disc of 1/8 of its height keeps ≥ 90% of the area (§0's "smallest shape ≥ 1/8") (assumption) | warn | `lint.json` `smallestShape` |
| 11 | Sockets and names in the rig | characters, enemies, bosses, ranged weapons | the §14 names for the asset's rig row (enemies: creature or machine; a machine shipped as a single rigid node has no names to check); every node a presentation rig map references exists | fail (`sock_muzzle`: warn) | `classes.json` `required_nodes`, `node_pattern`; name patterns in `lint.json` `rig`; rig maps in presentation |
| 12 | UVs and texel density | textured classes only | UVs inside 0–1, no overlap except mirrored halves; 150–600 px per u, islands within ×2 of the median (assumption) | warn | `lint.json` `uv` |
| 13 | Biome accent | biome `master.json` rows | each accent / emissive swatch ΔE2000 ≥ 15 from players, elements, hostile and gold | fail | `lint.json` `biomeAccentMinDeltaE` |
| 14 | Build-icon colours | strains, elements | existing `buildLint`: ΔE2000 ≥ 12 normal, ≥ 5 CVD, ≥ 4.5:1 vs ink | fail | `palette.json` `buildLint` (unchanged) |
| 15 | Icon stroke | vector icons | rasterised at 22 px: strokes ≥ 2 px, gaps ≥ 1.8 px, inside the §17 safe radius | fail | `lint.json` `icon` |
| 16 | Icon dHash | every icon | 64-bit dHash of the 26 px greyscale icon; Hamming distance ≥ 12 from every other icon and from the ● ▲ ■ ◆ markers (fail below 12; 12–16 warn: shown side by side on the sheet) (assumption) | fail / warn | `lint.json` `icon.dhashMin`, `icon.dhashWarn` |
| 17 | Icon fill | render icons | silhouette ≥ 35% of the 26 px box; contrast ≥ 3:1 with the card colour | fail | `lint.json` `icon` |
| 18 | File size | every file | > 10 MB fails anywhere (ADR-0005; also in `check.ps1`). Warn above: flat-class `.glb` 512 KB · character 3 MB · boss 4 MB · icon master 48 KB · committed review JPEG 250 KB and 1280 px (Q-122) | fail / warn | `lint.json` `fileSize` |
| 19 | Name | every file | `<prefix>_<kebab-name>[_<variant>].<ext>`, prefix matching the class (`pipeline.md` §4) | fail | `classes.json` `prefix` |
| 20 | Provenance | every shipped file | a `licenses.md` row; generated assets also a `provenance.json` | fail | `docs/art/licenses.md` |

- Not lints (judged by eye on the sheet): facing, the 3–6 big shapes, style match to the golden set, the grayscale and squint test (§3).

## Review notes
- **2026-11-06 ui-ux-designer (M2 UI pass, `docs/design/ui-ux.md` §10):** M2 mechanics with no visual cue yet. Proposals keep §3–§6 (player color = thin lines only, element = projectile core, friendly = soft edge, hostile red never). Please accept, change or replace each; the UI adds no HUD for these beyond the two noted.

  | Mechanic | What the player must read | Who | Co-op concern | UI-side proposal |
  |---|---|---|---|---|
  | **Taunt Gland** aura (Bulwark, ally DR within 6 m) | "am I inside the tank's cover?" | allies (owner: where it reaches) | 2 Bulwarks allowed → 2 rings; must not read as a hazard or a Tesla aura | soft ground ring at 6 m, owner-color dashed line ≤ 1.5 px, ~20% opacity, §4 friendly edge; drawn at 2P+ only (solo has nothing to read). Allies inside get a small upward chevron on **their own** identity ring (no new widget) |
  | **Targeting Eye** focus target (120 f) | "my autos are on that one" and when it expires | owner only | up to 4 focus targets at once; must not look like the Flare mark halo (everyone reads that) | 4 corner brackets around the enemy in the owner color + the owner's shape at one corner; brackets close in as the 120 f runs out; no fill, no hostile red |
  | **Brittle** (Cryo 3-set, +20% damage taken, frozen + 60 f tail) | "hit this one now" | everyone (a team debuff: the Cryo player sets it up, allies cash in) | 4 Cryo players; stays readable among freeze, Shatter and marks | crowds: crack lines across the freeze ice shell, kept on the thawed body for the tail; elites/bosses: a white "cracked hex" pip in the status row (must differ from the Shatter reaction glyph) |
  | **Frost Treads** patches (≤ 2 per player) / **Rot Grinder** spore clouds (≤ 3) | "my zone is here, it ends soon" | owner; allies lightly | up to 8 frost patches + 12 clouds at 4P; never confused with Spitter acid | §4 friendly: feathered edge, ≤ 35% element tint with glyphs, optional dashed owner line; fade over the last 0.5 s so the end is readable; both under the player-VFX opacity setting |
  | **Shard Spine** shards (3 per frozen kill, up to ~15 at once) | "my frozen kills pay off" | owner | must not read as a Shatter burst | 3 discrete Cryo hex shards with owner trails, ~0.7× a primary projectile (follow-ups); Shatter stays a burst of many tiny trail-less shards |
  | **Two-part hybrids**: Coilgun (arc / charged beam), Shatter Baton (jab / slam), Cryoflare Beacon (mines / flares) | "which part is firing: the auto part or my hand part?" (teaches that aiming matters) | owner | 4 hybrids at once; hand parts need to stand out from idle noise | auto part at reduced intensity with **no** owner aim cue; hand part uses the aimed language: owner dashed sight line (Coilgun charge), owner dashed landing ring (Baton slam, like Cryo Grenade), flare + mark halo (Beacon); Beacon detonations: a brief thin owner tether mark → mine. Each part's core = its own element. UI: the hand part owns the hybrid's aimed-arc segment (bright while aiming, dim idle) |
- **2026-11-06 ui-ux-designer (second note, user direction on the mockups; `docs/design/ui-ux.md` §2, §4, §6):** the user said "Lets use icon instead of HATL", "Weapon ready status should just be visual on the character" and "Character should get a health bar as well". This **supersedes the UI-side column of the hybrid row above**: there is no aimed-arc HUD any more; hybrid hand-part readiness is on the model. Please accept, change or replace each:

  | Ask | What the player must read | UI proposal | Constraints |
  |---|---|---|---|
  | **Body-slot icons** (replace the letters H/A/T/L everywhere) | which slot an implant uses / is free | 24 × 32 grid, front-facing human silhouette in outline (1.5 px, white 45%): head circle (12,5) r 4 · torso rect (7,10) 10 × 11 r 2 · arms rects (2,10) and (18,10) 4 × 11 r 2 · legs rects (7,22) and (12.5,22) 4.5 × 9 r 1.5 (1 px gaps between regions). The slot's region is filled solid white. **Body map** variant: every occupied region filled. Empty = dashed region; to-be-replaced = hatched | ≥ 26 px tall in the break, 36 px in waves; white/grey only (strain shows as a chip); must not read as a player shape (●▲■◆) or an element pictogram |
  | **Weapon readiness on the model** | "is my aimed shot / hand part ready?" | aimed **charge** (Railgun): emissive strip fills along the barrel in 3 steps, then a 6-frame ready glint at the muzzle · **cooldown** (Cryo Grenade, Flare Pistol): emissive dim while cooling, brightens + glint when ready · **fallback**: held weapon at low emissive · hybrid **hand parts**: Coilgun coils light as the charge builds, Shatter Baton head glows when the slam is ready, Cryoflare flare chamber lights; the auto part shows nothing · orbiting autos: nothing | brightness and motion only, never a new hue (colorblind-safe); the glow core = the element color as usual; must read at 48 px player height at 4P; a "Strong" glint option (bigger glint + outline pulse, flash-reduction aware) |
  | **In-world HP bar** | own and teammates' HP at a glance | above the head (head socket at base silhouette + 6 px, flips under the ring at the screen top): 42 × 8 px outer, 1.5 px player-color outline, 1 px dark gap, 4 px white fill on 50% black, quarter ticks; lost chunk light grey 0.4 s; low HP pulses 70↔100% at 1 Hz; Auto visibility (hidden at full HP). Overclocked heat gauge stacks under it (same width, 4 px, grey outline, 80% notch) | thin player-color line only (§5 rule); never red/green; drawn over player VFX like the X-ray silhouette |
  | **Character select assets** | who is who, what is locked | roster tiles (portrait or live render, 120 px / 96 px), locked = dark silhouette + lock, "?" Random tile; turntable lighting for the column model (128 px) with the player ground ring; **team-role icons**: tank shield · damage crosshair · support cross in a circle · control spiral · any = four small dots | role icons must not be solid geometric (player shapes) or element pictograms; 26 px min |
- **2026-11-04 (main session, user feedback on the toon pass):** the user asked for (1) the Brute's weapon in its hand, (2) a simpler Railgun that reads when zoomed out, (3) a Bulwark face closer to the rest of the style, and (4) a slightly thicker outline. Done in code and data: outline width 0.035 → **0.05 u** (world units, constant at any model scale; `outline.gdshader`, `enemy_outline.gdshader`, presentation `outline` default), Brute regenerated gripping its club, Bulwark with a dot-eyes face, Railgun rebriefed as "very simple chunky". art-director: please reflect the width in §2 (it currently says ~2 px screen-space) and the Brute's held club vs the "club arm" wording in §0.
- **2026-12-25 (main session, Lunger and Guard v2; proposed for §14):** the creature grammar has no joint names, and these two rigs have knees, elbows and feet. They stay inside it: the last digit is the joint and, for four legs, the first is front (0) or hind (1): `leg_L00`–`leg_L03` = left front thigh, shin, foot, toe. The Guard has one pair, so `leg_L0`–`leg_L3`, `arm_L0`–`arm_L2`; plain `arm` is the rifle he holds. The Lunger's `root` is its hips, `body` its ribcage, `spine` its neck and `head_L/R` its ears. Clearer joint names (`leg_FL_shin`) would need the §14 pattern extended.
- **2026-12-27 (main session, Q-199; for the owner to fold into §13):** Biome 3 is an abandoned warehouse, not the Core. The new palette row and the floor values are in [`warehouse-look.md`](warehouse-look.md); the Core row stays only as a Biome 4 candidate.
- **2026-12-30 (main session, user: attack indicators "feel like another layer instead of on the floor"; for the owner to fold into §4 and the telegraph render rule):** telegraphs are depth-tested now: they lie on the floor, and bodies and props cover them. This replaces "telegraph edges draw over characters" and `depth_test_disabled`.
- **2026-12-30 (main session, user: characters "too pixelated and jagged" in BUILD):** generated models get `tools/assetgen/scripts/clean_paint.py` after the palette snap. It smooths ragged colour borders with palette colours only, so lint #6 still holds.
- **2026-12-30 (main session, user: BUILD "still look like very rough shading"; accepted by the user the same day):** Baseline, Bulwark, Cryo Failure, Overclocked and Sightline are remodelled with recipe `character-sculpt`, so all characters but Triage are now clean solids with one swatch per part. `clean_paint.py` is no longer used by a shipped character. In UI pictures the outline goes behind the whole figure (`outline.gdshader`, `Portraits.PictureLayers`).
- **2026-12-30 (main session):** head implants are fitted to what moves with the head bone, so fins, sacs and tanks on the back don't lift or widen them.
