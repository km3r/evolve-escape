# Biome 3: four options

> **Decided 2026-12-25 (user): B, The Long Lift.** A, C and D are kept as candidates for a possible Biome 4. The spec: `long-lift.md`.

Status: Draft · Owner: level-boss-designer · Last updated: 2026-12-25

The last biome and the final boss. Biome 1 asks "can you kite and shoot?". Biome 2 asks "where do you stand, and for how long?". Players reach Biome 3 with a nearly finished build, so it should test the build and the team.

| Option | The question it asks | Final boss | How it ends |
|---|---|---|---|
| **A. The Core** (today's placeholder) | Can your build beat itself? | The Director | You beat the man in charge |
| **B. The Long Lift** | What do you protect? | The Retriever | You get out, into daylight |
| **C. The Final Exam** (recommended) | How much harder will you make it? | The Control Group | You find out why you were there |
| **D. The Furnace** | Where do you kill them? | The Stoker | You find out why, and everyone gets out |

## Same in every option
- **Run shape:** W1, W2, W3 (vote), mini-boss, W4, W5 (vote), final boss. About 12 minutes. Rewards as in Biomes 1 and 2.
- **Room:** one screen, at most 41 x 26 units. Fixed camera in boss fights.
- **Players:** enemy numbers, boss health and target counts follow the starting player count. Team tasks follow the players still up.
- **Enemies:** at most 8 types per wave and at most 40% of the threat walks straight at you. The new ones mix with older ones (Crawler, Stalker, Spitter, Brute).
- **Warnings:** normal attacks about 30 frames, big ones 45-60, room changes 60-90 (60 frames = 1 second).
- **Learned from Biome 2 bots:** a strong build ends a Purge or an Escape early, so more enemies barely change it. Each new objective below limits you by place, time or choice instead.
- **Cost words:** *data* = files only. *S* = a small addition to code we have. *M* = one new system. *L* = several that depend on each other. All costs, counts and numbers here are (assumption).

## A. The Core
**Pitch:** the command centre rebuilds the room around you, and its Director fights you with your own weapons.
**Question:** can your build beat itself?

- **Look:** dark blue-steel floor, pale steel walls (the "Core" palette row we have). The reactor can't glow orange, red or ice blue: those mean fire, danger and Cryo. **Landmarks:** a dull glass reactor column; a wall of screens showing your weapons.
- **Ending:** the Director's chair breaks, he runs for the door, and one hit ends it. You leave by his private exit.

| Hazard | What it does | Warning | Fun to exploit |
|---|---|---|---|
| **Surge lines** | floor cables go live for 2 s; hurt you and them | stripes, 60 frames | pull a crowd across, step off last |
| **Press lane** | a machine slams along a marked lane | the lane fills section by section, 90 frames | stand in the lane and leave late |
| **Sealed sections** | doors rise and split the room; shots pass | the Lockdown AI's door warning | cut a crowd in half, shoot through |

| New enemy | Job | Built from |
|---|---|---|
| Riot Officer (straight) | its shield stops shots from the front: go round | `chase`, new front shield |
| Tether Pair | two drones with a hurting beam between them | `hover-edge`, new beam |
| Mortar Walker | stays back, lobs three at a time | `keep-range`, `lob-pool` |
| Foreman | shields the machines near it | `follow-allies`, `shield-projector` |

| Slot | Wave | What's different |
|---|---|---|
| W1, W2 | Survive, Purge | surge lines, then the press lane |
| W3 vote | Hunt / Lockdown / Survive | doors split the room |
| Mini-boss | Twin Overseers | |
| W4 | **Reroute** (twisted Hold) | two zones, one powered at a time; power swaps every 10 s |
| W5 vote | Escape / hard Lockdown / Hunt | sections seal behind you |
| Final | The Director | |

| | Mini: **Twin Overseers** | Final: **The Director** |
|---|---|---|
| Core idea | two machines joined by a beam that cuts the room | he re-cuts the room and sends out Echoes: copies of your weapon types in enemy colours and bullet shapes |
| 1 Teach | one stands still, one walks; read the beam | doors move; his screens show what he'll copy |
| 2 Test | both move, and fire fans from each side | Echoes arrive: 1 / 1 / 2 / 2 by player count |
| 3 Twist | one dies, the other whips the loose beam end | he uses the team's favourite weapon type himself |
| Together | they place the beam to split you; kill the second one in time | an Echo hunts the player it copies; teammates hurt it 50% more |
| Solo | the beam turns slowly round its middle | one Echo at a time, normal damage |

- **1 / 2 / 3 / 4 players:** 1 is a duel with your own build. 2 swap Echoes. 3-4 get two Echoes and are cut into groups by doors and beam.
- **Biggest risk:** Echoes, your shots and door lines at once: "whose bullet is that?". Also, the idea only shows up in the last fight. Until then it's Biome 1's doors and Biome 2's timed floors again.
- **Data:** all three hazards, two enemies, most attacks. **New code:** hurting beam (M), Echoes as about 6 weapon-type patterns, not one per weapon (M-L), front shield (S), Reroute (S). **Total M-L.**
- **Art:** about 13 models: 4 enemies, 1 Overseer used twice, the Director, 5 room pieces, 2 landmarks. Echoes reuse player models.

## B. The Long Lift
**Pitch:** the way out is a huge freight lift. It climbs only while its engines run, and the lab wants the engines, not you.
**Question:** what do you protect?

- **Look:** dark steel deck, pale concrete shaft sliding past. The light gets warmer and brighter each wave as you near the surface. **Landmarks:** the lift engine; big painted floor numbers going by.
- **Ending:** the doors open on an ordinary staff car park at sunrise. A sign says "Thank you for your visit".

| Hazard | What it does | Warning | Fun to exploit |
|---|---|---|---|
| **Passing girder** | a beam sweeps one strip of the deck; hits everyone on it hard | striped strip, 90 frames | hold a crowd on the strip |
| **Open edge** | enemies pushed over are gone; players are stopped by the rail | bright rail, always there | Sledge, Riot Shield and other pushing weapons |
| **Broken deck** | a section falls away for the rest of the wave | cracks, 90 frames | narrows the way to an engine |

| New enemy | Job | Built from |
|---|---|---|
| Cutter | runs at an engine and ignores you until you hit it | `chase` with a new target |
| Boarder | jumps in from the shaft and lands in a circle | `leap-slam` |
| Hook Drone | cables the lift and slows it; shoot it off | `hover-edge`, the Mender's cord |
| Rail Gunner | hangs on the rail, fires, moves along | `hover-edge`, `burst-fire` |
| Ballast | walks to the middle and sits; the lift slows. Kill it or push it off | `chase` with a new target, `sweep` |

Only carried-over Crawlers and Brutes come straight at you: about 25%.

| Slot | Wave | What's different |
|---|---|---|
| W1 | **Ascend** (new) | the lift must climb for 45 s. An engine at zero stalls it until someone stands by it for 4 s, so you lose time, not the run |
| W2 | Purge | loading dock, no engine: a rest from guarding |
| W3 vote | Hunt / Lockdown (shoot off the clamps) / Ascend | |
| Mini-boss | The Foreman | |
| W4 | Hold | the zones are the engines: stand there to power them |
| W5 vote | Escape (service tunnel) / hard Ascend / Hunt | |
| Final | The Retriever | |

| | Mini: **The Foreman** | Final: **The Retriever** |
|---|---|---|
| Core idea | a repair crane that sits on an engine and stops it | the machine that brings subjects back climbs up after you: two claws and a head |
| 1 Teach | sits on one engine; hit it to move it off | claws grip the deck edge, slam a lane, then lie still for 1.5 s |
| 2 Test | charges between engines, lobs scrap | it climbs above and hooks a player on a short leash |
| 3 Twist | breaks an engine and wears it as armour | daylight: both claws and the head at once. Break the last grip and it falls |
| Together | one holds the free engine, the rest hit the crane | teammates hit the claw to free the hooked player |
| Solo | one engine, longer pauses | your dash always breaks the leash (the rule you set for the Snare Vine) |

- **1 / 2 / 3 / 4 players:** 1 / 2 / 2 / 3 engines. Solo has one thing to guard, in the middle. Four can give out jobs: two on engines, one on drones, one roaming.
- **Biggest risk:** too many things to watch, and many players dislike guard duty. The shaft moving past could hide warnings, so it must be dark, slow and outside the deck.
- **Data:** girder, broken deck, Boarder, Rail Gunner. **New code:** enemies that target objects (M), the Ascend objective (M), pushing over the edge (S-M), the lift cable (S), three-part boss on the Brood's link (M). **Total L.**
- **Art:** about 15 models: 5 enemies, the Foreman, 3 Retriever parts, 4 room pieces, engine, floor sign.

## C. The Final Exam
**Pitch:** the last floor is a clean test room with an audience. Your escape was the test, and you choose how hard the rest gets.
**Question:** how much harder will you make it?

**The wager.** A wave can carry a **condition**: one twist, one reward. Take it or leave it; no is always fine. Every yes pays now, and also gives one of the final bosses that same trick, so you practise what you'll meet.

First four, all from parts we have: **Bubbled** (some enemies carry shields), **Live tiles** (more floor switches on), **Fast elites** (more of them, quicker), **Small room** (doors close off the edges).

- **Look:** dark slate floor with chalk lines, pale grey walls, black glass. Neutral white light. **Landmarks:** a gallery window with still figures taking notes; a big score wall.
- **Ending:** the glass breaks and the gallery is empty. A printer hands you a badge: "PASS. Next batch starts Monday." It explains why there is always another run.

| Hazard | What it does | Warning | Fun to exploit |
|---|---|---|---|
| **Test tiles** | big squares go live in a repeating order; hurt you and them | stripes, 60 frames | learn the order, lead a crowd onto the next one |
| **Laser gates** | thin lines across the room, on and off | dotted line, 60 frames | dash through, let the crowd follow |

| New enemy | Job | Built from |
|---|---|---|
| Understudy | shoots, and sidesteps when you aim at it | `keep-range`, `burst-fire`, new dodge |
| Trainee Medic | gets one fallen Understudy back up | `keep-range`, the Mender's cord, new revive |
| Invigilator | puts a cord on one player: every shooter picks them. Kill it or hide from it | `keep-range`, the cord, new target rule |
| Pop-up Turret | can be hit only while it's up and firing | `burrow` in place, `spread-fire` |

Straight walkers are carried-over Crawlers and Brutes: about 30%.

| Slot | Wave | What's different |
|---|---|---|
| W1, W2 | Survive, Purge | yes or no to one condition each |
| W3 vote | Hunt / Lockdown / Survive | the condition is printed on each branch, so there's no second vote |
| Mini-boss | The Examiner | |
| W4 | **Pop Quiz** (new) | three short tasks in a row, 15-20 s each: hold, hunt, shut a vent. A missed one costs its pay only |
| W5 vote | Escape / hard Lockdown / Hunt | condition on each branch |
| Final | The Control Group | up to four of your yeses come back |

| | Mini: **The Examiner** | Final: **The Control Group** |
|---|---|---|
| Core idea | a marking machine that calls out rules | four subjects who passed before you: Wall, Shot, Medic, Trapper |
| 1 Teach | one rule, shown as a floor shape for 1.5 s: "stand in" or "stay out" | Wall and Shot: one charges, one fires fans |
| 2 Test | "together" or "apart". Pass, and it opens for bonus damage | when one falls, the others arrive and try to revive it, as you do. Stand on its marker to stop them |
| 3 Twist | two rules in a row. Only those who break one get hit | the last one standing: no more revives, all its tricks at once |
| Together | the rules need real talking | one guards the marker while the rest stop the Medic |
| Solo | "stand in", "stay out", "keep moving" | two at a time; their revive takes 8 s instead of 4 |

Each boss can be revived once, so the fight always ends.

- **1 / 2 / 3 / 4 players:** 2 / 2 / 3 / 3 bosses at once, never four. Big attacks at once: 1 / 1 / 2 / 2. Condition votes: solo decides, teams need a majority, a tie means no.
- **Biggest risk:** player-shaped bosses among four players: "which one is me?". They must be about twice your size, dark with red seams, on a notched ring. Second risk: one more choice in two breaks. One card, one line, yes or no. Some teams will always say no; that has to be fine.
- **Data:** hazards, all four conditions' ingredients, most boss attacks; several bosses in one fight already works. **New code:** wave conditions (M; the roadmap needs them anyway for ascension), boss revive and phases by number fallen (M), rule-calling (M), Pop Quiz (M), dodge, Invigilator, Trainee revive (S each). **Total L, but part of it is work already planned.**
- **Art:** about 14 models: 4 enemies, the Examiner, 5 room pieces, gallery, score wall, 2 props for the bosses. The four reuse player models in the enemy look; new bodies would add 4.

## D. The Furnace
**Pitch:** the lab's power plant runs on test subjects. Every kill is fuel, and you decide whose.
**Question:** where do you kill them?

- **Look:** soot-dark floor, ash-grey tiles, dull clay-brown pipes. The furnace burns a pale ash-white: orange is fire and red is danger. **Landmarks:** a giant furnace door; a wall counter, "Subjects used today".
- **Ending:** the fire dies, the power fails, and every door in the building opens. You walk out in a crowd of everything that's left.

| Hazard | What it does | Warning | Fun to exploit |
|---|---|---|---|
| **Grates** | kills on a grate fill it; after about 8 it blasts upward and hurts everyone on it | a ring fills, then stripes for 60 frames | fill it, step off, let the next crowd take it |
| **Belts** | carry everyone slowly one way (1.5 units/s; you walk 6) | moving arrows, always there | send a crowd into a blast |
| **Furnace mouth** | blasts a lane now and then | stripes, 90 frames | stand at the far end as bait |

| New enemy | Job | Built from |
|---|---|---|
| Runner | flees to the furnace mouth; if it gets in, the next blast is bigger | `chase` with a new target |
| Hauler | carries a drum across the room and ignores you. The drum explodes where it drops | new target, `fuse-burst` |
| Ash Thrower | stays back and lobs burning pools | `keep-range`, `lob-pool` |
| Slag Bulk (straight) | heavy; leaves a hot patch where it dies | `chase`, `sweep`, new patch |

The **Bloater** returns as living bad fuel. Straight walkers: about 35-40%.

| Slot | Wave | What's different |
|---|---|---|
| W1 | Survive | grates only: learn to fill and step off |
| W2 | **Feed the Grates** (twisted Purge) | only kills on a lit grate count; the lit ones move every 15 s |
| W3 vote | Hunt / Lockdown (shut the mouths) / Survive | |
| Mini-boss | The Sorter | |
| W4 | Hold | a belt runs through each zone |
| W5 vote | Escape (against the belts) / hard Feed / Hunt | |
| Final | The Stoker | |

| | Mini: **The Sorter** | Final: **The Stoker** |
|---|---|---|
| Core idea | a crane claw drops on circles and grabs whatever enemy is in them | a walking furnace that hunts its own fuel, not you |
| 1 Teach | one claw; walk away from the circle | it walks to enemies and eats them. Each meal makes its next attack bigger. It never heals |
| 2 Test | it throws what it caught | bad fuel: let it eat a Bloater, or pop one beside it, and it chokes for 5 s with its belly open |
| 3 Twist | two claws; lead both to one Bloater to jam them | no food left: it tears up the floor to burn, then comes for you |
| Together | the marked player leads the claw, others bring the Bloater | some clear the good food, one leads the bad |
| Solo | one claw, slower | food comes from one side; Bloaters appear near it |

- **1 / 2 / 3 / 4 players:** lit grates 1 / 2 / 2 / 3, food lines 1 / 2 / 2 / 3. Solo works one spot. Teams split over grates, or herd for one shooter.
- **Biggest risk:** too much on the floor: grates, belts, pools and warnings in one place. At most one belt and two hazard kinds per arena. Second risk: auto weapons kill where they like, so grates must be wide (about 5 units) and pay for near misses.
- **Data:** furnace mouth, Ash Thrower, Bloater, many attacks. **New code:** filling grates (M), Feed objective (S), belts (M: nothing carries players today), enemies that run to a place (M, shared with B), a boss that eats (M), claw (S-M). **Total L.**
- **Art:** about 13 models: 4 enemies, the Sorter, the Stoker, 5 room pieces, furnace door, counter.

## Side by side
| | A. Core | B. Lift | C. Exam | D. Furnace |
|---|---|---|---|---|
| Question | beat your own build | what to protect | how much risk | where to kill |
| Tests the build | in the last fight | partly | **all the way** | control and area most |
| Freshness | low, then high | high | **high** | high |
| Enemies not coming at you | fair | **best** | good | good |
| Readability risk | medium-high | medium | medium-high, last fight only | **high** |
| Co-op | good | **very good** | **very good** | good |
| Solo | good | weakest: guarding alone | **good** | fair |
| New code | M-L | L | L, part already planned | L |
| New models | 13 | 15 | 14 (up to 18) | 13 |
| Story payoff | thin | clear and happy | **strongest** | strong, darkest |

## Recommendation: C, The Final Exam
It's the only one that asks about your **build** in every wave: "are you sure enough to say yes?". It works the same solo and with four, and strong teams make their own challenge, which more enemies failed to do in Biome 2. The ending also explains why you keep running, and the conditions are reused later for ascension. Drop to B if player-shaped bosses can't be told apart from players in the prototype.

## What can be mixed
| Mix | Works? |
|---|---|
| **C with B's lift** as the W5 Escape: ride out of the exam | yes, the best mix; adds Ascend (M) and the enemies that go for engines |
| **C with D's grates** in one arena, or "kill them on the grate" as a condition | yes, adds M |
| **C's conditions in A, B or D** | yes, they're not tied to a place |
| **A's Overseers** as anyone's mini-boss | yes; the beam and the two-boss link stand alone |
| **A's Echoes inside C**: the Control Group carries your weapon types | yes, later; adds M-L |
| **D's Stoker without grates** | yes; it needs only food and Bloaters |
| **B's Retriever away from the lift** | no, it needs the edge and the climb |

## Smallest prototype for each
| | Build this | It lives if |
|---|---|---|
| A | one Echo of your best weapon type, in the Lockdown room | you recognise your own weapon within 5 s, and never mistake its shots for yours |
| B | Ascend with one engine and Cutters, on a plain floor, solo | you'd choose it again over Survive |
| C1 | yes-or-no on two conditions before two existing waves | you hesitate, and don't always pick the same answer |
| C2 | two big dark player-shaped bosses with the marker rule, 4 players on screen | everyone finds themselves within 1 s |
| D | Purge with one lit grate and existing enemies | you lead enemies there without being told, on auto weapons too |

## Needed whichever you pick
- The late-run number check first (roadmap N4). Biome 2 needed 2.8-4.2 times Biome 1's enemies, so the Biome 3 figures in `difficulty.md` are too low.
- A rule for the final boss's time limit, an ending screen, and music.
- New palette rows for B, C and D (art-director). Nothing here may use the hostile red, a player colour, an element colour or pickup gold.

## Questions only you can answer
1. **Which option, or which mix?**
2. **What feeling should the run end on?** A clean escape (B), a dark joke (C), an angry win (D), or beating the villain (A).
3. **What happens if the final boss's time runs out?** (a) "Survived, not escaped", as today (recommended); (b) a loss; (c) no limit, but it keeps getting harder.
4. **C: is one extra yes-or-no in two breaks fine**, after your note about complicated screens?
5. **A and C: do you like fighting something shaped like you**, or should those bosses get their own bodies?
6. **D: may the floor carry you slowly?** You allowed a leash that a dash breaks. A belt would be the first thing that moves you.

## Review notes
