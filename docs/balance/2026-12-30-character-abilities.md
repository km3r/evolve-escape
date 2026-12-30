# New abilities for four characters, new numbers for three (2026-12-30)

Status: Report, changes built · Owner: balance-analyst · Last updated: 2026-12-30 · Decisions: Q-236, Q-237

## Result
- Each of the four passive characters now has something to do: Bulwark's shield charge, Swarm Host's pointing, Triage's heal for whoever is hurt most, Twin's break bonus and solo drone.
- Strength stayed level for Bulwark, Swarm Host and Triage. **Twin alone is clearly stronger on Hard and Ascension 3** (47 → 65%, 44 → 63%): it had almost nothing alone before.
- Breaker came down where it was too strong (Ascension 3, 74 → 66%). Cryo Failure is no longer below Baseline there (34 → 47%).
- Overclocked was not weak on the ladder, so it got a third of the planned boost.
- **Not touched, but far ahead: Meltdown** (81% on Hard and on Ascension 3 alone; Baseline 43%).

## Before and after
Runs won, 150 runs a cell, same seeds. Differences under about 11 points can be chance. Each character with its own starting weapon. "Hard, 3 players": the character with two Baselines.

| Character | Normal, alone (average bots) | Hard, alone (good bots) | Hard, 3 players (good) | Ascension 3, alone (good) |
|---|---|---|---|---|
| Breaker | 42 → 43 | 55 → 55 | 59 → 61 | 74 → 66 |
| Bulwark | 43 → 40 | 55 → 50 | 69 → 70 | 53 → 49 |
| Cryo Failure | 31 → 35 | 48 → 58 | 57 → 63 | 34 → 47 |
| Overclocked | 35 → 40 | 56 → 54 | 52 → 53 | 48 → 52 |
| Swarm Host | 58 → 62 | 61 → 61 | 59 → 59 | 48 → 52 |
| Triage | 44 → 44 | 63 → 59 | 61 → 67 | 53 → 52 |
| Twin | 39 → 43 | 47 → 65 | 68 → 61 | 44 → 63 |
| *Baseline* | 29 | 43 | 48 | 43 |
| *Carrier* | 24 | 51 | 64 | 49 |
| *Medic Specimen* | 37 | 54 | 57 | 46 |
| *Meltdown* | 54 | **81** | 69 | **81** |
| *Sightline* | 35 | 73 | 61 | 57 |
| *The Gambler* | 45 | 61 | 61 | 60 |

## What the first try got wrong
| Character | First try | Finding | Now |
|---|---|---|---|
| Swarm Host | pointing on top of 2 starting drones | 73% on Normal | starts with 1 drone, still 6 at most (at level 10) |
| Twin alone | drone, save at 30% HP, 4% of its own stats | 75% on Hard. Keeping the drone away for 1 or 2 more waves changed little; without the drone 64% | save at 10% HP, no share of its own stats, the drone back every wave |
| Triage | two mists could heal the same player in one beat | the old mist never added up | whoever was just healed is passed over |

## Four of the same (Hard, good bots, 100 runs, about ±10)
| Team | Before | After |
|---|---|---|
| Four Baselines | 50 | |
| Four Bulwarks | 84 | 74 |
| Four Swarm Hosts | 78 | 81 |
| Four Triages | 75 | 88 |
| Four Twins | 75 | 76 |

Four Triages got better: partly the faster revives (82% without them), partly the heals (79% with half). Left as it is: a rare team, and one Triage in a team moved within chance. Watch it.

## Limits
- Bots point the drones at the nearest enemy and dash to dodge, never to cover someone. People should get more out of Swarm Host and Bulwark.
- Bulwark, Breaker, Cryo Failure and Overclocked were measured once with their final values; Triage's Normal and Ascension 3 columns are from before the last fix, which changes nothing alone.
- How it feels needs people: playtest scenario "New character abilities".

## Recommended next (user's call)
| Target | Current | Proposed | Metric that confirms it |
|---|---|---|---|
| Meltdown | +25% max HP, up to 9 armor from burning enemies | **Done 2026-12-30 (user): up to 6 armor**, 1 per burning enemy. Not measured again; do it with the next character sweep | 55 to 65% alone on Hard and Ascension 3 |
| Sightline | 73% alone on Hard, 57% on Ascension 3 | leave; look again after playtests, bots aim better than people | - |
