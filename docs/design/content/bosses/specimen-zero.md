# Boss: Specimen Zero (Biome 2 boss)

Status: Proposed · Owner: level-boss-designer · Last updated: 2026-12-23

1 u = 1 m, frames at 60 fps. Ranges here, values in data; **bold** = start value. All numbers (assumption) until tested. Biome: `../biomes/overgrown-labs.md`. Until Biome 3 exists this is the **last fight of the run**; if it withdraws, the run ends as "Survived" (already built).

## Purpose
The first experiment, grown out of its tank. **It walks. The floor doesn't stay.** Acid floods the room and leaves islands; Specimen Zero wades between them, so no island is yours for long.

- **Checks:** moving on time, and damage while moving. **Way through:** it always comes to you, and it stands still for 90 f after every stomp.
- **Not a second Lockdown AI:** that core never moves and you go to it. This one chases, and the room shrinks.
- Limits: soft 180 s, hard 240 s. Target **110–140 s**.

## Arena: specimen-vat (40 × 26)
```
 +-----------------------------------------+   # = island 10.5 x 9 (dry in every phase until it sinks)
 | ########### ~ ########### ~ ########### |   ~ = channel 2.5 u: one dash
 | ##  NW  ### ~ ##   N   ## ~ ###  NE  ## |   rim along the walls: also acid from phase 2
 | ########### ~ ########### ~ ########### |
 | ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~ |   Specimen starts on N, players on S
 | ########### ~ ########### ~ ########### |
 | ##  SW  ### ~ ##   S   ## ~ ###  SE  ## |
 | ########### ~ ########### ~ ########### |
 +-----------------------------------------+
```
| Piece | Where |
|---|---|
| Islands | centres x −13, 0, 13 and y ±5.75; 10.5 × 9. Each holds the whole team |
| Channels | x −7.75 to −5.25 and 5.25 to 7.75; y −1.25 to 1.25 |
| Rim | 1.75 u at the east and west walls, 2.75 u at the north and south |
| Gates (adds) | (±19, 0), (0, ±12) |

No cover and no walls: the whole room stays walkable, so nothing gets stuck. Camping a wall or corner stops working in phase 2, because the rim is acid. Fixed camera.

**Acid here:** **4** (3–5) on entry, then every 30 f, `zone`. A hop between islands costs one tick; wading costs more. It doesn't hurt Specimen Zero or its adds.

## Specimen Zero
HP **9000** at 1P (8000–10000), × 1 / 1.8 / 2.6 / 3.3. Armor 4. Radius 2.2 u. Speed **2.2** u/s, straight through acid. Check HP against the DPS bots really have going into this fight: HP = DPS on target × ~90 s.

## Phases
| Phase | HP | Floor | Story |
|---|---|---|---|
| **1 Teach** | 100–70% | dry. Bands of acid cross one quarter of the room for 3 s | it's slow, it stomps, acid hurts |
| **2 Test** | 70–35% | **the flood:** channels and rim turn to acid, six islands stay | hop on time; clear the nest on the next island |
| **3 Twist** | 35–0% | **islands sink:** 1–2 go under for 8 s, every 14–16 s | choose the next island before you need it |

- Each threshold: attacks stop, a roar, a 120 f breather with no damage. The flood is warned for the whole breather, so nobody gets caught.
- **Sinking sets:** N · S · NW + SE · NE + SW · NW + NE · SW + SE. After each one, at least 4 islands are dry, and all of them connect by one-dash hops. Never the same set twice in a row.

## Attacks
| Attack | Phase | Wind-up | Shape | Damage | After it | Counterplay | Piece |
|---|---|---|---|---|---|---|---|
| Swipe | all | **30 f** | arc r 4.5, 120° | 16 (12–18) | 40 f still | get behind it | exists: telegraph |
| **Stomp** | all | **45 f** | circle r 3.5, then a ring out to 10 u at 8 u/s | 20 (18–24) | **winded: 90 f still, +25% damage taken** | dash through the ring, then punish | exists: ring strike, `channel/vuln` |
| Spit fan | all | **36 f** | 7 bullets over 70°, 7 u/s | 8 (6–10) each | 40 f | stand in a gap | **new:** `piece/bullet-volley` |
| Acid bands | 1 | **60 f** | bands with 2 u dry lanes, 3 s | 5 per tick | — | stand in a lane | exists: `piece/stripe-field` |
| Lob rain | 2, 3 | **30 f**, then 60 f in the air | circle r 1.75 per target, pool for 3 s | 14 (12–18) | 40 f | keep moving on your island | **new:** `piece/lob-volley` |
| Spore burst | 2, 3 | **45 f** | 16 bullets all round, twice; the second fills the gaps of the first. 6 u/s | 8 (6–10) each | 60 f | back off: gaps are 2 u at 6 u away, 3.5 u at 10 | **new:** `piece/bullet-volley` |
| Grow nest | 2, 3 | **45 f** marker | a Hive Node on an island nobody is on | — | — | shoot it from here, or hop over | exists: `verb/spawn-enemy` + **new:** island targets |
| Sink | 3 | **90 f** cracks and bubbles | whole islands | as acid | 8 s under | hop early | **new:** island targets |
| Drool beam | 3 | **45 f** | 14 u, sweeps 150° in 90 f | 20 (18–22) | 60 f | dash through, or stay close behind it | exists: `piece/sweep-beam` |

**Never at the same time:** Sink's warning with Drool beam or Spore burst. No attack starts in the 60 f after an island goes under.

## How each build plays it
| Build | Answer |
|---|---|
| **Melee** | it walks to you. Fight behind it, dash the ring, and use the **90 f winded** after every Stomp. The channels are narrower than your dash, so you're never cut off |
| **Aimed** | it's huge and slow. Your job is the nests: shoot them from another island before they fill it |
| **Auto** | stay one island ahead. The adds come across the acid at you, and the boss is in range most of the time |
| **Lobs and area** | they reach any island from any island |

## 1–4 players
| | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| HP × | 1 | 1.8 | 2.6 | 3.3 |
| Lobs at once (players up) | 1 | 2 | 3 | 3 |
| Nests alive at most | 1 | 1 | 2 | 2 |
| Islands sunk at once | 1–2, by set, at every count | | | |
| Time between sinks | 16 s | 15 s | 14 s | 14 s |
| Adds (light) | 2.0 threat/s | ×1.4 | ×1.75 | ×2.1 |

- **Working together (2+):** nests grow on the island farthest from the team, so someone goes or someone shoots. Solo gets one nest, always one hop away.
- **Splitting up:** the boss follows one player at a time, which gives the others free time. It uses the shared target rule (nearest, weighted by Threat), so a tough player can draw it away on purpose.
- **Revives:** a marker on a sinking island moves to the nearest dry one, and an island with someone reviving on it never sinks.

## Worst case and limits
- **4P in phase 3:** two islands under, three lobs, a fan and two nests. **Limits:** 4 dry islands of 94 u² each; lob pools last 3 s and cover at most a third of an island; one boss attack at a time; adds capped at 25 / 32 / 38 / 45.
- **Bullets at once:** 32 from the boss (two rings), inside the medium density rule.
- **Caught in the far corner of a sinking island:** 7.5 u of walking plus a dash reaches the next one in ~83 f, inside the 90 f warning. Without the dash it costs one or two ticks.
- **Nobody can reach the last bit of HP:** it withdraws at 240 s; the run still ends as "Survived".

## Failure modes to watch
- **Hopping feels like a tax.** At 4 damage every ~8 s it costs ~30 HP a minute. If players hate it, make channels harmless during a dash before lowering the number.
- **Circling the boss for the whole fight.** Swipe and Stomp should make that cost something. Pass: melee players take damage from 10–25% of Stomps.
- **Acid isn't readable** under four players' effects. Dry islands need a bright, clean edge; check at 48 px and in greyscale.
- **Nests get ignored.** Then they're too weak or too far. Pass: nests live 6–12 s.

## Reuse and new work
| | |
|---|---|
| **Data only** | HP phases and breathers, Swipe, Stomp, winded window, bands, beam, adds, walking, `feature/acid-flood` (doesn't hurt enemies), the "Survived" ending |
| **New, small** | `piece/bullet-volley` and `piece/lob-volley` (shared with the Brood) |
| **New, small** | **island targets:** `verb/feature-add` and `verb/spawn-enemy` can only place things at the boss, or at a random point. Let them use an arena layout and pick one set from a list |
| **New, small** | acid looks and the sinking animation (client); an island with a revive on it doesn't sink |

The flood is 9 rectangles, and 11 with two islands under: well inside the cap of 32.

## Smallest prototype
Phase 2 alone in the greybox: Swipe, Stomp and Lob rain with the flood. Solo melee and solo aimed. One question: do you choose your next island, or just react?

## Needs registration
Acid flood, sinking islands, Hive Nodes as boss adds.

## On the ladder (Q-239, built 2026-12-30)
- Every step: **Shows its move first:** health waits at a phase's end until its main move (the stomp, then the spore burst) has been played once; the move comes at once then, at most 8 s. Acid bands open the fight about 1.5 s in.
- **From Hard, aftershock:** a second, weaker stomp ring 40 f after the first. Stand close once the foot has landed, or leave 10 u.
- **From Ascension 3, undertow:** from phase 2 it dives every 18 s (90 f gone) and comes up in the middle of the island nearest a player (75 f, 4 u), never the same player twice in a row. Winded for 60 f after.

## Review notes
- 2026-12-23, build (n3-specimen). Departures, for the owner to accept or change:
  - HP 30000 with ×1 / 1.6 / 2.3 / 3.0 per player count (spec 9000 with ×1 / 1.8 / 2.6 / 3.3): bots that get through W1–W5 arrive with ~580 DPS solo, ~1300 at 4P.
  - Sim radius 1.8 (spec 2.2): a bigger body changes the enemy grid for every wave and moves the frozen boss baselines. The model is drawn at its spec size.
  - The first pair of islands sinks on entering phase 3, not one clock later; the stomp's ring starts at 4.7 u so the foot and the ring never hit the same player together.
  - Damages sit at the top of the spec's ranges, the stomp at 24; rests between attacks are 30 / 24 / 18 frames.
