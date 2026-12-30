# Boss: The Brood (Biome 2 mini-boss)

Status: Proposed · Owner: level-boss-designer · Last updated: 2026-12-25

1 u = 1 m, frames at 60 fps. Ranges here, values in data; **bold** = start value. All numbers (assumption) until tested. Biome: `../biomes/overgrown-labs.md`.

## Purpose
Two halves of one creature. **Claw** charges and rakes; **Maw** stays back, spits and lobs. The question is **which one first**, because the last one alive gets worse if you leave it too long.

- **Checks:** splitting damage, then a burst. **Way through for a slow build:** a missed window makes the survivor faster, never immune.
- Adds: 40% Stalker, 30% Crawler, 30% Burrower at 2.1–2.5 threat/s (1P).
- Limits: soft 100 s, hard 150 s (then it withdraws: the reward is lost, the run goes on). Target **70–90 s**.

## Arena: brood-nest (36 × 24)
```
 +-----------------G-----------------+   E = egg cluster 2 x 2, breakable, blocks shots
 |                                   |   G = gates (add spawns): (0, ±11), (±17, 0)
 |       E       M       E           |   M = Maw starts (5, 4)
 G            C                      G   C = Claw starts (-5, 4)
 |                                   |   E = (±9, ±5.5)
 |       E               E           |   players start round (0, -7)
 +-----------------G-----------------+
```
No floor hazard: two bosses are enough. Fixed camera. Corners are inside Maw's lob range and Claw's charge lanes, so none is safe. Eggs are 8+ u apart, so nothing gets stuck.

## The two halves
| | **Claw** | **Maw** |
|---|---|---|
| HP (1P) | **2200** (1900–2600) | **1900** (1600–2300) |
| Armor, radius, speed | 4, 1.3 u, 2.8 u/s | 1, 1.4 u, 2.0 u/s |
| Moves | walks at the nearest player | keeps 6–10 u away, slowly |
| Look | long, low, one huge arm | upright, a wide glowing throat |

HP × 1 / 1.8 / 2.6 / 3.3 by player count. Check it against the DPS bots really have going into this fight: total HP = DPS on target × ~60 s.

A soft cord links them on screen. It does no damage; it shows that they belong together, and snaps when one dies.

## Phases
Each half has its own HP phases.

| Phase | When | What it adds |
|---|---|---|
| **Teach** | 100–55% | one attack each at a time |
| **Test** | under 55% (120 f breather for that half) | Claw charges twice in a row at 2P+; Maw adds the beam |
| **Twist: alone** | the first half dies | the **window** starts: **12 / 9 / 9 / 9 s** at 1 / 2 / 3 / 4 players up. The survivor takes **+25%** damage (15–35) during it |
| **Enraged** | the window runs out | the +25% ends; pauses between attacks × **0.7**, walking speed × **1.2**. Wind-ups never get shorter |

- The window uses the players up when the first half dies. If someone goes out during it, it gets longer at once, never shorter.
- The survivor finishes the attack it's in, then pauses 60 f, so the switch is never a surprise hit.
- **HUD:** two bars side by side, then one bar with the window draining above it. The survivor's body flashes along with it, so the bar isn't needed.

## Attacks
| Who | Attack | Wind-up | Shape | Damage | After it | Counterplay | Piece |
|---|---|---|---|---|---|---|---|
| Claw | Charge | **45 f** (second link 30) | lane 2.2 u to the wall or egg | 24 (20–28) | hits a wall or egg: **stuck 90 f, +25% damage taken** | step out of the lane; lead it into a wall | exists: `piece/ram-charge` |
| Claw | Rake | **30 f** | circle r 3 around it | 15 (12–18) | 45 f still | step back 3 u, or dash through on the hit | exists: telegraph |
| Maw | Spit fan | **36 f** | 5 bullets over 50°, 7 u/s | 7 (6–9) each | **60 f still** | stand in a gap: ~1.3 u at 8 u, wider further back | **new:** `piece/bullet-volley` |
| Maw | Acid lob | **30 f**, then 48 f in the air | circle r 1.5 per target, then a pool for 4 s | 12 (10–14), pool 4 | 40 f still | keep moving | **new:** `piece/lob-volley` |
| Maw | Beam (Test) | **45 f** | 12 u, sweeps 120° in 80 f | 18 (14–20) | **90 f still** | dash through, or get behind it | exists: `piece/sweep-beam` |

**One big attack at a time:** at 1–2 players up, Claw's Charge and Maw's Beam never overlap; one waits for the other. At 3–4 they can, on different targets.

## How each build plays it
| Build | Answer |
|---|---|
| **Melee** | **Maw first.** It walks at 2 u/s and stands still for 60–90 f after every spit and beam. Then Claw comes to you for the window, and a charge into a wall gives 90 f of free hits |
| **Aimed** | either. Claw's stuck time is a still target; Maw's open throat is a big one |
| **Auto** | kill whatever is closest. The HP adds up, and a missed window costs time, not the run |
| **Area** | pull Claw next to Maw: both in one blast is the fastest win |

## 1–4 players
| | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| HP × | 1 | 1.8 | 2.6 | 3.3 |
| Window (players up) | 12 s | 9 s | 9 s | 9 s |
| Charge links in Test | 1 | 2 | 2 | 2 |
| Lobs at once | 1 | 2 | 2 | 3 |
| Big attacks at once | 1 | 1 | 2 | 2 |
| Pause between attacks × | 1.3 | 1 | 1 | 0.9 |

Claw and Maw pick different targets when they can (`target/not-last`, `target/spread`), so splitting the team works. Stacking works too.

## Worst case and limits
- **4P, Test phase:** a charge lane, a beam, three lobs and Burrowers at once. **Limits:** lobs never land on a player who is in a warned lane; Burrower cap 1 / 2 / 2 / 3; pools last 4 s, so at most 3.
- **Solo:** two bosses chasing one player. The longer pauses and one big attack at a time are for this; if solo clears fall under 60% of 2P's, raise the pause to 1.5 first.
- **Both die on the same tick:** a win, no window.
- **A low-damage team at the limit:** it withdraws at 150 s, as the Warden does.

## Failure modes to watch
- Everyone always kills the same half first. Then its partner's Enraged state is too weak: raise that one only.
- Melee can't catch Maw. Pass: a melee bot is in reach of Maw at least 35% of the time. Else lower its speed.
- The window is never missed, or always. Target: made in 50–70% of fights.

## Reuse and new work
| | |
|---|---|
| **Data only** | both patterns' phases, arena, adds, Charge, Rake, Beam, stuck and +damage windows (`channel/vuln`) |
| **New, small** | `piece/bullet-volley` and `piece/lob-volley`, on the bullets and lobs enemies already use. Specimen Zero needs both |
| **New, medium** | **two linked bosses:** `objective/boss` starts one boss and the HUD shows one bar. Needs a partner list, the window, enrage scaling, the "one big attack" and "no lob into a warned lane" rules, two bars, and bots that know there are two targets |

Generic on purpose: Biome 3's Twin Overseers need the same link.

## Smallest prototype
Both bodies with only Charge, Rake and Spit fan in warden-yard, and the window printed as text. Solo and 2P. One question: do players talk about which one to kill first?

## Needs registration
Linked bosses, the kill window, Enraged.

## On the ladder (Q-239, built 2026-12-30)
- Every step: **Shows its move first:** health waits at a phase's end until its main move (Claw's charge, Maw's fan) has been played once; the move comes at once then, at most 8 s.
- **From Hard, eggs hatch:** a charge into an egg frees 3 / 4 / 5 / 6 Hatchlings (45 f markers). Lead Claw into walls instead.
- **From Ascension 3, the last one takes the other's move:** if Claw dies first, Maw charges; if Maw dies first, Claw spits. So the order you kill them in matters.

## Review notes
- 2026-12-23, build (n3-brood). Departures, for the owner to accept or change:
  - **HP 5,800 + 5,400** (spec 2,200 + 1,900), × 1 / 1.3 / 1.6 / 1.9 by players (spec 1 / 1.8 / 2.6 / 3.3): boss HP over the median fight comes to about 250 damage/s for a skilled solo bot and 510 for four normal ones (the spec assumed 70). Median fight: 45 s solo, 44 s at 2P, 54 s at 3P, 42 s at 4P, against 25 s (solo) and 36 s (4P) for the Warden, and 70–90 s in the spec.
  - **Damage:** charge 30, rake 18, spit 7 bullets over 70° at 11, lob 14, beam 20 (spec 24 / 15 / 5 × 7 over 50° / 12 / 18). At the spec's HP (4,100 together) skilled solo bots won 40 of 40 in a median 17 s.
  - **Adds 11 threat/s** with enemy HP × 2 (spec 2.1–2.5): Biome 2's waves run at 9–13 (Q-191).
  - **Solo pause × 1** (spec 1.3): solo bots won more often than larger teams before tuning.
  - **The window's clock stops while the one left is shielded in its phase breather**: 2 s of a 6 s window would be time nobody can use.
  - Maw backs off at 1.8 u/s (spec 2.0): melee bots are in its reach 37% of the time (pass: 35%).
  - Bots at 3–4 players nearly always kill Claw first; the window is made in 29% of 4P bot fights, 47% at 3P, 75% at 2P and about half of solo ones. A longer window for 3–4 players is the lever if people miss it as often.
- 2026-12-25 (user: "work on all of those"): **window at 3 and 4 players 7 and 6 s -> 9 s.** Bots kill the second half in time in 65% of 3P fights (was 51%) and 60% of 4P ones (was 46%; 29% before the new implants), inside the 50-70% target. Fight length, wins and health lost don't move. 11 s at 4P gave 68%.
