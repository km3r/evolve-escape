# Enemy: Cutter

Status: Draft · Owner: combat-designer · Last updated: 2026-12-25

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (HP ×3). All numbers (assumption). Drafted by level-boss-designer for `../biomes/long-lift.md`.

## Job
**Goes for the engine, not for you.** It gives a crowd a direction that isn't "at the player", and it is easy to turn round.

## Behavior
1. Runs to the nearest engine by the shortest way, round holes and walls, and ignores players.
2. At the engine it saws: 24 f to start, then a bite every **30 f**.
3. **Any hit from a player turns it on that player for 3 s** (2–4). It chases like a Crawler, then goes back. New hits start the 3 s again.
4. Engine stopped or protected: it goes for the nearest player until the engine runs again. No engine in the arena: it chases, so it's safe in any wave.

| Attack | Wind-up | Danger shape | Damage | Counterplay |
|---|---|---|---|---|
| Saw | 24 f | the engine only | **2** per bite (1.5–3) to the engine; 6 of them stop it in ~4 s | hit it once |
| Contact | — | touch | **5** (4–6), only while it's after a player | keep moving |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **24** (20–32) | a bit more than a Crawler |
| Speed | **3.4 u/s** (3–3.8) | 3–5 s from the rail to the engine |
| Radius | 0.45 u | |
| Threat cost | **2** | |
| `maxAlive` 1–4P | **8 / 12 / 16 / 20** | about 7 per engine |

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | stand in its path: it won't dodge you. One swing turns the lot |
| **Aimed** | a line of targets that hold their course |
| **Auto** | nothing special needed: autos hit what runs past, and each hit helps |

## Statuses and knockback
All in full. Slow and freeze buy engine time. Damage over time counts as a hit only when it's applied, not on each tick.

## Wave role
Ascend only (W1, W3 C, W5 B). Pairs with Boarders (they pull you off the line). Never in Hold, Purge or a boss fight.

## 1–4 players
Picks the engine nearest to where it boarded and keeps it, so one side's crowd means one engine. Damage to engines isn't scaled.

## Elites
Armored yes · hasted yes (max 4.4 u/s) · explosive yes, but the blast never hurts an engine · regenerating no.

## Worst case
4P: 20 Cutters on one engine at once: stopped in about 3 s of sawing. **Limits:** 8 saw at a time per engine; the rest wait behind. The team only loses a third of the lift's speed.

## Readability
- Swarm class. Low, wedge-shaped, one big round saw held out in front; reads as a wheel on legs.
- **Head down, saw forward = after the engine. Upright, saw raised = after you.** Pose, not colour.
- Sound: one grinding loop shared by all of them, quiet, only while sawing.

## Build: reuse and new
| Piece | |
|---|---|
| **New `behaviour/seek-objective`** | go to a target point (`engine` or `centre`), act there, turn on whoever hits it (`angerTicks`). The Ballast uses it too |
| **New in the core** | a second path field towards objective points; a call to hurt an engine |
| Contact, chase | exists |

Needs registration: enemies that target an object; "a hit turns it" (counts as a taunt?).

## Open / TBD
- Smallest test: the biome's step 1 prototype.
- TBD (systems-designer): Taunt Gland and Threat. Suggest: they work on a Cutter as a hit does.

## Review notes
- **2026-12-29:** alive caps, HP and speed as specified, now at Biome 3 strength (HP × 3 to 3.9). The "8 saw at a time" limit is not built: the engine's sides hold more, and stops are inside the target without it.
