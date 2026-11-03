# Combat and controls

Status: Draft · Owner: combat-designer · Last updated: 2026-11-03

**Units:** 1 world unit = 1 m. A character is ~0.8 units across (assumption). Timings are frames at 60 fps. Every number here is a proposal or `(tune in prototype)`. Final values go in data files (ADR-0003).

## Controls (decided layout, Q-055)
| Pad | KBM | Action |
|---|---|---|
| Left stick | WASD | Move |
| Right stick | Mouse cursor | Aim `mode:aimed` and `mode:hybrid` weapons |
| **LT** | Space (alt: Shift) | **Dash** (universal, Q-007) |
| **RT** | **LMB (hold)** | **Focus / fire** (see parity table) |
| **LB** | E | Interact (shop terminals, vote markers, pickups that need confirming). **Never needed to revive** |
| **RB** | RMB | Reserved (candidate: ping, later). No implant or item binds here |
| Start | Esc | Pause (any player) |
| A / B | Enter / Esc | Menus only, never in combat |

- **Thumb rule:** no combat action takes the right thumb off the stick. Combat lives on LT/RT; LB/RB are optional.
- **Implants are passive** (Q-055). No mutation, implant or item adds an active button. The dash is the only active.
- **No movement accuracy penalty** on aimed weapons (owner call).
- **Remapping:** per player (Q-043). The defaults above must also work one-handed on the right side (accessibility, with ui-ux).

## Dash (decided: universal, Q-007 / Q-039)
| Parameter | Start value `(tune in prototype)` |
|---|---|
| Distance | ~3 units over ~10 frames |
| I-frames | ~8 frames, starting frame 1 |
| Cooldown | ~90 frames (1.5 s), 1 charge; mutations may add a 2nd |
| Firing during a dash | weapons keep firing; aimed weapons keep the current aim |
| Camera wall | the dash stops at the max-zoom wall (i-frames still run) |

**What i-frames protect against** (proposal). Every damage source is either a **hit** or a **zone**:
| Kind | Examples | Dash i-frames |
|---|---|---|
| **Hit** | bullets, melee swings, contact, explosions, lunges, slams, sniper shots | **ignored** while i-frames are active |
| **Zone** (persistent ground or beam) | acid pools, floods, live floors, hostile Frostbite patches, tether beams, laser grids | **not ignored**. A zone damages on entry, then every 30 frames inside. So a dash *across* a thin zone costs exactly one entry tick, and dashing stays the fastest way through |

Level and boss designers tag every damage source `hit` or `zone` in data.

**Self-disables** (e.g. Overclocked overheat): at least a 30-frame warning (gauge flash + sound), at most 45 frames long, they can't start during a dash, and another can't start for 300 frames after one ends (proposal; characters.md owns the rule itself).

## Aiming (Q-005, Q-056)
Each weapon is `mode:auto`, `mode:aimed` or `mode:hybrid` (fusion only). Players mix them freely.

### Aim states
| State | Pad | KBM | Aimed weapons do |
|---|---|---|---|
| **Aiming** | right stick past the deadzone (0.25 inner, per-player setting) | LMB held: aim at the cursor | full rate toward the aim direction, all unique effects |
| **Grace** | stick returns to idle | LMB released | full rate in the last direction for **12 frames** `(tune)`, so flicking through center doesn't drop fire |
| **Focus** | **RT held**, stick idle | (LMB held already locks to the cursor) | full rate in the **last aimed direction**, for as long as RT is held |
| **Fallback** | stick idle past grace, RT not held | LMB not held | auto-fire at **−55% rate** (proposal; balance confirms) using auto targeting (nearest enemy in range); **charge, mark and similar effects don't trigger** (shots fire uncharged) |

- **Pad option "trigger fires"** (per player, off by default): the stick only aims and RT fires. Releasing RT → grace → fallback. This is exactly the KBM model, for players who prefer it.
- **Parity:** pad "stick past deadzone" = KBM "LMB held". Pad RT focus has no KBM button because the cursor already stays where you leave it. Neither device gets extra damage. KBM gets precision, pads get aim assist.
- **Owner-color aim line:** while aiming, a short line (≈2 units) in the player's color shows the direction. It's the main "where am I shooting" cue.
- **Watch** `(prototype)`: RT focus as a no-attention lane lock in corridors.

### What aiming buys (decided: burst + unique effects, no weak points)
Aimed weapons trade attention for **higher burst** and **unique effects** (pierce, charge, ricochet, knockback lane, pull, lob over cover, mark). Autos trade those for **safety and coverage**: they work while you dodge.

**The rule for the −55% fallback:** an aimed weapon used by hand beats the same weapon idling whenever your hit efficiency is above **45% of auto targeting's**. So aiming wins at every skill level, and unique effects only fire when aimed, which widens the gap. An aimed weapon left idle lands a bit below an auto of the same tier, so ignoring the stick is a fair, slightly weaker choice and never a trap. eDPS targets: `weapons.md`.

### Hybrid weapons (Evolved, auto + aimed parents)
- **Always fires its auto part** at full rate with auto targeting, whatever the stick does. There is **no fallback penalty**.
- **When aiming** (stick past deadzone, RT focus, or LMB held) it **adds** its aimed bonus (e.g. a charge shot) toward the aim direction. The auto part keeps auto-targeting.
- **For mutations it counts as both `mode:auto` and `mode:aimed`, at half strength for each** (proposal, balance confirms). Example: "+20% aimed damage" gives the hybrid +10%.

### Aim assist (pads only; per-player input setting, Q-043)
| Setting | Cone (half-angle) | Behavior |
|---|---|---|
| Off | 0° | raw stick |
| Low | ±4° | shot bends halfway toward the target nearest the aim line |
| **Default** | ±8° | shot bends fully onto that target |
| High (accessibility) | ±14° | as Default, and prefers targets already hit |

- Targets must be within the weapon's range and on screen. There's no "sticky" slowdown (no cursor to slow down).
- **Doesn't scale with difficulty.** Difficulty is team-wide, aim assist is per player, and comfort settings never change difficulty (`difficulty.md`). Balance measures median skill at **Default**.
- Off for KBM. **Gyro / trackpad aim on handhelds (Deck, handheld): later.** Steam Input can already map gyro to the right stick, and native gyro would be a later setting.

### Mixed KBM + pads
- Up to **one KBM player** plus pads (assumption: the engine sees a single mouse; tech-architect to confirm).
- The KBM cursor is a reticle in the player's color, projected onto the ground plane and clamped to the screen. Menus confine it to that player's quadrant (ui-ux).
- Same aim states, fallback and balance targets as pads.

## Combat feel budget
Hit-stop is **presentation only**: the sim never pauses, so there's no gameplay or determinism effect.
| Effect | Per event | Cap when 4 players stack |
|---|---|---|
| **Hit-stop** | **freezes only the hit entity's visuals**, 0–3 frames, only on heavy aimed hits (charge, Railgun) and reactions. Attacker, other players and the world keep moving | 1 per entity per 20 frames; at most 8 entities frozen at once (extras skip it) |
| **Screen shake** | trauma model (0–1, decays ~0.03 per frame); translation only, max offset 0.3 units at trauma 1 | player-caused trauma capped at 0.3 total; bosses and hazards may reach 1.0. Global slider 0–100% (Q-043) |
| **Hit flash** | 2-frame emissive tint on the hit mesh | 1 per enemy per 6 frames |
| **Full-screen flash** | never from player effects; boss phase change ≤6 frames at ≤30% opacity | flash-reduction setting halves or removes it |
| **Recoil** | visual kick ≤0.1 units; never moves the aim | — |
| **Damage numbers** | ui-ux owns the setting; combat asks for merging above 10 per second per player | — |

Feedback language (element looks and sounds, own-hit vs ally-hit cues) is shared with art-director and audio-designer.

## Co-op combat rules
| Topic | Rule |
|---|---|
| **Out** | 0 HP = out (Q-011). Spectates (Q-017). Their summons and auras stop. Their DoTs and lingering patches keep ticking and keep crediting them |
| **Friendly fire** | Off. Ascension 7 turns it on (Q-042); the damage share is set in `difficulty.md` |
| **Enemy targeting** | Each enemy re-picks its target every 60 frames, and right away when its target goes out. Score = distance ÷ Threat, plus a crowding penalty so enemies spread across players. **Threat affects melee and shooters alike** (`enemies.md`). Out players are never targets. Reviving doesn't draw extra aggro |
| **Kill credit** (cross-cutting rule, systems owns) | The player whose hit **or reaction trigger** dealt the killing damage. DoT and lingering patches credit the player who applied them, even if that player is out. Summons credit their owner. XP goes to everyone anyway; credit matters for `trigger:on-kill` |

### Revive (Q-011, Q-038, Q-054, Q-055: stand on the marker)
| Rule | Proposal `(tune in prototype)` |
|---|---|
| Marker | Placed where the player went out; radius **1.5 units**. Never inside a hostile zone: it snaps to the nearest safe point and moves again if a zone later covers it. It counts as a camera framing point |
| Start | Standing on the marker starts the channel. No button. Locked (greyed) if the team has 0 charges |
| **Channel time** | **120 frames** (2 s); **80 frames** with two or more revivers (no further speed-up) |
| **Damage** | Each hit or zone tick on a reviver **pauses** progress for 30 frames. Nothing is lost |
| **Leaving** | Progress **resets** only when *nobody* is on the marker. Walking or dashing out cancels it. A dash that ends inside the radius doesn't |
| Two revivers | Progress is shared. If one leaves, the other continues at single speed |
| Charge | Spent on **completion** only. A cancelled channel costs nothing |
| **Wave ends mid-channel** | The channel aborts with no charge spent. The player returns at wave end (core-loop rule) |
| **On revive** | **90 frames of i-frames** (outline blinks); a push-out wave (2.5 units, knockback only, no damage, bosses immune); dash ready; weapons fire at once. Returning HP: `core-loop.md` / `coop.md` |
| Firing while channeling | Yes. Revivers can move freely inside the radius |
| Solo second wind (Q-054) | Automatic, so there's no marker. The same 90 i-frames and push-out apply. Delay and HP: `coop.md` |

### Shared camera (Q-059: hard wall)
- Shared top-down 3D camera. It frames every **alive player plus any revive marker**, with a margin, and zooms between a closest zoom (solo default) and a **max zoom-out set by art-director** (minimum on-screen character height at 1280×800).
- **At max zoom the frame edge is a hard wall for players.** Moving, dashing, knockback and pulls all stop at it. Enemies and projectiles aren't bound by it.
- Zoom and pan ease over ~20 frames. They never jump.
- Enemies don't start attacks while off screen (`enemies.md`). Arenas and objectives must fit the max-zoom frame (level-boss-designer).

| Players | Camera | Revive |
|---|---|---|
| 1 | follows, closest zoom | second wind only |
| 2–4 | frames all alive players + markers; hard wall at max zoom | stand on the marker |

## Prototype plan (smallest test per open feel question)
| Question | Smallest prototype |
|---|---|
| Is −55% fallback right, and does aiming beat idling at low skill? | **Aim bench:** 1 player, one Railgun-like aimed + one SMG-like auto, 60 s of Crawlers + Guards. Log hit efficiency stick vs idle for 5 testers of mixed skill |
| Grace 12 frames, RT focus, "trigger fires" | same bench, with toggles |
| Aim assist cones | bench with moving dummies; Off / Low / Default / High |
| Revive 120/80 frames, damage pause | 2 pads, flat arena, 6 Guards shooting, a fake out marker |
| Hard wall feel and max zoom | 4 pads (or bots) in a flat arena; art's zoom candidates |
| Hit/zone split for dash | 1 player, an acid pool strip + Lunger; count entry ticks and dash success |
| Feel budget | spike bench mode: 4 bots firing heavy aimed hits into 300 enemies; check noise and frame time |

## Open / TBD
- Dash numbers `(tune)`. Max zoom-out value (art-director). Returning HP on revive (core-loop/coop).
- Balance confirms −55% and hybrid half strength.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Revive on A breaks the thumb rule (Q-055). Proposed layout: LT dash · RT focus/fire · LB interact · RB reserved.
- "Idle stick" is undefined on mouse and keyboard (Q-056); it blocks the aimed eDPS check.
- Aim math: with the −40% fallback, low-skill aiming loses to idling. Needs ≈ −55–60% or a changed target (balance + combat).
- Kill credit for reactions is stated as decided here but TBD in `interactions.md` and `coop.md`: align them.
- Hybrid weapons: do they count as aimed, auto or both for mutations? Where does the auto half fire while aiming?
- Camera limits and team-splitting wave types (Q-059). Dash i-frames vs acid pools, tethers and floods; does damage or a dash interrupt a revive channel? Hit-stop only on the hit entity.

**Revision 2026-11-03:** resolved Q-055 layout and passive implants, revive channel rules, Q-056 KBM aim states and pad parity, −55% fallback rule, hybrid behaviour, kill credit aligned with the brief, Q-059 hard wall, hit vs zone for i-frames, hit-stop on the hit entity only, mixed KBM + pads, gyro deferred; still open: max zoom value (art), returning HP (core-loop/coop), balance confirmation of −55% and hybrid half strength, all frame numbers `(tune)`.
