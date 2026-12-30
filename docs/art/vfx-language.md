# VFX language: telegraph vs attack

Status: Approved (user, 2026-12-11) · Owner: art-director · Last updated: 2026-12-30

> **Revision 2026-11-24 (N1 Issue 1 gap fill; approved with the whole doc by the user 2026-12-11):** adds the **death and spawn grammar** (§7) and **`vfx_` naming and families** (§8). The §6 check ran in the M6 B5 lock (`reviews/2026-11-16-b5-lock.md`); the one item left is the expanding ring band, which waits on a sim signal. Q-164 asks the user to approve this doc.

Answers M3 playtest F19 / C11 (approved 2026-11-13): "attack indicators and the attacks should be clearly visually distinct." Builds on `style-guide.md` §3 (hierarchy), §4 (edge rule) and §7 (telegraphs), and **replaces §7's "the last 6 frames flash white"**. The rest of the VFX grammar (heal, buff, crit, reactions) stays in `style-guide.md` §9 until it moves here. Numbers are `(proposal)` until the screenshot check in §6 passes.

## 0. Why it fails today (verdicts, from reading the client)
| Case | Today | Verdict |
|---|---|---|
| Slam, burst, sniper shot (instant hits) | the decal reaches full fill, flashes **white over the whole area for the 6 frames before impact**, then vanishes on the impact tick. The hit itself has no visual | **FAIL**: the brightest moment is a warning, and the real hit is invisible |
| Beam sweeps (Warden, Lockdown AI), lunges, Warden charge | after impact the same line decal stays, red at fill alpha 0.45, i.e. *dimmer* than the pre-impact flash | **FAIL**: the hit reads weaker than the warning |
| Purge ring, Warden ring | the full r 24 disk stays filled while a 1 u band travels outward; the band isn't drawn | **FAIL**: the danger shown is the whole circle, and the real danger, the moving band, is never shown |
| Sniper "locked" | `glow` lifts the whole line to near-solid hot white **before** the shot | **FAIL**: the lock already looks like the shot |
| Sentry fan while firing | thin faded rays; the bullets are the attack | PASS (keep) |
| Live floor | warning = line decal (fill up to 0.45); live = striped hostile zone, alpha 0.18–0.38 | **FAIL (weak)**: the live floor looks fainter than its own warning |

## 1. The rule: an outline warns, solid light hurts
| | **Telegraph** (it *will* hit here) | **Attack** (it *is* hitting here, now) |
|---|---|---|
| One-line read | an outlined area on the floor | a solid, white-hot shape with some height |
| Fill | hollow: hostile red `#FF2D55`, alpha **0.08** where the progress hasn't reached, **0.28** where it has. No stripes | **solid**: white core `#FFFFFF` at alpha 0.95; hostile-red sheath at 0.85 |
| Edge | the §4 hostile edge from frame 0: dark rim `#1A0A10` 0.07 u + hot edge `#FFE0E6` 0.12 u (≥ 3 px at max zoom) | dark rim 0.07 u only, no hot edge band (the whole inside is the hot part) |
| Progress | a **front line** (hot `#FFE0E6`, 0.08 u, alpha 0.8) moves from the origin to the outline: "when the line meets the edge, it hits". The fill trails behind it | none: it's happening |
| Final beat (last 6 frames before impact) | **edge only**: the hot edge goes pure white and widens 0.12 → 0.18 u. The fill never flashes | — |
| Motion | none except the progress front (still floor paint) | instant hits: a 10-frame strike (2 frames white, 8 frames fading to red, growing 6%). Persistent hits: a core shimmer of ±8% width at 12 Hz (a width change, not a brightness strobe) |
| Height (3D cue) | flat on the floor (y 0.05) | rises off the floor: a short wall or bar from the true hit area up to 0.5 u (with models; greybox step 2). The base always sits on the true area, so the ortho 60° camera never shifts it |
| Grayscale | a bright ring with a dark rim around a dark, see-through inside | the brightest **filled** area on screen (L* ≥ 90 core) |
| Squint (blurred) | reads as a ring | reads as a blob |
| Timing | `StartTick` → `ImpactTick` (≥ 24 f floor; Normal ≈ 30 f) | from `ImpactTick` for as long as the sim tests damage; instant hits add a 10-frame afterimage that does no damage |
| Draw order | render priority 20, `depth_test_disabled` (unchanged) | priority 22: above every telegraph; depth-tested volume (bodies inside it intersect it naturally) |

**Two more states:**
- **Fizzle** (the attack was cancelled: its enemy died or was stopped before impact): fill off, edge turns gray `#8A8A90` and fades to 0 over 8 frames while shrinking to 90%. It teaches "killing it stopped the attack."
- **Live floor** (persistent hazards: live floor, Spitter pools, gas): these hurt now, so they're attacks. Diagonal stripes stay their signature ("stripes = live"), stronger: alpha **0.30–0.55** (was 0.18–0.38). The moment they go live gets the 10-frame strike over their area.

**Truth rules:**
1. Never draw less than the true hit area. Drawing a little more is allowed for ≤ 1 s (a Warden charge shows its path ahead as active while only the body hurts).
2. Only draw the attack look where and while the sim actually tests damage (§4: a `Strike` event), never by guessing from the timer. A sector that only warned (the sweep arc) just clears at impact; it doesn't strike. Fizzle is only for telegraphs removed **before** their impact tick.
3. Stripes only mean live floor. Telegraphs never have stripes; friendly areas never have stripes or hard edges (§4).

## 2. Shape table (current sim shapes)
| Attack (who) | Telegraph | Attack look | Sim source |
|---|---|---|---|
| Slam / burst / death burst (`Circle`, instant) | disk outline, front ring grows from the centre | 10-frame strike disk; with models, a shock wall rising at the rim | `HitPlayersInTelegraph`, pending bursts |
| Swipe (`Arc`, instant) | sector outline, front arc grows outward | 10-frame strike sector | same |
| Lunge (`Line`, persistent) | line outline, front moves along it | the whole line solid while the dash runs (it hurts anywhere on it) | `HitPlayersInTelegraph` every tick of the dash |
| Warden charge (`Line`, persistent, body hits) | line outline | the line ahead of the body is active (solid); behind the body it's spent and clears; a solid disk of the hit reach around the body | `HitPlayersNearBody` |
| Sweep beam (`Line` turning; Warden, Lockdown AI) | the sector (`Arc`) shows the whole swept area, plus the beam's start line | the beam is a solid bar (white core = centre 50% of the width); the sector clears at impact | beam: `HitPlayersInTelegraph` per tick; arc: no hit call |
| Expanding ring (`Circle` + band; Warden, Purge) | the full disk outline (where the ring will reach) | **only the band** is solid: inside it (already passed) is clear floor; outside it stays telegraph (still to come, fill 0.08 + outline) | `HitPlayersInRing(inner, outer)` |
| Sniper (`Line`, tracking → locked → shot) | tracking: width 30% → 100%, edge alpha 0.4 → 1; **locked: edge white and 0.18 u, fill stays 0.28** | the shot: a 10-frame strike along the line | `HitPlayersInTelegraph` once |
| Sentry fan (`Fan`) | rays outline | firing: rays drop to thin, 50% (as now); the **bullets** are the attack | bullets |
| Enemy bullets | — | already attacks: white-hot centre, hostile-red body, ~3.5 px dark rim (§6 of the style guide; built in M6 B5 r1) | — |
| Live floor stripe (`Line` → zone) | line outline + front | the live zone (stronger stripes), opened by a strike | pending hazard → zone |

## 3. Four players, max enemies
- **Stacking can't fake a hit:** telegraph fill is ≤ 0.28, so two overlapping telegraphs reach ~0.48 and three ~0.63, still under an attack's 0.85–0.95 solid fill. Edges stay separate lines.
- **Who is winding up:** the attacker's hostile eyes brighten with its telegraph's progress (crowd `CUSTOM.a`, `style-guide.md` §15), so in a crowd you can find the source, not just the area.
- **Seeing yourself in it:** telegraph fill is see-through (≤ 0.28), so rings and bodies show through. An attack's full-white phase lasts 2 frames; persistent beams and ring bands are ≤ 1 u wide.
- **Player VFX can't be mistaken for either:** player areas are soft-edged, never striped, no dark rim, ≤ 35% (§4), and the player-VFX opacity setting never touches telegraphs or attacks. The ≤ 20% player-VFX budget (§16) excludes both.
- **Counts:** attack tokens (G23) cap simultaneous enemy attacks; with the bench's 8 telegraphs, the decal cost is 8 quads plus ≤ 8 strike quads.
- **Flash safety:** white strike frames are small (a slam ≈ r 2–3 u ≈ 3% of the frame) and 2 frames long. The final beat is a steady widening, not a blink. With "reduce flashing" (Q-043), strike white becomes light hostile `#FF8FA6` (still the brightest thing, less contrast).
- **Colour-blind:** the split is fill vs outline and luminance, not hue, so it holds in grayscale and for protan/deutan/tritan players.

## 4. Change now (greybox) vs with real models
| | Now (shader + client, this milestone) | With models (later) |
|---|---|---|
| Telegraph | new fill alphas, progress front, edge-only final beat, locked = edge only | unchanged (decals stay procedural quads, `pipeline.md` §5) |
| Attack | the same quad in "active" mode; a strike afterimage on instant hits; the ring band; a fizzle | add a volume per attack: beam bar mesh with a scrolling core, slam shock wall, ring wall (≤ 0.5 u, unshaded, no outline), plus 4–8 grey debris chips on slams |
| Source | eyes brighten with wind-up (crowd shader `CUSTOM.a`) | the wind-up pose holds as long as the telegraph (VAT wind-up clip, `style-guide.md` §14); the release frame lands on `ImpactTick` |
| Sim support | a `Strike` event and the ring band (two presentation-only additions; see the build list) | — |
| Live floor | stronger stripes + strike at onset | an electrical crackle on the stripe edges |

## 5. Not covered here
Hit sounds and the wind-up audio (audio-designer). The objective HUD (ui-ux-designer). Boss-specific attack VFX beyond these shapes (level-boss-designer specs the attack; this grammar applies).

## 6. Check before Approved
Screenshot the Warden and the Lockdown AI at max zoom with 4 bot players (`-- --screenshot`), desaturate, and blur: a fresh viewer must tell every telegraph (ring) from every attack (blob) within ~1 s. Then check a protan/deutan/tritan simulation of the same frames.
- **Done 2026-11-16 (M6 B5 lock): pass** for the built shapes, squint and colour-blind (after the bullet-rim cap). Open: the expanding ring band (needs a presentation-only sim signal, tech-architect); re-check when it lands. Every new boss attack gets this check in its telegraph audit.

## 7. Death and spawn grammar
**One rule: spawn rises out of the floor and its lights come on last; death puts the lights out first and sinks back to ground value.** Neither uses the attack look (solid white-hot) or the telegraph look (a closed hard rimmed outline), so neither is ever mistaken for danger. Grey means "no threat any more", as in the fizzle.

| Event | Shape | Colour and value | Motion and timing | Notes |
|---|---|---|---|---|
| **Enemy spawn warning** (`SpawnMarker`) | **4 corner ticks** (open brackets) around the footprint; no closed outline, no fill | hostile red, alpha 0.6, no dark rim | ticks close in from 1.5× to 1× the footprint over `spawnMarkerTicks` (wave data, 30 today) | **Today's marker is a filled red disc at 0.6 alpha: FAIL**, it is denser than a telegraph fill (≤ 0.28) and reads as an attack area. Brackets read "something arrives here", not "this hurts" |
| Enemy spawn-in | the body | starts at ground value | dissolves in bottom-up over 12 f (shader); hostile eyes light on the last 2 f; a ground-value dust ring r 0.6 u | the vent spawn charge (`asset-list.md` §1) stays the vent's own warning. TBD combat-designer: whether a spawning enemy can hurt or be hurt before it is fully in |
| Elite spawn | + the notched ring | hostile ring | the ring draws first (one spin-in, 8 f), then the body | — |
| **Crowd enemy death** | the body + 2–4 chips | hostile accents **off on frame 0**; body desaturates and darkens to ground value; chips in body colour ≤ ground + 15 L*, never red | the existing 2-frame hit flash, then sinks and dissolves top-down over 10 f; chips fall ≤ 0.8 u; nothing left after 0.5 s except an optional stain decal (stage-dirt rules: ground ± 8, fades over 2 s) | the eye leaves a dead enemy at once because its red goes out first |
| Elite death | + the ring | grey | the ring breaks into its notch pieces, which drop flat and fade over 12 f | — |
| Death burst (Bloater-type) | the burst is an attack | §1–§2 | telegraph then strike, drawn over the death | the death look stays under it |
| **Boss / mini-boss death** | the part rig | lamps and eyes go out over 20 f (channels); a neutral white-grey soft ring, r ≤ 6 u, no hard edge | parts slump or sink over 60–90 f; **every telegraph it still owns fizzles grey** (§1) | no strike white, no full-screen flash; reduce-flashing safe by design |
| Player out | the character | keeps outline, rim and ring (still "me"); body desaturates 50% | the `down` clip; the ring becomes dashed and the revive marker appears (ui-ux owns the marker) | never fully grey: grey is for enemies and spent threats |
| Player revived | owner-colour ring burst (the level-up grammar, 0.7× size) | owner colour | ≤ 0.5 s; the invulnerable window shows as a slow owner-colour rim pulse (2 Hz, no strobe) | — |
| Player spawn-in (run and wave start) | the character | owner-colour ring draws first | body rises in over 12 f, then the ring's shape marker pops | — |
| Player deployable expires (turret, drone, mine) | the deployable | owner colour | fades and shrinks to 0 over 8 f | never grey (that is an enemy fizzle) |

- **Budget:** ≤ 40 enemy death effects alive at once (assumption); past that the newest skip their chips. Chips are one MultiMesh. Death and spawn effects count toward the overdraw bar, not the 20% player-VFX budget.
- **Reduce flashing:** the 2-frame hit flash on death stays (it is small); nothing in this table flashes the screen.
- Data home: per-kind death and spawn styles in presentation data under the `vfx/death/…` and `vfx/spawn/…` IDs (§8); the exact files are tech-architect's (Issue 11's presentation records).

## 8. `vfx_` naming and families
- **Files:** `vfx_<family>-<name>[_<variant>].<glb|png>` in `game/client/art/vfx/` (the built `vfx_core-bolt.glb` … `vfx_core-shard.glb` already follow it). `vfx_` replaces the old `fx_` prefix in `pipeline.md` §4. Shaders keep their code names (`*.gdshader`).
- **Data IDs:** `vfx/<family>/<name>`. Sim cues (Issue 5, `SimEventType.Cue`) map to these IDs in presentation data; a new cue never needs a new family.
- **The family decides the layer** (style guide §3): draw order, whether the "Player VFX opacity" setting applies and whether it counts toward the ≤ 20% player-VFX budget. A new effect picks a family; a new family is an edit here first.

| Family | Meaning | Layer (§3) | Opacity setting | 20% budget |
|---|---|---|---|---|
| `tele` | telegraph (it will hit here) | 1 | no | no |
| `atk` | attack look, strike, beam, ring band | 1 | no | no |
| `live` | live floor, hazards that hurt now | 1 | no | no |
| `fizzle` | a cancelled attack | 1 | no | no |
| `bullet` | enemy bullets | 1 | no | no |
| `spawn`, `death` | §7 | 3 (enemies) / 2 (players) | no | no |
| `core`, `trail` | player projectile cores and owner trails | 4 | yes | yes |
| `impact` | player hit sparks, element impacts | 4 | yes | yes |
| `area` | friendly areas, auras | 4 | yes | yes |
| `react` | reaction bursts | 4 | yes | yes |
| `status` | status looks on enemies | 3 (shader on the body) | no | no |
| `heal`, `buff`, `debuff`, `shield`, `crit`, `level` | the style guide §9 meanings | 2–4 | yes, except `heal` motes on players | yes |
| `pickup` | pickup spawn, idle and collect | 5 | no | no |

## Review notes
- **2026-12-26, implementation (user: "We need to update many of the ground animations. We want them to feel a bit more natural, not the harsh outline they have today"; Q-198). Changes §1 "Edge" and "Progress", §2's outline words and `style-guide.md` §4; the owner should fold it in.** No drawn lines on the floor any more. **Warning:** a glow that starts at the true edge, is brightest about 20 cm inside it, frays inward (never outward) and sits on a faint dark scorch; the fill warms up behind a soft front; the last frames still brighten the edge only. **Hit:** still the brightest filled area, with soft sides; it breaks up unevenly as it fades. **Hostile areas that stay** (spore clouds, pools): a rolling red cloud, no stripes. Only the live floor keeps its bands, now soft. **Cracks and spore warnings:** a patchy glow instead of a dashed line. **Pulses, bursts and reaction rings:** a soft wave out to the true radius (six-sided for Overload); Combust throws fire puffs. **Sweep trails and arrows:** soft rim and arrowheads. Hit areas are unchanged and every shape still starts at its true edge. The rule itself holds: glowing edge with a dark, see-through inside = warning, full and white-hot = hit. **Re-check needed:** §6's squint and colour-blind test was passed with the hard rim and the light inner line (ui-ux §20.7.5 fix 2), both gone now.
- **2026-12-26, implementation (user: flamethrower and sledge "have weird attack animations. Make them better"):** cone weapons choose a look in data (`look.cone`): `flame` (Incinerator, Napalm Lance) and `spray` (Acid Sprayer) pour a steady stream of soft puffs from the muzzle to the attack's true reach and angle; `swing` (Sledge, Slag Hammer, Siege Ram) sweeps the weapon, arm and hips across the cone, side to side, with a torn smear and dust. The hit is still instant in the sim; the sweep starts on that tick and takes 0.17 s. `wedge` (the old flat flash) stays as the default for add-ons.
- **2026-12-30, implementation (user: attack indicators "look weird with the squared off end and often layered on top of the enemy"). Changes §2 "Draw order"; the owner should fold it in.** Telegraphs are depth-tested, lifted 0.12 u toward the camera so the floor never cuts them. Line telegraphs end round (corner radius up to 0.6 u); the hit area in the rules is unchanged, so at a line's corners a player can be hit with up to ~0.45 u between their body and the drawn shape (0.2 u with the square ends). The hit area stays square (user, 2026-12-30).
- **2026-12-30, implementation, second round (user: "just rounding of the attack indicators is not right. needs to feel part of the art style more"). Replaces the soft look of 2026-12-26 and the round ends of the note above; the owner should fold it in.** Danger on the floor is drawn like the models: flat colours, straight facets, the models' dark line; no blur, no grain (`facets.gdshaderinc`). **Warning:** a hostile band along the true edge, its inner side cut in facets; the low-poly triangles inside light up as the charge passes (fill 0.2-0.27, under the 0.28 cap); the final beat still whitens the edge only. Circles are polygons and a line's corners are cut, both inside the true area (at most ~0.24 u at a corner). **Hit:** solid white, then red, breaking up triangle by triangle. **Pools:** two flat tones that shift slowly, no stripes. **Live floor:** clean stripes and arcs. **Cracks and spores:** the same band. The red is now truly #FF2D55 (it was mixed in the wrong colour space and came out pink).
