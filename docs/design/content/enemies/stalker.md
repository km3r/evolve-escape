# Enemy: Stalker

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges here, values in data (`game/content/base/enemies/stalker.json`). Bold = start value, same as the build on 2026-12-23. All numbers `(tune in prototype)`.

## Job
**Flanker: make you check your sides.** A Crawler that won't come at your front: it circles to your side or back, then rushes.

## Behavior
1. **Approach:** follows the flow field until it is within **6 u** with a clear line.
2. **Circle:** moves around its target on a ring of **4.5 u** (4–5), away from the direction the target faces, on whichever side it is already on. If a wall blocks the ring, it swaps sides (at most once per 60 f).
3. **Commit:** when it is **100° or more** off the target's facing (90–120), it stops and rushes. After **240 f** of circling (180–300) it commits from wherever it is, so staring it down buys time but never stalls a wave.
4. **After the rush:** 30 f stuck next to you, then it backs onto the ring and starts again.

**Facing** = the aim direction while the target aims by hand (Aiming, Grace, Focus); otherwise its last move direction. Read every 10 f, so flicking the stick doesn't make the pack jitter. With several players, only its own target's facing counts.

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Rush | **30 f** (flat crouch) | line **5** u × **0.8** u, direction locked on frame 0 | **7** (6–10), `hit` | **30 f** | sidestep 0.8 u (8 f of walking), or turn and hit it first |
| Contact | — | — | **4** (3–5), `hit` | — | as Crawler |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **20** (16–24) | as Crawler: finding it is the fight, not killing it |
| Armor | 0 | |
| Move speed | **4** u/s (3.6–4.2) | goes half way round you in ~3.5 s; you still outrun it |
| Radius | 0.4 u | Crawler body |
| Rush speed | **18** u/s (16–20) | slower than the Lunger's 25 |
| Rush cooldown | **150 f** (90–180) | |
| Threat cost | **2** | |
| `maxAlive` 1–4P | **5 / 8 / 11 / 14** | |
| `tokensPerTarget` | **2** | |

Attack data: rush `form: strike`, `damageKind: hit`, `targeted: true`, `heavy: false`; contact as Crawler. Tags: none.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it waits outside your reach (4.5 u), then ends its rush beside you and stands there for 30 f. Bone Saws and Riot Shield hit it on arrival; Sledge has time to turn and swing |
| **Aimed** | **turn toward it and it has to go round again.** Sweep across the pack, or let an auto cover your back |
| **Auto** | the reason to carry an auto next to an aimed weapon: autos shoot behind you. All-auto players just keep moving |

## Statuses and knockback
- Freeze, stun or a push ≥ 0.5 u in the wind-up cancels the rush (30 f re-arm). In the rush, freeze or stun stops it and a push ends it.
- Chill slows the circling, so it stays in front longer. Good for Cryo builds. Knockback, pull, throw: full.

## Wave role
- Biome 1 from **W1–W2**, replacing Crawler spawns (not on top of them). Biome 2: every wave.
- Pairs with Guards and Brutes (something in front worth looking at).

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; count by spawn budget. Players standing back to back cover each other: the ring around one crosses the other's front.

## Elites
Armored yes · hasted yes (capped at 5.4 u/s; wind-up and rush unchanged) · explosive yes (30 f ring beside you) · regenerating **no** (too small to notice, and it's behind you).

## Worst case
**14 Stalkers and hasted elites around a 4P team at the wall, with Lungers in front.** Lines from two sides at once. **Limits:** 2 tokens per player (separate from the Lunger's 2, so at most 4 lines on one player), 30 f wind-up with a line on the ground, `maxAlive`. In a mixed wave keep Stalkers + Lungers ≤ 40% of spawns.

## Readability
- Swarm class, **same size as the Crawler but a different outline**: long, thin, tail up, moves sideways. Two hostile-red eye dots; the head always points at its target.
- At 48 px the **sideways motion** tells you, not the model. The rush line is drawn like the Lunger's, thinner.
- The camera is top-down, so "behind you" is on screen; it can't start off screen (G13).
- Audio: a dry click-click at frame 0, one voice, panned to the side it comes from.

## Build: reuse and new
| Piece | |
|---|---|
| Movement | new **`behaviour/flank`** (in the build): approach by flow, then circle. Movement only, so any enemy can use it |
| Attack | reuse `behaviour/lunge` with two new optional params: `minFacingAngleDegrees` (0 = off, so the Lunger doesn't change) and `patienceTicks` |
| Core | new context call `TargetFacing` |

## Open / TBD
- Smallest test: 1 player, 6 Stalkers + 1 Brute, flat arena. Ask "did you notice they weren't coming straight at you?" and log the angle at each rush (pass: 70% or more from the side or back).
- When you run away, your facing points away from the pack, so chasing Stalkers count as "behind you" and rush at once. If that feels like plain chasing, make them overtake to the side first.

## Review notes
