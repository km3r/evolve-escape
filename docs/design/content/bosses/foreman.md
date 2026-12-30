# Boss: The Foreman (Biome 3 mini-boss)

Status: Draft · Owner: level-boss-designer · Last updated: 2026-12-25

1 u = 1 m, frames at 60 fps. Ranges here, values in data; **bold** = start value. All numbers (assumption) until tested. Biome: `../biomes/long-lift.md`.

## Purpose
A repair crane that has decided the engines are safest underneath it. It sits down on one, stops the lift and winds itself up. **Hit it hard enough and it falls off, dazed.** The question: are you ready to hit when it sits?

- **Checks:** a burst at the right moment. **Way through for a slow build:** a missed knock-off costs one ring to dodge, nothing more.
- Adds: 35% Crawler, 35% Boarder, 30% Stalker at **14** threat/s (10–18) at 1P. No Cutters: the crane is the only one after the engines.
- Limits: soft 100 s, hard 150 s (then it withdraws: the reward is lost, the run goes on). Target **70–90 s**.

## Arena: foreman-bay (36 × 24)
```
 +-----------------G-----------------+   E1 = engine at 1P (0, 0), 4 x 3
 |                 F                 |   e2 = engines at 2P, 3P (±11, 0)
 |         #               #         |   4P: (-11, -4), (11, -4), (0, 6)
 G   [e2]        [E1]        [e2]    G   # = bollards 1.6 x 1.6 at (±6, ±7), block bodies and shots
 |         #               #         |   G = gates (0, ±11), (±17, 0)
 |                 P                 |   F = Foreman starts (0, 10), P = players round (0, -8)
 +-----------------G-----------------+
```
- No floor hazard and no open edge: the crane is enough. Fixed camera.
- **No safe corner:** scrap lobs and charge lanes reach all four. Bollards are 1.5 u+ from any path between engines, so nothing gets stuck.
- Engines here have **no HP and no meter**: they are places the boss wants. They block bodies, not shots.

## Body
| | |
|---|---|
| HP (1P) | **20,000** (16,000–28,000) × 1 / 1.3 / 1.6 / 1.9 by players. Set it from measured bot damage × 60–70 s on target |
| Armor, radius, speed | 4 (phase 3: 8), 1.6 u, 2.4 u/s |
| Look | squat tracked base, one long folding arm, a welding mask for a face. When it sits, the arm wraps round the engine |

## Phases
| Phase | HP | Teaches, tests, twists | Changes |
|---|---|---|---|
| **1 Sit** | 100–65% | teaches: it sits, you hit, it falls off | one attack between sits |
| **2 Rounds** | 65–30% | tests: it moves between engines and throws scrap | sits more often; at 2P+ picks the engine furthest from the most players |
| **3 Wear it** | 30–0% | twist: it rips an engine out and wears it | no more sitting; armour 8, two charges in a row, then it overheats |

Phase change: 120 f breather, `cue/boss-phase`. In the phase 3 breather the engine tears loose with a long groan; its place becomes plain floor.

## Attacks
| Attack | Phase | Wind-up | Shape | Damage | After it | Counterplay | Piece |
|---|---|---|---|---|---|---|---|
| **Sit** | 1, 2 | **45 f**, lane to the engine 2.4 u wide | hits on the way in | 24 (20–28) | sits up to **8 s** (6–10), still. **Knocked off** after **10%** (6–14) of max HP in damage: dazed **120 f**, +25% damage taken | step out of the lane, then everything you have | **new:** `piece/dock` |
| **Overload** | 1, 2 | **60 f** | ring from the engine out to 12 u, 9 u/s | 18 (14–22) | climbs off by itself | dash through the ring | exists: ring telegraph |
| **Swing** | all | **36 f** | circle r 3.2 round it | 18 (15–22) | 45 f still | 3 steps back, or dash through | exists: telegraph |
| **Scrap** | 2, 3 | **30 f**, then 48 f in the air | circle r 1.5 per target | 14 (12–18), no pool | 40 f still | keep moving | exists: `piece/lob-volley` |
| **Double charge** | 3 | **45 f**, second **36 f** | lane 2.4 u to the wall or bollard | 28 (24–32) | **overheats 90 f, +35% damage taken** | lead it into a bollard | exists: `piece/ram-charge` |

- Overload only follows a sit nobody broke.
- Sit comes every **14 / 12 / 12 / 12 s** in phase 1, **10 / 9 / 9 / 9 s** in phase 2.
- **One glance:** while it sits, the engine under it glows and shakes harder each second. No timer on the HUD; the normal boss bar is the only bar.

## How each build plays it
| Build | Answer |
|---|---|
| **Melee** | sitting is a gift: 1.6 u of boss that doesn't move for up to 8 s |
| **Aimed** | save the burst for the sit. In phase 3 the worn engine's vents open for 90 f |
| **Auto** | stand near the engine it wants. Autos turn on it when it's the closest thing, so clear adds before the sit |
| **Area** | adds crowd round you during the sit: both in one blast |

## Together, and alone
- **2P+:** it goes for the engine the team isn't at. **Someone standing within 3 u of an engine makes it choose another one.** Hold the free engines and you pick where it sits; the rest wait there. All engines held: it takes the nearest.
- **Solo:** one engine, so you always know where. Longer time between sits, one charge fewer in phase 3 (single, not double).
- Bots and strangers win without any of this: it always sits somewhere, and a hit is a hit.

## 1–4 players
| | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| Engines | 1 | 2 | 2 | 3 |
| HP × | 1 | 1.3 | 1.6 | 1.9 |
| Scrap at once | 1 | 2 | 2 | 3 |
| Charges in phase 3 | 1 | 2 | 2 | 2 |
| Pause between attacks × | 1.2 | 1 | 1 | 0.9 |

## Worst case and limits
**4P, phase 2:** Overload ring, three scrap circles and Boarder circles at once. **Limits:** no scrap while an Overload ring runs; Boarder cap 3 / 4 / 5 / 6 here; scrap never lands on someone in a warned lane (`avoidLanes`).

## Expected failure modes
- **It's knocked off at once, every time.** Target: broken in 50–75% of sits. Lever: the 10%.
- **Never knocked off by weak builds**, so they see eight rings in a row. After two missed sits in a row, halve the 10%.
- **Players kite far away and the sit is a free pause.** The ring reaches 12 u; if they still leave, let adds come faster while it sits.
- **Same as the Warden?** Both charge. The sit has to be what people talk about; if they don't, cut Swing.

## Reuse and new work
| | |
|---|---|
| **Data only** | arena, phases and armour, Swing, Overload ring, Scrap, Double charge, dazed and overheated windows (`channel/vuln`), adds, `wave/foreman` on `objective/boss` |
| **New, small to medium** | **`piece/dock`**: pick a spot from a layout by player count, warned lane to it, sit, count damage taken, outcomes `knocked` and `timeout`. It stops at the engine's edge; the model leans over it, so no rule about walking through walls changes |
| **New, small** | a **director piece `piece/engine-set`**: places the engines by player count and removes one on a phase change (`SetFeatures` and layouts exist there) |
| **Not needed** | engine HP, a second bar, a second boss |

## Smallest prototype
The Foreman with Sit, Overload and Swing only, one engine, solo, in warden-yard with an engine-sized block. One question: do players run **towards** it when it sits down?

## Needs registration
Dock (sit, knock-off by damage), engines as boss places.

## Open / TBD
- TBD: does dazing it with Stun or Freeze count as a knock-off? Bosses resist both today, so no for now.

## On the ladder (Q-239, built 2026-12-30)
- Every step: phase 2 opens with a sit. Each sit broken in a row makes the next need 25% more damage (up to ×1.75); a sit nobody breaks resets it. In phase 3 only a **bollard** overheats its charge (120 f, and the bollard is gone); a wall just stops it for 45 f.
- **From Ascension 1 it comes off swinging:** knocked off, it swings once (36 f, 4.5 u), then is dazed. Hit, step back, return.
- **From Ascension 4, swinging load:** from phase 2 a girder crosses one or two strips of the bay about every 10 s, between sits (90 f stripes). The strips miss the engines at every player count, and it hits the crowd hard.

## Review notes
- **2026-12-29, build step 5: the fight is in the game** (slot 4 of the biome, after choice 1; PLAYTEST, "Biome 3: the Foreman"). Built as specified: three phases, sit and knock-off, overload ring, swing, scrap, double charge, an engine worn in the last phase, engines by player count. The model is a stand-in made from primitives, not reviewed. **Its question, "do players run towards it when it sits down?", needs a person.** For the owner to accept or change:
  - **HP 26,000 × 1 / 2.5 / 3.8 / 5.4** (spec 20,000 × 1 / 1.3 / 1.6 / 1.9): with the spec's team numbers four players killed it in about 30 s.
  - **Knock-off at 6.5 / 7 / 7.5 / 7.5% of max HP** (spec 10%), after two missed sits half of that.
  - **Adds 8 threat a second** × 1 / 1.5 / 2 / 2.5 (spec 14): at 14 an average solo bot spent the fight on the crowd.
  - **The first sit comes in the first seconds** (spec: after the full 14 s clock), so everyone sees the idea before anything else.
  - **Engines are 5 × 3.6** (spec 4 × 3), the lift's engine model made smaller. At 4P they stand in a row, x −11, 0 and 11, y 0 (spec (−11, −4), (11, −4), (0, 6)): with the spec's places the crane got stuck between an engine and a bollard.
  - Of the engines nobody holds it prefers one it can run straight at, then the one furthest from the team. It walks by a way wide enough for its body.
  - **Its charges stop at engines and bollards.** Bollards never break.
  - While it sits, a small meter over it says "KNOCK IT OFF": white fills with damage, the red line under it runs out. Not in the spec; without it nothing on screen said that damage matters more now.
  - **Bots, average player** (64 runs each, builds from two whole biomes, best-damage picks; targets: 70–90 s, 50–75% of sits broken):

    | | 1P | 2P | 3P | 4P |
    |---|---|---|---|---|
    | Won | 40 of 55 | 59 of 64 | 63 of 63 | 63 of 64 |
    | Median length | 61 s | 70 s | 75 s | 61 s |
    | Health bars lost each | 0.96 | 0.81 | 0.64 | 0.56 |
    | Sits, broken | 5.0, 53% | 4.1, 77% | 4.1, 81% | 3.6, 78% |

    Random picks: 80 / 84 / 72 / 69 s, 55–76% broken, 125 of 128 won. Picks that follow one tag: 85 / 103 / 97 / 113 s, but only 11–24 runs a cell, and they lose a third to two thirds of them.
  - **Teams break a little more sits than the target**, and best-damage builds end it early solo and at 4P. Left there until someone has played it: bots always go for it when it sits, people may not.
