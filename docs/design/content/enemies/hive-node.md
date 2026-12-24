# Enemy: Hive Node

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (difficulty-designer). All numbers `(tune in prototype)`.

## Job
**Spawner: a reason to push out.** It never moves or attacks. Leave it alone and the swarm doesn't stop.

## Behavior
- **Arrives like a Sentry** (`sentry.md`): inside the frame, ≥ 8 u from every player, ≥ 3 u from the frame edge, on open floor, growing over 60 f. Never on a hazard or a collapsing cell.
- **Brood:** every **240 f** (200–300) it glows for 30 f, then births **2** Crawlers beside it, on the side away from the nearest player, with a 30 f spawn marker.
- **At most 4 of its own Crawlers alive** at once. At 4 it waits.
- When it dies, its Crawlers stay.

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Brood | **30 f** (vent glow, then a marker) | — (spawn markers) | — | — | freeze, stun or kill it during the glow: no brood |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **160** (130–200) | about 2 s for a full tier 1 loadout (Brute: ~3 s) |
| Armor | 0 | |
| Move speed | 0 | solid, `resist.displace: immune` |
| Radius | 0.9 u | |
| Contact damage | 0 | |
| Threat cost | **8** (7–9), **includes a typical brood** | |
| `maxAlive` 1–4P | **1 / 2 / 2 / 3** | |

**Its Crawlers are "children"** (same rule as `splitter.md`): no XP, no currency, no elite roll, not counted for Purge. So nobody farms a Node. The Node itself pays for its full cost.
Tags: none. No attack data.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | the best enemy in the biome for you: it can't fight back. Getting there is the test |
| **Aimed** | a big, still target you can shoot from anywhere with a clear line |
| **Auto** | nearest-first autos shoot its Crawlers instead, so walk up to it. The free kills feed on-kill effects meanwhile |

## Statuses and knockback
- Displace immune. Freeze and stun pause the brood timer. All damage over time and armour shred work.

## Wave role
- Biome 2 from **W3** (`../biomes/overgrown-labs.md`). Pairs with Mender (heals the swarm, never the Node) and Spitter guarding the approach. No Snare Vine within 5 u.
- **Nest waves (Lockdown):** Nodes stand in for the vents. There the wave feeds them, so their own brood is **off**, their HP comes from the wave, and none are bought from the budget on top.
- Not a Purge stall: it doesn't block the quota.

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; brood size and timing unchanged (more players means more Nodes). At 2–4P one player can go and kill it while the others hold.

## Elites
Armored yes (about 6 s for a tier 1 loadout) · hasted **no** (doesn't move) · explosive yes (3 u ring) · regenerating **no** (it would force you to finish it in one visit).

## Worst case
**3 Nodes at 4P behind Spitters and Brutes, ignored for a whole wave:** 12 extra Crawlers alive, up to about 40 born a minute between them. **Limits:** 4 alive per Node, `maxAlive`, the wave's alive cap (at the cap, no brood), no rewards.

## Readability
- Heavy, static. A **tall ribbed bulb with one open mouth on top**; nothing else in the biome is taller. It must not look like a spore vent (hazard): vents are flat and flush with the floor.
- At 48 px the pulse is the cue: slow swell, bright mouth for 30 f, birth.
- Audio: a wet heartbeat that speeds up before each brood.

## Build: reuse and new
| Piece | |
|---|---|
| Spawning | **new `behaviour/brood`** (`enemyId`, `count`, `maxOwned`, `intervalTicks`, `glowTicks`), using `SpawnAdd` |
| Core | **new: an owner id on spawned adds** (to count its own), and the same child flags as Splitter |
| Arrival | the Sentry's in-frame spawn |

`behaviour/brood` and `behaviour/split-on-death` share one "spawn children" helper; bosses can use it.

## Open / TBD
- Child enemy could be a Stalker instead of a Crawler (data only) if waves still feel like straight chasing.
- Smallest test: 1 player, 1 Node + 15 Crawlers, 60 s. How long until the player decides to go for it?

## Review notes
- 2026-12-23, build (n3-specimen): the child is its own def, `enemy/hatchling` (a Crawler with no XP, no currency and no quota count), so the no-farming rule is data.
