# Enemy: Boarder

Status: Draft · Owner: combat-designer · Last updated: 2026-12-25

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (HP ×3). All numbers (assumption). Drafted by level-boss-designer for `../biomes/long-lift.md`.

## Job
**Arrives from the side, over the front line.** Its first move is a jump onto the deck, so standing between the crowd and the engine is never the whole answer.

## Behavior
1. Appears hanging on the rail, on the side the lift is passing.
2. **Leaps** at a player within 9 u: circle, jump, landing. Out of range, it comes in on foot and leaps when it can.
3. Lands and stays down for **60 f**: the time to hit it.
4. Then keeps 4–6 u away, and leaps again after about **5 s**.

| Attack | Wind-up | Danger shape | Damage | Recovery | Counterplay |
|---|---|---|---|---|---|
| Leap | **40 f** + 30 f in the air | circle r **1.8** (1.6–2.2), fixed at the start | **14** (12–17), `hit`, 1 u push | **60 f** | walk out: 1.8 u is 18 f. Then hit it where it lies |

No contact damage.

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **40** (32–50) | dies in one recovery window |
| Speed | 3.0 u/s | |
| Radius | 0.5 u | |
| Threat cost | **3** | |
| `maxAlive` 1–4P | **5 / 7 / 9 / 11** | lower in boss fights |
| `tokensPerTarget` | **2** | at most two circles on one player |

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it lands next to you. Step off, step back |
| **Aimed** | pre-aim the circle |
| **Auto** | it's the closest thing when it lands, so autos take it |

## Statuses and knockback
A push of 0.5 u or more in the air knocks it down (as the Slammer). **Pushed at the rail, it goes straight back over:** the best target for the edge.

## Wave role
Every wave of Biome 3; the common one. Pairs with Cutters and Rail Gunners. Not with more than one Slammer per player: the circles look alike.

## 1–4 players
Count by budget. Targets spread by the normal token rule. It never aims at an engine and never hurts one.

## Elites
Armored yes · hasted yes · explosive yes · regenerating yes.

## Worst case
4P: 8 circles of 1.8 u on 864 u² of deck, about 9% of the floor. **Limits:** tokens, `maxAlive`.

## Readability
- Light class. Long arms, hunched, a grapple hook on its back; hangs by both hands before the jump.
- Smaller circle and body than the Slammer: r 1.8 against 3.
- Sound: a clang when it grabs the rail, one per group.

## Build: reuse and new
| Piece | |
|---|---|
| `behaviour/keep-range` + `behaviour/leap-slam` | **data only**. It leaps early because it spawns at the edge points in range of the deck |
| Hanging on the rail | client pose, during the spawn marker |

Needs registration: nothing new (pushed over the edge is the biome's).

## Open / TBD
- Smallest test: W1's mix without Cutters, 1P. Circles hit under 1 in 5.
- TBD: shares the `pin` group with the Slammer and Burrower? Start without; add it if two circles and a leash meet.

## Review notes
- **2026-12-29, built** (`enemies/boarder.json`): data only, as specified, plus a small switch so its leap clears the lift's engine (`overLow`; low things stop feet, not leaps). Placeholder model from primitives, not rigged, not reviewed. Hanging on the rail before the jump is not drawn yet: it climbs out of the normal spawn marker. The push over the edge comes with step 3.
