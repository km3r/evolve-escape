# Boss: Lockdown AI

Status: Approved (user, 2026-11-07); **revision Proposed 2026-11-13** (playtest F07, F21, F22; C1 / C11 / C12): door variety, longer windows, Meltdown, core-state readability; **boss pass 2026-11-16 (M4 F2): fixes + retune, Proposed**; **2026-11-20 (playtest 2026-11-17 G1 / G2): attack sources, door and live-floor looks, damage step, Proposed**; **Pattern form (N1) Approved (user, 2026-12-04)** · Owner: level-boss-designer · Last updated: 2026-12-04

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
**Sectors** are fixed by geometry, not by which doors are up: phase 1 = one sector; phase 2 = the two halves of **the line on screen** (horizontal: north / south by y = 0; vertical: west / east by x = 0; see Door variety); phase 3 = four quadrants. A body's sector is the side of the line its centre is on. A dropped segment never changes sector membership.

**Segment IDs** (data): 0 W outer, 1 W inner, 2 E inner, 3 E outer, 4 N inner, 5 N outer, 6 S inner, 7 S outer. Horizontal line = 0–3, vertical line = 4–7.

### Door rules (ready to build)
| Rule | Value |
|---|---|
| **What a closed door blocks** | **Bodies only**: players, enemies and deployable placement. Dashes, knockback, pulls and push-outs stop at it like a wall (i-frames still run). Summons: combat-designer decides (digest C8; recommended: summons ignore doors, they're leashed) |
| **What passes** | **All damage**, both ways: player and enemy bullets, beams, lobs, areas, strikes, melee that reaches across. Doors are never `cover`; auto weapons target through them (line of sight ignores doors) |
| Pickups | ignore doors (magnet pull and wave-end pull-in go straight through) |
| Flow field | a closed segment is an impassable dynamic obstacle; rebuilt during its warning (every change has ≥ 60 f warning) so the field is current when the door goes live |
| **Rise** (closing) | warning: amber chevrons along the segment + an amber **ghost of the wall**, **60 f** (90 f for the phase-2 Door seal and phase-transition lines). When it goes solid, every body overlapping it is **pushed to the nearest free spot on the nearest side**, never inside the door. Players pushed take a **light hit** (i-frames ignore it; the push still happens) |
| Push-out ties and edge cases (qa G07) | a body exactly on the line: a player goes to their nearest active teammate's side; solo, to the side with a lit terminal, else north / west; an enemy goes to its target's side. Down bodies and Sentries push like any body. Deployables on the segment (mines, Frost Treads patches) despawn with no burst; friendly `zone` patches stay |
| **Drop** (opening) | 60 f warning (the field blinks at ~2.5 Hz, descending hum), then sinks into its rail; harmless |
| Revive markers | snap ≥ 1.6 u from any door line, so a marker's 1.5 u radius never straddles a closed door |
| Unreachable enemies | the shared recycle rule: no path to any player for 3 s → walk to their sector's vent and respawn from a vent in an occupied sector, budget kept (`levels-and-bosses.md`) |
| Look (with art-director) | a translucent red force field (~1.2 u tall) that **rises out of a floor rail**: hot top edge, white base, red light spilled on the floor both sides (so the line reads end-on); slams up with a flash. The rail stays visible for the wave once its line has been used. Must read as **a wall you can shoot through**, never as a floor hazard. Greybox 2026-11-17; art-director restyles (M6) |

### Door variety (Proposed 2026-11-13, F21: "door raising clear, could be more variable")
What varies: **which** doors, **how many**, **when**, and **in what order**. What never varies: the drop language (blink + descending hum, 60 f) and the rise language (amber chevrons + ghost wall, 60 f / 90 f, push-out). Players liked that the doors read clearly; only the pattern changes.

**Phase 2: the line alternates.**
| Rule | Value |
|---|---|
| First line | horizontal (north / south), as before: it's the teach |
| Each reseal | the **other** orientation (`order: alternate`): horizontal ↔ vertical (west / east, segments 4–7). Data option `random` (seeded, never the same orientation 3 times running) |
| Sectors and sync | follow the line on screen. The switch happens on the tick the new line's 90 f Door seal warning starts; a cycle's terminals light on that same tick, so the warning shows where to stand |
| Regroup | after each window: the line drops (60 f), stays down **3 s** (was 6), then the other line's seal warning |
| Revive markers, push-out, tie rules | as Door rules; the vertical line's tie side is west (solo with no lit terminal) |

**Phase 3: door patterns.** One pattern at a time; the next starts a random **8–12 s** (A = 1: **5–7 s**) after the last pattern's segments are all back up. Never the same pattern twice in a row. Seeded from the encounter RNG.
| Pattern | Drops (one set picked at random) | Down | Weight | What it does |
|---|---|---|---|---|
| `single` | any 1 segment | 8 s | 3 | a gate between two quadrants (the M3 behaviour) |
| `pair` | [0, 3] · [1, 2] · [4, 6] · [5, 7] | 7 s | 2 | two opposite gates: briefly two halves again, in either orientation |
| `ring` | [0, 3, 5, 7] (every outer segment) | 5 s | 1 | the team can circle along the walls; a regroup beat |
| `hub` | [1, 2, 4, 6] (every inner segment) | 5 s | 1 | every quadrant meets at the core: stacked teams and melee reach it and each other |

- Every segment of a pattern warns and drops together, and rises together (one flow-field rebuild per change, inside the 60 f warning).
- The Live floor still picks the busiest quadrant; a pattern can be the way out of it.
- Revive drops (M5) are separate events and may overlap a pattern; a segment held down by either stays down.
- Test matrix: 4 patterns × A = 1–4; push-out and the flow rebuild are the same code for any set, so the tests loop over every set.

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
| Body | solid, r 1.8, at (0, 0); hittable from every sector. The boss HP bar (with phase ticks at 70%, 35% and 10%) is the core's HP |
| **Closed** (default) | the shell **absorbs shots like cover**: no hit event, so no damage, statuses or procs (a spark and a "clang"). Statuses already on it keep their timers but deal 0 damage while closed. Autos never target the closed core |
| **Open** (the window) | a normal `enemy:boss`: takes damage, statuses and procs. **High-priority** auto target for weapons in range. Shell retracts with a bright emissive core and a rising alarm; the last 60 f tick down (warning ticks, flicker) |
| Window length | phase 1: **7 s** (was 5); phases 2–3, synced (A ≥ 2): **8 s** (was 6); phases 2–3, A = 1: **7 s** (was 5) (ranges 5–9 s). Fixed by A on the tick it opens (qa G08). Proposed 2026-11-13 (F07): the window is the fight's uptime, so it's the structural lever |
| Thresholds | HP clamps at 70%, 35% and 10% (overflow lost); the shell closes at once and the breather starts |
| **Meltdown** (10–0%, Proposed 2026-11-13) | after the 10% breather the shell **blows open for good**: no terminals, every door segment drops (60 f warning), the core takes damage until it dies. See Phases |
| Hazards | the core takes no hazard damage; it emits the Sweep laser and Purge ring |

### Core state readability (Proposed 2026-11-13, F22: "core sealed mechanic needs some visual indication")
For art-director (C11), with ui-ux (boss bar) and audio. The greybox shows only the bar and a HUD line; with real models the core itself must say its state. Readable from anywhere in the 40 × 26 arena in **< 0.5 s** with four players' VFX on screen; **sealed vs open differ in silhouette and motion**, not only hue (colourblind rule).

| State | Players must read | Must be visible (shape / motion) | Audio |
|---|---|---|---|
| **Sealed** | "my shots do nothing here" | closed armour shutters over a dark, matte core (no emissive); every shot sparks and **visibly deflects** off the shell, with no damage numbers; boss bar greyed with a lock mark | metallic "clang" per hit (rate-limited) |
| **Sync progress** | "how many more terminals" | **lock pips** on the shell, one per `needed` (1–4), each lights when a terminal arms; a floor conduit from each armed terminal to the core pulses toward it. A pip disappears when the anti-stall drops the need | one click per pip, a chord when the last one lights |
| **Open** | "hit it now" | shutters retract within ~20 f; bright emissive core and a rising light column (the silhouette grows taller); bar un-greys | rising alarm |
| **Closing** | "last second" | the last 60 f: shutters creep back, core flickers, ticks on the bar | warning ticks |
| **Meltdown** | "open for good, finish it" | shutters blown off (gone), cracked core, red strobe on the floor around it | alarm loop |

- Damage stages on the core model at 70 / 35 / 10% (pairs with F06's "damage stages on eventual models").
- The open core must never look like a terminal (lit terminals = ring glow at floor height; the open core = vertical light column), and a sealed core must never look like cover players can hide behind (it is, for shots, but nothing should invite standing behind it).

### Sync rules (phases 2–3)
- A cycle lights **every terminal**. The **first** terminal armed starts the **sync window**. The core opens when **`needed`** terminals in **different sectors** are armed before the window ends.
- **`needed = max(1, min(A, sectors) − stallDrops)`** (sectors = 2 in phase 2, 4 in phase 3). The `max(1, …)` floor also covers a solo down: the built second wind marks the player out, and A = 0 must never open the core for free (qa G02).
- **Sync window:** **3 s** at A = 2, **4 s** at A = 3–4 (proposal). At `needed` = 1 no window is needed: arming any one terminal opens the core.
- **Failed sync:** every terminal disarms (buzzer, fizzle), relight after 2 s, and **the next window is 1 s wider** (cumulative for the fight, cap +4 s).
- **Anti-stall (decided, Q-095):** after **3 failed syncs in a row**, `stallDrops` goes up by 1 (one terminal fewer, min 1). A success resets the streak and `stallDrops` to 0. A phase threshold neither succeeds nor fails: the streak carries over, `stallDrops` resets (the new phase's need starts fresh).
- **A changes mid-cycle:** `needed` is recomputed at once. If the armed count already meets the new need, the core opens on that tick. A revived player raises `needed` from the next cycle, not the current one.
- Out players never count; a downed body near a terminal does nothing.

## Phases
Breather between phases: **120 f**, shell closed, no new adds, alive adds act. Cue: alarm sting, lighting change (white → amber → red), AI voice line. The door line for the next phase rises **inside the breather** with a 90 f rise warning, so players pick their side (into Meltdown, every segment drops instead).

| Phase | HP | Doors | Teaches | Tests | Twist | Transition cue |
|---|---|---|---|---|---|---|
| **Intro** (~8 s) | — | open | — | — | — | "Subjects detected. Initiating lockdown." Core rises; HP bar fills |
| **1 Teach** | 100–70% | open | one terminal lit at a time, clockwise from the one farthest from the team; arm it → core opens 7 s | Sweep laser, Turret deploy | — | "Containment breach. Sealing sector." |
| **2 Test** | 70–35% | one line (2 sectors), **horizontal then vertical, alternating** | split across the line (or reach across it) | sync min(A, 2); the line drops after each window and the **other** line seals: **read the split, pick your side** | Door seal | "Sector sealed. Quadrant protocol." |
| **3 Twist** | 35–10% | full cross (4 sectors); **door patterns** (single, pair, ring, hub) | sync min(A, 4); rotate through dropped segments | Live floor in your quadrant; Purge ring after each window | the arena rearranges every 8–12 s | core cracks, lights die, "Purge." |
| **Meltdown** (Proposed) | 10–0% | every segment drops | — | the core is open for good: damage race through Sweeps and Purge rings | the shell fails | shutters blow off, red strobe, "Core integrity critical." |

**Cycle per phase (proposal; timers in data; revised 2026-11-13):**
| Phase | Cycle |
|---|---|
| 1 | LIGHT one → armed → OPEN **7 s** → CLOSE → relight after **2 s** (was 3) |
| 2 | line up → LIGHT all → sync → OPEN **8 s** → CLOSE → the line drops (60 f), down **3 s** → the **other** line's Door seal (90 f); **terminals light as the warning starts** → sync … (was: down 6 s, light after the seal rose +1 s; ~9.5 s → ~4 s of dead time) |
| 3 | LIGHT all → sync → OPEN **8 s** → CLOSE → **Purge ring** → relight after **2 s**. Independently: a **door pattern** every 8–12 s (A = 1: 5–7 s), one at a time |
| Meltdown | 120 f breather → every segment drops (60 f) → shell open until the core dies; Sweep every ~5.5 s, Purge ring every 5 s; no Live floor, no new deploys; adds keep coming |

Failed-sync relight: **1.5 s** (was 2).

Target length: **100–150 s** of fight (target ~117 s + ~8 s intro ≈ the 125 s `difficulty.md` budget), about **2 / 2 / 2 windows** per phase, then Meltdown (~5–10 s). **Effect at the same HP (estimate):** the core is open ~50% of each cycle instead of ~35%, so a fight is ~25–30% shorter; the playtest's human (half the HP in 240 s) would get to ~70% in 240 s before any HP change, plus the 10% Meltdown sprint. Structure alone doesn't close the gap: the rest is HP, retuned by difficulty-designer against a human-strength baseline (C1; review note in `difficulty.md`).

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

**Every attack comes out of something (playtest G1, 2026-11-20).** Each attack has a visible **source** on the core or the floor, and the wind-up plays on it as well as on the decal. The source reads the core's telegraph, so it never disagrees with the hit. The shared decals stay as they are. Sources are greybox (client); art-director restyles them (M6).

| Attack | Phase | Wind-up @60 | Source (wind-up on it) | Danger shape | Counterplay | Audio cue |
|---|---|---|---|---|---|---|
| **Sweep laser** | 1–3 | **40 f** | **emitter turret on the core's crown**, tracking the nearest player at rest. Wind-up: swings to the beam's start edge while its lens charges red → white. Active: turns with the beam, a hot bar dropping from its muzzle to the floor beam | sector-shaped decal from the core to the walls (r 24), 120°, centred on the target's bearing; start edge + arrow. Beam 0.6 u, rotates over 60 f, passes doors | dash **across** the beam (the Warden's lesson), or stand outside the 120° arc | core hum rising, a "scan" chirp when it rotates |
| **Turret deploy** | 1–3 | **45 f** | **hatch on the core**: the pod rises out of it (first ~30% of the wind-up), then is lobbed in an arc onto its impact ring, landing on the impact tick | ring markers r 1.2 in occupied sectors (≥ 4 u from players, ≥ 3 u from the core, not on door or terminal cells); pod impact inside | leave the ring (follow the lob); kill the Sentry while it rises (60 f), or avoid its fan arc | hatch clank, falling whistle |
| **Door seal** | 2 | **90 f** | the **floor rails** the line rises from | the whole line about to rise (horizontal or vertical, alternating): amber chevrons + an amber ghost of the wall | **read the split, pick your side**; anyone on the line is pushed to the nearest side and takes a light hit | klaxon "whoop" ×3, servo grind |
| **Door pattern drop / rise** | 3 | **60 f** each | the floor rails | every segment of the pattern blinks (drop) / shows chevrons + ghost wall (rise) at once | plan the rotation; don't stand in a gap when it rises | descending hum / rising hum (one cue per pattern, not per segment) |
| **Meltdown purge** | Meltdown | **36 f** | as Purge ring | as Purge ring, every 5 s | as Purge ring | as Purge ring, alarm loop under it |
| **Live floor** | 3 | **60 f** | **a floor conduit from the core to each band**: the power front runs out along it and reaches the band as it goes live; it stays lit while the band is live | one quadrant (the one with the most active players; ties random; see the build deviation in Failure modes) striped: live stripes 2.5 u, safe lanes ≥ 2 u, ≥ 2 safe lanes, the terminal always on a safe lane. Live for 180 f; white arcs crackle along the bands and the hot edge burns down like a fuse with the time left | **stand in a lane**, or leave through a dropped segment. Hurts enemies too (lure adds onto it; those kills credit nobody and drop nothing, digest C6) | electrical buzz building, a breaker "clunk" when it goes live |
| **Purge ring** | 3 | **36 f** | **vent ring round the core's base** (dim red at rest): heats to white and pulls in over the 36 f; the ring leaves from it | ring outline charging at r 2; the ring (1 u thick) expands to the walls at 12 u/s (~110 f), clear behind it, passes doors | **dash through it** (the Warden's lesson) | inhale "whoom", bass pulse on release |

**Attack data fields** (data holds the values; the 2026-11-20 values in brackets, all inside the tiers):
| Attack | `form` | `damageKind` | `targeted` | `heavy` | Damage tier |
|---|---|---|---|---|---|
| Sweep laser | beam | hit (one per player per sweep) | yes | yes (≥ 30 f recovery) | medium (18) |
| Pod impact | area (r 1.2 u) | hit | no | no | light (10) |
| Door seal / segment rise push | strike | hit | no | no | light (8) |
| Live floor | area | **zone** (entry, then every 30 f) | no | no | light per tick (7), untyped |
| Purge ring | area | hit (one per player) | no | no | medium–heavy (25) |

G2 (2026-11-20, "a little too easy now"): the step up is **threat, not HP**. More HP pushes slow teams into the 240 s limit; damage and sweep cadence don't.

**Scheduler rules:** one AI attack wind-up starts per 30 f at most; **Live floor and Purge ring never share active frames**; Sweep never fires during a Purge ring; ≥ 30 f from the end of one attack's active frames to the next wind-up. Sweep roughly every 5.5 s (P3: 7 s; Meltdown: 5.5 s); deploy every ~16 s (P3: ~20 s; Meltdown: none); live floor every ~10 s in P3 only; Purge ring after each window (P3) or every 5 s (Meltdown).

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
| Terminal sync | `needed` terminals in different sectors within the window | any one terminal opens the core (7 s window) |
| Door seal (P2) | split across the line (orientation alternates) | stay on either side; the AI's adds come from your side only |
| Door patterns (P3) | every 8–12 s | every 5–7 s, so you can rotate away from the live floor |
| Meltdown | everyone converges on the core | the same |
| Turret deploy | pods by A at deploy time (2 / 2 / 3 at A = 2 / 3 / 4), one per occupied sector first | 1 pod |
| **Revive across doors** (**M5**, needs co-op revives; M3 ships without it) | when a player goes out (and the team has a charge), the segment(s) on the shortest path between their marker's sector and the nearest active teammate's sector drop (60 f warning) until the revive ends or 6 s pass, then rise (60 f warning, push) | — (second wind is automatic) |
| Live floor quadrant | the most-occupied quadrant (anti-stack) | your quadrant |

**Auto vs. aimed:** autos clear their sector's adds, arm the lit terminal in their sector, and pile onto the open core. Aimed players can arm a neighbouring sector's terminal from the shared door, so a stacked team with an aimed player still syncs at A = 2–3.

## Scaling 1/2/3/4 players
Numbers use the run's player count N; mechanics use active players A.

| | 1 | 2 | 3 | 4 | Basis |
|---|---|---|---|---|---|
| Core HP × | 1.0 | 1.8 | 2.6 | 3.3 | N (`difficulty.md`; data `hpByPlayers`, 2026-11-13 retune) |
| Base core HP (1P, Normal) | 4,500–7,000 (data: 4,500, the range floor, since 2026-11-16; unchanged 2026-11-20) | | | | ~8 windows × ~5.3 s × ~140 single-target DPS per player at W5 (balance confirms). Retuned against a human-strength baseline (difficulty, C1) |
| Pods per deploy | 1 | 2 | 2 | 3 | **A** at deploy time (was N), capped by Sentry `maxAlive` (2 / 3 / 3 / 4, by N) |
| Add budget | TBD (difficulty) | | | | N |
| `overrideDamage` | 60–100 | same | same | same | flat |
| Terminals needed (P2 / P3) | 1 / 1 | 2 / 2 | 2 / 3 | 2 / 4 | max(1, min(A, sectors) − stallDrops) |
| Sync window | — | 3 s | 4 s | 4 s | A; +1 s per failed sync (cap +4) |
| Core window (P1 / P2–P3) | 7 / 7 s | 7 / 8 s | 7 / 8 s | 7 / 8 s | A |
| Door pattern interval (P3) | 5–7 s | 8–12 s | 8–12 s | 8–12 s | A |
| Meltdown | from 10% HP | same | same | same | flat |
| Soft / hard limit | 180 / 240 s | same | same | same | flat |
| Wind-ups, shapes, attack cadence | same | same | same | same | learnable |

## Build checks
| Build / team | Problem | Way through |
|---|---|---|
| All-auto team that stacks | can't arm terminals in other sectors | split at the 3 s regroup before the Door seal; rotate through dropped segments in P3 (a `ring` or `hub` pattern opens everything for 5 s); failed syncs widen the window and the anti-stall drops the need |
| Pure aimed | adds pile up in your sector | fallback fire still clears; arm two sectors' terminals from one door spot |
| Low burst / DoT | damage only lands in windows; DoT doesn't arm terminals | more cycles (no enrage, hard limit at 240 s); DoT and chill applied in a window keep working inside it; hits from the same weapons arm terminals |
| Melee | must reach the core | the core touches all four quadrants at the cross; melee reaches across doors |
| Low mobility | live floor, rings | safe lanes ≥ 2 u (walk), the ring is dashable once per cycle and the dash is fixed-distance |

**Aimed-weapon moments:** cross-door terminal overrides (≤ 13 u), charged shots into the core window, sniping rising Sentries. **Auto jobs:** each sector's adds, the local terminal, the open core.

## Expected failure modes
- **Everyone stacks in one sector;** only aimed builds can sync. Accepted as the build check; anti-stall guards it.
- **Accidental early arm:** stray auto fire arms a terminal and starts a window before the team is ready. Auto range keeps this mostly in-sector; accepted (a fail widens the next window).
- **Add pile-ups at doors:** handled by the unreachable recycle rule; test at 4P.
- **Vertical line surprise** (P2): the first vertical reseal pushes players who stood on x = 0. The 90 f chevrons and ghost wall show it; if the playtest shows it feels unfair, the first vertical seal gets 120 f.
- **`ring` / `hub` make the sync trivial** for a stacked team: intended relief (5 s, weight 1 of 7); if bots show syncs cluster only in those windows, cut their weight.
- **Meltdown too swingy:** at 4P a strong team may burn 10% in 2 s and never see it; fine. A weak team sits in Purge rings for 20+ s; if deaths spike there, stretch the purge to 7 s.
- **Longer windows make strong teams skip phases** (overflow is lost at thresholds, so not by much); bot check: no phase ends in a single window at the human-strength baseline.
- **Live floor quadrant (build deviation, 2026-11-16):** the build picks the quadrant of the player nearest the core, not the busiest one. Same result at 1P; for co-op the busiest-quadrant rule is still TBD (keep or adopt nearest-to-core after a 4P playtest).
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
- **Force-field door** (`feature/door`): blocks bodies (players, enemies, deployable placement, dash, displacement; summons per C8), never damage or line of sight; dynamic flow-field obstacle; push-out on rise (+ light `hit`) with the G07 tie rules; segments; revive-marker clearance 1.6 u.
- **Terminal** (`objective-target/terminal`): lit / armed states, `overrideDamage` meter from player hits and area / `zone` ticks (no DoT), no statuses or procs, low auto priority, no rewards.
- **Core shell**: a boss state that absorbs shots like cover (no hit event); statuses deal 0 while closed; high auto priority while open.
- **Sync rule**: `needed = max(1, min(A, sectors) − stallDrops)` armed terminals in distinct sectors within a window; widen on fail; `stallDrops` +1 after 3 fails in a row; recomputed when A changes.
- **Sectors by geometry** (side of a door line), independent of door state; used by sync, add spawns, turret pods, live floor and revive drops.
- **Live floor**: hostile hazard floor, `zone`, untyped, hurts enemies, no kill credit and no drops (C6); layer order below decals and revive markers.
- **Boss withdraw at the hard limit** (shared with the Warden): the boss becomes untargetable on the limit tick, the wave fails, the boss reward is skipped.
- **Revive door drop** (M5): going out (with a team charge) drops the segments between marker and nearest active teammate for ≤ 6 s.
- Reused from `warden-unit.md` (ADR-0004 §8): `piece/sweep-beam`, `telegraph` strike `ring`, `verb/spawn-enemy`.
- **Door patterns** (2026-11-13): named segment sets with weight and down time, one at a time, interval by A; phase-2 line orientation (alternate / random) and sectors that follow the line on screen. Data in the boss's params, no new verb.
- **Meltdown** (2026-11-13): a final boss phase where the shell is permanently open and all doors drop; a timed Purge ring.

## Pattern form (N1)
Status: **Approved** (user, 2026-12-04) · Last updated: 2026-12-04 · For N1 Issue 9 (the port, the part rig, and removing the per-boss code; the same spike bar as the Warden).

The Lockdown AI **as the code plays it today** (Q-176 (b)), in the ADR-0004 §8 names (the one ID list, frozen 2026-12-04; `levels-and-bosses.md` "Boss pattern vocabulary (N1)" uses the same names). Names in the "Values" columns are today's C# or data parameter names. Today it is two plug-ins:
- `behaviour/lockdown-ai` (`LockdownAiBehaviour.cs`) runs the attacks.
- `objective/lockdown-ai` (`LockdownAiObjective.cs`, 618 lines) runs the cycle, terminals, sync, doors, sectors, vents and revive doors.

They share one flag: the objective closes the shell, and the behaviour takes `ShellJustClosed` once for the Purge; in the pattern that flag is the runner event `channel-closed:channel/shell`, read with `if: { "pending": … }`. The pattern form is **one boss pattern with two tracks**, the phases' **`attacks`** and the **`director`** (today's cycle), plus the arena's feature sets. P1–P3 and Meltdown = code phase index 0–3. "(data)" = set in `enemies/lockdown-core.json` or `waves/lockdown-ai.json` today; the rest are C# defaults that move into data unchanged.

**Framework (stays):**
- HP: 4500 (data), `hpByPlayers` 1 / 1.8 / 2.6 / 3.3 (N).
- Phases: `fromHp` 1.0 / 0.7 / 0.35 / 0.1, breather 120 f, armor 0, displace immune, never moves.
- Limits: soft 180 s, hard 240 s (withdraw).
- Intro: 8 s.

**`director`** (the cycle; the gate; it owns `channel/shell`)
| Phase | `onEnter` (in the breather) | Cycle | Values |
|---|---|---|---|
| P1 | spawn the core, shell closed | wait the intro (first cycle only) or the relight → light **one** terminal (first: the farthest from the team's centre; then clockwise) → armed → shell open 7 s → close → relight 2 s | `windowSeconds`[0] 7, `relightSeconds` 2, `overrideDamage` 60 (data) |
| P2 | clear terminals, shell closed, `stallDrops` 0 (the fail streak is kept); the first line (`horizontal`) rises, 90 f warning | relight 2 s → light all 4 → sync over 2 sectors (the line's halves) → open 8 s (A = 1: 7 s) → close → the line drops (60 f) → down 3 s → the other line rises (90 f); terminals relight on the tick its warning starts | `windowSeconds`[1] 8, `soloWindowSeconds` 7, `lineDownSeconds` 3, `phase2Lines` horizontal / alternate (data) |
| P3 | as P2, with the full cross (8 segments) | relight 2 s → light all → sync over 4 quadrants → open 8 s (A = 1: 7 s) → close → relight 2 s. Alongside: the door deck | `windowSeconds`[2] 8 |
| Meltdown | clear terminals, shell closed, every up or rising segment drops (60 f), revive holds cleared | wait 121 f (hard-coded) → shell open for good | — |
| Failed sync | — | the sync timer runs out → disarm all, streak +1, the next sync +1 s (cap +4 s), every 3 fails in a row `stallDrops` +1 → relight 1.5 s | `failRelightSeconds` 1.5 (data), `syncSeconds` [0, 3, 4, 4], `widenPerFailSeconds` 1, `widenCapSeconds` 4, `stallAfterFails` 3 |

**`attacks`** (`pick: priority`, `idle: "hold"`, `usesAttackToken: false`, `gapFrames` 30 after each attack; when idle, the first eligible attack wins, in this order)
| # | Attack | When (`if`, clocks) | Telegraph | Do | Values (today) |
|---|---|---|---|---|---|
| 1 | **Purge ring** (after a window) | P3+ (`phaseAtLeast` 2) and `if: { "pending": "channel-closed:channel/shell" }` | `circle` r 24, shown from r 2; 36 f | `telegraph` strike `ring`, band ±0.5, 2 → 24 at 12 u/s (~110 f); hit 25 once per player; passes doors | `purgeFromPhase` 2, `purgeWindup` 36, `purgeStart` 2, `purgeMax` 24, `purgeSpeed` 12, `purgeDamage` 25 (data) |
| 2 | **Purge ring** (timed) | `everySeconds` `purgeEvery` by phase, `clock` C (shared), `resetAt: start` | as 1 | as 1 | `purgeEvery` [0, 0, 0, 5] (data) |
| 3 | **Turret deploy** | `everySeconds` `deployEvery` by phase (0 = never), `resetAt: start` | a spawn marker and an impact `circle` r 1.2 per pod; 45 f | `verb/spawn-enemy` `enemy/sentry` × `pods` (`byUp`) at `free-point` ≥ 4 u from players, with `impact` (r 1.2, 10: an owner-less hit at each pod) | `deployEvery` [16, 16, 20, 0], `pods` [1, 2, 2, 3], `podRadius` 1.2, `podDamage` 10 (data), `deployWindup` 45; the attack takes 45 f + the gap |
| 4 | **Live floor** | P3 only, `everySeconds` 10, `clock` C (shared), `resetAt: start` | the stripes (`line` per band); 60 f | `piece/stripe-field` (`feature/live-floor`); then `wait` 240 f `move: hold` (the 60 + 180 f), so no other attack runs | `liveFloorFromPhase` 2, `liveFloorUntilPhase` 2, `liveFloorEvery` 10, `liveFloorDamage` 7 (data), `liveFloorWindup` 60, `liveFloorTicks` 180, `stripeWidth` 2.5, `laneWidth` 2 |
| 5 | **Sweep laser** | `everySeconds` `sweepEvery` by phase, `resetAt: end`, and a target exists | `arc` r 24, half 60°, on the nearest up player (`target/nearest`) + beam `line` 0.6; 40 f | `piece/sweep-beam` (reused from the Warden), 120° over 60 f; hit 18, targeted; passes doors | `sweepEvery` [5.5, 5.5, 7, 5.5], `sweepDamage` 18 (data), `sweepWindup` 40, `sweepRadius` 24, `sweepHalfDegrees` 60, `sweepTicks` 60, `sweepWidth` 0.6 |

Clocks count every tick, through other attacks. Resets: the sweep clock when the sweep ends (`resetAt: end`); the deploy clock when a deploy starts; clock C when a live floor or a timed purge starts (one shared `clock`). `onEnter` Meltdown: end every live-floor band (`verb/feature-set` op `end`).

**Door deck** (P3; `piece/feature-deck`): one pattern at a time from `doorPatterns` (data: `single` 3 / 8 s, `pair` 2 / 7 s, `ring` 1 / 5 s, `hub` 1 / 5 s), weighted and never the same twice in a row; one of the pattern's sets at random; the next roll waits until every segment is back up (revive holds too), then waits `patternEverySeconds` by A (data: 5–7 s at A = 1, else 8–12 s). P2's line alternation is the same piece with `order: alternate`, triggered by the `director` (a step), not by the timer. Segments are `feature/door` instances.

**1–4P (A = players up)**
| | A = 1 | A = 2 | A = 3 | A = 4 | Rule |
|---|---|---|---|---|---|
| `needed` P2 / P3 | 1 / 1 | 2 / 2 | 2 / 3 | 2 / 4 | `max(1, min(A, sectors) − stallDrops)`, A **latched at the lowest A since the terminals lit**; opens on the tick armed sectors ≥ need |
| Sync window | none | 3 s | 4 s | 4 s | by A when the first terminal arms, + widening |
| Core window P2–P3 | 7 s | 8 s | 8 s | 8 s | by live A at open |
| Door deck interval | 5–7 s | 8–12 s | 8–12 s | 8–12 s | by A at each roll |
| Pods | 1 | 2 | 2 | 3 | by A at deploy (`byUp`) |
| Add vents | vents weighted by up players per sector (all equal if none up) | | | | `piece/occupied-sector-spawns`, every tick |
| Live floor | the nearest up player's quadrant | | | | `piece/stripe-field` (`target: target/nearest`) |
| Revive doors | — | path segments drop for ≤ 6 s | | | `piece/revive-path-doors`, `reviveDoorSeconds` 6 (data) |

**Channels and rig:**
- **Channels:**
  - `channel/shell` (flag).
  - `channel/window-left` (s). Today the rig reads it from the objective's `SyncView`.
  - `channel/sync-need` and `channel/sync-armed` (the pips).
  - `channel/phase` (one petal hangs skewed from P2; set by the runner, read-only).
  - `channel/breather` (set by the runner, read-only).
- **Attack sources:** telegraphs carry attack IDs, so the sources pose by ID: the sweep emitter, the purge vent ring, pods from the hatch, live-floor feeds. Today `WorldView.CoreSources.cs` finds the core by its hard-coded ID and guesses each attack:
  - a `Line` narrower than 1.5 = the sweep;
  - any other core `Line` = a live-floor band;
  - an owner-less `Circle` ≤ 2 = a pod.
- **Rig nodes:** `petal_n`, `lamp_n`, `core`.
- **Iris drivers needed:**
  - petal hinge angle from `channel/shell` and `channel/window-left`: ease-out when opening, the creep follows the timer in the last second, a fast slam when sealing;
  - lamps visible while `channel/shell` is closed;
  - core material by state: dark, hot with a 1 Hz pulse and scale, a 4 Hz flicker in the last second, a 2-frame white flash on opening.

**Arena features used:** `feature/door` segments, line and pattern sets, sector modes, connectors, terminal, vent and core sockets, and `feature/live-floor` (see `levels-and-bosses.md` "Arena features and layouts for Issue 6").

**Behaviour pieces** (no new verbs: this boss reuses `piece/sweep-beam` (the check-3 reuse), the `telegraph` strike `ring`, `verb/spawn-enemy` with `impact`, `verb/set-channel`, `verb/play-cue` and `verb/feature-set`)
| ID (ADR-0004 §8) | Typed params | Contract test checks |
|---|---|---|
| `piece/terminal-sync` | terminal enemy, socket set, `overrideDamage`, `lightMode` (`one-clockwise-from-farthest` / `all`), sector mode, `syncSeconds[4]`, widen per fail and cap, `stallAfterFails`, `failRelightSeconds`; outcomes `armed`, `synced`, `failed`; sets `channel/window-left`, `channel/sync-need`, `channel/sync-armed` | the need table for A = 0–4 × sectors 1 / 2 / 4 × stallDrops 0–3 (never below 1); the latch never raises the need mid-cycle and lowers it at once; fail → widen → stall progression; a success resets the streak and stallDrops; terminals stay dark while open; a threshold clears all |
| `piece/feature-deck` | named sets (weight, down seconds), `order` (`weighted-no-repeat` / `alternate` / `random-max-2-in-a-row`), interval [low, high] by A, `waitAllUp`, drop and rise warning ticks, trigger (`timer` / `step`) | never the same pattern twice in a row; alternation; waits for every segment up; seeded draws reproduce; every change has ≥ 60 f warning and the flow field is current at go-live; push-out on rise |
| `piece/revive-path-doors` | hold seconds, warning ticks, connector set | neighbouring quadrants open one arm, opposite ones open two via the closer neighbour; nothing in the same sector or when the arm is already open; the hold ends when the revive ends or times out; a pattern + revive overlap keeps the segment down |
| `piece/occupied-sector-spawns` | vent socket set, sector mode | weights = up players per sector; downed bodies don't count; all vents equal when nobody is up |
| `piece/stripe-field` | `target` (a `target/…` selector), `feature` (`feature/live-floor`), core clearance (2 u, hard-coded today), stripe and lane widths, warning, live ticks, damage per tick | ≥ 2 safe lanes ≥ 2 u in every quadrant at 40 × 26; the quadrant follows the target's signs; bands hurt enemies too with no kill credit; ended by the Meltdown `onEnter` |

**Hardest to port**
1. **The cycle (`director`).** It is a 618-line state machine kept in a `Meters` float array (66 slots), with the revive overlay on top of the segment states. It splits into the pieces above and the `director` steps per phase. Its order of operations within a tick (phase change → segments → revive doors → deck → cycle step → zones → vents) is what the goldens see.
2. **The part rig.** The iris is procedural animation: easing, a timer-driven creep, material swaps. The mech's poses come from guessing the shape and width of the telegraph. Both need channel drivers plus attack IDs, and `channel/window-left` must move from the objective's view onto the boss.
3. **Cross-plug-in coupling.** The `ShellJustClosed` flag and the objective-before-behaviour tick order become one pattern's runner event (`channel-closed:channel/shell`) and its own order.
4. **Hard-coded phase meaning.** Meltdown = phase index 3; sectors per phase; 121 f; segment geometry; terminal and vent sockets that exist only as C# defaults. All of it moves to data.
5. **Dead path.** `segmentDropEvery` and `maxSegmentsDown` (the old P3 random drops) never run with the base data (it has `doorPatterns`). Drop them in the port.

**Spec vs code.** Q-176 (b), decided 2026-12-04: **the port keeps every difference below as coded** (so the spike comparison stays valid). Each fix to spec is a **later change of its own**, with goldens updated on purpose and the 1–4P bot sweep (the add-pool fix is per player count). Marked (Q-176) = one of the five listed there.
- (Q-176) A Purge ring also fires right after the P3 and Meltdown breathers. The `channel-closed:channel/shell` event stays `pending` (latched) from earlier windows, and the threshold closes the shell too.
- The live floor uses the quadrant of the player nearest the core (already logged under Failure modes).
- (Q-176) The add pool is Crawler / Guard / Lunger for the whole fight (body: per-phase pools with Shield projector and Bloater).
- The threshold interrupt (cooldown ≥ 30) bumps the sweep clock up to 30 if it was lower.

**Parity checklist (Issue 9):** the same RNG streams and draw order (objective stream: line order, pattern, set, interval; enemy-AI stream: pod points); wind-ups and stripe warnings scale through the difficulty path; the tick order above. Issue 9 updates the boss goldens once, on purpose; the bar is the spike bar (clear rate, kill time ±5%, screenshots), not hash parity.

## On the ladder (Q-239, built 2026-12-30)
- **From Normal, twin laser** in phases 2 and 3: two opposite beams, half a turn each in 90 f. Dash across the one that reaches you.
- **From Ascension 2, diagonal purge** in phase 2 (every 15 s) and Meltdown (12 s): two opposite quarters go live for 5 s after 90 f of warning. Each side of the doors keeps a dry quarter with its terminal. Never in phase 3, whose closed doors would trap people.

## Review notes

### 2026-12-04 level-boss-designer: Pattern form terms now follow ADR-0004 §8 (QA G01); rename only, no behaviour, number or decision changes; Spec vs code says the port keeps the quirks (Q-176 (b))

### 2026-11-16 boss pass (playtest M4 F2: "too easy; animations too quick or missing; unique moves don't all work")
Report and before/after frames: `docs/reviews/2026-11-16-lockdown-ai-pass.md`.
- **Fixed (sim + greybox client):**
  - Purge ring: the decal flooded the arena and the ring was never drawn. It now shows the ring charging at r 2, then travelling.
  - Turret deploy: it had no pod impact ring or hit. Now a ring r 1.2 (45 f), then a light hit.
  - Door rise: it had no push hit. Now a light hit (8) on push-out.
  - Meltdown: the shell stayed open through the breather and the core showed its closing warning forever. Now it seals for the breather, then shows "CORE EXPOSED".
- **Retuned (data):**
  - Core HP 2400 → 4500 (this spec's range floor).
  - Deploy every 20/20/25 → 16/16/20 s; live floor 12 → 10 s.
  - New fields: `podRadius` 1.2, `podDamage` 8, `doorPushDamage` 8.
  - Effect: `skilled` bot kill time solo Normal 60 → ~95–99 s, and every phase now needs 2+ windows.
  - Watch: `human-normal` hits the hard limit in 17% of runs (check: < 2%).
- **Body updates for the owner:** Scheduler rules "deploy every ~20 s (P3: ~25 s)" → ~16 s (P3: ~20 s); "live floor every ~12 s" → ~10 s; the Pod impact row gets r 1.2 / light 8. Deviation kept: the live floor picks the nearest-to-core player's quadrant, not the busiest.
- **Art (M6 session):** core wind-up poses (Sweep hum, Purge flare), a pod drop visual, ring band styling, and the sealed core reading pale in phases 2+.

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

### 2026-11-13 level-boss-designer: playtest revision (F07, F21, F22; C1 / C11 / C12) — **Proposed**
- F21 door variety: phase 2 alternates horizontal / vertical lines (sectors follow the line on screen); phase 3 door patterns `single` / `pair` / `ring` / `hub` with a random 8–12 s interval (A = 1: 5–7 s). Same drop and rise language.
- F07 length (structure, not HP): windows 5/6/5 → 7/8/7 s; relight 3 → 2 s; fail relight 2 → 1.5 s; phase-2 regroup 6 → 3 s with terminals lighting as the seal warning starts; new Meltdown at 10%. Estimated −25–30% fight length at the same HP; HP retune stays with difficulty (note in `difficulty.md`).
- F22: core-state readability table for art (sealed / sync pips / open / closing / Meltdown).

### 2026-11-06 level-boss-designer: revised for Q-094, Q-095, Q-097
- Changed: door regions renamed **sectors**; new Limits section (soft 180 s add ramp only, **hard 240 s → the AI withdraws, wave failed, biome ends without its boss reward, run continues**; slice ends "survived, boss not defeated"); anti-stall decided (`stallDrops`, reset rules); `needed = max(1, …)` (G02); turret pods follow A (Q-097); revive-across-doors moved to M5; terminals take no DoT (C9); summons vs doors deferred to combat-designer (C8); G07 push-out and G08 sync-timing proposals adopted; live-floor kills drop nothing (C6). Open questions replaced by a Decisions section.

### 2026-11-20 Lockdown boss session (playtest 2026-11-17 G1 / G2): **folded into the body 2026-11-20** (level-boss-designer)
Folded: a Source column in the Attacks table (G1); door rise / drop looks and the floor rail (review follow-up 2026-11-17) in Door rules and Door variety; live-floor arcs and fuse edge; damage values in the data-fields table and the threat-not-HP note (G2); sweep cadence 5.5 / 5.5 / 7 / 5.5 s in the scheduler and Meltdown cycle; the HP rows matched to data (4,500; `hpByPlayers` 1.8 / 2.6 / 3.3). Also fixed: phase 1 window "5 s" → 7 s in the Phases table. The 2026-11-16 note's body updates were already in.
- Original note:
  - G1: every attack now has a visible source (client only): a sweep emitter turret on the crown, a purge vent ring at the base, pods lobbed from a hatch on the core, and live-floor conduits from the core to the bands.
  - G2: damage and sweep cadence went up a small step: sweep 18, purge 25, live floor 7, pod 10; sweepEvery 5.5/5.5/7/5.5. HP is unchanged.
  - Suggested body changes: the "Sweep laser / Purge ring / Turret deploy / Live floor" telegraph rows could name the source and its wind-up. Details are in `docs/reviews/2026-11-16-lockdown-ai-pass.md` (2026-11-20 section).
