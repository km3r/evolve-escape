# Enemy: Hook Drone

Status: Draft · Owner: combat-designer · Last updated: 2026-12-25

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (HP ×3). All numbers (assumption). Drafted by level-boss-designer for `../biomes/long-lift.md`.

## Job
**Pulls the lift back.** It never hurts anyone. It gives someone a reason to leave the crowd and shoot at the rim.

## Behavior
1. Flies in on the side the lift is passing and hovers **1.5 u inside the rail**.
2. Fires a cable to the deck in front of it: 60 f, then it's hooked and the lift is **15%** slower (10–20).
3. Stays there, straining, until it dies or is pushed. A push of 0.5 u or more tears the cable off; it needs **3 s** to hook on again.

| Attack | Wind-up | Danger shape | Damage | Counterplay |
|---|---|---|---|---|
| Cable | **60 f** (visible line) | none | none; lift −15% each, all slowing together never past 50% | kill it, or push it |

No contact damage.

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **40** (30–55) | |
| Speed | 4 u/s to its spot, then still | |
| Radius | 0.5 u | |
| Threat cost | **4** | |
| `maxAlive` 1–4P | **2 / 3 / 3 / 4** | at most −30 / −45 / −45 / −50% |

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it's inside the rail and doesn't back off. One good push throws it into the shaft |
| **Aimed** | its favourite: a still target at long range, and the lift visibly picks up when it drops |
| **Auto** | autos prefer closer enemies, so walk over. It's slow and steady trouble, never urgent |

## Statuses and knockback
All in full. Frozen or stunned: the cable goes slack, no slowing, until it ends.

## Wave role
Ascend from W3 on (C, and the hard one in W5). Not in W1: that wave teaches the engine only. Pointless without a climb, so nowhere else.

## 1–4 players
Same slowing at every count. Cap by table. One team job for whoever has the longest reach.

## Elites
Armored yes · hasted no · explosive yes · regenerating no.

## Worst case
Ignored all wave at 4P: the lift runs at half speed and the climb takes 90 s. **Limit:** the 50% floor, and the wave still ends.

## Readability
- Light class. A round body with two rotors, tipped backwards, pulling on a thick chain-like cable. It looks as if it's **straining**; posture tells you it's hooked.
- The cable is neutral pale with a hostile glint at the hook. Not a danger line: thick, straight down to a hook on the deck, no stripes.
- Sound: one clank on hooking. No loop.

## Build: reuse and new
| Piece | |
|---|---|
| `behaviour/hover-edge` | exists (`inset` 1.5, no `relocateTicks` once hooked: a small switch) |
| **New, small:** `behaviour/lift-drag` | wind-up, cable, adds its share to Ascend's slowing while hooked |
| **New, small:** a cord to a point | the Mender's cord links two enemies only |

Needs registration: lift slow (cap 50%).

## Open / TBD
- Smallest test: W3 C solo with 2 of them. Someone goes for a drone within 6 s of it hooking on, without being told.

## Review notes
- **2026-12-29, built** (`enemies/hook-drone.json`, `behaviour/lift-drag`, `hover-edge` with `stay`). Departure: a freeze or a stun tears the cable off like a push does (3 s, then 60 f to hook again) instead of only going slack while it lasts: simpler, and it pays the player more. Placeholder model from primitives, not reviewed.
