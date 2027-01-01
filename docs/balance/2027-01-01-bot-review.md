# Bot review: accuracy and speed (2027-01-01)

Status: Report, nothing built yet · Owner: balance-analyst · Last updated: 2027-01-01 · Follows: `2027-01-01-smarter-bots.md` · Decision needed: Q-262

## Result
1. **Runs are decided in the first biome.** On Normal, an average bot that beats the Lockdown AI wins 99% of the time. Extra biomes add length, not danger.
2. **Bots still undersell melee builds.** They stand too far away: 20% of Hard runs won, 39% when told to step in.
3. **How often a player aims by hand and watches the floor matters far more than reaction time.** Those two are what we need from real runs.
4. **Sweeps can be made much faster** without changing a single game: about half of an average player's cell is start-up that could be paid once.

## Every player on every step (one player, sensible shopper, 100 runs, ±1 to 10)
| Step | New | Average | Good |
|---|---|---|---|
| Easy | 76 | 100 | 100 |
| Normal | 33 | 75 | 99 |
| Hard | 5 | 36 | 95 |
| Ascension 1 | 2 | 30 | 92 |
| Ascension 2 | - | 27 | 86 |
| Ascension 3 | - | 19 | 88 |
| Ascension 4 | - | 20 | 83 |
| Ascension 5 | - | 15 | 70 |

Each column falls as it should. The old targets looked odd because each step used a different player.

## Where runs are decided
Runs out of 100 that get past each point. The Lockdown AI is wave 7; "Biome 2" is its final boss, wave 14.

| Step, player | 6 waves | Lockdown AI | Biome 2 | Win | Losses inside biome 1 |
|---|---|---|---|---|---|
| Normal, new | 72 | 36 | 33 | 33 | 95% |
| Normal, average | 97 | 76 | 75 | 75 | 96% |
| Hard, average | 68 | 43 | 36 | 36 | 89% |
| Ascension 3, average | 45 | 32 | 20 | 19 | 83% |
| Ascension 5, average | 37 | 25 | 16 | 15 | 88% |
| Ascension 5, good | 88 | 81 | 70 | 70 | 63% |

The Lockdown AI alone ends half of a new player's Normal runs that reach it. After it, builds grow faster than the enemies do. This is a bot result: check it against real runs before changing anything.

## Accuracy: what to fix
| # | Problem | Evidence | Fix | Size |
|---|---|---|---|---|
| A1 | Melee builds played from too far | melee-only shop, Breaker: Hard, average 20 → 39; A5, good 82 → 89 (within error) | `BrawlShare = 0.5` on the three profiles | S |
| A2 | Everyone shops equally well | average player, random choices instead: Normal 75 → 49, Hard 36 → 11 | a shopping skill per level: a share of choices made at random | S |
| A3 | Teams are always four equals | Normal, two players: new + new 21, new + good 90 | add one mixed team to every sweep | S |
| A4 | Ratings near 100% show nothing | aimed-only shop on Hard, good player: 100 | rate weapons where wins are near half: average on Hard, good on A5 | S |
| A5 | Human limits are guesses | table below | Issue 8, recording hand aim and damage from warned attacks first | M |

Damage-first shopping (`greedy-dps`) is worse than random for an average player on Hard (1 against 11): it buys no defence. Retire it from reports.

**Which limits matter** (average player, Hard, one change at a time, 120 runs, ±9, base 36):

| Change | Won |
|---|---|
| Watches the floor 70% of the time, not 35% | 55 |
| Aims by hand 70% of the time, not 35% | 51 |
| Dodges 90% of what it sees, not 40 to 55% | 47 |
| Dashes out 80% of the time, not 35% | 43 |
| Aim error 3°, not 7° | 41 |
| Reacts in 0.17 s / 0.5 s, not 0.33 s | 38 / 31 |

## Speed: what to fix
| # | Change | Measured or estimated | Same games? |
|---|---|---|---|
| S1 | One process for a whole sweep | measured: each cell pays about 6 s of start-up and warm-up; that is half of a 100-run average cell, a third of a good one | yes |
| S2 | Stop a cell once it is clearly above or below its target | simulated: 52 runs instead of 150 at 20 points off, 110 at 10; false alarm 5.5% | yes, fewer |
| S3 | Remember stat values until something changes | prototype: 400 runs 27.9 → 23.2 s (−17%); 100 runs −12%; teams of four −10 to 12%. 140 runs compared, all identical | yes |
| S4 | Cheaper path maps | 12% of solo time for enemies, 5% for bots; saving not measured | must be |

S3 also makes the game itself cheaper, which helps handhelds.

**Tried, no use:** turning off .NET's tiered compilation (faster in short tests, 20 to 40% slower in full sweeps), server memory mode, bigger memory blocks. Bots thinking less often could save 5 to 8% at most. More than 8 jobs helps little on 8 cores. Waves cleared is no better than wins at telling two setups apart.

## Limits
- The melee test used one character and one shop. Team effects of A1 and A2 are not measured.
- The timings are from one PC and vary by about 5%.
