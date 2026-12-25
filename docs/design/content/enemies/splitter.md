# Enemy: Splitter

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (difficulty-designer). All numbers `(tune in prototype)`.

## Job
**Make where and when you kill matter.** One slow body that turns into three quick ones.

## Behavior
- Slow flow-field chase. It is one of Biome 2's few straight chasers, on purpose: the slow wall in front of everything that doesn't come straight at you.
- **On death (any cause):** three **Splitlings** appear in a ring 1.2 u around it, after a 12 f marker. While the marker shows they can't hurt or be hurt.
- Splitlings chase fast and die fast. They never split.

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Contact (Splitter) | — | — | **8** (6–10), `hit` | — | walk away: a third of your speed |
| Contact (Splitling) | 12 f harmless at birth | — | **3** (2–4), `hit` | — | they arrive together: one sweep kills all three |

## Numbers
| Stat | Splitter | Splitling | Notes |
|---|---|---|---|
| HP | **80** (70–100) | **9** (8–12) | a Splitling dies to one hit of most weapons |
| Move speed | **2** u/s (1.8–2.3) | **3.8** u/s (3.4–4) | |
| Radius | 0.75 u | 0.3 u | |
| Threat cost | **5** (4–6), **includes its Splitlings** | 0 | |
| `maxAlive` 1–4P | **5 / 7 / 9 / 11** | none | |

**Splitlings are "children":** no XP, no currency, no elite roll, and they don't count for Purge quotas. They do count for the alive cap, and they trigger your on-kill effects.
Attack data: contact as Crawler. Tags: none.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | kill it inside your reach and the ring appears around the body, already in your swing. Push it into the pack first if you're low |
| **Aimed** | kill it far away: the Splitlings have to cross the gap, bunched up, in your line |
| **Auto** | autos pick the Splitlings off as they arrive. Splash and piercing builds lose their one-shot clear, which is the point |

## Statuses and knockback
- Knockback, pull, throw: full. A thrown Splitter that dies splits where it lands.
- Splitlings start clean: no statuses carry over. A Combust on the parent doesn't hit them (12 f marker).

## Wave role
- Biome 2 from **W2**. Pairs with Mender (heal the big one while the small ones keep you busy) and Spitter.
- Collapsing floors: children never appear on a missing cell.

## 1–4 players
Parent and child HP × 1.0 / 1.1 / 1.2 / 1.3; three children at every count; count of parents by spawn budget.

## Elites
Armored yes · hasted yes · explosive yes (**the ring first, then the children at the end of the fuse**, so the two never overlap) · regenerating yes. Splitlings are never elites. A "splitting" elite trait stays on the later list; if it ever comes, not on this enemy.

## Worst case
**A 4P team kills 11 Splitters in one blast at the alive cap:** 33 Splitlings at once, 22 over the cap. **Limits:** `maxAlive`, 12 f harmless, 9 HP, the 10 f contact grace (≤ 18 damage a second), spending pauses until the count is back under the cap. On-kill builds gain 3 extra kills per Splitter: balance-analyst to check heal-on-kill items.

## Readability
- Mid-heavy, wide. **Three visible lumps** on one body with seams between them, so you can see what it will become. Splitlings are the same lump with legs.
- At 48 px the three-lobed outline is the cue; the seams open as its HP drops.
- Audio: a wet stretch below half HP, a triple pop on the split.

## Build: reuse and new
| Piece | |
|---|---|
| Movement | reuse `behaviour/chase` |
| Split | **new `behaviour/split-on-death`** (`enemyId`, `count`, `ringRadius`, `markerTicks`), using the existing `OnKilled` hook and `SpawnAdd` |
| Core | **new `countsForQuota: false`** on the child enemy (planned in `interactions.md` "Purge counting"). No rewards needs no code: `xp: 0`, `currency: 0` in its data |

## Open / TBD
- Smallest test: 1 player, 4 Splitters + 10 Crawlers, once with Bone Saw, once with Railgun. Does either feel punished for killing?

## Review notes
