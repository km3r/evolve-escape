# Two open findings: the Lockdown AI, and stacked items (2027-01-01)

Status: Report, bot fault fixed, no content changed · Owner: balance-analyst · Last updated: 2027-01-01 · Follows: `2027-01-01-bot-fixes.md`

## Result
1. **Much of the Lockdown AI's toll is a bot fault, not the boss.** Below a set health, bots back away for the rest of the fight and never return to the terminals, so the core stays shut. Without that habit, new players win the fight 86% of the time instead of 60% (Normal), and average players 86% instead of 71% (Hard).
2. **Fixed the same day, and the ladder measured again.** Alone on Normal, a new player goes from 25 to 59% and an average one from 75 to 94%. The new table is in `2027-01-01-bot-fixes.md`.
3. **What is left is a test of dodging, not of builds.** A good player wins it 96 to 99% of the time with the very same builds.
4. **Stacked copies are not what makes good players strong on Hard.** With at most one of each item they win as often (85%). Having many items matters; having them twice doesn't.

**Recommendation:** leave the boss alone. With fixed bots it costs new and average players 1 in 6 on Normal and 1 in 7 on Hard, which suits a biome boss. Judge it in the recorded runs.

Bots compare well but predict people badly; these are solo runs.

## The Lockdown AI (wave 7)
Method: real runs up to wave 7, then every build that got there fights the boss again with one thing changed. 422 builds (average, Hard) and 386 (new, Normal), all 13 characters, ±5 points.

| Changed | Average, Hard | New, Normal |
|---|---|---|
| **Nothing** | **71** | **60** |
| Never backs away when hurt | **86** | **86** |
| Backs away only under 20% health (now: 40% and 50%) | 81 | 81 |
| Dodges like a good player | 83 | 82 |
| Aims by hand like a good player | 79 | 77 |
| Never backs away *and* dodges like a good player | 95 | 97 |
| Everything like a good player, same build | 96 | 99 |
| Sweep laser does no damage | 87 | 86 |
| Purge ring does no damage | 86 | 81 |
| Live floor does no damage | 72 | 63 |
| A fifth of the small enemies | 68 | 56 |
| Core health -25% | 76 | 71 |
| All boss damage -25% | 81 | 72 |
| Core open 10 s instead of 7 | 72 | 64 |
| No spare life / one / two | 66 / 79 / 88 | 53 / 68 / 79 |

Why it ends runs (200 more runs a level, with telemetry):
- **It costs a full health bar.** Players lose 0.8 to 1.0 bars in the fight; the waves before it, the Warden apart, cost 0.0 to 0.4. Few small enemies means few heals.
- **Winners and losers take damage equally fast** (0.7 to 0.8 bars a minute). Losers deal half the damage (50 against 97 a second on Hard), so their fight lasts twice as long and they run out of health first.
- **The spare life is often gone.** About 6 in 10 arrive without it.
- The sweep laser and the purge ring do nearly all the harm. Live floor, small enemies and the length of the open core hardly matter.

### Whole runs without the habit
One player, same 150 seeds as the ladder. Share won, and share of those reaching wave 7 who lose there.

| Cell | As is | Backs away under 20% | Never |
|---|---|---|---|
| Normal, new | 25 (51) | 42 (32) | **59** (16) |
| Normal, average | 75 (19) | 91 (3) | **94** (1) |
| Hard, new | 3 (68) | 9 (46) | **10** (38) |
| Hard, average | 41 (34) | 42 (18) | **50** (14) |
| Hard, good | 90 (2) | 95 (1) | **95** (0) |
| Ascension 5, average | 14 (28) | 13 (15) | **21** (16) |
| Ascension 5, good | 73 (7) | 73 (2) | **75** (3) |

- **How people behave lies somewhere between.** They do step back when hurt, but they go back in, because health doesn't return by waiting.
- The QA session found the same fault on its own: bots waiting up to 97 s outside Hold zones, nests and terminals.
- The older `-v1` bots have it too, so **every earlier result for new and average players leans low**.
- Good players hardly change, so the hunter and broken-build results stand.

### The fix (`StaysInTheFight`)
A hurt bot now backs off only from what is close to it, and never from a Hold zone, nest or terminal that still needs it. New, average and good bots have it; `Perfect` and the `-v1` bots stay as they were.

| | Before | After |
|---|---|---|
| Hold, nest and Lockdown AI waves with the bot kept at 20% health: finished, of 6 each | 0 / 0 / 0 | 6 / 6 / 6 |
| Lockdown AI fight won: average, Hard (366 builds) | 68% | **86%** |
| Lockdown AI fight won: new, Normal (328 builds) | 53% | **82%** |
| Runs that stall, new player on Easy, of 100 | 4 | 1 |

- **Still a test of dodging:** fixed bots that dodge like a good player win 94% on both, and either the sweep laser or the purge ring without damage gives 91 to 97%.
- **Some stalls are left:** 34 in about 23,700 runs, all at the Lockdown AI's terminals. They end by themselves.

### What to do
1. **If the boss stands out in recorded runs**, the knobs that work are the sweep laser's and purge ring's damage, or a spare life handed back before the fight. Core health helps less; the open time doesn't help.
2. **Watch in the recorded runs** how often people are hit by the purge ring. Dashing through it is easy to learn, and bots may be too bad at it.

## Stacked copies on Hard (good player)
An ordinary finished Hard build holds **64 items, 40 different**: 23 extra copies, mostly Black Budget (+4.1), Lead Apron (+2.6), Riot Vest (+2.5), Hollow Needles (+2.3) and Scope Shard (+2.2).

| Finished build | Items | Strength (as tough enemies as the full build = 1) |
|---|---|---|
| Extra copies taken away, one of each kept | 40 | 0.48 (0.44 to 0.52) |
| **As many taken away, picked at random** | 40 | **0.49** (0.46 to 0.53) |
| No items at all | 0 | 0.20 (0.19 to 0.22) |
| Shopped with at most 1 of each | 49 | 0.75 (0.68 to 0.82) |
| Shopped with at most 2 of each | 58 | 0.92 (0.84 to 1.01) |
| Shopped with at most 3 of each | 62 | 1.01 (0.94 to 1.10) |

| Whole runs won, most copies bought | Any | 3 | 2 | 1 |
|---|---|---|---|---|
| Hard, 390 runs, ±4 | 85 | 85 | 85 | 85 |
| Ascension 5, 390 runs, ±5 | 68 | 68 | 68 | 69 |

- **A second copy is worth what any other item is worth.** Losing the copies costs as much as losing the same number of random items.
- **Items together are worth five times the toughness.** The strength comes from money turning into some 60 items, not from a few stacked ones.
- **It doesn't decide runs**, because those are decided in biome 1, before stacks exist.
- With the limit at 1, winners still end with 6 extra copies instead of 16: some items come free.

**Recommendation:** no copy limits for balance's sake. If Hard must get harder for good players, look at how much money reaches the last biome, or at how tough that biome is.

## Run it again
```
dotnet run --project docs/balance/tools/bots-v2/one-change -c Release -- boss game/content hard human-normal docs/balance/tools/bots-v2/one-change/boss.variants 780 8
dotnet run --project docs/balance/tools/bots-v2/one-change -c Release -- stack game/content hard 130 8
dotnet run --project docs/balance/tools/bots-v2/one-change -c Release -- caps game/content hard 390 8
```
Whole runs: `sweep` cells with `knobs=RetreatBelowHp=0`.
