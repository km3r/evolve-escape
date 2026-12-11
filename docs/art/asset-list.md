# Asset list (objective props and pickups)

Status: Approved (user, 2026-12-11) · Owner: art-director · Last updated: 2026-12-11

> **2026-11-24 (N1 gap fill):** names follow `pipeline.md` §4 (`bos_lockdown-core`, `pik_heal`, `pik_currency`; the vent and core are built as models, the pickups are drawn procedurally today, M6 B3–B5); budgets and lints are `pipeline.md` §5 and `style-guide.md` §18. Q-164 asks the user to approve this list.

Started for the M3 playtest (approved 2026-11-13): **F06 / C2** vent health ("damage stages on eventual models"), **F22 / C11** the core-sealed indication, **F11 / Q-108** the rare shared heal drop. Each asset has a brief for the eventual model and a greybox stand-in the client can draw now. Budgets follow `pipeline.md` §5; colours follow `style-guide.md` §3–§5. The HP ring and the ⊗ / ⊘ glyphs are ui-ux's (`ui-ux.md` §11, §13); these states are the in-world half and must read without them.

## Summary
| Asset | Purpose | Size | Frames / states | Palette notes | Priority |
|---|---|---|---|---|---|
| `env_containment-vent` (+ `-damaged`, `-critical`, `-shut`) | Lockdown spawn vent (objective target) | footprint 1.8 × 1.8 u (sim radius 0.9), ≤ 0.5 u tall; ≤ 400 tris | intact · damaged · critical · shut; spawn-charge glow; stage-break burst | frame steel L* 38–45 with outline; hostile-red grille glow (enemy accent); shut = ground value | P1 |
| `bos_lockdown-core` | the Lockdown AI's core | footprint 3.6 u (radius 1.8); closed ≤ 2.2 u tall, open crown ~6 u wide; ≤ 6,000 tris, skinned or rigid parts | sealed · opening · open · closing warning · sealing · breather · phase damage (×2) · withdraw | petals matte steel L* 45–50; open core white-hot to hostile red; sealed shows no glow except four small lock lamps | P1 |
| `pik_heal` | rare shared heal (Q-108) | 0.7 u across (≈ 20 px at max zoom); ≤ 100 tris | spawn pop · idle · expiring (if it expires; TBD systems) · collected | white `#F4FFFA` + soft teal `#5FD6C0` accent; dark outline | P1 |
| `pik_currency` | currency (exists) | 0.32 × 0.42 u, scales up to 1.8× with amount | idle · collected | gold `#FFC83D` (reserved) | done (keep) |

## 1. Spawn vent: damage stages
**Brief (model):** a square floor hatch: a chunky frame, **three thick louvers** over a glowing pit, two hinge blocks. 3–5 big shapes, read from the top. The louvers are the health read: they come off one at a time. No small detail.

| Stage | HP (proposal; data, see build list) | Silhouette from above | Glow (hostile red, emissive) | Extra |
|---|---|---|---|---|
| Intact | 100–67% | frame + 3 louvers | steady | — |
| Damaged | 66–34% | 1 louver gone, 1 bent up 25° | flickers ~6 Hz, uneven | crack decal around it, r 1.2 u (ground layer, dark lines, no red) |
| Critical | 33–1% | 2 louvers gone, the last bent 40°, frame dented / tilted 5° | stutters (drops out for 3 frames every ~0.5 s) | smoke puff every ~1.2 s; crack decal r 1.6 u |
| Shut | 0 | a heavy shutter plate slams over the pit | **off** | stays for the rest of the wave as a matte prop at ground value (L* within ground + 8, ≤ 15% saturation). ui-ux's ⊗ sits over it |

- **Stage break moment** (crossing a threshold): 2-frame white flash on the whole vent, 4–6 grey chips (≤ 0.15 u) thrown ~1 u, a "clank" (audio-designer). Together with the louver count this is a health read with no bar.
- **Shut moment:** the plate drops in 6 frames, a white dust ring (r 1.6 u, 0.25 s), a steam puff (0.5 s).
- **Spawn charge:** the glow brightens toward white over the 30 f before a burst (the vent is the spawn telegraph, `m3-wave-types.md`). It's an enemy accent, not a ground shape, so it never competes with attack telegraphs.
- **Grayscale:** the stages read by louver count and how much glow area is left, not by hue. **Pass condition:** at max zoom, a fresh viewer can sort three vents at 100 / 50 / 10% by eye.
- The same `damageStages` data works for any destructible (Hunt props, breakable pillars later).

## 2. Lockdown AI core: sealed vs open
**Brief (model):** a squat plinth ring, a spherical "eye" core, and a **shell of four armoured petals** that close into a dome (an iris). Optional: four floor conduits from the terminals to the plinth that light as terminals arm (ground decal; P3). Sealed vs open must read by **silhouette and luminance**, never hue alone.

| State | Sim source | Silhouette | Value / colour | Motion |
|---|---|---|---|---|
| **Sealed** | `Shelled` and `BreatherTicks == 0` | closed dome ~3 u wide, no core visible | petals matte steel, outlined; four small hostile-red **lock lamps** on the petal tops; core dark | still. Hits that do nothing: a grey-white deflect spark, no flash, no number (needs a sim "blocked" event, TBD tech-architect) |
| **Opening** | `Shelled` true → false | petals swing out over 12 f | 2-frame white flash on the core | ease-out |
| **Open** (window) | not `Shelled` | open crown ~6 u wide (petals splayed 50°), core exposed | core: white-hot centre fading to hostile red at its rim, the brightest object in the arena; lamps off | core pulses 1 Hz (scale 1.0–1.05); normal hit flash |
| **Closing warning** | open, `Sync.OpenLeft` ≤ 1 s | petals creep inward (50° → 35°): the shell is the timer | core flickers 4 Hz white ↔ hostile red | linear |
| **Sealing** | false → true | petals slam shut in 6 f | dust ring flash r 2.5 u | — |
| **Breather** (phase change) | `BreatherTicks > 0` | closed | petals pulse lighter grey 1 Hz (matches the HUD's ⛨ hatch) | the white/amber rotating alarm light (`style-guide.md` §7) |
| **Phase 2 / 3 damage** | `BossPhase` 1 / 2 | P2: dents, one petal skewed; P3: glowing hostile-red crack seams on every petal ("core cracks, lights die") | — | — |
| **Withdraw** (hard limit) | limit tick (needs a sim signal) | slam shut, sink 1.5 u into the floor over 60 f | — | — |

- **Hierarchy check:** the open core is bright, like an attack, but it's a lit 3D object at body height with an outline, it holds for 5–6 s, and it never sits on the floor. Attacks are floor shapes or short volumes that last frames. Verdict to confirm in the screenshot check: **expected pass** (needs a grayscale test with a Purge ring crossing the open core).
- Sealed is the darkest the core ever is, open is the brightest: the change is the largest value jump in the fight, which is the point.

## 3. Heal pickup vs currency (Q-108: rare, shared)
| | **Heal** (rare) | **Currency** (common) |
|---|---|---|
| Shape | a fat **plus** (two crossed bars, 0.62 × 0.2 × 0.14 u each), always facing the camera | a gold prism |
| Value | white, L* ~97 | gold, L* ~82 |
| Size | 0.7 u (≈ 20 px) | 0.32–0.58 u (≈ 9–16 px) |
| Motion | **no spin**; bobs 0.15 u at 1 Hz and "breathes" (scale 1.0 ↔ 1.08, in phase with the bob) | spins 1.5 rad/s (the glint) and bobs |
| Ground | a soft friendly ring (§4 friendly edge, white, ≤ 25%) at the **shared heal radius** (data; TBD systems-designer), at 2P+ only: "stand together to share it" | none |
| Spawn | pop 0 → 1.2 → 1.0 over 0.25 s + a white ring flash r 1.0 (rare, so the drop must be noticed) | none |
| Collected | a soft white/teal ring burst out to the heal radius; rising "+" motes on every healed player (`style-guide.md` §9 heal) | — |
| Expiring (only if heals expire; TBD) | blinks at 4 Hz for the last 2 s | — |
| Never | **red** (reserved hostile; a red cross on white is also a protected emblem, so avoid it), gold, green-dominant (Toxic and P3 mint) | — |

- **Colour-blind:** heal vs currency is told apart by shape, size, motion and the ring; hue is the fourth cue. Holds in grayscale and under protan/deutan/tritan simulation (verify with the screenshot check).
- **Against white player hits** (non-elemental hits are `#F2F2F2` streaks): hits last ≤ 0.12 s and move; the heal is still, has a dark outline and a ring.
- Later stats that raise the heal rate or amount (Q-108) need no new look; a bigger heal amount may scale the plus up to 1.25×.

## Review notes
