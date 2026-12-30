# Biome: The Long Lift (Biome 3)

Status: Draft · Owner: level-boss-designer · Last updated: 2026-12-25

The way out is a huge freight lift. It climbs only while its engines run, and the lab wants the engines, not you. Same units, slots, vote and failure rules as `containment.md`: 1 u = 1 m, 60 fps frames, (0, 0) = arena centre, x east, y north. **Bold** = start value, brackets = range. Every number is an (assumption) until bots and a playtest have run on it. Bosses: `../bosses/foreman.md`, `../bosses/retriever.md`. Enemies: `../enemies/` (cutter, boarder, hook-drone, rail-gunner, ballast). Expands option B of `biome-3-options.md`.

## Purpose
Biome 1 asks "can you kite and shoot?", Biome 2 "where do you stand?". Biome 3 asks "**what do you protect?**"

**The feel:** you are the wall between the crowd and the machine. The lift passes a lit landing, a crowd jumps aboard on that side, and you go to meet it.

**Keeping it from being a chore:**
- **Losing the engine costs time, never the run.** You restart it and the lift climbs on.
- **The fight is on the way, not at the engine.** Each crowd comes from one side, shown by a lit landing. Go out to it; the edge there kills whatever you push off.
- **Every hit helps.** A Cutter you hit turns on you for 3 s. One wide swing pulls a crowd off the engine.
- **One glance is enough.** The engine's own movement tells its state. No extra bar, no arrows.
- **Breaks from guarding.** Only W1 and two voted waves have engines to defend.

| Build | Why it's fun here |
|---|---|
| **Fully auto** | Cutters run past in a line, and every hit turns one round. Where you stand is the skill |
| **Aimed** | Hook Drones and Rail Gunners sit still at the rim: clean long shots that visibly speed the lift up |
| **Melee** | the crowd comes to a place you know. Meet it at the rail and knock it off the lift |

## Hazards
At most **two kinds per arena**.

| Hazard | Players | Enemies | Warning and look |
|---|---|---|---|
| **Passing girder** | one strip of the deck is hit once: **15** (12–18), `zone` (a dash doesn't dodge it, walking off does) | the same strip, **×4** (3–6) damage | the strip fills with stripes for **90 f**, then the beam flashes past |
| **Open edge** | the rail stops them. Nobody can be pushed off | **pushed** over the edge = gone, full pay to the pusher. Walking and crowding never sends one over | pale rail with gaps, black beyond it. Always there |
| **Broken deck** | pushed to the edge of the hole, **10** (8–12) once. You walk round it, shots cross it | pushed out, no damage; they path round | cracks for **90 f**, then black with a pale rim |

- **What pushes:** Sledge, Riot Shield, Breacher, Siege Ram, Slag Hammer, Panic Button, Spring Tendons, the Myo set. Bosses and `displace: immune` enemies never go over; elites move half as far, as today.
- **Drops** from an enemy that goes over land on the deck, 1 u inside the rail.
- **The shaft** outside the deck is near-black, slow and blurred, with no moving stripes. If a tester takes it for a warning once, slow it down again.
- Colourblind check: stripes = about to hurt, cracks = about to go, black with a rim = no floor. Shape alone must be enough. No hostile red, player, element or pickup-gold colours in the set.

## Ascend (`objective/ascend`, new)
**Goal text:** ASCEND · FLOOR −12. The number counts up to 0 with the climb. That's the only HUD element, on the objective bar we have.

| Rule | Value |
|---|---|
| Climb | **45 s** at full speed (40–55). Only time and lift speed count, so kills never shorten it |
| Lift speed | running engines ÷ all engines. Solo: a stopped engine is a full stop. 2 engines: half speed. 3 engines: two thirds |
| Slowed by enemies | Hook Drone **−15%** each, Ballast **−25%** |
| Never slower than | **50%** (40–60) while any engine runs, whatever adds up |
| Engine | **100** HP (80–140). Six Cutters left alone stop it in about 4 s. Players can't hurt it or shoot it by mistake; it blocks bodies, not shots |
| Repairs itself | after **3 s** (2–4) untouched, 10 HP/s |
| Restart | stand within **3 u** for **4 s** (3–5) in total: two players take 2 s, three or more 1.4 s. Leaving keeps the progress for 1 s, then it drains |
| On restart | 60% HP, **8 s** (6–10) nothing can hurt it, and a blast throws enemies within 5 u back by 4 u |
| Emergency power | after **20 s** (15–25) of full stop in one wave, an engine starts by itself and can't be stopped again that wave |
| Side calls | five in 45 s, **9 s** each (7–11), from the side the lift passes. Shuffled, never the same side twice in a row. The last call opens two sides |
| Limits | target 50 s, soft 75 s, hard 120 s. The worst climb (always slowed, all the stops) takes 110 s |

**What you lose by letting it stop:** time, more enemies to fight, and the fast-clear bonus (full by 50 s, gone at 75 s; exists as data).

| Engine state | What you see and hear |
|---|---|
| Running | big flywheel spins, pistons pump, deck hums low |
| Under attack | the wheel slows and wobbles, the housing rocks away from the Cutters |
| Nearly stopped | the whole engine tilts and jerks, thick dark smoke, the hum drops |
| Stopped | it slumps, the wheel stands still, the shaft outside stops. One clunk. A 3 u ring appears round it: stand here |
| Restarted | it jumps upright, one clunk, hum back |

No alarm and no repeating sound: the hum falling is the warning. Art-director and audio-designer own the details.

## Run table
| Slot | Wave type | Arena | New here | Reward |
|---|---|---|---|---|
| W1 | **Ascend** | lift-deck | engine, Cutter, Boarder, girder, open edge | — |
| W2 | Purge | loading-dock | Rail Gunner. No engine: a rest from guarding | — |
| **Choice 1** → W3 | A **Hunt** · B **Lockdown "Clamps"** · C **Ascend** (default) | lift-deck (all) | clamps to shoot off (B); Hook Drone (C) | A bonus item · B extra money · C normal |
| Mini-boss | The Foreman | foreman-bay | — | bonus item |
| W4 | Hold (2 zones) | lift-deck-worn | the zones are the engines; Ballast; broken deck | — |
| **Choice 2** → W5 | A **Escape** (default) · B **Ascend, hard** · C **Hunt** (2P+) | A service-tunnel · B lift-deck · C loading-dock | — | A extra XP · B special shop · C Exchange |
| Boss | The Retriever | lift-top | — | bonus item, then the ending |

- About 12 minutes. Rewards pair with the slots as in Biomes 1 and 2.
- **Light:** each slot is a step warmer and brighter; floor numbers −40 (W1) to 0 (Retriever, phase 3).
- **Arrival:** full heal and one revive charge back, as Q-188. Card: "Engine: if it stops, stand by it" · "Rail: push them over" · "Stripes: a girder is coming".

## Wave table
Shares are **% of threat** (weight in data = share ÷ `threatCost`). **Straight** = Crawler, Lunger, Brute. Cutters aren't in it: they run at the engine. Rates are threat per second at 1P.

| Wave | Crawler | Lunger | Brute | Stalker | Slammer | Mender | Cutter | Boarder | Rail Gunner | Hook Drone | Ballast | **Straight** | Rate |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| W1 Ascend | 20 | 10 | | 15 | | | 35 | 20 | | | | **30%** | **10** (9–14) |
| W2 Purge | 15 | | 15 | 20 | 15 | | | 20 | 15 | | | **30%** | **19** (15–24) |
| W3 A Hunt (escorts) | 15 | 10 | | 25 | 10 | | | 20 | 20 | | | **25%** | **13** (10–16) |
| W3 B Clamps | 20 | | 10 | 20 | | 10 | | 20 | 20 | | | **30%** | **18** (15–23) |
| W3 C Ascend | 15 | | | 15 | | | 30 | 15 | 10 | 15 | | **15%** | **16** (13–20) |
| Foreman adds | 35 | | | 30 | | | | 35 | | | | **35%** | **14** (10–18) |
| W4 Hold | 15 | 10 | 10 | 15 | | | | 20 | 15 | | 15 | **35%** | **18** (15–24) |
| W5 A Escape | 15 | 10 | 10 | 25 | | | | 25 | 15 | | | **35%** | **27** (22–32) |
| W5 B Ascend, hard | 10 | | | 15 | | | 25 | 15 | 10 | 15 | 10 | **10%** | **20** (17–26) |
| W5 C Hunt (escorts) | 10 | | 10 | 20 | 15 | 10 | | 20 | 15 | | | **20%** | **18** (15–22) |
| Retriever adds | 40 | | | 30 | | | | 30 | | | | **40%** | **3** (2–5) |

- **At most 7 enemy types in any wave.** Elites 8% (6–10).
- **Hunt targets:** elite Brute, elite Splitter; a second elite Brute at 3P+ (as Biome 2: they walk at you). They don't go over the edge: a Hunt target counts as `displace: immune`, or one Sledge swing ends the wave.
- **Clamps = Lockdown** with `enemy/clamp` in place of vents: 3 / 3 / 4 / 4 clamps on the deck edge, `targetWord: "clamps"`.

### Budget
| | Range | Tune to |
|---|---|---|
| Threat rate | **×4–7** the same Biome 1 slot (Biome 2: 2.8–4.2) | health lost per wave about 1.2× the same Biome 2 wave |
| Enemy HP | **×3** (2.5–4), then ×1 / 1.1 / 1.2 / 1.3 by players (Biome 2: ×2) | Crawlers die in 1–2 hits, a Brute in 3–4 s |
| Enemy damage | unchanged | — |
| Purge quota | **140** at 1P (110–180) × 1 / 1.4 / 1.75 / 2.1 | median clear 45–55 s |
| Escape | HP of the panels ×1.5 Biome 2's | median 28–35 s |
| Ascend | climb time is fixed | solo median end 48–60 s; engine stopped 0–2 times per wave |

Strong builds end Purge and Escape early whatever we spawn. Ascend and Hold are the waves that keep them busy; don't answer an early Purge with more threat, raise its quota.

## Arenas
All fit the frame. Edge spawn points sit 1 u inside the rail and pass their spawns on when a player is within 4 u.

### lift-deck (36 × 24): Ascend, Hunt, Clamps
Hazards: girder, open edge (all four sides).
```
 +--------n--------------n--------+    E1 = engine at 1P (4 x 3)
 |     |//|              |//|     |    // = girder strips 3 wide, north to south
 w     |//|      (e)     |//|     e    e2 = engines at 2P and 3P
 |  [e2]//|     [E1]     |//[e2]  |    (e) = third engine at 4P
 w     |//|              |//|     e    n e s w = the four landings
 |     |//|              |//|     |
 +--------s--------------s--------+    rail all round, open to the shaft
```
| Piece | Where |
|---|---|
| Layout `engines-1` | (0, 0) |
| Layout `engines-2` (2P, 3P) | (−11, 0), (11, 0) |
| Layout `engines-3` (4P) | (−11, −4), (11, −4), (0, 6) |
| Girder strips | x −8 to −5 and x 5 to 8, full depth. First at **10 s**, then one every **12 s** (9–15), taking turns. Never touches an engine |
| Landings | N (±6, 11) · S (±6, −11) · E (17, ±5) · W (−17, ±5) |
| Clamps | (−17, 0), (17, 0), (0, 11), (0, −11) |
| Hunt sockets | (0, 9), (−14, −9), (14, 9) |

- **No engine is ever out of reach:** solo it's 18 u from the far rail, 3 s on foot. A team's engines are 22 u apart, 4 s, less with a dash.
- **No safe corner:** two landings are within 13 u of each corner, and Boarders leap 9 u.
- **Pathing:** no walls but the engines. Watch Cutters packed on one face of the engine: they need the field to lead to all four faces.

### lift-deck-worn (36 × 24): Hold W4
Hazards: open edge, broken deck.
```
 +--------n--------------n--------+
 |            [ D1 ]              |   A (-10, 0)  B (10, 0) = zones on the engines, r as today's Hold
 w            [ D1 ]              e   D1 (0, 7), D2 (0, -7), each 7 x 6: fall at 8 s and 20 s
 |    ( A )            ( B )      |
 w            [ D2 ]              e
 |            [ D2 ]              |
 +--------s--------------s--------+
```
- The middle bridge stays 8 u wide, with 2 u ledges north and south, too narrow for a Brute pair but wide enough for one (1.6 u).
- Engines here can't be hurt and don't block. A wheel spins up as its zone fills: same shape language, other job.
- The Ballast sits down **in a zone**: a body you have to move.

### loading-dock (41 × 26): Purge W2, Hunt W5
Hazards: girder (here a crane load), open edge on the **north side only**.
```
 +=v======v======v======v======v===+   === = open shaft edge
 |                                 |   ## = crate stacks 3 x 2 (cover) at (-9, -4), (9, -4)
 |/////////////////////////////////|   // = crane strip y 3 to 6, full width
 v                                 v
 |        ##               ##      |
 +--------v----------------v-------+   v = spawn points
```
- One strip, first at 8 s, every **14 s** (11–18). The crowd wants to cross it to reach you in the south; you choose when.
- **Points:** (±14, 12), (±7, 12), (0, 12), (±19.5, 0), (±9, −12).
- **No safe corner:** the south corners have a gate 11 u away and are in Rail Gunner range.

### service-tunnel (41 × 24): Escape W5
Hazards: smoke front (from the west, `gasLabel` "smoke"), broken deck.
```
 x: -20.5     -9      -1       7       17.5
    +---------|---v----|---v---|---v-------+   | = bulkheads at x -9, -1, 7
    v         |[ F1 ]  |       |[ F3 ]     |   F1 (-5.5, 6), F2 (2.5, -6), F3 (10.5, 5), 5 x 6 each:
    | start   |        |       |      pad  |       fall at 8, 16, 24 s
    v         |        |[ F2 ] |           |
    +---------|---v----|---v---|---v-------+
```
- Start (−14, 0), pad (17.5, 0). Panels (first = solo): (−10, −8), (−10, 8) · (−2, 8), (−2, −8) · (6, −8), (6, 8).
- Spawns come only from behind or beside the smoke. The middle lane (y −2.5 to 2) never falls. Test that no Brute sticks between a hole and a bulkhead.

### foreman-bay (36 × 24) and lift-top (40 × 26)
In the boss specs.

## 1–4 players
| | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| Engines | 1, in the middle | 2 | 2 | 3 |
| One engine stopped | lift stops | half speed | half speed | two thirds |
| Budget × | 1 | 1.4 | 1.75 | 2.1 |
| Sides open per call | 1 | 1 | 1 (2 from the third call) | 2 |
| Boarder / Rail Gunner cap | 5 / 3 | 7 / 4 | 9 / 5 | 11 / 6 |

- **Solo** is the whole idea in its cleanest form: one thing to guard, one side to watch, a hit always peels a Cutter off. Two sides are open only in the last call.
- **3 players on 2 engines** leaves one free to roam. **4 players on 3 engines:** two guard, one hunts drones, one roams. Nobody has to: Cutters go for the nearest engine to their landing, so the team can move together.
- **Someone is out:** engine count stays (starting players); the restart counts players up. A reviver standing in the engine ring does both.

## Reuse and new work
| Feature | State |
|---|---|
| Run file, biome file, votes, rewards, arrival card, budgets | **data only** |
| All six arenas except the open edge; broken deck (`feature/collapsing-floor`) | **data only** |
| Girder (`feature/girder`: `hurts`, `hurtsEnemies`, `warningFrames` 90, scheduled with `onFrames` < 30 for one hit) | **data only**; the ×4 on enemies is a **small code** field on `hurts`; the beam itself is client |
| Purge, Hunt, Clamps, Hold, Escape | **data only** (`ventEnemy: enemy/clamp`; a smoke `gasFeature`) |
| Boarder, Rail Gunner | **data only** (`leap-slam`, `hover-edge` + `burst-fire`; see their specs) |
| **`objective/ascend`** and its `wave-type/ascend` row | **new code**, medium. Engine HP fits in the objective's `Meters`; engines are placed with `SetFeatures`; the restart ring is a goal zone, so bots walk to it already; side calls use `SetSpawns` |
| **Enemies that go for a place** (`behaviour/seek-objective`) | **new code**, medium. Enemies share one path field, aimed at players. This adds a second one, aimed at the engine's edges, and calls to hurt an engine or slow the lift |
| **Pushed over the edge** | **new code**, small to medium: `openEdges` on the arena, a check in `World.PushEnemy`, and who pushed (that call has no owner today) |
| Hook Drone cable | **new code**, small: a cord to a point (today a cord links two enemies) |
| Hunt targets that can't be thrown off | **new code**, tiny |
| Moving shaft, floor numbers, engine animation, ending screen | **new code**, client |
| Bots: hit Cutters first, watch the engine | **new code**, small, needed before any balance numbers count |

## Expected failure modes
- **Players stand on the engine all wave.** Watch the share of time within 4 u of it: over 40% is a fail. Lever: longer way for Cutters, then side calls earlier.
- **Players ignore it.** If stopping it costs nothing, the wave is a Survive. Lever: more threat while stopped, never a lost run.
- **Stopping it on purpose for more kills.** Bounded by 20 s; check money per minute in bots.
- **Melee throws everything over the edge.** Target: 10–25% of kills. Lever: the push needed to go over (now: centre past the rail).
- **Four Cutter crowds, girder, Boarder circles at 4P.** Cut Boarders first, then the second open side.

## Smallest prototype (step 1)
Ascend with **one engine, Cutters and Crawlers, a plain 36 × 24 floor, solo**. No girder, edge, art or sound. Three waves back to back: Survive, Ascend, Ascend.

| | Pass | Kill the idea |
|---|---|---|
| "Which would you play again?" | Ascend, for 3 of 4 testers | Survive, for 3 of 4, after one round of tuning |
| Engine stops | 0–2 per wave, and they restart it unprompted | they never notice it stopped |
| Time within 4 u of the engine | under 30% | over 50% after moving the spawns |
| Three builds (auto, aimed, melee) | each passes the first row | one build hates it whatever we tune: make Ascend vote-only |

## Build order
Each step ends in something to play.
1. **Prototype above:** `objective/ascend`, `seek-objective`, Cutter. Go or no-go.
2. **W1 and W3 C at 1–4 players:** engine counts, side calls, Boarder, Hook Drone, bots.
3. **The edge and the girder:** lift-deck complete. Question: does melee walk to the rail by itself?
4. **All waves:** Rail Gunner, Ballast, clamps, Hold, loading-dock, service-tunnel. A run of Biome 3 without bosses, first budget pass.
5. **The Foreman.**
6. **The Retriever and the ending.** A full three-biome run.
7. Art, music, light by slot, second budget pass.

## Needs registration (systems-designer, `interactions.md`)
Ascend and engines (not enemies, no statuses, no friendly effects); enemies with an object target and how a hit turns them; lift slow (caps at 50%); pushed over the edge (credit, drops, on-kill effects, Purge count, elites); girder as an untyped zone; broken deck as Biome 2's.

## Open (user)
- **Final boss time limit:** see `../bosses/retriever.md`.
- **Pushed enemies pay in full** (specced), or nothing, as with hazards.
- **A stopped engine at 2P+** slows the lift (specced), or stops it.

## Review notes
- **2026-12-25, build step 1 is in the game** (user: "Build it now"): run "Lift test" on character select, three waves (Survive, Ascend, a harder Ascend) for a fresh build at any player count. Built: `objective/ascend`, `behaviour/seek-objective`, `World.Guarded` (things a team protects), side calls, restart ring, emergency power, a stand-in engine, a stand-in Cutter. Departures for the owner to accept or change:
  - **Restart takes 3 s** (spec 4) and drains at a quarter speed when you step out; the ring is 4 u from the engine's centre.
  - The HUD line adds "ENGINE FAILING" under 45% HP, because the engine can be off the screen on this deck.
  - No girder, open edge or fast-clear bonus yet. Cutters hurt on touch like any enemy, also on their way.
  - **Bots, solo average player:** the first Ascend takes a median 50 s, the second 57 s (target 48-60); the engine stops 1.0 and 1.4 times (target 0-2). Skilled: 45 s, 0-0.3 stops. Two players 45-47 s, four 45-46 s: too easy there.
  - **Time within 4 u of the engine:** 17-23% solo and at 2P (pass: under 30%), 38% at 4P with three engines.
  - Bots that start with a Bone Saw or a Railgun stand still for 14-17 s a wave: they dodge out of the restart ring. Watch whether people do too.
  - Not answered by bots: whether it is fun. That is the go or no-go above.
- **2026-12-26, first human try** (user, solo: "Wasn't sure how much health the engine should have, maybe make bigger to force fighting around it?"). Changed for the owner to accept or change:
  - **Engine 7 × 5** (spec 4 × 3), so it is something to fight around; HP **150** (spec 100, range 80–140), because more Cutters fit round it. The restart ring is 6 u and the restart blast 7.5 u, to match.
  - **Its health is shown now:** ten lamps along its front edge go out one by one (and fill again while you restart it), and the HUD line says "ENGINE 60%" from the first damage. This goes against "No extra bar" in Pillars above: the movement alone didn't tell the player.
  - **Bots, solo average player:** 49 s and 51 s, 0.8 and 1.3 stops, 24–27% of the time within 4 u (was 17–20%; pass is under 30%). With a Bone Saw 30–33%. **Teams are still too safe:** 2P 45–47 s and 4P 45–46 s, 0.3–1.1 stops. With three big engines a 4P team is within 4 u of one 60% of the time (2P 33–40%): there is little floor left that is not beside an engine, so read that number with care.
  - "Lift test" moved from the difficulty menu to PLAYTEST ("Biome 3: guard the engine"), with two questions at the end. **Fun or chore is still not answered.**
- **2026-12-27, the look** (user: "industrial abandoned warehouse vibes", Q-199; [`../../../art/warehouse-look.md`](../../../art/warehouse-look.md)): lift-deck has its art, shaft, landings and engine model, and loading-dock exists as an arena (PLAYTEST, "Biome 3: the warehouse look"). For the owner to accept or change: the dock got two pallets of drums (±15.5, −8.5) and a low row of pallets (0, −9) besides the two crate stacks. No girder, crane strip or open edge yet. The Survive wave on the deck climbs at 0.6 speed, only as a look.
- **2026-12-27, the other rooms** (user: "keep going with the other rooms … catwalks and railing in addition to industrial walls … certain rooms not a box … make the lift animated"). All six arenas exist and play (PLAYTEST, "Biome 3: the warehouse rooms": five short waves with today's enemies, no bosses). Room shapes for the owner to accept or change; the lift deck's cut corners are also in the Lift test:
  - lift-deck: 5 x 4 cut from each corner. **The Hunt socket at (-14, -9) and (14, 9) of the table above are in those cuts now**: move them to (-11, -6.5) and (11, 6.5) when Hunt is built.
  - lift-deck-worn: 8 x 5 gone north-west and south-east, 5 x 4 at the other two. The south section falls at 20 s as specified.
  - loading-dock: an 8 x 5 office in the south-east corner. service-tunnel: boilers south-west and north-east, drops north-west and south-east. foreman-bay: boilers north, office and pit south. lift-top: 5.5 x 4 cut from each corner, clear of the grips.
  - Bots (human-normal, 12 runs each at 1 and 4 players): every room is finished every time, in both the rooms run and the Lift test.
  - Fixed on the way: a body or a spawn point that ended up inside a block touching the arena's edge was put straight back inside it.
- **2026-12-29, build step 2 is in the game**: W1 (`wave/lift-ascend`) and W3 C (`wave/lift-ascend-c1`) at 1–4 players, with the Boarder and the Hook Drone, at Biome 3 strength. PLAYTEST, "Biome 3: guard the engine" hands out a late build first. **Fun or chore (Q-201) is still open**; steps 3 and 4 go on beside it. The fresh-start Survive and second Ascend of step 1 are gone. For the owner to accept or change:
  - **Teams get two open sides from 2P up** (spec 1 / 1 / 1 / 2). With one side open the whole team met one crowd together and nothing was at risk; with two, someone has to take each side. The last call opens a second side for solo, as specified.
  - **Bigger team budgets than the usual × 1 / 1.4 / 1.75 / 2.1:** W1 × 1 / 1.7 / 2.5 / 3.3, W3 C × 1 / 1.6 / 2.3 / 3.0.
  - **W3 C is lighter than the spec:** rate 12 (spec 16) and Hook Drones 9% of threat (spec 15%). At 16 the median climb took 73 s solo and 28 of 32 bots lived.
  - The HUD line says "SLOWED 30%" while drones pull, and is shorter for teams. The climb you see slows down with it.
  - Bots now dodge inside the restart ring instead of running out of it, send the nearest two to a stopped engine, and send the nearest one after a drone.
  - **Bots, average player** (32 runs each, the builds bots bring after two whole biomes; targets: end 48–60 s, 0–2 stops):

    | | 1P | 2P | 3P | 4P |
    |---|---|---|---|---|
    | W1: median end, stops | 50 s, 1.1 | 49 s, 2.2 | 48 s, 1.9 | 47 s, 2.0 |
    | W1: health bars lost each | 0.28 | 0.29 | 0.27 | 0.24 |
    | W3 C: median end, stops | 59 s, 1.3 | 61 s, 3.2 | 57 s, 2.6 | 60 s, 3.0 |
    | W3 C: health bars lost each | 0.54 | 0.32 | 0.25 | 0.29 |
    | Waves won (both, of 64) | 62 | 64 | 64 | 64 |

    Before this step teams stopped 0.3–1.0 times and lost 0.03–0.14 of a bar. **Skilled bots still find both easy** (0.2–0.7 stops, about 0.1 of a bar), like most of Biome 2.
  - **Time within 4 u of an engine:** 36% solo, 45% at 2–3P, 60–65% at 4P (pass: under 30%). The bots now stand and restart, and with 7 × 5 engines much of the deck counts as "near". Read it with care; the playtest answers it better.
- **2026-12-29, build step 3 is in the game**: the open edge (`openEdges` on the arena; lift-deck and lift-deck-worn all round, loading-dock north) and the passing girder (`feature/girder`) on the lift deck. PLAYTEST, "Biome 3: over the edge" is the same two waves with a hammer, a shield and a ram. **Its question, "does melee walk to the rail by itself?", needs a person.** For the owner to accept or change:
  - **Going over:** a push that brings a body against the rail tips it over (spec: its centre past the rail). The cut corners count as edge too. A killing blow that would have carried it over knocks it over as well: same pay, it just falls instead of vanishing.
  - **What it would do on death happens in the shaft:** no Splitlings, no Bloater burst, no elite blast. Pushing those off is a real answer to them.
  - **The engine's restart blast throws enemies off too**, credited to nobody, still paid.
  - **Hunt targets** are pushed like anything else but never go over (spec: they count as immovable; this keeps Biome 1 and 2 as they are).
  - **Girder strips** are at x ±4.25 to ±7.25 (spec ±5 to ±8): the engines grew to 7 x 5 and the old strips cut into them. First at 10 s, then one every 12 s, taking turns. **× 5.5 on enemies** (spec 4, range 3–6), so it kills a Crawler at every player count.
  - **Bots:** the length of both waves, engine stops and health lost moved within noise. Average bots push 0–2% of kills over the edge. A new `brawler` profile (fights up close when most weapons are melee, goes to the lit side) reaches **2–5% solo and 7–8% at 4P; the target is 10–25%**. Two reasons: a tier 4 hammer kills most things before it can push, and enemies come at you, so the fight is rarely at the rail. Not tuned further until someone has played it. The lever left is more push near the edge.
  - **Melee played up close is the strongest way to guard the engine:** 0–0.6 stops a wave (average ranged builds 1–3), for about the same health lost (0.3–0.46 of a bar).
  - The girder takes 4–6% of the kills solo and 1–2% at 4P. Those kills pay nothing, like every hazard.
- **2026-12-29, build step 4 is in the game**: every wave, both votes and their rewards, the Rail Gunner, the Ballast and the clamps. The biome is W1, W2, vote, W4, vote; the two boss slots are missing (steps 5 and 6), and with them two bonus items. PLAYTEST, "Biome 3: the climb" (ranged build) and "Biome 3: over the edge" (melee) both play all five waves. For the owner to accept or change:
  - **Purge quota 300 / 480 / 600 / 720** (spec 140, 110–180): late builds emptied 140 in 27 s. Rate 17 (spec 19), team budget x 1.8 / 2.35 / 2.9.
  - **W4 Hold rate 10** (spec 18), team budget x 2.0 / 3.4 / 4.6: at 18 an average solo bot won 13 of 29. Two Brutes at 2P, one alone.
  - **W5 B Ascend, hard: rate 15** (spec 20), Ballast 15% and Hook Drones 10% of threat (spec 10% and 15%), so the Ballast shows up in every climb.
  - **Clamps:** rate 12 (spec 18), 2,200 HP each at 1P, team total x 2.9 / 4.6 / 6.6. The lift stands still until the last one is off. The wave has its own goal line ("Break every clamp", new optional `hudGoal` on a wave).
  - **Hunts:** 3,700 and 4,000 HP per target. **Escape:** panels 2,700 / 3,200 / 3,900 HP, rate 22 (spec 27).
  - **Crane at the dock:** the strip runs the full width as specified (y 3 to 6), first at 8 s, then every 14 s.
  - **Ballast spots on the lift** (layout `sit`): the middle, and 4.2 u north and south of it; spots against an engine don't count.
  - On the worn deck the lift speeds up as the zones fill (look only).
  - **Bots, average player** (48 runs each, after two whole biomes; median seconds, health bars lost each, waves won). Voted waves have only 13–22 runs a cell, so read their wins as rough:

    | | 1P | 2P | 3P | 4P | Target |
    |---|---|---|---|---|---|
    | W2 Purge | 45 s, 0.75, 46/48 | 41 s, 0.44, 46/48 | 42 s, 0.35, 48/48 | 43 s, 0.40, 47/48 | 45–55 s |
    | W3 A Hunt | 35 s, 0.59, 14/15 | 34 s, 0.47, 15/15 | 41 s, 0.43, 16/16 | 48 s, 0.47, 16/16 | about 50 s |
    | W3 B Clamps | 36 s, 0.47, 11/15 | 34 s, 0.30, 13/15 | 40 s, 0.22, 15/16 | 27 s, 0.18, 15/15 | about 55 s |
    | W4 Hold | 50 s, 0.86, 38/43 | 48 s, 0.60, 43/46 | 52 s, 0.64, 46/48 | 44 s, 0.53, 47/47 | about 55 s |
    | W5 A Escape | 23 s, 0.41, 16/17 | 22 s, 0.32, 12/13 | 26 s, 0.45, 12/16 | 23 s, 0.39, 13/15 | 28–35 s |
    | W5 B Ascend, hard | 62 s, 0.77, 21/22 | 67 s, 0.62, 16/16 | 59 s, 0.55, 16/16 | 62 s, 0.62, 16/16 | 48–60 s |
    | W5 C Hunt | (2P+) | 34 s, 0.29, 14/14 | 42 s, 0.28, 15/15 | 41 s, 0.38, 16/16 | about 50 s |

    With one vote forced for 40 runs: solo Clamps 39/40, 2P Clamps 39/40, 3P Escape 37/40. The lost Clamps mostly ran out of time: some builds reach a clamp badly.
  - **The same bots do much worse in Biome 2** (its Hold: 0 of 7 solo, 1 of 21 at 4P; its Nest solo: 3 of 10), so "1.2 times the same Biome 2 wave" was not used as the target. Biome 2 needs a second look with late builds before the full run.
  - Hunt, Clamps and Escape still end early for teams. Left there on purpose until the clamp pass (late-run numbers) and a playtest.
- **2026-12-29, build step 5 is in the game**: the Foreman, slot 4 (after choice 1), pays the bonus item. The biome now lacks only the Retriever (step 6). Numbers, changes from the spec and bot results: review notes of `../bosses/foreman.md`.
- **2026-12-29, build step 6 is in the game**: the Retriever and the ending. **The biome is complete**, and `run/three-biomes` plays the whole game (PLAYTEST, "The whole run: three biomes"; not in the menu). Details: review notes of `../bosses/retriever.md`.
  - **The whole run with bots** (24 runs each, no help): average player, finished 1 of 24 alone and 15 of 24 at 4P; skilled, 10 of 24 alone and 24 of 24 at 4P. 13–17 minutes of fighting without breaks.
  - **Biome 3 is too easy for whoever gets there.** Not one of the 50 runs that reached it lost a wave in it, bosses included: only strong builds survive Biome 2, and they meet waves tuned on average ones. Runs end earlier: alone, average bots lose 19 of 24 in Biome 1 already and 4 more in Biome 2. For skilled bots the Foreman lasts 26–42 s and the Retriever 52–63 s. This is the late-run pass the roadmap (N4) asks for; it needs Biome 2 and Biome 3 looked at together, so it was not started here.
