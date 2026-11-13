# Levels and bosses

Status: Draft (direction decided 2026-11-03); **playtest additions Proposed 2026-11-13** (cover vs vents, arena-changer variety, boss uptime rules, Lockdown AI summary) · Owner: level-boss-designer · Last updated: 2026-11-13

## Goal
"A tad more complexity" than Brotato's single flat arena, while keeping the quick, readable feel of a wave arena. Arenas and bosses should create decisions, not just look different.

## Biomes (placeholder names, sci-fi lab escape)
| Biome | Theme | Hazard theme (draft) | Enemy flavor (draft) |
|---|---|---|---|
| 1. **Containment** | cell blocks, security checkpoints | security doors, laser grids, turrets | guards, security drones, escaped lab animals |
| 2. **Overgrown Labs** | research wings taken over by failed experiments | acid pools, spore vents, collapsing floors | mutants, swarms, plant-like growths |
| 3. **Core** | reactor and command center | power surges, moving machinery, sealed sections | elite security, war machines, the director's creations |

## Run structure (decided, Q-037 / Q-050)
```
W1  W2  [CHOICE]  W3  MINI-BOSS WAVE  W4  [CHOICE]  W5  BIOME BOSS
```
- **Mini-boss wave = a fixed slot right after W3.** It is never a branch and can't be skipped or swapped. Choice points pick only W3 and W5 (type + reward).
- Mini-boss wave: the mini-boss plus light adds; ends when the mini-boss dies.
- Biome boss at the end; biome 3's boss is the **final boss**. 6 boss designs per run (3 mini + 3 biome).
- **Biome ≈ 11–12 min, run ≈ 35 min** (Q-050). Time budget per biome (proposal; difficulty owns pacing):

| Block | Count | Each | Total |
|---|---|---|---|
| Normal waves | 5 | ~50 s | ~4.2 min |
| Mini-boss wave | 1 | ~70 s | ~1.2 min |
| Biome boss | 1 | ~2–2.5 min (final ≤ 3 min) | ~2.2 min |
| Breaks (shop after every fight) | 7 | ~32 s avg (30–45 s) | ~3.7 min |
| Votes | 2 | ~10 s | ~0.3 min |
| **Biome** | | | **≈ 11.6 min** |

## The frame (Q-059: hard wall at max zoom-out)
Let **F** = the play frame at max zoom-out (art sets the zoom and world size; `docs/art/`).
- **Every arena fits F**, with HUD margins: playable area ≤ 90% × 80% of the frame (proposal). The arena walls sit inside the camera wall, so the wall is a backstop that should never engage.
- **Every objective fits F:** Hold zones, vents, terminals, exits, the Hunt elite, boss bodies' hittable parts, and every telegraph decal. A large boss body may overlap the arena edge for drama, but nothing players must hit or dodge is off-frame.
- **Spawns are visible:** enemies enter only through vents/doors inside F, with a spawn telegraph ≥ 30 frames and ≥ 4 units from any player (proposal). No off-frame shooters.
- **Camera zoom-in** (request to combat, who owns the camera): in waves the camera may zoom in on a clustered team but always shows ≥ 60% of the arena (proposal); **boss fights use a fixed arena-fit framing**, so every telegraph is always on screen.
- **Splitting check:** the widest split any mechanic asks for is ≤ 0.6 F between zones (proposal). Hold multi-zones, Lockdown vents, Lockdown AI zones and Lone wolf all fit. Lone wolf's "no ally near" radius should be ≤ 0.2 F (coop owns it), so splitting across zones triggers it without leaving the frame.

## Arenas
- Each wave uses an arena from its biome's pool; the wave type picks a fitting layout (Hold needs zones, Lockdown vents, Escape an exit pad and a seal path).
- **Feature menu** (pick 1–2 per arena, never all of them):

| Feature | Creates the decision | Aimed-weapon angle | Risk |
|---|---|---|---|
| Cover (lab benches, pillars; some destructible) | hide vs. push out | lobs arc over it; piercing doesn't pass it | pathing, safe corners |
| Cyclic hazards (laser grids, vents) | timing and positioning | — | readability under VFX |
| Lure-able hazards (gas tanks, electrified floors) | kick enemies into them | shoot to trigger | balance with `delivery:area` builds |
| Spawn vents | split up vs. group | aimed shots close vents from range | co-op scaling |
| Security doors that open/close between waves | re-plan each wave | — | test-matrix size |
| Narrow corridors | hold a line vs. get surrounded | `effect:pierce` aimed weapons shine | safe corners |
| Power cut / darkness modifier | stay near light | muzzle flash reveals | readability (telegraphs stay emissive) |

### Height and cover (proposal, resolves the old TBD)
- **Height is visual only.** Gameplay is a flat plane: no ramps or ledges that change reach, aim or line of sight.
- **The one exception: objects flagged `cover`.** Cover blocks straight projectiles and beams from **both** sides (players and enemies), including `effect:pierce`. Auto weapons don't pick targets behind cover (line-of-sight check), so they don't waste shots.
- **Lobbed shots arc over cover** (grenade launcher, Spitter acid) and land on a landing decal. `delivery:area` and `delivery:strike` ignore cover.
- Destructible cover has HP and breaks under fire from either side.
- Tech note: per-cell flags `walkable`, `blocksShots`, `hazard`; lobs ignore `blocksShots`.

### Cover vs shoot-objectives (Proposed 2026-11-13, playtest F20)
Cover is good (playtest: "pillars were nice"), but a cover piece close to a vent throws a wide shadow: the shadow's width grows with (distance to the shooter ÷ distance to the cover). The M3 checkpoint had a bench 9 u from a vent shadowing ~11% of the arena, including a Hold zone.
- **Distance:** a free-standing cover piece (long side ≤ 4 u) stands ≥ **2.5 × its long side** from every socket that can be a shoot-objective (vents, Hunt sockets, terminals): 4 u bench → ≥ 10 u, 2 u pillar → ≥ 5 u. Longer walls are layout walls, judged by the share rule only.
- **Hub lines:** no cover on the straight line from such a socket to a **hub** (arena centre r 4, each Hold zone, the player start).
- **Share:** each live vent has clear line of sight from ≥ 75% of walkable cells; the layout's one "far" vent from ≥ 40%, and from ≥ 1 cell outside its pocket within auto range (11 u).
- **Check:** a content property test on a 0.5 u grid for every Lockdown layout (and logged for Hold spawn points). Lobs, `area` and `strike` ignore cover, so the test uses straight shots.

### Hazards
- **Hazards hurt enemies too** (with `enemies.md`). They deal **untyped damage and apply no element status** (proposal), so they don't feed reactions or the cascade queue.
- Kill credit: a hazard a player triggered (shot gas tank) credits that player; passive hazard kills credit nobody (no on-kill procs).
- Hostile ground hazards use the hostile edge/shape rule (art) so they never read like friendly spore/acid patches.
- **Layer order (top first, hard rule):** telegraph decals → revive markers → hazard floors (floods, live floors, gas) → ground. Mid-fight hazards never cover a telegraph; a boss attack landing on acid still draws its decal on top.
- **Revive markers on hazard floors:** a marker snaps to the nearest safe walkable cell when created and again whenever a hazard covers it (short slide, revive progress kept). Its beacon stays visible through floods, fog and power cuts. Every hazard pattern must leave safe cells, so a safe cell always exists.
- Floor hazards are not dash-proof walls: gaps a design expects players to cross are ≤ 1 dash (~2.5 units), and walking through costs about one damage tick (combat owns i-frame rules vs floor ticks).

### Arena changers and pathing (note for tech)
- Anything that changes the walkable map mid-fight (doors, moving walls, floods, live floors, broken cover) is a **dynamic obstacle in the flow field**. Walls and doors = impassable; hazard cells = high cost (enemies route around but cross if it's the only way, and take damage).
- Each change is telegraphed ≥ 60 frames ahead; the field updates by the time it goes live (proposal: rebuild during the telegraph).
- Enemies caught on a sealing cell are pushed to the nearest open side, never inside a wall.
- **Vary the pattern, never the language** (Proposed 2026-11-13, F21: "door raising clear, could be more variable"). An arena changer varies *which* pieces change, *how many*, *when* (a random interval inside a range) and *in what order* (alternate, weighted deck, no immediate repeat), as named sets in data. The warning look, sound and duration stay the same for every pattern, so variety never costs readability. Each pattern is one more test row, so 3–4 patterns per changer.
- **Unreachable enemies** (no path to any player) walk to their zone's vent and recycle there after 3 s, re-spawning in an occupied zone; budget is kept (proposal). This prevents door pile-ups and empty "safe zones".
- **No safe corners:** every standable cell is reachable by a flow path from at least one vent and is in some ranged enemy's line. Each arena spec lists its corners and how they're covered.

### Wave-type layouts (all inside F)
| Type | Layout rule |
|---|---|
| Hold | 1 zone, or 2–3 zones ≤ 0.6 F apart; zones never on hazard cells |
| Lockdown | 3–5 vents inside F, at least one reachable only by aimed range or a short walk past cover |
| Hunt | elite spawns visibly inside F; escorts from vents |
| **Escape (redesigned)** | **The arena shrinks toward an exit pad inside F** (below) |

**Escape: shrink to the exit.**
- An exit pad (freight lift) sits at one edge of the arena. Quarantine gas fronts advance from the far side toward it in 3–4 steps; each step marks the cells about to seal with a striped decal 90 frames ahead (proposal).
- Sealed cells become a gas hazard: heavy damage per tick to players **and** pursuers, high flow cost. No walls move, so nobody gets crushed or stuck.
- Pursuers spawn on the gas side (they take gas damage: lure them).
- The pad opens after the second-to-last step. Stepping on it = **exited**: locked on the pad, invulnerable, still firing to cover stragglers (proposal).
- Ends when **every player who isn't out has exited** (out players don't block it). The last step reaches the pad's ring: that's the soft limit.
- The whole team is always in one shrinking frame; nothing seals anyone off-screen.

## Boss rules
**Styles chosen (Q-027):** arena changers, co-op mechanics, pattern dancing. Weak points are not a focus; aimed weapons are rewarded through burst and unique effects (`weapons.md`).
- Phases go teach → test → twist. Transitions: a sound sting, lighting change and a **~2 s breather** (boss shielded, no new adds).
- Every attack lists wind-up frames at 60 fps, danger shape (ground decal), counterplay and audio cue. **Normal ≈ 30 frames; big attacks 45–60; absolute floor 24 frames** that no difficulty or ascension can break.
- Medium bullet density, built around the universal dash. At any moment a player can see an escape lane.
- Build checks, not walls: each boss names the weakness it checks and the route for builds that lack it.
- Every boss gives aimed players a precise target and auto builds a job (adds, vents, area denial).
- Arena changes follow the frame, hazard and pathing rules above.
- **Fight length is tuned for humans, through uptime first** (Proposed 2026-11-13, F05 / F07: both bosses ran long for a human while bots were on target). Before cutting HP, check the boss's **damage uptime**: the share of the fight where it can take full damage. Levers, in order: (1) the dodge lesson pays out (a baited miss opens a vulnerable window); (2) gated bosses (shells, windows) keep the open share ≥ ~50% of each cycle; (3) dead time between cycles ≤ ~4 s; (4) the last ~10% of HP never costs another full cycle (a finale where the gate fails). HP is then set by difficulty against a human-strength baseline (C1).
- **State reads from the body:** a gated boss's closed / open / closing state must be visible on the model by silhouette and motion, not only on the HUD bar (F22; first spec: `lockdown-ai.md` "Core state readability").

### Co-op mechanics when players are out
- **Numbers scale by the run's player count N** (boss HP, adds, damage; Q-053). **Mechanic requirements adapt to active players A** (not out), so a mechanic is never impossible:
  - "N players must…" becomes "min(A, needed) players must…".
  - Hold-the-switch/plate mechanics fall back to a **timer** (the plate self-charges at half speed when nobody's on it, proposal) or a single-player version.
  - Sync windows ("kill both close together", "hit terminals together") **widen as A drops**.
- The switch happens at once when A changes (a player goes out mid-hold → that hold converts to the fallback). A revived player brings the co-op version back at the next mechanic cycle.
- A downed body never counts as standing on a plate or in a zone.
- Losing a teammate costs their damage, never makes the fight unwinnable.

### Boss resist flags
**Single source of truth: `interactions.md` §5.8** (and §4.4 for chill/freeze). Mini-bosses and biome bosses use the same rule; numbers are not restated here. Design intent only:
- Bosses never freeze or stun; Frosted (§5.8) is the Cryo route, and Shatter and Overload still have a job (Overload hits boss shields and adds' bubbles).
- Knockback, pull and throw do not affect bosses, so no boss mechanic may rely on displacing one (arena pulls act on players and adds only).
- No control effect interrupts a boss wind-up, so telegraph timers stay learnable.
- Per-boss tuning (e.g. Shatter cooldown, shield strip %) goes in `content/bosses/<name>` data, never against the "never freeze / never stun" lines without a review.

## Bosses (concepts; full specs go in `content/bosses/`)
| Boss | Slot | Style | Core idea | Checks / route | Fewer active players |
|---|---|---|---|---|---|
| **Warden Unit** | B1 mini | pattern | Security mech: sweeping laser, turret deploys, dash-able charge. Teaches the dash; a charge baited into a wall **Jams** it (punish window) | dodging / turrets give autos a job | n/a (no co-op mechanic) |
| **Lockdown AI** | B1 boss | arena changer + co-op | One arena carved into zones by doors (below) | spread vs. aimed range | terminals needed = min(A, zones); sync window widens |
| **The Brood** | B2 mini | co-op | Two linked mutants (ranged + melee) that pull apart; kill the second within a window of the first or it **enrages** (faster, not invulnerable) | split damage / burst | window 12 / 9 / 7 / 6 s at A = 1 / 2 / 3 / 4 (proposal) |
| **Specimen Zero** | B2 boss | pattern + arena | Giant failed experiment; phase 2 floods the floor with acid, leaving islands; spits bullet patterns | mobility / lobs reach it from islands | ≥ 3 islands, each fits 2 players, gaps ≤ 1 dash |
| **Twin Overseers** | B3 mini | co-op | A tether beam between them damages anyone crossing it (dash i-frames pass through). 2+ active: they place the beam to cut the team, one Overseer per side | positioning / aimed shots across the beam | A = 1: the beam slowly rotates around their midpoint instead |
| **The Director** | Final | all three | Rewrites the arena each phase; spawns mutated copies of the team's top weapon types, **drawn in enemy palette and bullet shapes** | whatever the team leans on | each copy mechanic uses min(A, …) |

### Lockdown AI (redesign for one frame)
No separate rooms. Force-field doors rise along a cross and carve **one arena inside F** into zones. Doors **block movement** (players and enemies, flow-field obstacles) but **let shots through** both ways, so teammates cover each other and no zone is a safe zone.
```
+-----------+-----------+        T = terminal (one per zone)
| T     v   |   v     T |        v = spawn vent (one per zone)
|           :           |        : = phase-3 door line
|     ======[CORE]======|        = = phase-2 door line (core sits on it,
|           :           |            hittable from both sides)
| T     v   |   v     T |
+-----------+-----------+
```
| Phase (HP) | Doors | Mechanic | Attacks (wind-up @60 fps · shape · counterplay) |
|---|---|---|---|
| 1 Teach (100–70%) | open | Corner terminals light in turn; damage a lit one to open the core for ~7 s | Turret deploy (45 f · ring marker · kill or avoid its arc) · Sweep laser (40 f · line · dash through) |
| 2 Test (70–35%) | one line → 2 halves; **horizontal and vertical alternate** at each reseal | min(A, 2) terminals on different sides, hit within the sync window, open the core (~8 s) | + Door seal (90 f · striped door line · read the split, pick your side) |
| 3 Twist (35–10%) | cross → 4 quadrants; **door patterns** (single / pair / ring / hub) every 8–12 s (60 f warning) | min(A, 4) terminals in different quadrants within the window | + Live floor in one quadrant (60 f · stripes that leave safe lanes · stand in a lane) · Purge ring (36 f · expanding ring · dash through) |
| Meltdown (10–0%) | all drop | the shell fails: the core stays open until it dies | Sweep · Purge ring every 5 s |

*(2026-11-13, Proposed: windows 5/6 → 7/8 s, door variety and Meltdown; full rules in `content/bosses/lockdown-ai.md`.)*

- **Sync window:** 3 s at A = 2, 4 s at A = 3–4 (proposal). Each failed sync widens it by 1 s (anti-stall). A = 1: any single terminal opens the core for a shorter window, and door segments drop more often so a solo player can rotate.
- **Revive across doors:** when a player goes out, the door segment between their marker and the nearest active teammate opens (60 f warning) until the revive ends or 6 s pass.
- **Auto vs aimed:** autos target terminals in range (low priority) and clear each zone's adds; aimed weapons can hit any terminal anywhere in F across the force fields, so a stacked team with an aimed player still works.
- **Expected failure modes:** everyone stacks in one zone and only aimed builds can sync (accepted as a build check); add pile-ups at doors (handled by recycling); live floor + Purge ring overlap too dense at 4P (test).
- **Smallest prototype:** grey-box square arena, cross doors as flow-field toggles, 4 terminals, core with a damage window, bot players; test sync at A = 1–4 and flow rebuild time.

## Open / TBD
- Arena pool size per biome (proposal: 3 wave arenas + 1 per boss; each extra arena multiplies the test matrix).
- *Decided (Q-066):* **F ≈ 46 × 33 world units** (48 px minimum player height at 1280×800, `docs/art/style-guide.md`). Arenas must fit inside it.
- *Decided (Q-060):* mechanic requirements adapt to players still up (min(required, players up)); HP and spawns keep the run count.
- Full specs for all six bosses in `content/bosses/`; register cover, hazard floors, terminals and resist flags in `interactions.md` (systems).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Mini-boss "can be a branch" contradicts Q-037's fixed slot (and makes it skippable).
- Lockdown AI splitting players across rooms and Escape sealing conflict with one shared screen (Q-059).
- Co-op boss mechanics (hold a switch, kill both close together) break when players are out; boss resist flags.
- Mid-fight hazards (floods, live floors) must not cover telegraph decals; arena changers need dynamic obstacles in the flow field; decide whether height matters (cover vs lob).
- **Revision 2026-11-03:** resolved mini-boss fixed slot after W3, one-frame rule for all arenas/objectives, Lockdown AI zones-in-one-arena and Escape shrink-to-exit, out-player fallbacks (min(A, n), widening windows, timer plates), hazard/telegraph/revive layer order, flow-field dynamic obstacles, height visual-only with `cover` + lobs, 11–12 min biome budget, boss resist flags; still open: F in world units (art), arena pool size, full boss specs, interactions registration, user confirmation that mechanics may adapt to active players while numbers use run count (Q-053).

### 2026-11-13 level-boss-designer: M3 playtest (debrief F05, F07, F20, F21, F22; C1 / C11 / C12, user-approved) — **Proposed**
- New: "Cover vs shoot-objectives" (distance, hub lines, line-of-sight share, property test); "Vary the pattern, never the language" for arena changers; boss rules on human-strength length via uptime first, and boss state read from the body.
- Lockdown AI summary updated (windows, alternating phase-2 line, phase-3 door patterns, Meltdown). Specs: `content/biomes/containment.md` (checkpoint), `content/bosses/lockdown-ai.md`, `content/bosses/warden-unit.md`.

### 2026-11-03 systems-designer (M1 Issue 1, registration): align boss resist flags
Three docs disagreed (`enemies.md`, here, `interactions.md` §5.8). §5.8 now holds one aligned table; please align "Boss resist flags" to it (level-boss-designer):
- **Mini-bosses and biome bosses share one rule**: never freeze (drops "mini-boss freezes for 30%, then 10 s immune"; M1 Issue 11 tests "`enemy:boss` never freezes"). Your **Frosted** is adopted: at the freeze threshold, chill slow held at max (move only, ≥ −30%), 60–120 f, counts as frozen for Shatter.
- `resist.shatter`: ×0.5 and your **2 s per-boss Shatter cooldown** adopted (mini-boss 60% dropped for one rule; per-boss data may tune).
- `resist.stun`: none on all bosses (≤ 6 f flinch, never shifts timers), matching Issue 13.
- `resist.overload`: no stun, burst damage, strips 25–50% (50) of the boss's own shield, adds' bubbles fully.
- **Revision 2026-11-04:** "Boss resist flags" table replaced by a pointer to `interactions.md` §5.8 / §4.4 plus design intent (mini-boss 30% freeze / 25% stun / 60% Shatter dropped; −35% Frosted figure removed in favour of §5.8's "chill slow at max, ≥ −30%"). Added rule: no boss mechanic may depend on displacing a boss. No disagreement with §5.8.
