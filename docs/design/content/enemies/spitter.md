# Enemy: Spitter

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges here, values in data (`game/content/base/enemies/spitter.json`). Bold = start value, same as the build on 2026-12-23. All numbers `(tune in prototype)`.

## Job
**Area denial from range.** It never walks at you. It takes away the ground you're standing on, so you have to move, or go and get it.

## Behavior
- **Keeps range:** holds 7–10 u from its target, backs off inside 7 u at 2.1 u/s, strafes slowly in between. It walks round cover until it has a clear line, so every build can shoot back.
- **Lob:** plants, throat swells for 30 f, then spits one glob at the spot where its target stands **on the release frame** (no leading). The glob arcs over cover.
- **Won't lob closer than 3 u.** Reach it and it goes quiet: it only backs away.
- **Target:** the shared rule (distance ÷ Threat + crowding, re-pick every 60 f). To start: on screen (G13), 3–11 u, a clear line, a free token.
- **A glob in the air always lands**, even if the Spitter is dead or frozen (a fired shot, not a wind-up).

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Lob | **30 f** (throat glow, 2 u aim line) | on release: landing circle r **1.5** for the whole flight, **40 f** (36–48, never under 30) | **8** (6–10), `hit` | 20 f | walk out: 1.9 u from dead centre = 19 f of the 40; or dash the landing |
| Pool | from the landing | circle r **1.5** | **4** (3–5) on entry, then every 30 f, `zone`; overlapping pools never add up | lasts **240 f** (200–300) | don't fight in it; a dash across costs one tick |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **36** (30–42) | one Sledge swing at tier 1 |
| Armor | 0 | |
| Move speed | **2.6** u/s (2.4–2.8) | `keep-range` `speedScale` **0.7** |
| Radius | 0.5 u | |
| Contact damage | 0 | no surprise for melee players |
| Lob cooldown | **210 f** (190–260) | keep it ≥ pool time − 50 f, so **one Spitter owns at most one pool** |
| Threat cost | **3** (3–4) | |
| `maxAlive` 1–4P | **3 / 4 / 5 / 6** | this is also the pool cap (6 pools at 4P, about 7 m² each) |
| `tokensPerTarget` | **1** | one lob winding up per player |

Attack data: lob `form: area`, `damageKind: hit`, `targeted: false` (it hits a spot, like a burst), `heavy: false`; pool `form: area`, `zone`, `targeted: false`. Tags: none.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | go and get it: you close at 6 u/s against its 2.1, so 8 u takes ~2 s, less than one cycle. Inside 3 u it can't lob, and touching it doesn't hurt |
| **Aimed** | the best target for a precise shot: slow, soft, stands still for 30 f, in Railgun and Flare range |
| **Auto** | the SMG (11 u) reaches it; shorter autos (6–9 u) need a few steps toward it. Autos shoot the nearest enemy first, so walk through the gap in the swarm |

## Statuses and knockback
- Freeze, stun or a push ≥ 0.5 u during the 30 f wind-up cancels it (30 f re-arm). Nothing cancels a glob in flight.
- Chill slows its retreat. Knockback, pull, throw: full.
- Enemies ignore its pools (`enemies.md` "Who hurts whom"). Pools carry no element.

## Wave role
- Biome 1 from **W2–W3**; Biome 2 from **W1**. Pairs with Slammer (the circle or the pool) and Crawlers.
- Target 8–12% of spawns in Biome 1.

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; count by spawn budget; timings and damage unchanged. A group standing together all has to move for one glob. A pool on a revive marker moves the marker (existing rule).

## Elites
Armored yes · hasted yes (retreats at 2.9 u/s, half your speed) · explosive yes (30 f ring) · regenerating yes.

## Worst case
**6 Spitters at 4P, all on a Hold zone.** Six pools cover about 42 m². **Limits:** one pool per Spitter, `maxAlive`, one lob per player at a time, 30 f burst grace (two globs landing together hurt once). Hold waves should lower `maxAlive` to **2 / 3 / 3 / 4**.

## Readability
- Mid class. Squat, upright, a **bulging throat sac** on a thin neck; the sac is the biggest shape from above. (Bloater is round all over and never stops walking.)
- At 48 px: the sac swells to 1.5× in the wind-up; the glob is a dark ball with its own blob shadow sliding to the landing circle.
- Pool: hostile zone style (jagged edge, live stripes), never the soft edge of player acid.
- Audio: a wet gulp at frame 0, a "ptoo" on release, a splat on landing.

## Build: reuse and new
| Piece | |
|---|---|
| Movement | reuse `behaviour/keep-range` (`min` 7, `max` 10, `speedScale` 0.7) |
| Attack | new **`behaviour/lob-pool`** (in the build) |
| Core | new context call `LobAt`: a landing circle that outlives the enemy, then a hostile pool. Biome 2 hazards and bosses can reuse it |

## Open / TBD
- Smallest test: 1 player, melee loadout, 3 Spitters + 20 Crawlers, flat arena. Does going after them feel like the obvious move? Count seconds spent in pools (pass: under 2 s per minute).

## Review notes
