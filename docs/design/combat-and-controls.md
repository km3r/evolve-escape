# Combat and controls

Status: Draft · Owner: combat-designer · Last updated: 2026-11-13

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
| **Distance is fixed** (G07) | the dash ignores the move-speed pool: slows, the Overclocked vent's −50%, Bulwark's malus and move-speed bonuses never change its distance or length. A future dash-distance stat would be its own stat. The dash is the escape tool, so it must be the same dash in every state |
| **Input in cooldown** (G25) | **buffered** for the last **6 frames** of the cooldown (`dashBufferFrames`, range 4–8, data): a press in that window dashes on the first ready frame. Earlier presses are dropped (no surprise dash a second later). Pause doesn't count down the buffer |

**I-frames vs enemy attacks** (G11):
| Attack kind | Rule |
|---|---|
| **One-shot hits** (bullets, Sniper shot, death bursts) | an ignored bullet **passes through** (not destroyed) and can never hit that player afterwards; it can still hit another player. A burst checked on an i-frame is spent for that player. So a dash "eats" only the rounds it overlaps (8 i-frames ≈ 2 Guard rounds 6 f apart), and bullets never become a shield |
| **Multi-frame active hits** (Brute sweep, Lunger dash body, contact) | checked every active frame; i-frames skip frames, they don't cancel the attack. Still overlapping after the i-frames → it hits then (contact and ignored hits don't consume the repeat delay). Each attack instance hits a player at most once |

**What i-frames protect against** (proposal). Every damage source is either a **hit** or a **zone**:
| Kind | Examples | Dash i-frames |
|---|---|---|
| **Hit** | bullets, melee swings, contact, explosions, lunges, slams, sniper shots | **ignored** while i-frames are active |
| **Zone** (persistent ground or beam) | acid pools, floods, live floors, hostile Frostbite patches, tether beams, laser grids | **not ignored**. A zone damages on entry, then every 30 frames inside. So a dash *across* a thin zone costs exactly one entry tick, and dashing stays the fastest way through |

Level and boss designers tag every damage source `hit` or `zone` in data.

**Self-disables** (e.g. Overclocked overheat): at least a 30-frame warning (gauge flash + sound), at most 45 frames long, they can't start during a dash, and another can't start for 300 frames after one ends (proposal; characters.md owns the rule itself). One that is due while you dash is **latched** and starts when the dash ends; the dash can't cancel it (`interactions.md` §5.11).

## Aiming (Q-005, Q-056)
Each weapon is `mode:auto`, `mode:aimed` or `mode:hybrid` (fusion only). Players mix them freely.

### Aim states
| State | Pad | KBM | Aimed weapons do |
|---|---|---|---|
| **Aiming** | right stick past the deadzone (0.25 inner, per-player setting) | LMB held: aim at the cursor | full rate toward the aim direction, all unique effects |
| **Grace** | stick returns to idle | LMB released | full rate in the last direction for **12 frames** `(tune)`, so flicking through center doesn't drop fire |
| **Focus** | **RT held**, stick idle | (LMB held already locks to the cursor) | full rate in the **last aimed direction**, for as long as RT is held |
| **Fallback** | stick idle past grace, RT not held | LMB not held | auto-fire at **−55% rate** (proposal; balance confirms) using auto targeting (nearest enemy in range, then locked); fast weapons fire it as **paired volleys** (same average rate; next section); **charge, mark and similar effects don't trigger** (shots fire uncharged) |

- **Pad option "trigger fires"** (per player, off by default): the stick only aims and RT fires. Releasing RT → grace → fallback. This is exactly the KBM model, for players who prefer it. States (G09):
  | RT | Stick | State |
  |---|---|---|
  | held | past deadzone | **Aiming** toward the stick |
  | held | idle | **Focus**: last aimed direction (like LMB held with a still cursor) |
  | not held | past deadzone | **Fallback**; the aim line shows the stick direction, dimmed, so the next RT press fires where you point |
  | released | any | **Grace** 12 f in the last direction, then fallback |

**State changes mid-cycle** (G08; proposal `(tune)`):
| Change | Rule |
|---|---|
| Fallback → by hand (aiming, focus) | The remaining cooldown **rescales** to the new rate: remaining × (fallback rate ÷ full rate), i.e. × 0.45. The weapon keeps its progress through the cycle, so starting to aim never waits out a 133 f Railgun fallback cooldown, and toggling gains nothing |
| By hand → fallback (grace ends) | Same rescale the other way (÷ 0.45) |
| Grace ends **mid-charge** (Railgun) | The charge is lost, no shot. The weapon is ready and fires its uncharged fallback shot at the next valid target, then runs fallback cooldowns. Grace and focus are by-hand states, so a charge keeps building through them |
| Attack-speed changes (stats, Overclocked heat) | Apply from the next cycle (no rescale), as today |

Shot-count tests (TP-m1-12 to 15) count with the rescale.
- **Parity:** pad "stick past deadzone" = KBM "LMB held". Pad RT focus has no KBM button because the cursor already stays where you leave it. Neither device gets extra damage. KBM gets precision, pads get aim assist.
- **Owner-color aim line:** while aiming by hand, a short line (≈2 units) in the player's color shows the direction. It's the main "where am I shooting" cue. It is **hidden on fallback**, where a lock bracket on the target takes over (next section).
- **Watch** `(prototype)`: RT focus as a no-attention lane lock in corridors.

### Fallback read, second pass (M3 C10 / F18; Proposed)
M1 F01 was fixed with a target lock and a feet ring (742ac53); M3 F18 says it still isn't distinct (P1, pillar 2). Why the first pass didn't land:
- **The shots are the same.** By hand and fallback differ only in rate and missing unique effects: same projectile look, and hit-stop and heavy shake fire for any `mode:aimed` hit ≥ 20 damage, fallback included.
- **The one cue contradicts the fire.** On fallback the dimmed arrow still points the **last hand direction**, while shots go to the lock target.
- **The feet ring is low contrast** next to the player ring and the heat arc.

**Rule: by hand = a line from you; fallback = a bracket on them.** Every channel switches on the same frame (the sim's aim-state change).

| Channel | By hand (Aiming, Grace, Focus) | Fallback |
|---|---|---|
| **Fire pattern** (sim) | steady cadence at full rate along the aim | **Paired volleys** on weapons with `fallback.volley` 2: two shots 6 f apart, then a longer gap. Same average rate (0.45×), but a different rhythm ("da-dat … da-dat"). Slow weapons (Railgun, Cryo Grenade) stay single: their read is the plain, uncharged shot |
| **Aim line** | owner color, **2.2 u** long, α 0.75, starts 0.5 u from the centre. On entry it draws out 0 → full over **4 f**. Grace: α fades 0.75 → 0.35 over its 12 f. Focus: plus a 0.5 u crossbar at the tip ("held") | **hidden** (retracts over 6 f). Exception (G09): "trigger fires" with the stick past the deadzone shows the dim line, α 0.3 |
| **Target marker** | none (aim assist bends shots and draws nothing) | **lock bracket** on each locked target: 4 corner ticks on the ground, owner color α 0.85, half-size = enemy radius + 0.35 u, arms 0.3 u, 0.07 u thick. It snaps in 1.6× → 1.0× over **8 f** on each new lock. Max **2 per player** (distinct targets, lowest slot first) |
| **Feet** | entry flash: owner-color ring r 1.1 u, α 0.6 → 0 over 8 f | **AUTO ring**: dashed (8 dashes, 50% duty), r 0.9 u, white α 0.5, rotating 90°/s, fading in over 8 f. Replaces the pulsing solid ring |
| **Shots** | as now. **Hit-stop and heavy-hit shake only on by-hand hits** | aimed-weapon shots: core 0.7× size, α ×0.6, owner trail ×0.5 length; beam and cone streaks ×0.6 width. No hit-stop, no heavy shake |
| **Weapon glow** | readiness glow (ui-ux §4) | 0.08 (as built) |
| **Audio** (audio-designer) | an "engage" cue on entry; full shot sound | an "auto" cue on entry; thinner shot sound |

All presentation values are `(tune in prototype)` and live in presentation data, not the sim. **KBM:** the same (LMB held = by hand). **Accessibility (ui-ux):** a per-player "aim-state cues: full / reduced" setting; reduced keeps the line and ring and hides the brackets.

**Fallback volley** (sim; data in `combat.json` + weapon data):
| Rule | Value |
|---|---|
| Data | weapon `fallback.volley` (int 1–4; default `fallbackVolley` **1**) and `fallback.volleyGapTicks` (default `fallbackVolleyGapTicks` **6**). Slice: **Flare Pistol 2, Incinerator 2, Acid Sprayer 2**; Railgun and Cryo Grenade 1 |
| Cadence | Fallback interval *I* = 60 ÷ (rate × (1 + attack speed) × 0.45). Shots land at 0, *g*, … (*n*−1)*g*; the next volley starts *n* × *I* after the first shot, so the cooldown after the last shot is *n*·*I* − (*n*−1)·*g*. **Average rate is exactly the fallback rate** |
| Examples | Flare Pistol: *I* 66.7 f → a pair every 133 f. Incinerator / Acid Sprayer: *I* 13.3 f → two pulses 6 f apart every 26.7 f (a sputter) |
| Too fast | if *g* ≥ *I* (high attack speed), it fires steady at *I*, with no volley |
| Target | every shot uses the fallback lock (threat override included) |
| Nothing to hit | a follow-up with no target ends the volley; the weapon stays ready (as today) |
| State change | To by hand: the volley ends (an unfired follow-up is dropped), then the G08 rescale. To fallback: G08 rescale, then the next shot starts a fresh volley |
| Scope | `mode:aimed` only. Autos and hybrid auto parts never volley |
| Balance | rate-neutral on paper; balance-analyst confirms overkill loss on the aim bench (expect < 3%) |

**Co-op:** 1P sees one line or bracket set. At 2–4P each player's line and brackets are in their own color (at most 8 brackets on screen); the white AUTO ring sits at that player's feet, so it is attributable. State cues cap at 1 voice per player.

**Note for audio-designer** (greybox values in `presentation/feedback.json`; final sounds are yours):
| Cue | Event | Greybox | Mix |
|---|---|---|---|
| `cue/aim-engage` | aim state → by hand | rising click, 700 → 1400 Hz, 70 ms | −8 dB, priority 75, 1 voice per player, min gap 15 f |
| `cue/aim-auto` | aim state → fallback | falling servo, 900 → 450 Hz, 110 ms | −10 dB, priority 75, 1 voice per player, min gap 15 f |
| `cue/shot-hand` | aimed weapon fired by hand | crisp, 1400 → 1000 Hz, 40 ms | −16 dB, priority 20, 1 voice per player, min gap 4 f, duckable |
| `cue/shot-fallback` | aimed weapon fired on fallback | dull, 500 → 400 Hz, 40 ms (low-passed in final) | −22 dB, priority 15, 1 voice per player, min gap 4 f, duckable |

Intent: you should be able to hear your own state flip with your eyes on the enemies. Keep the fallback shot clearly "smaller" than the by-hand shot; auto weapons stay silent as now (F09 busy mix).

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

**Devices and aim sources per slot** (G10, with tech-architect; Proposed):
| Case | Rule |
|---|---|
| **Unjoined devices** | Never drive a slot: no move, aim, fire or dash. The player count is locked at run start (Q-053), so a pad pressing A mid-run does nothing; it can be assigned only from the pause menu (unplug flow). Stray mouse clicks with no KBM player are ignored |
| **One device per slot** | A slot is bound to the device it joined with. KBM = one device. The **Steam Deck** built-in controls are one device: if Steam Input maps a trackpad to the mouse, those mouse events belong to the Deck's slot when no KBM player has joined (TBD: tech-architect confirms Steam Input exposes this; otherwise trackpad-as-mouse is unsupported in local co-op) |
| **Two aim sources in one slot** (Deck stick + trackpad mouse) | The **last deliberate aim input wins**, no blending: the stick crossing the deadzone, or the mouse moving ≥ 8 px (at 1280×800) or LMB pressed. It stays the source until the other one does that. Same frame: the mouse wins (it names a point). RT focus is not an aim source; with LMB and RT both held, the cursor decides |
| **Cursor on your own character** | Within 0.5 u of the character's centre the aim direction holds its last valid value (never a zero vector); the state stays Aiming while LMB is held |

## Enemy damage rules (Proposed, M1 QA gaps)
Shared by every enemy; values in data (`registries/combat.json` and attack data). `enemies.md` lists them with the enemy rules.

| Rule | Value |
|---|---|
| **Contact repeat delay** (G12) | Per enemy, **shared across players**: an enemy that touches P1 can't deal contact damage to anyone for its `contactCooldownSeconds` (default 0.5 s = 30 f, enemy data). One player per contact (the first in slot order that it overlaps) |
| **Player-side contact grace** (G12) | After a player takes a **contact** hit, further contact hits on that player are ignored for `contactGraceFrames` **10** (range 6–12). Contact only: bullets, strikes and bursts are never limited by it. Ignored contacts don't consume the enemy's delay. Caps a pinned player at one contact hit per 10 f (5 damage → 30 DPS) however many Crawlers overlap. Why: at the hard camera wall, 6–8 overlapping Crawlers would deal 60–80 DPS with no counterplay but the dash (`crawler.md`) |
| **"On screen"** (G13) | An enemy is on screen when its **centre is ≥ 1 u inside the sim's camera frame** this tick (`onScreenInset` 1.0, data; the frame the hard wall uses). One test for: starting a telegraph, starting a death fuse (Bloater, explosive elite: otherwise it fizzles), and a shooter's own "I'm on screen" check. Sniper's "body ≥ 1 u inside" becomes this rule. The **danger shape may extend past the frame** (a Brute arc at the edge): the source and the part near the players are visible. Once started, an attack finishes even if the camera moves (unchanged). TBD: tech-architect confirms the rendered camera never lags the sim frame by more than the inset |
| **Heavy attacks** (G17) | Attack data field `heavy` (bool, default false). Lint: `heavy: true` ⇒ recovery ≥ `heavyRecoveryMinFrames` 30. Heavy = a telegraphed attack built around a punish window. Slice: Brute sweep, Lunger lunge = heavy; Sniper shot = heavy (re-aim ≥ 30 f before the next laser); Guard burst, Sentry fan, contact, death bursts = not heavy |

## Weapon hit rules (G16)
- **Multi-part strikes** (Bone Saw saws, future blade rings): **each part hits a given enemy at most once per cycle** (a revolution, a swing). With 2 saws an enemy in the band takes a hit every 30 f at base. This is the `bone-saw.md` rule and what the balance numbers use; Issue 15's "once per spin per enemy" is out of date (plan owner).

## Combat feel budget
Hit-stop is **presentation only**: the sim never pauses, so there's no gameplay or determinism effect.
| Effect | Per event | Cap when 4 players stack |
|---|---|---|
| **Hit-stop** | **freezes only the hit entity's visuals**, 0–3 frames, only on heavy **by-hand** aimed hits (charge, Railgun; never fallback shots, M3 C10) and reactions. Attacker, other players and the world keep moving | 1 per entity per 20 frames; at most 8 entities frozen at once (extras skip it) |
| **Screen shake** | trauma model (0–1, decays ~0.03 per frame); translation only, max offset 0.3 units at trauma 1 | player-caused trauma capped at 0.3 total; bosses and hazards may reach 1.0. Global slider 0–100% (Q-043) |
| **Hit flash** | 2-frame emissive tint on the hit mesh | 1 per enemy per 6 frames |
| **Full-screen flash** | never from player effects; boss phase change ≤6 frames at ≤30% opacity | flash-reduction setting halves or removes it |
| **Recoil** | visual kick ≤0.1 units; never moves the aim | — |
| **Damage numbers** | ui-ux owns the setting; combat asks for merging above 10 per second per player | — |
| **Aim-state cues** (M3 C10) | aim line or lock brackets, AUTO ring, entry flash (8 f) | ≤ 2 brackets per player (8 on screen); entry flash at most once per 15 f per player |
| **Reaction names** (M3 C13, `weapons.md`) | a name popup ("SHATTER") for 36 f | 1 per reaction type per 30 f within 4 u (repeats merge into "×N"); ≤ 4 on screen; setting on/off (ui-ux), default on |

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
| **Is fallback now unmistakable?** (M3 C10) | **Observer test:** 2 people, one plays the aim bench (Flare Pistol + Incinerator), the other watches only the player's character and calls "hand" / "auto" at 20 random state flips. Then the player does it with eyes on the enemies (audio + periphery). Pass: ≥ 18/20 called within 30 f, both ways. A/B the old cues to confirm the gain |
| Volley pattern vs plain rate | same bench, `fallback.volley` 1 vs 2 on the Flare Pistol; ask which reads as "auto", log eDPS (balance) |
| Aim assist cones | bench with moving dummies; Off / Low / Default / High |
| Revive 120/80 frames, damage pause | 2 pads, flat arena, 6 Guards shooting, a fake out marker |
| Hard wall feel and max zoom | 4 pads (or bots) in a flat arena; art's zoom candidates |
| Hit/zone split for dash | 1 player, an acid pool strip + Lunger; count entry ticks and dash success |
| Feel budget | spike bench mode: 4 bots firing heavy aimed hits into 300 enemies; check noise and frame time |

## Open / TBD
- Dash numbers `(tune)`. Max zoom-out value (art-director). Returning HP on revive (core-loop/coop).
- Balance confirms −55% and hybrid half strength.

## Review notes

**Revision 2026-11-13 (M3 playtest C10 / F18, approved for build):** new "Fallback read, second pass" section: by hand = owner aim line, fallback = lock bracket + dashed AUTO ring (the dim arrow pointed the wrong way); paired fallback volleys on fast aimed weapons (`fallback.volley`, rate-neutral); fallback shots drawn smaller, no hit-stop or heavy shake on fallback hits; aim-state and shot cues (note for audio-designer); observer test in the prototype plan. Feel budget gains aim-state cue and reaction-name rows (C13). For ui-ux-designer: the aim line, brackets and ring are at-character state cues in your §4 table; please fold them in or reply here.

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Revive on A breaks the thumb rule (Q-055). Proposed layout: LT dash · RT focus/fire · LB interact · RB reserved.
- "Idle stick" is undefined on mouse and keyboard (Q-056); it blocks the aimed eDPS check.
- Aim math: with the −40% fallback, low-skill aiming loses to idling. Needs ≈ −55–60% or a changed target (balance + combat).
- Kill credit for reactions is stated as decided here but TBD in `interactions.md` and `coop.md`: align them.
- Hybrid weapons: do they count as aimed, auto or both for mutations? Where does the auto half fire while aiming?
- Camera limits and team-splitting wave types (Q-059). Dash i-frames vs acid pools, tethers and floods; does damage or a dash interrupt a revive channel? Hit-stop only on the hit entity.

**Revision 2026-11-03:** resolved Q-055 layout and passive implants, revive channel rules, Q-056 KBM aim states and pad parity, −55% fallback rule, hybrid behaviour, kill credit aligned with the brief, Q-059 hard wall, hit vs zone for i-frames, hit-stop on the hit entity only, mixed KBM + pads, gyro deferred; still open: max zoom value (art), returning HP (core-loop/coop), balance confirmation of −55% and hybrid half strength, all frame numbers `(tune)`.

**Revision 2026-11-04 (M1 QA gaps):** resolved G07 fixed dash distance, G25 6 f dash buffer, G11 i-frames vs one-shot and multi-frame hits, G08 cooldown rescale on aim-state changes and charge loss, G09 "trigger fires" state table, G10 device binding and aim-source rule (tech-architect to confirm the Deck trackpad and camera-lag points), G12 per-enemy shared contact delay + 10 f player-side contact grace, G13 one "on screen" test (centre ≥ 1 u inside the sim frame), G17 `heavy` attack field, G16 once per part per cycle. Combat feel calls inside Q-005/Q-007/Q-056, so no open question. Code follow-ups: dash buffer, aim-state rescale, `contactGraceFrames`, `onScreenInset`, `heavy` lint.

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G08 aim-state transitions (decision):** going fallback → aiming, does the next shot wait out the rest of the fallback cooldown (up to 133 f Railgun, 147 f Grenade) or re-time to the full-rate cycle? And aiming → fallback mid-Railgun-charge? It's a feel issue, and Issue 6's shot-count tests depend on it.
- **G09 "trigger fires":** with RT held and the stick idle, does it fire in the last direction (like focus) or fall back? With the stick past the deadzone and no RT, is it fallback?
- **G10 one slot, two aim sources (with tech-architect):** Deck trackpad-as-mouse + RT, or a KBM player who touches a pad: which wins? Can an unjoined device drive a slot? What happens when the cursor is over your own character (zero aim vector)?
- **G11:** do enemy bullets pass through a dashing player, or are they destroyed?
- **G12:** the contact repeat delay (crawler.md assumes 30 f per enemy per player) and a player-side cap across sources.
- **G25:** is a dash input during cooldown buffered or dropped?

### 2026-11-06 ui-ux-designer (user direction on the M2 mockups; `ui-ux.md` §4)
- The user said "Weapon ready status should just be visual on the character." The UI no longer plans a HUD aimed arc or cooldown segments; this doc never described one, so nothing here is wrong. Readiness now lives on the model (asks in `docs/art/style-guide.md` Review notes): charge fill + ready glint (Railgun), dim-while-cooling (Cryo Grenade, Flare Pistol), low emissive in **Fallback**, hybrid hand-part glow. The owner-color aim line (Aiming) stays the aim-state cue.
- Please confirm, per slice aimed/hybrid weapon, which readiness state it has (charge vs cooldown vs none), and that the G08 "charge lost when grace ends" reads from the model alone (strip drains at once, no glint).
- Also new: an in-world HP bar above each character (42 × 8 px at 48 px player height, Auto = hidden at full HP); it doesn't change any combat rule.
