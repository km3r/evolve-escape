# Enemy: Rail Gunner

Status: Draft · Owner: combat-designer · Last updated: 2026-12-25

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (HP ×3). All numbers (assumption). Drafted by level-boss-designer for `../biomes/long-lift.md`.

## Job
**Pressure from the rim.** It fires in short bursts from the rail, so the engine is not a place to stand still.

## Behavior
1. Rides the rail **1.2 u inside** the edge, picks a spot, stops.
2. Fires a burst at a player it can see, then sits out a pause.
3. After **5 s** (4–7) it slides to another spot. It doesn't back away from you.

| Attack | Wind-up | Danger shape | Damage | Recovery | Counterplay |
|---|---|---|---|---|---|
| Burst | **36 f** (barrel glows, thin aim line) | 3 bullets, 8 f apart, 8 u/s, aim fixed at the start | **8** (6–10) each, `hit` | **70 f** | walk sideways; all three miss |

No contact damage.

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **45** (36–60) | |
| Speed | 3.5 u/s along the rail | |
| Radius | 0.55 u | |
| Threat cost | **4** | |
| `maxAlive` 1–4P | **3 / 4 / 5 / 6** | |
| `tokensPerTarget` | **2** | |

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it stops for long pauses at a place where any push kills it |
| **Aimed** | still while it fires, no cover at the rail |
| **Auto** | in range only when you go to it; the aim line says which one to visit |

## Statuses and knockback
All in full. A push off the rail sends it over. Stun and freeze cut the burst.

## Wave role
W2 to W5, 10–20% of threat. Pairs with Ballast and Brutes (something slow in the middle). Not in W1 or the boss fights. Together with a Sniper Drone it's too much from the rim: never both.

## 1–4 players
Targets spread by tokens. Bullets pass engines, so an engine is no cover.

## Elites
Armored yes · hasted yes (moves more often, same wind-up) · explosive yes · regenerating yes.

## Worst case
4P: 6 gunners, 18 bullets in the air. That's the medium density we agreed on. **Limits:** tokens, `maxAlive`.

## Readability
- Mid class. A torso on a rail clamp, long gun out in front, no legs. Always **facing in** with its back to the shaft.
- Standard enemy orbs, nothing new.
- Sound: the normal enemy burst, quiet; no sound for moving.

## Build: reuse and new
| Piece | |
|---|---|
| `behaviour/hover-edge` + `behaviour/burst-fire` | **data only** for the first version |
| **New, small, optional:** "stay on this side" for `hover-edge` | today it may pick a spot across the deck and fly straight over it. Without this it doesn't look like it's on a rail |

Needs registration: nothing new.

## Open / TBD
- Smallest test: W2's mix, 1P, once with an auto build. Under 25% of health lost comes from bursts.

## Review notes
- **2026-12-29, built** (`enemies/rail-gunner.json`), with the optional "stay on this side" (`hover-edge` `slideTicks`): it never crosses the deck. 180 f pause between bursts (110 f + 70 f recovery). Placeholder model from primitives, not reviewed.
