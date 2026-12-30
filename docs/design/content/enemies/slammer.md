# Enemy: Slammer

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges here, values in data (`game/content/base/enemies/slammer.json`). Bold = start value, same as the build on 2026-12-23. All numbers `(tune in prototype)`.

## Job
**Break up groups and make you leave your spot.** It watches from mid range, then jumps to where you were.

## Behavior
- **Waits at mid range, doesn't chase:** holds 5–8 u from its target with a slow strafe, and backs off inside 5 u.
- **Leap:** needs a target within 8 u, a clear line (**it can't leap through cover**), on screen, a free token. It works down to 0 u, so a cornered Slammer slams on the spot.
- **The landing point locks on frame 0**, where the target stands then. No tracking, no leading.
- **45 f in total:** 15 f crouch, then 30 f in the air. The full circle is on the ground from frame 0.
- It can be hit all the way, crouched or airborne. It deals no contact damage.
- **Slam:** one tick, everyone in the circle, pushed 1.5 u out. Then 50 f stuck in place.
- If something blocks the path and it ends more than **1 u** from the circle's centre, the slam is **cancelled** (no hit). A shown circle never hits from somewhere else.

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Leap slam | **45 f** (crouch 15 + air 30) | circle r **3** at the landing point | **20** (16–24), `hit`, 1.5 u push | **50 f** (45–60) | keep moving: from dead centre you need 34 f to walk out, so if you stand still you'll want the dash. Or dash through the landing |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **130** (70–150) | between Lunger and Brute; go lower if melee can't finish it in two recoveries |
| Armor | **2** (0–3) | |
| Move speed | **2.6** u/s (2.4–3) | `keep-range` `speedScale` **0.8** |
| Radius | 0.7 u | |
| Contact damage | 0 | the slam is its only threat |
| Leap cooldown | **180 f** (150–220) | from the end of recovery |
| Threat cost | **6** (4–7) | goes with HP |
| `maxAlive` 1–4P | **2 / 3 / 4 / 5** | |
| `tokensPerTarget` | **1** | never two Slammer circles aimed at one player |

Attack data: `form: area`, `damageKind: hit`, `targeted: true`, `heavy: true`. Tags: none.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it comes to you. Step or dash out, then hit it for the 50 f it's stuck: 3 u back is 30 f of walking, or one dash. A push of 1.1 u or more (Q-233) **swats it out of the air** (Sledge 2.2 u, Riot Shield 1.2 u; both also work on elites) |
| **Aimed** | you know where it will be 45 f ahead: line up the Railgun on the circle |
| **Auto** | keep walking. The slam misses anyone who moves, and autos hit it while it's stuck |

## Statuses and knockback
- Freeze, stun or a forced move ≥ 0.5 u at any point in the 45 f cancels the slam: it drops where it is, 30 f re-arm.
- Knockback, pull, throw: full. Chill never changes the leap's timing; a slow of more than about half can make a long leap fall short, and then it's cancelled.
- Corrode shreds its 2 armor.

## Wave role
- Biome 1 from **W3** (one at a time first); Biome 2 from **W1**. Pairs with Spitter (the circle or the pool), Brute, Guards.
- Target 4–6% of spawns in Biome 1 (it is worth 6 threat).

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; count by spawn budget; timings and damage unchanged. At 2–4P the circle covers everyone standing together, and two players side by side should run opposite ways. A slam on a reviver pauses the revive and may push them off the marker: guard them.

## Elites
Armored yes · hasted yes (repositions faster; the leap is unchanged) · explosive yes (30 f ring) · regenerating yes.

## Worst case
**5 Slammers at 4P, circles overlapping on a tight team near a wall.** One circle per player, but four can overlap. **Limits:** one token per player, `maxAlive`, circles only where someone stood (the space between spread players stays open), and dash i-frames cover the one-tick hit. The real check is a slam while your dash is on cooldown: after a ~15 f reaction, walking from the centre doesn't quite clear it. Log slams taken by players who were moving (pass: under 10%).

## Readability
- Heavy-mid (1.3–1.4×). **Huge back legs, small arms, wide flat feet**: a frog-like wedge from above. Brute = upright with one big arm; Slammer = low and wide.
- At 48 px: the crouch flattens it to half height; in the air it scales up 1.2× with a blob shadow shrinking toward the circle's centre.
- Audio: a low growl at frame 0, a whoosh at the jump (frame 15), a heavy thud on landing.

## Build: reuse and new
| Piece | |
|---|---|
| Movement | reuse `behaviour/keep-range` (`min` 5, `max` 8, `speedScale` 0.8) |
| Attack | new **`behaviour/leap-slam`** (in the build) |
| Core | `TelegraphTicksLeft` and `SetTelegraphFlight` (a body or a lob flying to a circle), reusable by the Burrower, bosses and pods |

## Open / TBD
- Smallest test: 1 player, 2 Slammers + 15 Crawlers, at 40 / 45 / 50 f. Log slams taken while moving vs while standing, and hits landed in the recovery.
- Leaping **over** cover later, if cover makes it too easy to ignore (needs an airborne flag in the core).

## Review notes
