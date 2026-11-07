# Boss: Lockdown AI

Status: Approved (user, 2026-11-07) · Owner: level-boss-designer · Last updated: 2026-11-07

Biome 1 boss (slot after W5). Built from `levels-and-bosses.md` "Lockdown AI (redesign for one frame)". Units: 1 u = 1 m, frames at 60 fps. Numbers are ranges; data holds the values (ADR-0003). Damage tiers as in `warden-unit.md` (**light** 6–10, **medium** 12–18, **heavy** 20–30); combat-designer tunes the values. **Sector** = a door region of this arena (glossary); not a Hold zone, and not the `zone` damage kind.

## Fantasy and purpose
The facility's security AI seals the block around you. Force-field doors carve **one arena** into sectors, and its core only opens when the team overrides terminals in different sectors at the same time. It is an **arena changer + co-op** boss.
- **Tests** what Containment taught: dash across lines and through rings (Warden), shoot objectives from range (Lockdown waves), take a position under pressure (Hold).
- **Checks: spreading out vs. aimed range.** A team splits across sectors, or someone with aimed range overrides terminals across the doors. Secondary check: burst inside the core windows.

## Arena: Lockdown core (`arena/lockdown-core`)
40 × 26 u (x ±20, y ±13), inside F. **Fixed arena-fit camera** for the whole fight. No cover, no other hazards: the doors and the live floor are the features.
```
 y=+13 +---------v---------+---------v---------+     v  = spawn vent, (±7, ±13), one per quadrant
       |                   N                   |     T  = terminal, (±12, ±7), one per quadrant
       |         T         N         T         |     NN = vertical door line x = 0 (phase 3), arms N and S
       |                   N                   |     == = horizontal door line y = 0 (phase 2+), arms W and E
  y=0  |=========W=========(CORE)=====E========|     CORE = (0, 0), r 1.8, solid, sits where the lines cross
       |                   S                   |     Each arm = 2 segments (inner, outer), split at its midpoint:
       |         T         S         T         |       W/E: inner 1.8–10.9, outer 10.9–20 (|x|)
       |                   S                   |       N/S: inner 1.8–7.4,  outer 7.4–13  (|y|)
 y=-13 +---------v---------+---------v---------+     8 segments in total; doors are 0.5 u thick
     x=-20                x=0                x=+20
```
**Sectors** are fixed by geometry, not by which doors are up: phase 1 = one sector; phase 2 = north half / south half (split by y = 0); phase 3 = four quadrants. A body's sector is the side of the line its centre is on. A dropped segment never changes sector membership.

### Door rules (ready to build)
| Rule | Value |
|---|---|
| **What a closed door blocks** | **Bodies only**: players, enemies and deployable placement. Dashes, knockback, pulls and push-outs stop at it like a wall (i-frames still run). Summons: combat-designer decides (digest C8; recommended: summons ignore doors, they're leashed) |
| **What passes** | **All damage**, both ways: player and enemy bullets, beams, lobs, areas, strikes, melee that reaches across. Doors are never `cover`; auto weapons target through them (line of sight ignores doors) |
| Pickups | ignore doors (magnet pull and wave-end pull-in go straight through) |
| Flow field | a closed segment is an impassable dynamic obstacle; rebuilt during its warning (every change has ≥ 60 f warning) so the field is current when the door goes live |
| **Rise** (closing) | warning decal: hazard stripes along the segment + edge glow, **60 f** (90 f for the phase-2 Door seal and phase-transition lines). When it goes solid, every body overlapping it is **pushed to the nearest free spot on the nearest side**, never inside the door. Players pushed take a **light hit** (i-frames ignore it; the push still happens) |
| Push-out ties and edge cases (qa G07) | a body exactly on the line: a player goes to their nearest active teammate's side; solo, to the side with a lit terminal, else north / west; an enemy goes to its target's side. Down bodies and Sentries push like any body. Deployables on the segment (mines, Frost Treads patches) despawn with no burst; friendly `zone` patches stay |
| **Drop** (opening) | 60 f warning (segment flickers, descending hum); harmless |
| Revive markers | snap ≥ 1.6 u from any door line, so a marker's 1.5 u radius never straddles a closed door |
| Unreachable enemies | the shared recycle rule: no path to any player for 3 s → walk to their sector's vent and respawn from a vent in an occupied sector, budget kept (`levels-and-bosses.md`) |
| Look (with art-director) | translucent force field, enemy hue, hard hazard-stripe base; must read as **a wall you can shoot through**, never as a floor hazard |

### Terminal rules
| Rule | Value |
|---|---|
| Body | solid pillar r 0.6 at (±12, ±7); blocks movement; **absorbs** shots that hit it (it's not cover for anything behind it, it's too small to matter) |
| States | **dark** → **lit** (ring glow, chime pitched per quadrant) → **armed** (locked glow, click) → reset to dark when the cycle ends or a sync fails. Terminals stay **dark while the core is open** (no pre-arming), and a phase threshold resets every terminal (qa G08) |
| Arming | a lit terminal arms when it has taken **`overrideDamage` 60–100** (start 80) from players: hits, area and `zone` ticks; **no DoT** (objective targets hold no statuses, digest C9). Flat at every N and A: it's a gate, not a sponge. No decay while lit |
| What it isn't | not an enemy: no HP bar, no statuses, no on-hit or on-kill procs, no XP or currency, not in the alive cap |
| Auto targeting | lit, unarmed terminals are **low-priority** auto targets (in range and line of sight, through doors); dark and armed ones are never targeted |
| Reach | from the door edge next to a neighbouring sector, the terminal there is ≤ 13 u away (within aimed range). Diagonal terminals are out of reach from most spots: at A = 4 in phase 3 the team must split at least two ways |

### Core rules
| Rule | Value |
|---|---|
| Body | solid, r 1.8, at (0, 0); hittable from every sector. The boss HP bar (with phase ticks at 70% and 35%) is the core's HP |
| **Closed** (default) | the shell **absorbs shots like cover**: no hit event, so no damage, statuses or procs (a spark and a "clang"). Statuses already on it keep their timers but deal 0 damage while closed. Autos never target the closed core |
| **Open** (the window) | a normal `enemy:boss`: takes damage, statuses and procs. **High-priority** auto target for weapons in range. Shell retracts with a bright emissive core and a rising alarm; the last 60 f tick down (warning ticks, flicker) |
| Window length | phase 1: **5 s**; phases 2–3, synced (A ≥ 2): **6 s**; phases 2–3, A = 1: **5 s** (ranges 4–7 s). Fixed by A on the tick it opens (qa G08) |
| Thresholds | HP clamps at 70% and 35% (overflow lost); the shell closes at once and the breather starts |
| Hazards | the core takes no hazard damage; it emits the Sweep laser and Purge ring |

### Sync rules (phases 2–3)
- A cycle lights **every terminal**. The **first** terminal armed starts the **sync window**. The core opens when **`needed`** terminals in **different sectors** are armed before the window ends.
- **`needed = max(1, min(A, sectors) − stallDrops)`** (sectors = 2 in phase 2, 4 in phase 3). The `max(1, …)` floor also covers a solo down: the built second wind marks the player out, and A = 0 must never open the core for free (qa G02).
- **Sync window:** **3 s** at A = 2, **4 s** at A = 3–4 (proposal). At `needed` = 1 no window is needed: arming any one terminal opens the core.
- **Failed sync:** every terminal disarms (buzzer, fizzle), relight after 2 s, and **the next window is 1 s wider** (cumulative for the fight, cap +4 s).
- **Anti-stall (decided, Q-095):** after **3 failed syncs in a row**, `stallDrops` goes up by 1 (one terminal fewer, min 1). A success resets the streak and `stallDrops` to 0. A phase threshold neither succeeds nor fails: the streak carries over, `stallDrops` resets (the new phase's need starts fresh).
- **A changes mid-cycle:** `needed` is recomputed at once. If the armed count already meets the new need, the core opens on that tick. A revived player raises `needed` from the next cycle, not the current one.
- Out players never count; a downed body near a terminal does nothing.

## Phases
Breather between phases: **120 f**, shell closed, no new adds, alive adds act. Cue: alarm sting, lighting change (white → amber → red), AI voice line. The door line for the next phase rises **inside the breather** with a 90 f striped warning, so players pick their side.

| Phase | HP | Doors | Teaches | Tests | Twist | Transition cue |
|---|---|---|---|---|---|---|
| **Intro** (~8 s) | — | open | — | — | — | "Subjects detected. Initiating lockdown." Core rises; HP bar fills |
| **1 Teach** | 100–70% | open | one terminal lit at a time, clockwise from the one farthest from the team; arm it → core opens 5 s | Sweep laser, Turret deploy | — | "Containment breach. Sealing sector." |
| **2 Test** | 70–35% | horizontal line (2 sectors) | split across the line (or reach across it) | sync min(A, 2); the line drops after each window and reseals: **pick your side** | Door seal | "Sector sealed. Quadrant protocol." |
| **3 Twist** | 35–0% | full cross (4 sectors); one segment drops at a time | sync min(A, 4); rotate through dropped segments | Live floor in your quadrant; Purge ring after each window | the arena rearranges every ~10 s | core cracks, lights die, "Purge." |

**Cycle per phase (proposal; timers in data):**
| Phase | Cycle |
|---|---|
| 1 | LIGHT one → armed → OPEN 5 s → CLOSE → relight after 3 s |
| 2 | line up → LIGHT all → sync → OPEN 6 s → CLOSE → **line drops for 6 s** (regroup) → **Door seal** (90 f) → LIGHT all … |
| 3 | LIGHT all → sync → OPEN 6 s → CLOSE → **Purge ring** → relight after 3 s. Independently: a **segment drop** every ~10 s (A = 1: ~6 s), each down for 8 s, at most 2 down at once |

Target length: **100–150 s** of fight (target ~117 s + ~8 s intro ≈ the 125 s `difficulty.md` budget), about 2 / 3 / 3 windows per phase.

## Limits (decided, Q-094; values in data)
| Limit | Value | What happens |
|---|---|---|
| Soft | **180 s** (`m3-wave-types.md`) | the shared add ramp only. **No enrage** (digest C7); rewards never shrink (Q-091) |
| **Hard** | **240 s** (range 210–270; ~1.9× target, like the Warden's 150 / 70 s) | **"Lockdown timeout": the AI withdraws.** On the limit tick the shell slams shut and the core sinks into the floor, every door drops, all adds despawn (wave-end order), voice line "Containment failed. Rerouting." The wave **fails** and the biome **ends without its boss reward**; the run continues |

- **Clock:** the wave clock includes the ~8 s intro and keeps running through the 120 f breathers. A limit that lands on a threshold tick fails the wave (a threshold clamp isn't the objective). Same-tick order holds: if the core dies on the limit tick, it's a clear (`core-loop.md`).
- **What a failed biome boss costs** (within Q-092, "only survival is needed to move on, but reward based on success"): **lost**: the boss clear reward (what it pays is TBD: systems-designer, qa G04) and the "boss defeated" mark on the results screen (and any challenge that needs the kill). **Kept**: XP and currency earned in the fight, the floor pull-in, the break and its shop (Q-093), and the next biome starts as normal, with no extra difficulty.
- **The slice (M3):** Biome 1 is the whole run, so after a withdraw the run ends on the results screen as **survived, boss not defeated** (not a loss). ui-ux and systems word it.
- **Why 240 s:** the anti-stall rules guarantee progress, so the limit only catches teams far behind on damage. At ~60% of the expected DPS a team needs ~13 windows, about 200–220 s with intro and breathers; 240 s lets them finish. Check: < 2% of biome-boss fights hit it (bot sim).
- **The withdraw never adds time:** its animation plays under the 1.5 s "WAVE FAILED" banner; the core is untargetable from the limit tick.

## Attacks
All wind-ups ≥ 24 f at every difficulty (lint). Decals are top layer, enemy hue, hazard-stripe edges; they draw over the live floor and through doors.

| Attack | Phase | Wind-up @60 | Danger shape | Counterplay | Audio cue |
|---|---|---|---|---|---|
| **Sweep laser** | 1–3 | **40 f** | sector-shaped decal from the core to the walls (r 24), 120°, centred on the target's bearing; start edge + arrow. Beam 0.6 u, rotates over 60 f, passes doors | dash **across** the beam (the Warden's lesson), or stand outside the 120° arc | core hum rising, a "scan" chirp when it rotates |
| **Turret deploy** | 1–3 | **45 f** | ring markers r 1.2 in occupied sectors (≥ 4 u from players, ≥ 3 u from the core, not on door or terminal cells); pod impact inside | leave the ring; kill the Sentry while it rises (60 f), or avoid its fan arc | ceiling hatch clank, falling whistle |
| **Door seal** | 2 | **90 f** | the whole horizontal line striped and glowing | **pick your side**; anyone on the line is pushed to the nearest side and takes a light hit | klaxon "whoop" ×3, servo grind |
| **Segment drop / rise** | 3 | **60 f** each | the segment flickers (drop) / stripes (rise) | plan the rotation; don't stand in a gap when it rises | descending hum / rising hum |
| **Live floor** | 3 | **60 f** | one quadrant (the one with the most active players; ties random) striped: live stripes 2.5 u, safe lanes ≥ 2 u, ≥ 2 safe lanes, the terminal always on a safe lane. Live for 180 f | **stand in a lane**, or leave through a dropped segment. Hurts enemies too (lure adds onto it; those kills credit nobody and drop nothing, digest C6) | electrical buzz building, a breaker "clunk" when it goes live |
| **Purge ring** | 3 | **36 f** | core flare + ring outline at the core; the ring (1 u thick) expands from r 2 to the walls at 12 u/s (~110 f), passes doors | **dash through it** (the Warden's lesson) | inhale "whoom", bass pulse on release |

**Attack data fields:**
| Attack | `form` | `damageKind` | `targeted` | `heavy` | Damage tier |
|---|---|---|---|---|---|
| Sweep laser | beam | hit (one per player per sweep) | yes | yes (≥ 30 f recovery) | medium |
| Pod impact | area | hit | no | no | light |
| Door seal / segment rise push | strike | hit | no | no | light |
| Live floor | area | **zone** (entry, then every 30 f) | no | no | light per tick, untyped |
| Purge ring | area | hit (one per player) | no | no | medium–heavy |

**Scheduler rules:** one AI attack wind-up starts per 30 f at most; **Live floor and Purge ring never share active frames**; Sweep never fires during a Purge ring; ≥ 30 f from the end of one attack's active frames to the next wind-up. Sweep roughly every 6 s (P3: 8 s); deploy every ~20 s (P3: ~25 s); live floor every ~12 s.

## Adds
From each quadrant's vent, **only vents in occupied sectors** (weighted by active players per sector), 30 f spawn marker, ≥ 8 u from players; if no vent qualifies the spawn waits. Budget, caps and timing: **TBD (difficulty)** (`docs/design/content/waves/m3-wave-types.md`).
| Phase | Pool |
|---|---|
| 1 | Crawler, Guard; Sentries from deploys |
| 2 | + Lunger, Shield projector (Overload's job: strip bubbles) |
| 3 | + Bloater (lure them onto the live floor) |

All adds despawn when the core dies or the AI withdraws (wave end order, `core-loop.md`).

## Resist notes
The core follows `interactions.md` §5.8 (and §4.4) exactly. In this fight: it never moves, so Frosted only matters as "counts as frozen for Shatter" (inside windows); there is no boss shield, so Overload is burst damage on the core plus full bubble strips on adds; armor 0–5 (start 3), shred works as normal. The shell is not a resist: while closed, nothing reaches the core at all.

## Co-op mechanics and the solo version
**Count-based mechanics scale the number of things, not just HP (Q-097):** terminals needed = min(A, sectors); turret pods follow A; core HP alone carries the N scaling.

| Mechanic | 2–4 active players | A = 1 |
|---|---|---|
| Terminal sync | `needed` terminals in different sectors within the window | any one terminal opens the core (5 s window) |
| Door seal (P2) | split across the line | stay on either side; the AI's adds come from your side only |
| Segment drops (P3) | every ~10 s | every ~6 s, so you can rotate away from the live floor |
| Turret deploy | pods by A at deploy time (2 / 2 / 3 at A = 2 / 3 / 4), one per occupied sector first | 1 pod |
| **Revive across doors** (**M5**, needs co-op revives; M3 ships without it) | when a player goes out (and the team has a charge), the segment(s) on the shortest path between their marker's sector and the nearest active teammate's sector drop (60 f warning) until the revive ends or 6 s pass, then rise (60 f warning, push) | — (second wind is automatic) |
| Live floor quadrant | the most-occupied quadrant (anti-stack) | your quadrant |

**Auto vs. aimed:** autos clear their sector's adds, arm the lit terminal in their sector, and pile onto the open core. Aimed players can arm a neighbouring sector's terminal from the shared door, so a stacked team with an aimed player still syncs at A = 2–3.

## Scaling 1/2/3/4 players
Numbers use the run's player count N; mechanics use active players A.

| | 1 | 2 | 3 | 4 | Basis |
|---|---|---|---|---|---|
| Core HP × | 1.0 | 1.7 | 2.3 | 2.9 | N (`difficulty.md`) |
| Base core HP (1P, Normal) | 4,500–7,000 (~5,800) | | | | ~8 windows × ~5.3 s × ~140 single-target DPS per player at W5 (balance confirms) |
| Pods per deploy | 1 | 2 | 2 | 3 | **A** at deploy time (was N), capped by Sentry `maxAlive` (2 / 3 / 3 / 4, by N) |
| Add budget | TBD (difficulty) | | | | N |
| `overrideDamage` | 60–100 | same | same | same | flat |
| Terminals needed (P2 / P3) | 1 / 1 | 2 / 2 | 2 / 3 | 2 / 4 | max(1, min(A, sectors) − stallDrops) |
| Sync window | — | 3 s | 4 s | 4 s | A; +1 s per failed sync (cap +4) |
| Core window (P2–P3) | 5 s | 6 s | 6 s | 6 s | A |
| Segment drop interval (P3) | ~6 s | ~10 s | ~10 s | ~10 s | A |
| Soft / hard limit | 180 / 240 s | same | same | same | flat |
| Wind-ups, shapes, attack cadence | same | same | same | same | learnable |

## Build checks
| Build / team | Problem | Way through |
|---|---|---|
| All-auto team that stacks | can't arm terminals in other sectors | split at the 6 s regroup before the Door seal; rotate through dropped segments in P3; failed syncs widen the window and the anti-stall drops the need |
| Pure aimed | adds pile up in your sector | fallback fire still clears; arm two sectors' terminals from one door spot |
| Low burst / DoT | damage only lands in windows; DoT doesn't arm terminals | more cycles (no enrage, hard limit at 240 s); DoT and chill applied in a window keep working inside it; hits from the same weapons arm terminals |
| Melee | must reach the core | the core touches all four quadrants at the cross; melee reaches across doors |
| Low mobility | live floor, rings | safe lanes ≥ 2 u (walk), the ring is dashable once per cycle and the dash is fixed-distance |

**Aimed-weapon moments:** cross-door terminal overrides (≤ 13 u), charged shots into the core window, sniping rising Sentries. **Auto jobs:** each sector's adds, the local terminal, the open core.

## Expected failure modes
- **Everyone stacks in one sector;** only aimed builds can sync. Accepted as the build check; anti-stall guards it.
- **Accidental early arm:** stray auto fire arms a terminal and starts a window before the team is ready. Auto range keeps this mostly in-sector; accepted (a fail widens the next window).
- **Add pile-ups at doors:** handled by the unreachable recycle rule; test at 4P.
- **Live floor + Purge ring too dense at 4P:** the scheduler forbids shared active frames; the 4P phase 3 squint test (art) must pass before Issue 15 ships.
- **Push-out confusion** when a segment rises under a player. Playtest whether the nearest-side push feels fair; fall back to "segments never rise under a player" (delay the rise) if not.
- **Stalls:** a team that keeps failing syncs or bots that never split. Guards: window widening, anti-stall need drop, the 240 s hard limit; bot runs at 1P and 4P must finish (Issue 15).
- **Withdraw feels like a loss:** a team that survived 4 minutes gets no boss reward. Intended (Q-092); the results line must say "survived" clearly. Watch the hard-limit rate (< 2%).
- **DoT builds feel weak** because ticks outside windows deal 0 and DoT doesn't arm terminals. Balance watch; if it's bad, let statuses pause instead of ticking for 0.

## Smallest prototype
Grey-box 40 × 26 arena; the 8 door segments as flow-field toggles with push-out; 4 terminals with `overrideDamage`; the core with open/closed states and the window; the hard-limit withdraw. No attacks, Crawlers only. Bot players at A = 1–4 (and A dropping mid-cycle): measure syncs per minute, failed syncs, `stallDrops` reached, time to finish each phase, and the flow-field rebuild time per door change (must fit inside the 60 f warning). Then add the attacks one at a time in phase order.

## Decisions (user, 2026-11-06)
- **Q-094:** hard limit for both bosses; this spec proposes 240 s and the withdraw rule above (see Limits).
- **Q-095 (i):** anti-stall need drop, yes.
- **Q-097:** count-based mechanics scale by A (terminals, pods).
- Open: what a boss clear pays (systems, G04); the final boss's hard-limit rule (biome 3, not M3; a withdraw can't "move on" from the last fight). TBD: level-boss-designer with systems before Biome 3.

## Needs registration (for systems-designer; `interactions.md`)
- **Force-field door** (`arena-object/force-door`): blocks bodies (players, enemies, deployable placement, dash, displacement; summons per C8), never damage or line of sight; dynamic flow-field obstacle; push-out on rise (+ light `hit`) with the G07 tie rules; segments; revive-marker clearance 1.6 u.
- **Terminal** (`objective-target/terminal`): lit / armed states, `overrideDamage` meter from player hits and area / `zone` ticks (no DoT), no statuses or procs, low auto priority, no rewards.
- **Core shell**: a boss state that absorbs shots like cover (no hit event); statuses deal 0 while closed; high auto priority while open.
- **Sync rule**: `needed = max(1, min(A, sectors) − stallDrops)` armed terminals in distinct sectors within a window; widen on fail; `stallDrops` +1 after 3 fails in a row; recomputed when A changes.
- **Sectors by geometry** (side of a door line), independent of door state; used by sync, add spawns, turret pods, live floor and revive drops.
- **Live floor**: hostile hazard floor, `zone`, untyped, hurts enemies, no kill credit and no drops (C6); layer order below decals and revive markers.
- **Boss withdraw at the hard limit** (shared with the Warden): the boss becomes untargetable on the limit tick, the wave fails, the boss reward is skipped.
- **Revive door drop** (M5): going out (with a team charge) drops the segments between marker and nearest active teammate for ≤ 6 s.
- Reused verbs from `warden-unit.md`: `verb/sweep-beam`, `verb/expanding-ring`, `verb/deploy`.

## Review notes

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): **Approve** (non-blocking fixes)
- Open questions 1 and 2 → Q-094 (no hard limit, rec (a)) and Q-095 (i) (anti-stall, rec yes).
- Call the door regions **sectors** (glossary; "zone" collides with Hold zones and `zone` damage).
- Revive-across-doors needs co-op revives: schedule it in M5, not Issue 15.
- Summons vs doors: `interactions.md` §11.7 recommends summons ignore doors; combat-designer settles it (digest C8). Terminals take area/zone ticks but not DoT (objective targets hold no statuses, C9).
- Live-floor kills credit nobody and drop nothing (C6). Watch the 4P phase 3 squint test before Issue 15 ships.

### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G07 push-out holes:** a solo body exactly on the line (the tie rule needs a teammate); a push target that's taken (terminal, body, live floor); a solo **down** body; a deployed Sentry; deployables on the segment (mines, Frost Treads patches). Proposal: solo tie → the side with the lit terminal, else north/west; push to the nearest free spot; down bodies and Sentries push like any body; deployables on the segment despawn with no burst; friendly `zone` patches stay. TP-M3-86, charter C1.
- **G08 sync timing:** are terminals dark during an open window (no pre-arming)? Is the window length (by A) fixed when it opens? Does a threshold reset every terminal? Proposal: yes to all three. TP-M3-69, 81.
- **G02:** the built solo second wind marks the player out during the down. If the plug-in counts "players not out", A = 0 and min(0, sectors) = 0 opens the core. The need must stay 1 during a solo down. TP-M3-88.

### 2026-11-06 level-boss-designer: revised for Q-094, Q-095, Q-097
- Changed: door regions renamed **sectors**; new Limits section (soft 180 s add ramp only, **hard 240 s → the AI withdraws, wave failed, biome ends without its boss reward, run continues**; slice ends "survived, boss not defeated"); anti-stall decided (`stallDrops`, reset rules); `needed = max(1, …)` (G02); turret pods follow A (Q-097); revive-across-doors moved to M5; terminals take no DoT (C9); summons vs doors deferred to combat-designer (C8); G07 push-out and G08 sync-timing proposals adopted; live-floor kills drop nothing (C6). Open questions replaced by a Decisions section.
