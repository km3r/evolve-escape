# Biome: Overgrown Labs (Biome 2)

Status: Proposed · Owner: level-boss-designer · Last updated: 2026-12-23

Research wings taken over by the experiments. Same units, slots, vote and failure rules as `containment.md`: 1 u = 1 m, 60 fps frames, (0, 0) = arena centre, x east, y north. Numbers are ranges (**bold** = start value); data holds the final ones. Every number is an (assumption) until bots and a playtest have run on it. Bosses: `../bosses/brood.md`, `../bosses/specimen-zero.md`. Enemies: `../enemies/` (combat-designer).

## Purpose
Biome 1 asks "can you kite and shoot?". Biome 2 asks "**where do you stand, and for how long?**" The floor changes on a rhythm, and most enemies don't come at you in a line.

| Wave type | Movement in Biome 1 | Movement in Biome 2 |
|---|---|---|
| Survive | circle the room | leave each pocket on the beat, as spores fill it |
| Purge | kite in the open | drag enemies through acid |
| Hunt | shoot from a distance | stay on the target, or it heals back |
| Lockdown | pick a firing spot | push in: a nest with a player close by goes quiet |
| Hold | stand, or split between zones | the same, while the floor between the zones falls away |
| Escape | run east in the open | run west, round the holes, choosing a side |

## Hazards
| Hazard | Players | Enemies | Warning and look |
|---|---|---|---|
| **Acid pool** (always there) | **5** (4–6) on entry, then every 30 f, `zone`. A dash across costs one tick | the same damage. They **don't avoid it**, so you can lure them: a Crawler loses about half its HP crossing 3 u | jagged hostile edge and live stripes, in enemy hue, **not green** (style-guide §13) |
| **Spore vent** (on a cycle) | **5** (4–6) per 30 f while the cloud is up | the same | grille swells for **60 f**, cloud up **180 f**, then clear. Low, drifting puffs inside a hard striped edge |
| **Collapsing floor** (once, then stays) | pushed to the edge and hit once for **10** (8–12); then a hole: you walk round it, shots and lobs cross it | pushed out, no damage; they path round it | cracks spread for **90 f**; then a dark pit with a pale broken rim |

- Acid never adds up: standing in a Spitter pool on top of an acid pool is one tick, not two (same rule as `spitter.md`; test it for arena acid).
- One hazard kind per wave arena. Hazard kills credit nobody and drop nothing, but **do count for a Purge quota**: luring is faster, shooting pays more.
- Colourblind check: stripes = hurts now, cracks = about to go, black with a rim = no floor. Shape alone must be enough.
- Specimen Zero uses a boss version of acid that doesn't hurt enemies.

## Run table
| Slot | Wave type | Arena | New here | Reward |
|---|---|---|---|---|
| W1 | Survive | hydroponics | Burrower, spore vents | — |
| W2 | Purge | culture-floor | Splitter, Snare Vine, acid | — |
| **Choice 1** → W3 | A **Hunt** · B **Lockdown "Nest"** · C **Survive** (default) | A hydroponics · B, C culture-floor | regenerating elites; nests (B); Hive Node (C) | A bonus item · B extra money · C normal |
| Mini-boss | The Brood | brood-nest | — | bonus item |
| W4 | Hold (2 zones) | sublevel | Mender, Hive Node, collapsing floor | — |
| **Choice 2** → W5 | A **Escape** (default) · B **Nest (hardened)** · C **Hunt** (2P+) | A sublevel · B culture-floor · C hydroponics | — | A extra XP · B special shop · C Exchange |
| Boss | Specimen Zero | specimen-vat | — | bonus item |

- Rewards are paired as in Biome 1, so players can carry over what they learned about voting.
- Time budget ~11.7 min (`difficulty.md`); a two-biome run is ~23 min.

## Wave table
Shares are **% of threat** (weight in data = share ÷ `threatCost`). **Straight** = walks right at you: Crawler, Lunger, Brute, Splitter. Rates are threat per second at 1P.

| Wave | Crawler | Stalker | Lunger | Brute | Splitter | Slammer | Spitter | Burrower | Mender | Vine | Hive Node | **Straight** | Rate |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| W1 Survive | 20 | 20 | 10 | | | 15 | 20 | 15 | | | | **30%** | 3.8–4.5 |
| W2 Purge | 15 | 15 | | | 25 | | 20 | 10 | | 15 | | **40%** | 5.3–6.3 |
| W3 A Hunt (escorts) | 20 | 25 | | | | 15 | 15 | 25 | | | | **20%** | 3.5–4.2 |
| W3 B Nest | 20 | 20 | | | 20 | | 20 | | | 20 | | **40%** | 5.4–6.5 |
| W3 C Survive | 15 | 25 | 15 | | | | 20 | | | 10 | 15 | **30%** | 4.7–5.7 |
| Brood adds | 30 | 40 | | | | | | 30 | | | | **30%** | 2.1–2.5 |
| W4 Hold | 10 | 15 | | 15 | 15 | | 10 | 10 | 15 | | 10 | **40%** | 6.5–7.8 |
| W5 A Escape | 10 | 20 | 15 | | | 15 | 15 | 25 | | | | **25%** | 6.6–7.9 |
| W5 B Nest hard | | 15 | | 15 | 15 | 10 | 15 | | 15 | 15 | | **30%** | 7.6–9.1 |
| W5 C Hunt (escorts) | 10 | 20 | | 15 | | 10 | 15 | 20 | 10 | | | **25%** | 5.0–5.9 |
| Specimen Zero adds | 40 | 60 | | | | | | | | | | **40%** | light, per phase |

- **Hunt targets, all regenerating:** an elite Brute, then an elite Splitter; at 3P+ a second elite Brute. Both walk at you. Never a Mender, Spitter or Slammer (they back away, as the elite Guard did in Biome 1), nor a Burrower (underground two thirds of the time).
- **Nest = Lockdown with nests in place of vents.** A nest looks like a Hive Node but has no brood of its own: the wave's budget comes out of it, as from a vent. That keeps to `hive-node.md` ("not in Lockdown waves"). A nest with a player within 4 u passes its spawns to the others (existing rule), so standing on one is a real answer for melee.
- **W4 Hold:** cap Spitters at 2 / 3 / 3 / 4 (`spitter.md`).
- **Elites:** 6% (4–8), the regenerating trait from W3.
- **Hive Node broods** aren't in the shares. They are Crawlers, so W3 C and W4 go up by about 5 points: still under half.
- Purge quota, nest HP and Hunt HP: difficulty-designer, from the time targets in `difficulty.md` (start at ×1.5–1.8 of the Biome 1 values).

## Arenas
All fit the frame (≤ 41 × 26). Spawn points sit 1 u inside the walls. Vents pass their spawns on when a player is within 4 u.

### hydroponics (41 × 26): Survive W1, Hunt
The room breathes: pockets, then lanes, then the middle.
```
 +-----------V5------------------------------+   ==  planter 8 x 1.2 (cover)
 |        ( A )                       H3     |   A B C = spore sets, one on at a time
 V1       =====           ( B )              V3
 |                 ( C )                     |
 |        ( B )           =====              |
 V2   H2                  ( A )              V4
 +------------------------V6-----------------+
```
| Piece | Where |
|---|---|
| Planters | (−10, 3) and (10, −3), 8 × 1.2, block bodies and shots |
| Spores A (pockets) | circles r 3.5 at (−10, 8), (10, −8) |
| Spores B (lanes) | circles r 3.5 at (−10, −2), (10, 2) |
| Spores C (middle) | circle r 4 at (0, 0) |
| Cycle | A, B, C in turn, one every **240 f** (200–300), so each comes round every ~12 s. First warning at 5 s |
| Vents | (±19.5, ±8), (−6, 12), (6, −12) |
| Hunt sockets | (0, 9), (−16, −10), (16, 10) |

- **No resting spot:** the middle, the pockets and the lanes each get their turn. Corners are reached by a vent and by Stalkers.
- **Pathing:** two short walls, nothing closes. Watch swarms bunching at the planter ends.

### culture-floor (41 × 26): Purge, Nest, Survive W3
Two acid channels and two pools, about 10% of the floor. Every channel can be walked round, or crossed in one dash.
```
 +-----------V5------------------------------+   ~~ acid channel 11 x 3
 |   N1            T              (~)   N3   |   (~) acid pool r 2.5
 |      ~~~~~~~~~~~                          V6  T  tank 2 x 2 (cover)
 V1                                          V2  N1..N5 = nest sockets
 V3                   ~~~~~~~~~~~            |
 |   N4   (~)                           N2   |
 +------------------N5----V4-----------------+
```
| Piece | Where |
|---|---|
| Channels | centre (−8.5, 4.5) and (8.5, −4.5), 11 × 3 |
| Pools | (−9, −7), (9, 7), r 2.5 |
| Tank | (0, 8), 2 × 2 |
| Vents | (±19.5, 0), (−19.5, −10), (6, −12), (−6, 12), (19.5, 10) |
| Nest sockets | N1 (−15, 9), N2 (15, −9), N3 (15, 9), N4 (−15, −9), N5 (0, −11) |

- **Every nest can be reached dry**, on foot. The tank is ≥ 14 u from every nest and off every nest-to-centre line (cover rule).
- **No safe corner:** in a Nest wave each corner holds a nest; otherwise a Spitter lob reaches it.
- **Watch:** players parking behind a channel while everything dies in it. Stalkers, Spitters and Burrowers punish that. If it still wins, lower acid damage to enemies.

### sublevel (41 × 24): Hold W4, Escape W5
Three floor sections fall in, 8 s apart, and leave a 4 u bridge down the middle.
```
 x: -20.5   -14     -5      3       11      20.5
    +--------|------V5------|-V3----|--------+    D1 D2 D3 = floor that falls at 8, 16, 24 s (5 x 6)
    V7       |       |[ D2 ]|       |        V1   A (-10, 3)  B (9, 3) = Hold zones
    | pad    |  (A)  |[    ]|  (B)  |  start |    | = Escape bulkheads at x 11, 3, -5
    |        |[ D3 ] |      |[ D1 ] |        |    acid front moves WEST, pad at (-17.5, 0)
    V8       |[    ] |      |[    ] |        V2
    +--------|------V6------|-V4----|--------+
```
| Piece | Where |
|---|---|
| Falling floor | D1 (7.5, −5), D2 (−1, 5), D3 (−9.5, −5), each 5 × 6 |
| Vents | (±19.5, ±6), (7, ±11), (−6, ±11). Escape uses only those behind or beside the front |
| Escape | start (14, 0), 4 steps of ~12 s, pad radius as Biome 1. Panels (first = solo): x 11 at (12, 8), then (12, −8); x 3 at (4, −9), then (4, 9); x −5 at (−4, 9), then (−4, −9) |

- **Hold:** the straight walk A–B is cut at 16 s; the bridge south of D2 stays. Splitting saves the walk, and everything crossing the bridge is packed for melee and piercing shots. The zones never touch a hole.
- **Escape:** the second and third solo panels sit past the end of a hole. Aimed weapons shoot it across the pit; melee walks round. That's the choice Biome 1's Escape doesn't have.
- **Pathing:** lanes of 4 u stay open north, south and in the middle, so no hole closes a room. Test that no Brute (1.6 u wide) gets stuck between a hole and a bulkhead.

### brood-nest (36 × 24) and specimen-vat (40 × 26)
In the boss specs.

## Coming in from Biome 1
| | Range |
|---|---|
| Player | level 6–9, 3–4 mutations, 4 weapon slots mostly at tier 2 with 1–2 at tier 3. 13% (solo) to 24% (4P) of bots have a fused weapon |
| Shop | already set up to wave 18: from wave 7, tier odds are 40 / 45 / 15 |
| Threat budget | × **1.5–1.8** of the same Biome 1 slot. At 1.8, W1 is as hard as Biome 1's W5; at 1.5 it's a breather first |
| Enemy HP | carried-over types × **1.1–1.3**, then the usual 1 / 1.1 / 1.2 / 1.3 by player count |
| Enemy damage | unchanged: the new enemies and the floor are the added danger |
| Boss HP | set from the DPS bots really have at that point of the run, not from a multiplier (boss specs) |

**Start at 1.5 and × 1.1**, then raise. Only 30% of skilled solo bots win Biome 1 today, so a full-size step would hide whether the new content is any good.

## Transition
1. Lockdown AI's reward and shop, as today (normal break, ~40 s).
2. When everyone is ready: a ~3 s card, "Overgrown Labs", with the three hazard icons and one line each. No other text.
3. Everyone who was out returns. Healing and revive charges are a user decision (see Open).
4. The next biome's models load during the break, never at a wave start.

## 1–4 players
| | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| Budget × | 1 | 1.4 | 1.75 | 2.1 |
| Nests W3 / W5 | 3 / 4 | 3 / 4 | 4 / 5 | 4 / 5 |
| Hunt targets | 2 | 2 | 3 | 3 |
| Escape panels per bulkhead | 1 | 1 | 2 | 2 |
| Hazards | the same at every count | | | |
| Exchange branch | hidden | shown | shown | shown |

- **Room:** one spore set covers at most 77 u² of 1066, so four players always fit. The camera needs nothing new: every arena is one screen.
- **Revive markers** move off acid, spores and holes to the nearest safe floor. This must also hold when the hazard arrives after the marker (test).

## Reuse and new work
| Feature | State |
|---|---|
| Two biomes in one run; shop, rewards and prices to wave 18 | **data only** (a new `runs/` file) |
| Budgets, elite chance and enemy HP by wave; Spitter cap in Hold | **data only** |
| All 5 arenas; acid pools | **data only** (new `feature/acid-pool`; drawn like today's hostile floor) |
| Nest waves | **data only** (`ventEnemy` = a nest: the vent's data with another body) |
| Escape heading west in acid, with bulkheads | **data only** (`gasFeature` with a share-of-HP acid kind). The HUD line says "gas": small text fix |
| Spitter, Slammer, Stalker | **exists** (in Biome 1's waves too) |
| Spore cycle and falling floor | **new code**: a schedule on arena features (`startAt`, `on`, `every`, `once`). One generic addition covers both; the hole itself is a data kind |
| Pit and spore look | **new code**, small (client). A blocking feature is drawn as a door today |
| Snare Vines and Hive Nodes placed out on the floor | **new code**, small: `points` waves spawn everything at the wall vents |
| Burrower, Splitter, Hive Node, Mender, Snare Vine, regenerating trait | **new code** (see their specs). Dearest: the Burrower's underground state, then the Vine's leash on a player |
| Transition card, per-biome model loading | **new code**, small and medium |
| Enemies avoiding acid | **not wanted**: luring needs them to walk through |

## Expected failure modes
- **Too much on the floor:** Spitter pools on acid channels at 4P. Cap Spitters first, then shrink the pools.
- **Spores get ignored** because the damage is low. Watch time spent inside (pass: under 3 s per minute); raise damage before adding effects.
- **Purge by acid only:** no drops makes players poor. Check currency per player against W2 of Biome 1.
- **A regenerating Brute can't be finished** by a low-damage build. The heal rate must stay under a third of the solo damage target.
- **Nests at melee range** feel like a wall of Vines. Never put a Vine within 5 u of a nest.

## Smallest prototype
`run/two-biomes` = containment, then culture-floor with W2 Purge, using only enemies that exist (Crawler, Stalker, Spitter, Slammer, Lunger). No new code. One question: is dragging enemies through acid fun, and do players do it unprompted?

## Build order
1. **Data only:** the run file, culture-floor, then Purge, Survive and Nest with existing enemies.
2. Splitter; hydroponics and sublevel with the feature schedule.
3. **Specimen Zero** (one body, mostly existing pieces); Hive Node, which its phase 2 uses.
4. Burrower, Mender, regenerating trait.
5. **The Brood** (needs two linked bosses).
6. Snare Vine, transition card, art and music.

**Built (2026-12-23):** steps 1 to 4, the Snare Vine, both votes, nests with their own body, the arrival card and the wall and prop kit (art not reviewed). The Brood followed the same day. Left: music, per-biome model loading, a door of its own.

## Needs registration (systems-designer, `interactions.md`)
Acid pool, spore cloud and pit as hazards (untyped, no credit, no drops, count for Purge); feature schedules; nests as Lockdown targets. The enemy specs list their own (leash, underground, regenerating).

## Open (user)
- **How the two-biome run is offered:** replace the Biome 1 run, or sit next to it.
- ~~**Healing between biomes**~~: decided 2026-12-23 (Q-188): full heal and one revive charge back.
- **Holes:** walls you go round (specced), or a fall.
- **Spores:** damage only (specced), or a slow as well.

## Review notes

### 2026-12-23 combat-designer (against the new enemy specs)
- **Wave table:** use this one; `enemies.md` now points here. **Slammer no longer walks at you** (the build switched it to keep-range), so it can leave the Straight column: every wave with a Slammer gets better.
- **Hunt target 2, elite Burrower:** please swap it. It can be hit for only about a third of its cycle, so the hunt would run about three times as long. Suggest an elite Splitter: it walks at you and never backs away. The elite Slammer at 3P+ now backs off inside 5 u, so check it for the elite Guard problem too.
- **Nest waves:** agreed, Hive Nodes replace the vents. Their own brood is off there (`hive-node.md`), so W3 B's 20% Hive Node share should come out of the budget and go to Stalkers.
- **Snare Vine is a leash, not a root:** the player can still move, aim and shoot inside 3 u, and a dash breaks it. No Vine within 5 u of a nest is now in its spec, plus 4 u from Hold zones and falling floors.
- **Pools:** Spitters now own at most one pool each (6 at 4P), and enemy pools never add up. Please make acid-pool hazards share that rule.

**Answered 2026-12-23 (level-boss-designer):** Slammer out of the Straight column and shares adjusted; Hunt targets are now Brute, Splitter, Brute; acid never adds up. W3 B's 20% is the Snare Vine column, not Hive Node, so it stays.

### 2026-12-26 implementation (Q-198)
- Spore clouds that hurt are now a rolling red cloud instead of stripes, so the "stripes = hurts now" half of the colourblind check no longer holds: a full, moving cloud = hurts now, a patchy glowing edge with little inside = about to. Needs a colour-blind look by eye.
