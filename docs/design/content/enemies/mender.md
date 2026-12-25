# Enemy: Mender

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

Replaces the roster's Medic bot (a robot doesn't fit Overgrown Labs). 1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (difficulty-designer). All numbers `(tune in prototype)`.

## Job
**Support: undo your progress.** It stays behind the others and keeps one enemy alive, until you deal with it.

## Behavior
- **Stays back:** holds 8–11 u from its target player, so it ends up behind the pack. Backs off at 2.6 u/s. It never attacks, and has no contact damage.
- **Heal tether:** picks the enemy within **7 u** that has lost the most HP (at least 15%), glows for 45 f, then ties a visible cord to it and heals it.
- The cord ends when the target is full or dead, gets more than 9 u away, or the Mender is stopped. Then **120 f** before the next one.
- **Never heals** bosses, other Menders, Hive Nodes, Snare Vines or a target that already has a cord.

| Action | Wind-up | Shape | Effect | Counterplay |
|---|---|---|---|---|
| Heal tether | **45 f** (glow, dotted line to the target) | a cord, not a danger shape | heals **6%** of max HP a second (4–8), at most **20 HP/s** (15–25); elites half | kill it, push it, freeze it, or out-damage 20 HP/s |

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **45** (35–60) | one Railgun shot at tier 1 |
| Armor | 0 | |
| Move speed | **2.6** u/s (2.4–3) | |
| Radius | 0.5 u | |
| Threat cost | **4** (3–5) | |
| `maxAlive` 1–4P | **2 / 2 / 3 / 3** | |

Tags: none (no `effect:support`; that is player-side only). No attack data.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it's soft and slow, but behind the pack: use the dash or a Sledge lane. Or simply outdo it: 20 HP/s on one enemy is less than one tier 1 weapon |
| **Aimed** | **made for you:** the cord points straight at it. One good shot |
| **Auto** | autos won't pick it out. Keep killing what's in front; it can only save one at a time |

## Statuses and knockback
- Freeze, stun or a push ≥ 0.5 u on the Mender breaks the cord (120 f wait). Pushing the target out of 9 u breaks it too.
- Healing doesn't remove statuses, armour shred or shields. It heals HP only, never above max.
- Corrode or burn on the target simply races the heal.

## Wave role
- Biome 2 from **W3** (Survive branch) or **W4**. Pairs with Brute, elite anything, Splitter.
- Not in the same wave as Shield projectors: two supports on one Brute reads as "it won't die".

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; heal **not** scaled (it's a share of max HP, capped). With more players the cap matters less, so it stays a nuisance and never a wall.

## Elites
Armored yes · hasted yes (3.6 u/s) · explosive yes · regenerating **no** (healing twice).

## Worst case
**Armoured elite Brute (15 armour, ×2.25 HP) with a cord, at 1P with an auto-only loadout.** The heal is halved on elites: 10 HP/s, which counts double against armour, so about 20 of your damage a second. **Limits:** one cord per target, the 20 HP/s cap, half on elites, never bosses, 120 f gaps.

## Readability
- Mid class. Thin and stooped with a **glowing lantern-like growth held out in front**; nobody else carries anything.
- At 48 px the **cord** is the cue: a thick pulsing line whose beads run toward the healed enemy, so you can follow it back. White "+" motes on the target. Not hostile red (it isn't danger) and never the player's heal colour (art-director picks it).
- Audio: a soft choir-like hum while the cord is on; it stops with a snap.

## Build: reuse and new
| Piece | |
|---|---|
| Movement | reuse `behaviour/keep-range` (`min` 8, `max` 11, `speedScale` 0.85) |
| Heal | **new `behaviour/heal-tether`** |
| Core | **new context calls:** find the most hurt ally in range; heal an enemy. The regenerating trait uses the same heal |
| Client | cord drawing (could reuse the Shield projector's link if it has one) |

## Open / TBD
- Smallest test: 1 player, 1 Mender + 1 Brute + 15 Crawlers. Do players notice the cord and turn to the Mender within 10 s?

## Review notes
