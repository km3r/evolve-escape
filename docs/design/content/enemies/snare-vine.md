# Enemy: Snare Vine

Status: Approved (user, 2026-12-23) · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (difficulty-designer). All numbers `(tune in prototype)`.

## Job
**Trap: a part of the floor you have to respect.** Come near it and it catches you on a leash. It takes away space, never your controls.

## Behavior
- **Static.** Arrives like a Sentry (inside the frame, ≥ 8 u from players, growing over 60 f), and ≥ 4 u from any other Vine and from collapsing floors.
- **Lash:** a player within **5 u** with a clear line: 36 f wind-up, then a straight lash along a fixed line.
- **Leash:** a player it hits is pulled 1.5 u toward it, then can't go farther than **3 u** from the Vine for **90 f** (60–120). Inside that circle you walk, aim and shoot as normal.
- **A leash breaks at once if you dash** (at any time, full dash distance), the Vine dies, is frozen or stunned, or 90 f pass. A floor warning under you breaks it too.
- After a leash that player can't be leashed again for **180 f**. Never two leashes on one player.

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Lash | **36 f** | line **5** u × **0.9** u, direction locked on frame 0 | **6** (4–8), `hit`, then the leash | **40 f** | sidestep 0.9 u (9 f), or dash across it |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **60** (50–80) | under 1 s for a full tier 1 loadout; 2 Sledge swings |
| Armor | 0 | |
| Move speed | 0 | not solid; `resist.displace: immune` |
| Radius | 0.6 u | |
| Contact damage | 0 | |
| Lash cooldown | **210 f** (180–260) | |
| Threat cost | **3** | |
| `maxAlive` 1–4P | **2 / 3 / 4 / 5** | |
| `tokensPerTarget` | **1**, shared group **`pin`** (`burrower.md`), kept until the leash ends | |

Attack data: `form: strike`, `damageKind: hit`, `targeted: true`, `heavy: true`. Tags: none.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | being leashed puts you in reach of it: hit back. The leash (3 u) is about your swing length |
| **Aimed** | clear it from outside 5 u, or fight inside the leash: aiming is untouched |
| **Auto** | most autos out-range it (6–11 u) and kill it on the way past |

## Statuses and knockback
- Freeze or stun cancels the wind-up and breaks the leash. Displace immune, so pushes do nothing.
- Your own dash cooldown is the real currency here. If the dash isn't ready, 90 f is the longest it can last.

## Wave role
- Biome 2 from **W2**. Pairs with Spitter, Splitter and Brute.
- Never within 5 u of a Hive Node (a ring of Vines round a nest is a wall for melee), and never within 4 u of a Hold zone's edge, an Escape lane under 6 u wide, or the lift.

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; count by spawn budget. At 2–4P a teammate can free you by killing it. A leash holds only the player hit. Leashed at the camera wall: the wall still wins, and the leash breaks if the two pull apart. A player who goes out drops the leash.

## Elites
Armored yes · hasted **no** (doesn't move) · explosive yes (2.5 u ring; death breaks the leash, so you can always leave) · regenerating **no**.

## Worst case
**Leashed with the dash on cooldown while a Slammer circle (r 3) or a Burrower crack covers the leash area:** a hit you can't avoid. **Limit:** the shared `pin` token: while you're leashed, no Slammer or Burrower attack starts on you. What can still reach you (Spitter glob r 1.5, Lunger line 0.9 u, Brute arc) can be sidestepped inside a 3 u circle. **Left over:** a Slammer aimed at a teammate beside you. 45 f of warning, and it's rare; log it.

## Readability
- Swarm–mid. A **low knot with one long coiled arm**; a faint mat of roots on the floor (r 5, dull, not hostile red) shows its reach at all times. It never hides: no ambush from invisible plants.
- At 48 px: the arm rears up for the wind-up; the leash is a thick cord from the Vine to the player, plus a thin ring at 3 u in the player's colour, blinking when the dash can break it.
- Body in bone and violet tones, never saturated green (that colour means Toxic; style guide).
- Audio: a creak at frame 0, a whip crack, then a taut-rope hum until it breaks.

## Build: reuse and new
| Piece | |
|---|---|
| Attack | **new `behaviour/snare`** (line telegraph as Lunger, then the leash) |
| Core | **new: a leash on a player** (`LeashPlayer(slot, x, y, radius, ticks)`), applied where players move, next to the camera wall clamp; the dash clears it. First enemy effect on player movement, so it needs an `interactions.md` row |
| Core | `tokenGroup`, held through the leash (shared with Burrower and Slammer) |
| Client / UI | cord and ring |

## Open / TBD
- Why a leash and not a root: a root takes the left stick away, and a 35-minute couch game shouldn't have "I can't play" seconds.
- Smallest test: 1 player, 2 Vines + 15 Crawlers + 1 Spitter. Ask "did it feel like you lost control?" (pass: no) and log how leashes end (dash, kill, time).

## Review notes
- **2026-12-23 (built):** as specced. The pull is a quick reel-in (about 8 frames). The user OKed the look of the new enemies for now and wants to refine them later.
