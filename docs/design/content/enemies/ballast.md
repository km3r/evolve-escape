# Enemy: Ballast

Status: Draft · Owner: combat-designer · Last updated: 2026-12-25

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (HP ×3). All numbers (assumption). Drafted by level-boss-designer for `../biomes/long-lift.md`.

## Job
**A weight you have to get rid of.** It walks to the middle, sits down and stays. Kill it or shove it off its spot.

## Behavior
1. Walks to its spot, slowly, and ignores players on the way:
   - **Ascend:** the middle of the deck (beside the engine at 1P).
   - **Hold:** the zone nearest to it.
2. Sits. In Ascend the lift is **25%** slower (20–30) while it sits. In Hold it's simply in your way.
3. Sitting, it sweeps anyone within 2.8 u.
4. **Shoved 2.5 u or more from its spot** (in one push or several within 3 s), it gets up and has to walk back.

| Attack | Wind-up | Danger shape | Damage | Recovery | Counterplay |
|---|---|---|---|---|---|
| Sweep | **42 f** | arc r **3**, 120° | **22** (18–26), `hit`, 1 u push | **50 f** | step back, or behind it; then hit it |

No contact damage.

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **220** (180–280) | 5–6 s for one player on target |
| Armor | 4 | |
| Speed | **1.8 u/s** | ~7 s from rail to middle: that's the time to stop it |
| Radius | 0.9 u | |
| Threat cost | **8** | |
| `maxAlive` 1–4P | **1 / 1 / 2 / 2** | |

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | catch it at the rail, where one or two pushes send it over. Else shove it off its spot |
| **Aimed** | a big still target; the head behind the arc |
| **Auto** | it walks past you; it's the closest thing when it sits. No push needed, only time |

## Statuses and knockback
Pushed like any normal enemy, heavy as it looks: that's the point. Only a push of 1.1 u or more stops its sweep (Q-233). Slow and freeze work while it walks. Frozen while sitting, it still weighs.

## Wave role
W4 Hold and the hard Ascend in W5. Pairs with Rail Gunners. Never with Brutes at 1P: two slow sweepers are one too many (in W4, Brute cap 1 at 1P).

## 1–4 players
Two at 3P+ take two different spots. HP by the usual player table.

## Elites
Armored yes · hasted no · explosive yes · regenerating no (it sits still long enough).

## Worst case
Two sit in the two Hold zones at 4P and nobody has a push. ~5 s of team fire each; the zones still fill while you stand at the edge of the ring. **Limit:** `maxAlive`.

## Readability
- Heavy class. A walking concrete block with short legs. **Sits = legs folded, block flat on the deck, a ring of dust.**
- Different from the Brute: wider than tall, no arms until it sweeps.
- Sound: one heavy thud when it sits. In Ascend the lift's hum drops with it.

## Build: reuse and new
| Piece | |
|---|---|
| `behaviour/sweep` | exists (as the Brute's) |
| **`behaviour/seek-objective`** with `target: centre` | new with the Cutter; adds "sit", "shoved off" and the slowing |

Needs registration: enemies that sit on a spot, lift slow (cap 50%).

## Open / TBD
- Smallest test: W4 solo with one Ballast. Players say "get it off there" within one sitting; no build needs more than 8 s.

## Review notes
- **2026-12-29, built** (`enemies/ballast.json`, `behaviour/sit-on-spot`; the spec's `seek-objective` with `target: centre` became a plug-in of its own, because sitting has its own rules). For the owner to accept or change: at 1P it sits north or south of the engine, whichever is closer; a full Hold zone lets it go, and it looks for the next one; when no spot is free it chases you like anything else; small pushes add up until it has been left alone for 3 s. Getting up takes 45 f. On the way it doesn't sweep. Placeholder model from primitives, not reviewed; the lift slows visibly while it sits.
