# Bots that play today's game (2027-01-01)

Status: Report, bots built · Owner: balance-analyst · Last updated: 2027-01-01 · For: 0.2 Issue 4 · Decision needed: Q-261

## Result
1. **The ladder was tuned against bots that hardly shopped.** They finished solo Hard runs with about 1,500 coins unspent, teams of four with 10,000. A bot that spends its money wins far more on every step, with nothing else changed.
2. **The shopping makes the difference, not the dodging.** With the new shopping, old and new play win about equally often (within the error). With the old shopping, the new bot wins less, clearly so on Ascension 5: it now misses, reacts more slowly and has lapses.
3. **Automatic builds looked weaker than they are.** Aimed builds still lead alone, by 15 points on Hard (was 42) and 26 on Ascension 5 (was 37). Aim and shopping changed together here, so how much each one did is not measured.
4. **Skill still separates players.** An average player wins 36% alone on Hard and 15% on Ascension 5; a good one 95% and 70%.
5. **Chasing fusions works.** The bot that sold its own fusions won 1 to 5% of runs; now that it keeps them and buys items too, it wins 61 to 85%. That is still 2 to 19 points behind the sensible one.

**No content or difficulty number was changed.**

## What the bots do now
| | Old (`-v1`) | New |
|---|---|---|
| Warnings on the floor | noticed when standing in them | asks where it will be when they land |
| Dash | only across boss beams | when no walk gets out in time |
| New enemies | like any other | shoots past a Riot Guard's shield and runs round it · walks in on a Mortar Sentry · takes the Sapper first · keeps apart from a teammate when a Crowd Slammer is about |
| Aim of a good player | perfect, all the time | 80% of the time, 5° off |
| Reaction: good / average / new | 0.13 / 0.30 / 0.40 s | 0.27 / 0.33 / 0.43 s |
| Minds its feet | always | 60 / 35 / 20% of the time |
| Shop | damage cards only (`greedy-dps`) | `sensible`: weapons by what they add, fusions, then items that fit, rerolls with spare money |

The human limits are estimates: only two short human runs are on record. Replace them in Issue 8.

## Every step, before and after
Share of runs won for 1 / 2 / 3 / 4 players. Before: 150 runs a cell, ±8. After: 100 runs, ±3 to 9. Same seeds.

| Step | Player | Target | Before | After |
|---|---|---|---|---|
| Easy | new | 2 in 3 | 61 / 66 / 77 / 81 | 76 / 85 / 91 / 97 |
| Normal | average | 1 in 3 | 38 / 37 / 35 / 37 | 75 / 83 / 84 / 95 |
| Hard | good | 55% | 53 / 48 / 58 / 54 | 95 / 98 / 98 / 100 |
| Ascension 1 | good | 50% | 47 / 51 / 52 / 48 | 92 / 96 / 96 / 99 |
| Ascension 2 | good | 47% | 42 / 47 / 56 / 47 | 86 / 86 / 95 / 95 |
| Ascension 3 | good | 45% | 43 / 47 / 53 / 61 | 88 / 86 / 87 / 94 |
| Ascension 4 | good | 35% | 41 / 28 / 36 / 38 | 83 / 89 / 85 / 95 |
| Ascension 5 | good | 25% | 40 / 29 / 35 / 32 | 70 / 82 / 92 / 90 |

- **Three and four players now win more than one** on nearly every step. Before, that was clear only on Easy and Ascension 3.
- Average player alone: Hard 2 → 36%, Ascension 3 1 → 19%, Ascension 5 15% (not measured before).

## Which change did it? (solo)
| Step | Old play, old shop | Old play, new shop | New play, old shop | New play, new shop |
|---|---|---|---|---|
| Hard | 53 | 91 | 46 | 95 |
| Ascension 3 | 43 | 84 | 31 | 88 |
| Ascension 5 | 40 | 74 | 18 | 70 |

Three players, old play with the new shop: Hard 100%, Ascension 5 82% (new play: 98 and 92). Same picture. An average team of three wins 18% on Ascension 5.

On Hard, runs that reach the last waves collect 57 items instead of 30, many of them copies: on average five Black Budgets and about three each of Lead Apron, Scope Shard, Riot Vest and Hollow Needles. How much of the strength comes from the copies is not measured.

## Aimed and automatic builds (solo, 100 runs)
| The shop sells only | Hard, good: before → after | A5, good: before → after | Hard / A5, average: after |
|---|---|---|---|
| Aimed (10 weapons) | 67 → 100 | 46 → 84 | 40 / 10 |
| Automatic (14 weapons) | 25 → 85 | 9 → 58 | 24 / 13 |

## Fusion chasers
| | Before | After |
|---|---|---|
| Ascension 3, 1 / 3 players | 5 / 4 | 75 / 85 |
| Ascension 5, 1 / 3 players | 5 / 1 | 61 / 73 |

## Each new threat
Damage a minute from it, old bot against the same bot with the new knowledge (`BotSkillTests`, so reactions and aim are equal).

| Enemy | Old → new | Boss on Ascension 5 | 1 player | Team of 2 |
|---|---|---|---|---|
| Double Lunger | 81 → 31 | Warden | 269 → 152 | 281 → 169 |
| Tracker Guard | 44 → 14 | Lockdown AI | 63 → 41 | 151 → 78 |
| Twin Spitter | 101 → 12 | The Brood | 268 → 156 | 297 → 162 |
| Cut-off Stalker | 42 → 20 | Specimen Zero | 522 → 209 | 459 → 181 |
| Suppressing Gunner | 43 → 19 | The Foreman | 803 → 535 | 1135 → 800 |
| Mortar Sentry | 60 → 8 | The Retriever | 527 → 409 | 614 → 542 |
| Crowd Slammer (2 players) | 60 → 10 | | | |

- **A Riot Guard or a Braced Brute alone hardly hurts anyone** (10 or less a minute, old or new). The Riot Guard matters for what it covers: two Spitters behind one last 4.9 s instead of 7.2.
- Pools and bursts on the floor, mostly from Spitters and Bloaters, were a third of all damage the old bots took on Ascension 5.

## How much too easy? A first look
Good player alone on Hard (95%), average on Normal (75%); 50 runs each, ±8 to 13, on other seeds than the table above.

| Change | Hard | Normal |
|---|---|---|
| Enemy health +50% | 80 | - |
| Enemy health and attacks +30% / +20% | 74 | 66 |
| Money −20% / −40% | 92 / 80 | - |
| Money −30% | - | 62 |

None of these brings Hard near 55%. It would take bigger steps, several together, or a limit on stacking (not tried).

## Recommended
| Target | Now | Proposed | Metric that confirms it |
|---|---|---|---|
| The ladder's numbers | tuned to bots that don't shop | **wait for about ten recorded runs by the user**, then set each step again (Q-261) | the user's own results sit between the average and the good bot |
| Item stacking | the same item any number of times | look at it in the item verdicts (Issue 13) before touching enemies | items a run on Hard; share of power from third and later copies |
| Team size | 3 and 4 players win more | re-level `budgetByPlayers` with the same change | all team sizes within ±8 |
| Every later report | `greedy-dps`, old bots | `sensible` with the new bots | - |

## Limits
- **Bots compare well and predict badly.** These percentages are not what people will win.
- The sensible shopper knows prices, not true values, and never makes a bad mistake. A new player will shop worse, so Easy is probably harder than shown.
- Bots don't lead Claw's charges away from eggs on purpose, and don't plan around a teammate's build.
- Reports before this one used the old bots. Their comparisons between weapons lean toward aimed ones.

## Run it again
```
bash docs/balance/tools/bots-v2/ladder.sh <evolve-runner.exe> game/content <out dir> "" 10 100
python docs/balance/tools/bots-v2/table.py <out dir> [<other out dir>]
```
`taken.py` shows damage by source from `--telemetry` folders. Add `-v1` as the fourth argument and `SHOP=greedy-dps` for the old bots.
