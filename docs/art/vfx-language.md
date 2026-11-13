# VFX language: telegraph vs attack

Status: Proposed · Owner: art-director · Last updated: 2026-11-13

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
| Enemy bullets | — | already attacks: white-hot centre, hostile-red body, 2 px dark rim (§6 of the style guide; greybox is a plain red sphere today) | — |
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

## Review notes
