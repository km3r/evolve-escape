# Boss: The Retriever (Biome 3 boss, end of the run)

Status: Draft · Owner: level-boss-designer · Last updated: 2026-12-25

1 u = 1 m, frames at 60 fps. Ranges here, values in data; **bold** = start value. All numbers (assumption) until tested. Biome: `../biomes/long-lift.md`.

## Purpose
The machine that brings subjects back has climbed the shaft after you. **Two claws hold the lift, a head looks over the edge.** Break all three and it falls. The question: can you break its grip before it drags you back?

- **Checks:** hitting what matters now, damage over a long fight, and helping each other. **Way through for every build:** every part comes within reach, and nothing here must be done in a set time.
- Adds: 40% Crawler, 30% Boarder, 30% Stalker, light: **3** threat/s (2–5) at 1P.
- Target **120–150 s**. Soft limit 180 s, hard 240 s.

## Arena: lift-top (40 × 26)
```
 +---------------[ HEAD ]----------------+   HEAD leans in at (0, 11)
 |                                       |   W1 W2 W3 = west grips (-18.4, 7) (-18.4, 0) (-18.4, -7)
 W1                                     E1   E1 E2 E3 = east grips (18.4, same)
 |                                       |   players start round (0, -4)
 W2                                     E2   adds board from the south (±8, -12)
 |                                       |
 W3                                     E3
 +-------v--------------------v----------+
```
- Open deck, no cover. Hazard: open edge only, for the adds. Fixed camera. Parts sit **inside** the rail, so melee reaches all of them.
- **No safe corner:** a claw's lane reaches 18 u from any grip; the south corners are where the adds climb in.
- **Phase 3 is daylight:** the lift stops at the top, the shaft falls away, warm low sun from the north. Warnings keep their colours and dark rim. Check contrast there first.

## The parts
| | **Claw** (two) | **Head** |
|---|---|---|
| HP (1P) | **14,000** each (10,000–18,000) | **32,000** (24,000–42,000) |
| Armor, radius | 4, 1.7 u | 2, 1.8 u |
| Moves | not while gripping; swaps grips by going over the side | slides along the north rail, 2 u/s |
| Look | a three-finger clamp on a thick jointed arm | a lamp-eye on a long neck, with a shutter |

HP × 1 / 1.6 / 2.3 / 3.0 by players (as Specimen Zero). Total 60,000 (45,000–80,000): set it from measured bot damage × 100 s on target.

**HUD: one bar for all three**, with a mark where each phase ends. No kill window and no enrage, unlike the Brood: order is free.

## Phases
| Phase | Who's there | Teaches, tests, twists | Ends when |
|---|---|---|---|
| **1 Grip** | both claws | teaches: a slam, then a still claw you can hit | both claws are down to 60%. The first to get there lets go and hides; the other gets quicker (pauses × 0.8) |
| **2 Hook** | head, one claw at a time | tests: it hooks someone; free them | the head is down to 50%. A claw can lose up to 25% more here; that counts in phase 3 |
| **3 Daylight** | all three | twist: everything you learned, at once | all three broken. **The last one to break lets go, and it falls** |

Phase change: 120 f breather, everything pulls back over the edge. Between 2 and 3 the lift doors open and the light comes in: the one quiet moment of the fight, 180 f.

## Attacks
| Who | Attack | Phase | Wind-up | Shape | Damage | After it | Counterplay | Piece |
|---|---|---|---|---|---|---|---|---|
| Claw | **Slam** | 1, 3 | **45 f** | lane 3 u wide, 18 u long, from the grip at a player | 28 (24–32) | **lies still 90 f, +25% damage taken** | step sideways; then hit it | exists: line telegraph, one strike |
| Claw | **Scrape** | 1 (last claw), 3 | **40 f** | half circle r 4.5 round the grip | 18 (15–22) | 45 f still | step back, or dash through | exists: telegraph |
| Claw | **Swap grip** | all | gone 60 f, new grip warned **60 f** | circle r 2 at the new grip | 15 (12–18) | — | keep off the marked grip | **new:** `piece/withdraw` |
| Claw | **Hook** | 2, 3 | **45 f** | line 1 u wide, 16 u, at one player | none | leash, 5 u from the claw, up to **150 f** (120–180) | step off the line; **a dash always breaks it** | **new:** `piece/hook` |
| Head | **Lamp** | 2, 3 | **60 f** | beam 14 u, sweeps 100° in 90 f | 20 (16–24) | **90 f, shutter open, +25% damage taken** | dash through, or walk ahead of it | exists: `piece/sweep-beam` |
| Head | **Rivets** | 2, 3 | **36 f** | 7 bullets over 70°, 7 u/s | 12 (10–15) each | 60 f still | stand in a gap | exists: `piece/bullet-volley` |

- **The hook pulls nobody.** It's a leash: walk, aim and shoot inside it. It matters because the Lamp comes next, on the same side.
- **Freed by:** the player's dash; the end of the 150 f; or **4%** (3–6) of the claw's max HP in damage from anyone. A claw already at its phase floor still counts hits for this.
- **Weak points for the right stick:** the Lamp's open shutter; the claw's wrist lying at the grip.

## Together, and alone
- **Teams:** the hooked player keeps shooting, the others hit the claw. Freeing a teammate gives the claw a 60 f stumble (+25% damage taken), so helping is also the best attack.
- **Solo:** your dash is the answer, always. The hook waits until your dash is ready. No Lamp within 60 f of a hook. Solo gets the same 60 f stumble if you break it by damage instead.
- **Out players:** the hook never picks someone reviving.

## 1–4 players
| | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| HP × | 1 | 1.6 | 2.3 | 3.0 |
| Hook every | 12 s | 10 s | 9 s | 8 s |
| Players hooked at once | 1 | 1 | 1 | 2 (phase 3: two claws) |
| Big attacks at once (Slam, Lamp) | 1 | 1 | 2 | 2 |
| Pause between attacks × | 1.3 | 1 | 1 | 0.9 |

Parts pick different players when they can (`target/not-last`, `target/spread`).

## How each build plays it
| Build | Answer |
|---|---|
| **Melee** | claws come to the deck and lie still. Stand near a grip, dodge, hit for 90 f. The head's rail is in reach |
| **Aimed** | the shutter and the wrist, from anywhere on the deck |
| **Auto** | go where the nearest part is; the lane tells you which claw is about to lie still |
| **Area, damage over time** | parts don't stand together, so weaker here; adds round a grip make up for some of it |

## The ending
The last grip breaks. The Retriever drops past the edge, a long silence, then a far-off crash. The doors open on an ordinary staff car park at sunrise, and everyone walks out by themselves (~4 s, skippable).

**Ending screen** (one screen, any player's confirm goes to the results):
> **YOU'RE OUT**
> It's a staff car park. It's ten to seven. Nobody looks up.
> *Sign on the wall:* "Thank you for your visit."

**If the time runs out** (recommended: "survived, not escaped", as today):
> **SO CLOSE**
> The doors opened. It pulled you back in.
> *Sign on the wall:* "Please wait here. Someone will be with you shortly."

Losing earlier keeps today's results screen.

## Worst case and limits
**4P, phase 3:** two slams or a slam and the Lamp, a second hook, seven bullets, Boarder circles. **Limits:** two big attacks at most; no hook on someone in a warned lane; adds stop while two parts are left with under 20%; Boarder cap 2 / 3 / 3 / 4 here; Rivets never during a Lamp.

## Expected failure modes
- **Three things to look at.** Pass: testers can say what hit them, 8 times in 10. Lever: drop Scrape, then Rivets.
- **The hook is annoying, not exciting.** Watch dashes used on it. Under 1 in 3 freed by a teammate at 2P+: lower the 4%.
- **Phase 3 drags** when the head is left for last with 16,000 HP. Lever: more of the head's HP in phase 2.
- **Claws at opposite ends of 37 u** make melee run all fight. Lever: in phase 1 both grips on nearer rows, claws take turns.
- **Daylight washes out warnings.** Art check before any tuning.

## Reuse and new work
The Brood's linked bosses already allow three parts, and the fight already ends when all are dead. **What that code lacks:**

| Missing | Why it's needed | Size |
|---|---|---|
| **Shared phases** (`link.stages`): who takes part, and at what HP each part waits | today every part has only its own phases, nobody waits | medium |
| **Hidden parts**: a part that is over the side can't be hit, targeted or touched, and may start that way | all parts are there from the first second. Enemies can be underground, bosses can't | small to medium, with `piece/withdraw` |
| **No kill window** | every death starts one; the window must be above 0 today | small |
| **One bar** for the group, and a text of its own | one bar per living part, "DEFEAT ALL 3" | small, client |
| **`piece/hook`**: line, then leash, broken by damage to the holder | only the Snare Vine has a leash, and damage to it doesn't break one short of killing it | small to medium |
| Bots that know which part is open | they pick the nearest | small |

**Data only:** arena, all other attacks, still and open windows (`channel/vuln`), `idle: "hold"`, big-attack limit, adds, HP by players, "survived" at the hard limit. **Client:** arms and neck to the parts, daylight, fall, ending screen.

## Smallest prototype
1. **One claw** in an empty 40 × 26 room, solo: Slam, still, Swap grip. Question: do you walk **to** the claw after a slam?
2. Add the hook, 2P. Question: does the free player go and help without being told?

Build the shared phases only when both are a yes.

## Needs registration
Shared boss phases, hidden boss parts, hook (a leash that damage can break), one bar for a group.

## Open (user)
- **Time runs out:** (a) "survived, not escaped", no item, less research, as today (recommended); (b) a loss; (c) no limit.
- **Tone and text** of the ending.

## On the ladder (Q-239, built 2026-12-30)
- Every step: it was the easiest boss to survive although it is the last one, so all its hits are about 20% harder and adds come at 6 threat/s (was 4.5). In phase 2 the claw also scrapes and slams between hooks; alone, the last part attacks faster (pauses × 0.7).
- **From Ascension 1, drag:** the arm comes down beside you and drags 50° across (45 f, area shown), then lies still like after a slam. Dash through it, or go behind where it starts.
- **From Ascension 4, both hands:** both claws stay in for phase 2, and with two or more players up the Lamp turns to whoever is hooked (60 f). Alone: one hook, never a Lamp while hooked.

## Review notes
- **2026-12-29, build step 6: the fight and the ending are in the game** (last slot of the biome; PLAYTEST, "Biome 3: the Retriever" and "The whole run: three biomes"). Three phases, both claws, the head, the hook, one bar, daylight in the last phase, both ending screens. The models are stand-ins made from primitives, not reviewed. **The two prototype questions above were skipped**: the user asked for the boss, so it was built whole. They still need a person: do you walk to the claw after a slam, and does the free player help without being told? For the owner to accept or change:
  - **HP: claws 16,500, head 42,000, × 1 / 3.1 / 4.6 / 7.0** (spec 14,000 and 32,000, × 1 / 1.6 / 2.3 / 3.0): with the spec's team numbers it lasted about 55 s.
  - **Grips and head moved in**: grips at x ±16.6, y 5.5 / 0 / −5.5 (spec ±18.4, 7 / 0 / −7), head on a line at y 7 (spec 11). At the spec's places the claws were cut off at 16:10 and the head sat behind the boss bar. Their arms reach in from the lift's edge.
  - **The hook does draw you in, slowly**: it starts as long as the distance it caught you at and shortens by 3 u/s, down to 5 u. The spec says both "pulls nobody" and "5 u from the claw"; from 15 u away it can't be both. You can always walk inside it.
  - Alone, the claw waits up to 90 f for your dash to be ready, then doesn't throw. No Lamp while you are on the hook or for 60 f after it.
  - **Adds stop at 10% of the whole fight's HP** (spec: while two parts are left with under 20%). Simpler to see on one bar.
  - The claws hold still for 2 s at the start, so nobody is hit while the title shows.
  - Not built: everyone walking out of the doors in the arena itself. The ending screen shows the team walking into the car park instead.
  - **Time runs out: (a), survived, not escaped** ("SO CLOSE"), as recommended. Still the user's call (Q-196).
  - **Bots, average player** (48 runs each, builds from two whole biomes with the best-damage picks; target 120–150 s):

    | | 1P | 2P | 3P | 4P |
    |---|---|---|---|---|
    | Won | 27 of 36 | 41 of 45 | 45 of 48 | 44 of 45 |
    | Median length | 99 s | 104 s | 118 s | 100 s |
    | Health bars lost each | 1.35 | 1.02 | 0.95 | 0.74 |
    | Hooks landed, broken by damage | 0.5, 50% | 0.7, 70% | 1.1, 44% | 1.1, 44% |

    Random picks: 128 / 140 / 127 / 123 s, 91 of 96 won. Freed by damage is above the "1 in 3" the spec asks for, but hooks rarely land on bots: they step off the line. Expect more from people.
