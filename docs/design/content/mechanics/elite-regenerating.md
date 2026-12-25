# Mechanic: Elite trait: regenerating

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

Registry entry `elite-trait/regenerating`. Elite base package (HP ×2.25, ×3 threat): `elite-armored.md`. Bold = start value; all numbers `(tune in prototype)`.

## Problem it solves
Finish what you start. It rewards focus and damage over time, and punishes tagging an elite and wandering off. Biome 2's own trait.

## Rules
- After **90 f** (60–120) without taking damage, it heals **5%** of max HP a second (3–6), at most **25 HP/s** (15–30).
- **Any damage stops it at once**, and the 90 f start again. Burn and corrode ticks count as damage.
- Heals HP only, never above max. No statuses or shred removed.
- A Mender's cord and this trait don't add up: the larger one applies.
- From Biome 2 on. Not in the Biome 1 pool.

**Not on** (the roll picks another trait): Crawler, Stalker (too small to notice), Bloater (its job is dying), Splitling (never elite), Burrower (heals where you can't reach it), Hive Node, Snare Vine, Sentry (static: they'd just be a chore), Mender, bosses.
**So it lands on:** Lunger, Brute, Slammer, Spitter, Splitter, Guard, Sniper drone, Shield projector.

## Player-facing explanation
"Regenerating elites heal when you leave them alone. Keep hitting them, or set them on fire."

## How each build answers it
| Build | Answer |
|---|---|
| Melee | contact keeps it off. It only heals if you walk away |
| Aimed | one shot every 90 f is enough to hold it |
| Auto | autos hold it whenever it's in range; the trait bites when the swarm blocks them |

## Interactions
| With | How | Limit |
|---|---|---|
| Burn, corrode, any damage over time | holds the healing off for its whole duration | — |
| Freeze | frozen enemies still heal | the hit that froze it starts the 90 f; a freeze lasts about 30 f on an elite |
| Shield projector | a hit on the bubble counts as damage | — |
| Armored (Ascension 1 second trait) | slow to kill, but any hit stops the healing | armour cap 15 |

## Co-op
Same numbers at every player count. With more players something is always hitting it, so it gets weaker; that's fine, the elite count goes up.

## Readability
White "+" motes rising and a slow pulse (style guide §8), **only while it is healing**, so the effect tells you it's working. Audio: a soft rising hum while healing.

## Worst case
**A regenerating elite Spitter behind cover at 1P**, chipped by a slow weapon: up to 25 HP/s back. **Limits:** 90 f delay, the HP/s cap, Spitters come round cover for a clear line, elite chance.

## Build
New fields on the trait: `regen: { sharePerSecond, delayTicks, maxPerSecond }`, a "last damaged" tick per enemy, and the enemy heal call shared with `behaviour/heal-tether`. Exclusions use the existing `excludeEnemies` and `requiresMovement`. Size S.

## Open / TBD
- Smallest test: 1 player, 2 regenerating Brutes + 20 Crawlers. Do players notice, and do they change target?

## Review notes
