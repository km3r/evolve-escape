# Levels and bosses

Status: Draft (direction decided 2026-11-03); **playtest additions Proposed 2026-11-13** (cover vs vents, arena-changer variety, boss uptime rules, Lockdown AI summary); **players-up rules Proposed 2026-11-17** (M5 Issue 1); **boss pattern vocabulary + arena features Approved (user, 2026-12-04)** (N1 Issue 1) · Owner: level-boss-designer · Last updated: 2026-12-04

## Goal
"A tad more complexity" than Brotato's single flat arena, while keeping the quick, readable feel of a wave arena. Arenas and bosses should create decisions, not just look different.

## Biomes (placeholder names, sci-fi lab escape)
| Biome | Theme | Hazard theme (draft) | Enemy flavor (draft) |
|---|---|---|---|
| 1. **Containment** | cell blocks, security checkpoints | security doors, laser grids, turrets | guards, security drones, escaped lab animals |
| 2. **Overgrown Labs** (spec, Proposed: [`content/biomes/overgrown-labs.md`](content/biomes/overgrown-labs.md)) | research wings taken over by failed experiments | acid pools, spore vents, collapsing floors | mutants, swarms, plant-like growths |
| 3. **The Long Lift** (Q-194; `content/biomes/long-lift.md`) | a huge freight lift climbing to the surface | passing girders, open edges, broken deck | machines that attack the lift's engines, not you; the Retriever climbs after you |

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

### Co-op mechanics when players are out (Proposed 2026-11-17, M5 Issue 1; Q-060 decided)
**Two counts.** **N** = the run's player count, fixed at run start: boss and enemy HP, the add budget and alive caps, quotas, and the number and HP of vents, Hunt targets and Escape panels (Q-053, Q-097). **A** = players up, read every tick: mechanic requirements use **min(required, A)**. A never changes an N-scaled number. Losing a teammate costs their damage, never makes a fight unwinnable.

**Who counts as up (A)**
| State | In A? | Counts in a zone / on a plate / near a vent? |
|---|---|---|
| Up (incl. a teammate channelling a revive) | yes | yes, by body centre |
| Out (2P+): on a marker, being channelled, or spectating | no, until the revive completes | **never: a downed body never counts** |
| Solo second-wind down (~2 s) | no; every requirement floors at 1, so A = 0 never opens or completes anything (qa G02) | never. Escape still waits for them (built `IsReturningPlayer`) |
| Exited (Escape, on the lift) | yes (up, invulnerable, locked) | done for Escape; can't revive anyone |
| Left the run ("continue without Pn", Q-064) | no, for the rest of the run; never a target, never revived, never "returning" | never |

**When A changes**
| Event | Counters ("k things", "need n") | Timers (windows, intervals) |
|---|---|---|
| **A drops** (down, left) | recomputed the same tick. Progress already made stays (armed terminals, meters, exits). If progress meets the lower need, it **completes on that tick** | a running timer keeps its length (no timer ever shortens); the next one uses the new A |
| **A rises** (revive mid-cycle) | never raises a running requirement: the cycle's need is **latched at the lowest A seen this cycle** and the new A applies **from the next cycle**. Rate mechanics (Hold): the revived player counts in k at once, in A after a grace | the next timer uses the new A |
| **A = 0** | 2P+: everyone out = run over (wipe check after the objective, `core-loop.md`). Solo: the second wind runs; requirements floor at 1, so nothing completes for free | — |

**Biome 1 slice: every requirement** (full rules in the linked specs; data in `game/content/base/`)
| Mechanic | 1 / 2 / 3 / 4P, all up | With fewer up | Drop mid-cycle | Revive mid-cycle | Data home (range) |
|---|---|---|---|---|---|
| Survive, Purge, Hunt, Lockdown vents (W1–W5) | timer · quota by N · targets 1/1/2/2 by N · vents 3/3/4/4 by N | none: any player, any kill or damage | — | — | `waves/*.json` `quota[4]`, `targets[4]`, `vents[4]` |
| Lockdown vent "camped" | vent quiet while an **up** player is within 4 u | live | a downed camper unquiets it that tick | — | `quietRadius` 4 (3–5) |
| **Hold** (W4) | rate per zone `base + (1 − base) × min(k, A)/A`; all meters fill | k = up bodies inside, A live | rate rescales that tick; meters never decay | counts in k at once, in A only after the grace | `checkpoint-hold.json` **`reviveGraceSeconds` 5 (3–8), new**; `zoneShare[4]` by N: **TBD (Q-155)** |
| **Escape panels** (W5 branch) | 1/1/2/2 per bulkhead by N, damage | none: both panels are 8 u from the band centre (≤ 11 u auto range) | — | — | `freight-escape.json` `panels[4]` |
| **Escape exit** | every up player exited | live | the downed player stops blocking that tick; if every other up player has exited, the wave clears and they return at wave end (no charge spent) | the revived player must exit too | — |
| **Warden** pods | 1/2/3/3 | by A at deploy | a deploy in flight keeps its pods | next deploy | `enemies/warden-unit.json` `pods[4]` (Q-156) |
| **Warden** charge targets | never the same player twice in a row at A ≥ 2; a chain targets min(A, 3) players | by A at chain start | an attack winding up on them finishes on its locked lane; the next link picks another up player | next chain | `chainLength` 2–3 |
| **Lockdown AI** sync (P2 / P3) | `needed` 1/2/2/2 · 1/2/3/4 | `max(1, min(A, sectors) − stallDrops)`, latched per cycle | opens on that tick if armed sectors ≥ new need | need rises at the next Light | `waves/lockdown-ai.json` |
| Lockdown AI sync window | — / 3 / 4 / 4 s (+1 s per fail, cap +4) | by A when the first terminal arms | keeps its length | next | `syncSeconds[4]` (3–5) |
| Lockdown AI core window | P1 7 s; P2–3 8 s, A = 1: 7 s | by A at open | keeps its length | next | `windowSeconds[]`, `soloWindowSeconds` (5–9) |
| Lockdown AI door patterns (P3) | every 5–7 s at A = 1, else 8–12 s | by A at each roll | next roll | next roll | `patternEverySeconds[4]` |
| Lockdown AI pods | 1/2/2/3 | by A at deploy | as Warden | next deploy | `enemies/lockdown-core.json` `pods[4]` (Q-156) |
| Lockdown AI adds, live floor | adds only from sectors with up bodies, weighted by them; live floor in the busiest (up) quadrant | where, not how many (budget by N) | next spawn / next floor | same | — |
| **Revive across doors** (Lockdown AI, M5) | segments on the shortest path between the marker's sector and the nearest up teammate drop | on going out with a charge left | — | rise when the revive ends or the time passes (60 f warning, push) | **`reviveDoorSeconds` 6 (4–8), new**; warning `dropWarningTicks` 60 |
| Meltdown | none | — | — | — | — |

- **Plates and hold-switches** (none in Biome 1; Biome 2+): fall back to a **timer** (self-charge at half speed when nobody's on it, proposal) or a single-player version; sync windows ("kill both close together") widen as A drops.
- **Issue 5 tests:** every row at N = 4 with A = 3 / 2 / 1, once dropping mid-cycle and once reviving mid-cycle; at N = 1 a second wind mid-cycle (need stays 1); a downed body parked on each zone, vent radius and terminal; a "continue without Pn" mid-cycle; N-scaled HP, budget and counts unchanged throughout.

### Boss resist flags
**Single source of truth: `interactions.md` §5.8** (and §4.4 for chill/freeze). Mini-bosses and biome bosses use the same rule; numbers are not restated here. Design intent only:
- Bosses never freeze or stun; Frosted (§5.8) is the Cryo route, and Shatter and Overload still have a job (Overload hits boss shields and adds' bubbles).
- Knockback, pull and throw do not affect bosses, so no boss mechanic may rely on displacing one (arena pulls act on players and adds only).
- No control effect interrupts a boss wind-up, so telegraph timers stay learnable.
- Per-boss tuning (e.g. Shatter cooldown, shield strip %) goes in `content/bosses/<name>` data, never against the "never freeze / never stun" lines without a review.

### Boss pattern vocabulary (N1, Approved by the user 2026-12-04)
Design terms for the Q-163 (b, widened) port: bosses are data patterns, and logic the vocabulary can't express is a **behaviour piece** (an ID, typed params, called from a `use` step, with a contract test), never per-boss C#. The file format belongs to ADR-0004 (tech-architect); every ID and field name here is from **ADR-0004 §8** (the one list, frozen 2026-12-04; where anything differs, §8 wins). Each boss spec has a **Pattern form (N1)** section in these terms (`content/bosses/warden-unit.md`, `lockdown-ai.md`).

| Part | What it holds | Notes |
|---|---|---|
| **Framework** (unchanged) | HP clamp at thresholds, breather (shielded, no new adds, behaviours paused), per-phase armor, HP × `hpByPlayers` (N), soft/hard limit and withdraw | already generic (`World.Bosses.cs`) |
| **Boss-level blocks** | `attacks` (defined once, listed by ID per phase), `fragments` (named step lists, reused with `ref`), `director` (a second track beside the attacks: Lockdown's cycle), `channels` | |
| **Phase** | `fromHp`, `armor`, `onEnter` steps (run after the breather), `attacks` list, scheduler values by phase | a threshold interrupts the attack in flight: idle, gap ≥ 30 f (today's rule) |
| **Scheduler** (phase fields) | `pick`: `priority` (first eligible, in list order) or `weighted`; one attack at a time; `gapFrames` by phase (an attack entry may override it); `maxStreak` (when it leaves no valid attack, the pick ignores `if`); `usesAttackToken`; `idle`: a movement-only `behaviour/…` (`"behaviour/chase"`, flow field) or `"hold"` | |
| **Attack entry and steps** | entry: `attack`, `weight`, `if` (`clearShot`, `inRange`, `outOfRange`, `phaseAtLeast`, `playersUpAtLeast`, `pending`), `maxStreak`, `everySeconds`, `clock`, `resetAt`, `gapFrames`. Steps: `telegraph` (shape, size, wind-up ≥ 24 f after scaling; strike `once` / `ring` / `none`), `use` (a piece, with `on` branches by outcome), `do` (verbs), `wait` (recovery: `frames`, `move: hold` / `idle`), `repeat`, `ref` | a target is a `target/…` selector |
| **Clocks** | per attack `everySeconds` by phase; counts through other attacks; `resetAt`: `start` or `end`; may be shared (`clock`) | |
| **Events** | `onEnter` (phase start); runner event `channel-closed:<channel>`, read with `if: { "pending": … }` (Lockdown: `channel-closed:channel/shell`); piece outcomes, e.g. `piece/ram-charge` `wall` / `cover` / `none` | replace cross-plug-in flags |
| **Verbs** (sim, instant) | `verb/spawn-enemy` (count by A via `byUp`, `free-point` placement with min player distance, marker frames, optional `impact` hit), `verb/set-channel` (channel, value, optional frames), `verb/play-cue` (Issue 5), `verb/feature-add`, `verb/feature-set` (ops `drop` / `raise` / `end`; Issue 6). No `spawn-area` verb: a static area is a `telegraph` strike `once`, an expanding ring a `telegraph` strike `ring`, a rotating beam `piece/sweep-beam` | |
| **Channels** | named per-boss values the client rig reads: `channel/vuln`, `channel/jammed`, `channel/shell`, `channel/window-left`, `channel/sync-need`, `channel/sync-armed`, `channel/phase`, `channel/breather` | replace `Shelled`, `VulnBonus`, the `10+n` event |
| **Telegraph attack ID** | every telegraph carries its attack ID | the rig and attack sources pose by ID, not by guessing from shape and width (today's `MechDef.Poses`, `WorldView.CoreSources.cs`) |
| **Target selectors** | `target/nearest` (default), `target/not-last`, `target/spread` | |
| **Behaviour pieces** | Warden: `piece/sweep-beam`, `piece/ram-charge` (outcomes `wall` / `cover` / `none`). Lockdown AI: `piece/sweep-beam` (reused), `piece/terminal-sync` (outcomes `armed` / `synced` / `failed`), `piece/feature-deck`, `piece/revive-path-doors`, `piece/occupied-sector-spawns`, `piece/stripe-field` | each piece is reusable by later bosses (Brood, Specimen Zero, Overseers) |
| **Feature kinds** | `feature/gas`, `feature/door`, `feature/live-floor` | see the Issue 6 table below |

**Port rule (Issues 8–9; Q-176 (b), decided 2026-12-04):** the pattern plays the boss **as the code plays it today**, including where code and spec differ (each boss spec lists the gaps, quirks included). Each spec fix is a separate, deliberate change after the port, with goldens updated on purpose and the 1–4P bot sweep (see the boss specs' "Spec vs code").

### Arena features and layouts for Issue 6 (Approved by the user 2026-12-04)
What the two boss arenas need from `ArenaFeature` and arena `layouts`. Values are today's (data or code defaults); they move into the arena files as-is.

| Arena | Feature / socket set | Kind and flags | Today's home → layout |
|---|---|---|---|
| `arena/warden-yard` | 4 pillars (±8, ±5), 2 × 2 | `cover`: `blocksBodies`, `blocksShots`, `breakable` (hp 800); breaks when the charge's probe touches it, or under fire | `obstacles` (already data) |
| | sockets `gate` ×4: (0, ±11), (±17, 0) | spawn sockets | repeated in `waves/warden-unit.json` `params.gates` and `spawns.points` → one layout set |
| | socket `boss-start` (0, 9) | | `params.at` |
| `arena/lockdown-core` | `feature/door` segments 0–7 (IDs as `lockdown-ai.md`); geometry from arena half-size, core radius 1.8, half-thickness 0.25 (W/E split at \|x\| 10.9, N/S at \|y\| 7.4) | `blocksBodies`, not `blocksShots`; drop warning 60 f, rise warning 90 f (seal) / 60 f (pattern); push-out with a light hit (8) | computed in `LockdownAiObjective.cs` → explicit rects in the layout |
| | named segment sets: lines `horizontal` [0–3], `vertical` [4–7]; patterns `single`, `pair`, `ring`, `hub` | sets for `piece/feature-deck` | `waves/lockdown-ai.json` `doorPatterns`; lines in code |
| | sector modes: `one`, `halves-h` (y = 0), `halves-v` (x = 0), `quadrants` (NE, SE, SW, NW); a point's sector = the side of the line(s) its centre is on | layout data, read by sync, spawns, live floor, revive doors | code (`SectorAt`, `SectorOf`) |
| | connectors: N arm [4, 5] NW–NE, E arm [2, 3] NE–SE, S arm [6, 7] SE–SW, W arm [0, 1] SW–NW | for `piece/revive-path-doors` | code (`Arm`) |
| | sockets `terminal` ×4: (12, 7) NE, (12, −7) SE, (−12, −7) SW, (−12, 7) NW (clockwise order matters for phase 1) | | code defaults only, not in data |
| | sockets `vent` ×4: (±7, ±12) | spawn sockets | code defaults and `spawns.points` (different order) → one set |
| | socket `core` (0, 0) | | code |
| | `feature/live-floor` (spawned at runtime by `piece/stripe-field`) | hostile floor: `hurts` players and enemies, `zone` damage, untyped, no kill credit or drops; warning 60 f | `World` pending hazards → a feature kind |

Not boss features, but on the same Issue 6 list: Escape gas and Hold zones (their specs' owners).

## Bosses (concepts; full specs go in `content/bosses/`)
| Boss | Slot | Style | Core idea | Checks / route | Fewer active players |
|---|---|---|---|---|---|
| **Warden Unit** | B1 mini | pattern | Security mech: sweeping laser, turret deploys, dash-able charge. Teaches the dash; a charge baited into a wall **Jams** it (punish window) | dodging / turrets give autos a job | n/a (no co-op mechanic) |
| **Lockdown AI** | B1 boss | arena changer + co-op | One arena carved into zones by doors (below) | spread vs. aimed range | terminals needed = min(A, zones); sync window widens |
| **The Brood** ([spec](content/bosses/brood.md), Proposed) | B2 mini | co-op | Two linked mutants (ranged + melee) that pull apart; kill the second within a window of the first or it **enrages** (faster, not invulnerable) | split damage / burst | window 12 / 9 / 7 / 6 s at A = 1 / 2 / 3 / 4 (proposal) |
| **Specimen Zero** ([spec](content/bosses/specimen-zero.md), Proposed) | B2 boss | pattern + arena | Giant failed experiment that wades after you; phase 2 floods the floor with acid, leaving six islands; phase 3 sinks them in turns; spits bullet patterns | mobility / it comes to melee; lobs reach it from islands | ≥ 4 dry islands, each fits the team, gaps ≤ 1 dash |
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
- *Decided (Q-060):* mechanic requirements adapt to players still up (min(required, players up)); HP and spawns keep the run count. Per-mechanic rules: "Co-op mechanics when players are out". *Decided 2026-11-17 (user):* **Q-155 (b)** Hold's per-zone charge share follows A, read live (meter keeps its fill as a fraction; a revived player joins A after the grace). **Q-156 (a)** deploy pods follow A at deploy; "spawns keep the run count" means the add budget and caps.
- Full specs for all six bosses in `content/bosses/`; register cover, hazard floors, terminals and resist flags in `interactions.md` (systems).

## Review notes

### 2026-12-04 level-boss-designer: "Boss pattern vocabulary" and the Issue 6 table now use the ADR-0004 §8 names (QA G01); rename only, no behaviour, number or decision changes; port rule cites Q-176 (b)

### 2026-11-17 level-boss-designer: M5 Issue 1 specs check (Q-060) — **Proposed**
- **Revision 2026-11-17:** "Co-op mechanics when players are out" rewritten: N vs A, who counts as up (out, second wind, exited, left the run), drop vs revive rules (drops recompute at once and may complete; revives apply from the next cycle; timers never shorten; requirements floor at 1), and one row per Biome 1 requirement with its data home. New data fields: Hold `reviveGraceSeconds` (3–8, start 5), Lockdown AI `reviveDoorSeconds` (4–8, start 6). Open: Q-155 (Hold zone share), Q-156 (deploy pods vs "spawns keep N").
- Build findings for Issue 5 (sim): Lockdown AI need is live, not latched per cycle, so a revive raises it mid-cycle; HUD need reads up-or-returning while the sim reads up; Hold has no revive grace; Warden charge/chain targets don't rotate across players; revive-across-doors not built; Issue 2 must not reuse the second-wind timer for marker downs (Escape would wait on them).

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

### 2026-11-17 M5 Issue 5 build note (main session; for level-boss-designer)
- Built: Hold reads A live with `reviveGraceSeconds` 5 (data) for both the rate and `zoneShare` (Q-155 b); the Lockdown AI sync need is latched at the lowest A since the terminals lit and resets at Light, and its HUD now reads the sim's latched A (code finding 2). Pods already follow A at deploy (Q-156 a). Downed bodies never count in zones (test).
- Not built yet: Warden "never the same player twice in a row; a chain targets min(A, 3) players" (needs a target-other-player call on the enemy context) and "Revive across doors" (`reviveDoorSeconds`).
- Also built (Issue 5, later): the Warden never charges the same player twice in a row while 2+ are up, and a chain's links go at players not yet hit in it (once everyone up was hit, anyone but the player just charged), through a new `IEnemyContext.TargetPlayerExcluding` (default: no exclusion, so add-ons are unchanged; the enemy's own Threat-weighted pick stands unless excluded). The Lockdown "revive across doors" rule is still not built.
- Built 2026-11-20 (main session, the user asked for it): **Revive across doors**. A 2P+ down with a charge left opens, after the 60 f drop warning, the segment(s) on the shortest path between the marker's sector and the nearest up teammate's: the line's segment nearest their midpoint in phase 2; one segment per crossed arm in phase 3 (the shorter way round for opposite quadrants; an arm with a segment already open needs nothing). Held open until that revive ends (revived, locked at 0 charges, or the wave ends) or `reviveDoorSeconds` (6, `waves/lockdown-ai.json`), then it rises with the 60 f warning and the push. Built as an overlay on the segment states, so patterns and line drops are unchanged; the next phase-3 pattern waits for revive holds to end; a phase change or Meltdown clears them.

