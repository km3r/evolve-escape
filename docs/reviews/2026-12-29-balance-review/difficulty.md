# Difficulty: biome flow and the ladder

Status: Draft · Owner: difficulty-designer · Last updated: 2026-12-29

## Verdict
- **Today's Normal is a wall, then a rest.** Average bots win 0, 4, 10 and 16% of full runs with 1, 2, 3 and 4 players. Every one of those losses is in Biomes 1 and 2.
- **The new set levels the player counts and spreads the losses.** Normal (two biomes, no serums, implants or fusion): **43, 30, 41 and 38%** for 1 to 4 players. Easy: beginners **55 to 62%**, average bots 95% and up.
- **Tools change the balance more than any enemy number.** Without mutations, teams of four fall apart where solo doesn't, so each step needs its own team values. That needs one small field per step (below).
- **Hard to A3 are ready as numbers, not as steps.** What makes them different is enemies, boss moves and rules that aren't built yet.
- **The last boss is too safe for good players**, even with 50% harder hits. It needs the moves in `bosses.md`, not more numbers.

## How I measured
- Whole runs with each step's own length and tools. 200 runs a cell on Normal and for beginners on Easy (about ±7 points), 100 to 150 elsewhere (±8 to 10).
- **Win = the last boss is beaten.** A boss that leaves at the time limit doesn't count.
- **Average** = `human-normal`, **beginner** = `novice`, **good** = `skilled` (aims perfectly, so it flatters good players). Bots can't judge feel.
- Closing serums and implants needs code, so I used a **private copy of the runner** in `game/build/balance/difficulty/src` (not in git; nothing in `game/sim` or `game/tools` changed). With it, even levels and the pick before wave 1 give 1 of 3 free items, as in `systems.md`. The copy plays unchanged content exactly like the real runner (same end state on 6 seeds).
- Weapon buffs 2 to 4 of `builds.md` are in every "after" number. The character changes are not.

## 1. Biome flow on Normal: before and after
Health bars lost per player and wave, average bots. In brackets: share of the runs that saw the wave and ended there. Before = today's game with every tool, full run. After = Normal's own two biomes and tools.

| Wave | Before 1P | 2P | 3P | 4P | After 1P | 2P | 3P | 4P |
|---|---|---|---|---|---|---|---|---|
| 1 Survive | 0.24 | 0.08 | 0.06 | 0.05 | 0.06 | 0.04 | 0.05 | 0.06 |
| 2 Purge | 0.31 | 0.15 | 0.11 | 0.11 | 0.12 | 0.13 | 0.09 | 0.07 |
| 3 Choice 1 | 0.64 (19%) | 0.22 (1%) | 0.22 (1%) | 0.16 | 0.27 (2%) | 0.14 (1%) | 0.17 | 0.15 |
| 4 Warden | 0.97 (22%) | 0.78 (19%) | 0.70 (8%) | 0.61 (3%) | 0.65 | 0.58 (7%) | 0.64 (3%) | 0.63 (3%) |
| 5 Hold | 0.98 (**62%**) | 0.45 (13%) | 0.38 (9%) | 0.25 (2%) | 0.37 (2%) | 0.31 (6%) | 0.31 (6%) | 0.22 (1%) |
| 6 Choice 2 | 0.70 (40%) | 0.42 (12%) | 0.29 (4%) | 0.21 (2%) | 0.46 (6%) | 0.21 (3%) | 0.17 (2%) | 0.15 (1%) |
| 7 **Lockdown AI** | 1.26 (52%) | 1.08 (36%) | 0.93 (22%) | 0.89 (12%) | 0.97 (13%) | 0.77 (18%) | 0.77 (12%) | 0.86 (18%) |
| 8 Survive | 0.81 | 0.56 (5%) | 0.46 (2%) | 0.42 | 0.59 | 0.48 (1%) | 0.56 (4%) | 0.57 (4%) |
| 9 Purge | 0.52 | 0.31 (1%) | 0.30 (2%) | 0.31 (1%) | 0.26 | 0.31 (2%) | 0.26 (1%) | 0.25 |
| 10 Choice 1 | 0.99 (14%) | 0.82 (15%) | 0.63 (13%) | 0.60 (7%) | 0.82 (8%) | 0.57 (7%) | 0.60 (9%) | 0.63 (8%) |
| 11 Brood | 1.80 (67%) | 1.38 (**60%**) | 1.05 (29%) | 1.00 (27%) | 1.28 (12%) | 0.87 (18%) | 0.87 (14%) | 0.89 (21%) |
| 12 Hold | 2.04 (75%) | 1.45 (40%) | 1.21 (32%) | 1.16 (26%) | 0.51 (5%) | 0.47 (5%) | 0.42 (3%) | 0.29 |
| 13 Choice 2 | 0.57 | 0.58 | 0.40 (8%) | 0.32 (2%) | 0.98 (16%) | 0.67 (14%) | 0.50 (7%) | 0.45 (5%) |
| 14 **Specimen Zero** | - | 1.86 (40%) | 1.47 (57%) | 1.58 (**59%**) | 1.38 (17%) | 1.02 (29%) | 1.15 (24%) | 1.24 (28%) |

- **Spikes gone:** the solo Hold in wave 5, the Brood, the Biome 2 Hold. Bosses are the peaks again.
- **Biome 1 then loses 20 to 30% of Normal runs, Biome 2 another 36 to 41%.** Of the losses in Biome 1, about half are to the Lockdown AI. Average bots go from about 95% there on Easy to 70–80% on Normal: a step, not a wall.
- **Lockdown at choice 1** (average, solo): won 31 of 67 → 63 of 67.
- **Still open:** wave 9 is a dip (the bots end a Purge faster when more comes). Solo loses about half of the Nest waves in Biome 2; that costs the prize, not the run.
- **Today's Biome 3 in the full kit** cost average teams of three and four 0.2 to 0.6 bars a wave before the last boss. Its waves now send about 1.6 times as many enemies alone and 2 times with four, before the step's own row.

## 2. Targets and results per step
| Step | Target | Measured 1P / 2P / 3P / 4P | Other checks |
|---|---|---|---|
| **Easy** | beginner 2 in 3, average 9 in 10 | beginner 62 / 58 / 61 / 55%; average 95 / – / – / 97% (2P and 3P not run on this row) | random buyers, average: 83% / 91% |
| **Normal** | average 1 in 3 | average **43 / 30 / 41 / 38%** | good: 96 / 90%. Random buyers: 50 / 53% |
| **Hard** | good 55%, average 1 in 10 | good **64 / 59 / 59 / 63%** | average 6 / 3% (1P / 4P). Random buyers, on a slightly harder row: 80 / 92% |
| **A1** serums | good 50% | good **67 / 44 / 54 / 49%** | |
| **A2** implants | good 47% | good 65 / 67 / 62 / 52% | |
| **A3** fusion | good 45% | good **56 / 57 / 59 / 57%** | average 1 / 0%. Random buyers: 65 / 80% |
| **A4** | good 35% | estimate | A3 with only the shorter warnings: 50 / 42% |
| **A5** | good 25% | estimate | |

- **Hard to A3 are measured without their new enemies and moves.** The gap to the target is what those may cost: up to about 15 points a step (my estimate, not measured).
- **Not level yet:** Normal with two players (30%, against 43% alone) and A1 with two (44%, against 67% alone). Everything else is within about 10 points. Lower `budgetByPlayers` for 2P a little on both and re-measure; I haven't tested a value.
- **The numbers alone don't climb from Hard to A3** (about 61, 54, 62, 57%). New tools and more enemies cancel out, so the new threats must make the step.
- **The jump from Normal to Hard is the biggest on the ladder.** Average bots don't improve; people do. Watch how many groups stop there.
- **Bots that buy at random win more than bots that buy the most damage** (they buy armor and healing). A person is somewhere between, so real wins may sit above my numbers.
- **Free items matter:** with stat picks instead, Normal alone falls from 43% to 14%, four players from 38% to 9%, and good bots alone on Hard from about 65% to 22% (on a slightly harder row). If you choose stat picks, Normal and Hard need lower rows.

## 3. The threats of Hard to A5
At most three new things a step, matched to the tool it opens. Items marked ★ are in `enemies.md` or `bosses.md`; none are built. No step is only more health or damage.

| Step | New tool | New threats | What the player reads | What the tool answers |
|---|---|---|---|---|
| **Hard** | - (third biome) | 1. Biome 3. 2. Tracker Guard ★. 3. One changed move per boss ★ (twin laser, longer chains …) | "The full escape. Guards aim where you are going, and bosses have learned." | nothing new: you turn, stop and dash |
| **A1** | serums, strain sets | 1. Rallying elite ★. 2. Double-lob Spitter ★ | "Elites hurry the pack along. Break the pack." | sets that hit groups: burning enemies explode, frozen ones turn Brittle |
| **A2** | implants | 1. Double Lunger ★. 2. Cut-off Stalkers ★ | "Attacks come in twos, and Stalkers cut you off." | implants that dash, jump and protect |
| **A3** | fusion | 1. Riot Guard ★. 2. Braced Brute ★. 3. Mortar Sentry ★ | "Shields, armor and mortars. Small guns won't do." | fused weapons that pierce, lob or hit hard |
| **A4** | - | 1. One big change per boss ★ (live fence, both hands …). 2. Sapper ★. 3. Elites carry two traits | "Bosses change the room. Elites carry two traits." | the whole build |
| **A5** | - | 1. Warnings 15% shorter, never under 24 frames. 2. Slammers pick pairs ★. | "Everything is faster, and Slammers aim between you." | the team |

- **As built (Q-239, Q-240):** the threats start on Normal and are spread differently from this table; no friendly fire on any step. See `docs/design/difficulty.md`.
- **Old enemies come back** (Guards in Biome 3, Bloaters in Biomes 2 and 3) is data only and can fill Hard until Tracker Guard exists.
- **Measured for later:** A3 with 15% shorter warnings cost good bots 6 points alone and 15 with four, so they are a real step; healing 25% instead of 35% between waves changed nothing (54 / 57%); one shop card fewer changed nothing (56 / 54%). Neither is worth a step.
- **Left for A6 and up:** Leaking Bloater, a branch vote with extra trouble, less healing, fewer shop cards.
- **New systems, one per step** is also the order a new player meets them in. Two more I would hold back on Easy: the Exchange and the Special shop (from Normal). Judgment.

## 4. Close-up melee in groups
Four brawler bots, 100 runs a cell.

| Team | Today | A3, new set | Normal, new set | A3 with 1 armor per melee weapon instead of 2 |
|---|---|---|---|---|
| Four Baselines | 44% (`characters.md`) | 5% | 71% | 2% |
| Four Bulwarks | 94% (`characters.md`) | 61% | 94% | 50% (Normal: 97%) |
| Bulwark and Breaker up close, two others at range | 83% | 43% | 95% | not run |

- **Still far too safe.** The same average bots at range win 0% on A3 and 38% on Normal; up close, Bulwarks win 61% and 94%.
- **It needs its own fix, and armor isn't it:** half the armor per melee weapon moved Bulwarks from 61 to 50% on A3 (within the error) and not at all on Normal.
- **Next suspect:** any push of 0.5 u cancels any attack (`enemies.md`). I couldn't test that with data. Braced enemies (push under 1.5 u doesn't cancel) should come before any melee cut, on every step and not only A3.

## 5. What is shared and what is per step
- **Shared by every step:** wave files, boss stats, healing, revives. Tuned so a full kit has something to push against.
- **Per step, in its difficulty row:** seven numbers, two of them new. `budgetByPlayers` levels the team size and `budgetByBiome` makes a step climb. Money and XP per kill are divided by all three budget values, so income doesn't change.

| Row | budget | by players 1 / 2 / 3 / 4 | by biome 1 / 2 / 3 | enemy damage | boss HP | objective HP | other |
|---|---|---|---|---|---|---|---|
| Easy | 0.7 | 1 / 1 / 0.95 / 0.88 | 1 | 0.85 | 0.8 | 0.8 | as today: slower warnings, +1 revive, more healing drops |
| Normal | 0.9 | 1 / 0.97 / 0.86 / 0.8 | 1 / 1.05 | 0.95 | 0.9 | 0.75 | |
| Hard | 1.0 | 1 / 0.97 / 0.97 / 0.85 | 1 / 1.15 / 1.3 | 1.05 | 1 (was 1.5) | 0.85 (was 1.2) | elites as today |
| A1 | 1.15 | 1 / 0.92 / 0.9 / 0.87 | 1 / 1.05 / 1.15 | 1.1 | 1 | 1 | elites as Hard |
| A2 | 1.4 | 1 / 0.95 / 0.92 / 0.88 | 1 / 1.25 / 1.35 | 1.1 | 1 | 1 | elites as Hard |
| A3 | 1.45 | 1 / 0.95 / 0.97 / 0.88 | 1 / 1.35 / 1.6 | 1.1 | 1 | 1 | elites as Hard |
| A4, A5 | as A3 | | | | | | rules and enemies above |

### Shared values (`game/content/base`, old → new)
Every value, line by line: `game/build/balance/difficulty/diff-s8.txt`.

| File, field | Old → new |
|---|---|
| Every wave, `playerMultiplier` where it is 1 / 1.4 / 1.75 / 2.1 | **0.7 / 1.2 / 1.95 / 2.7** |
| … lower alone | `brood` 0.4 · `warden-unit`, `lockdown-ai`, `checkpoint-lockdown-hardened` 0.5 · `checkpoint-hold`, `freight-escape`, `labs-hold` 0.55 · `checkpoint-lockdown`, `labs-escape`, `labs-nest`, `labs-nest-hard` 0.6 |
| `labs-hold` for teams | 1.2 / 1.75 / 2.2 |
| Biome 3 waves, `playerMultiplier` | `lift-ascend` 0.7 / 1.2 / 2.0 / 3.0 · `lift-ascend-c1`, `lift-ascend-hard` 0.7 / 1.6 / 2.4 / 3.4 · `lift-hold` 0.7 / 1.8 / 3.2 / 4.8 · `lift-purge` 0.7 / 1.8 / 2.6 / 3.6 · `lift-escape` 0.7 / 1.6 / 2.3 / 3.2 · `lift-hunt` 0.7 / 1.7 / 2.5 / 3.2 · `dock-hunt` 0.7 / 1.6 / 2.5 / 3.2 · `lift-clamps`, `foreman`, `retriever`: only 1P → 0.7 |
| Purge `quota` alone | `cellblock-purge` 48 → 34 · `labs-purge` 96 → 67 · `lift-purge` 300 → 210 |
| `vents` / `hpMultiplier` | `checkpoint-lockdown` [2,3,4,4] / [1,2.4,3.15,3.9] · `-hardened` [3,4,5,5] / [1,2.13,2.8,3.47] · `labs-nest` [2,3,4,4] / [1,2.4,3.15,3.9] · `labs-nest-hard` [3,4,5,5] / [1,2.4,3.47,4.5] |
| Biome 2 `rate` | `labs-hold` 12.99 → 7.9 · `labs-nest` 14.36 → 12.2 · `labs-purge` 13.3 → 16.6 · `labs-hunt` 9.36 → 10.3 · `labs-hunt-hard` 13 → 14.3 · `labs-escape` 20.45 → 22.5 · `brood` 11 → 8 |
| Biome 2 `threat` | `labs-survive` 252 → 277 · `labs-survive-c1` 525 → 320 |
| Biome 3 `rate` | `lift-ascend` 10 → 22.6 · `lift-purge` 17 → 39.6 · `lift-ascend-c1` 12 → 25.3 · `lift-clamps` 12 → 29.7 · `lift-hunt` 12 → 28 · `lift-hold` 10 → 23.3 · `lift-ascend-hard` 15 → 31.7 · `lift-escape` 22 → 43.3 · `dock-hunt` 18 → 41.9 · `foreman` 8 → 10.4 · `retriever` 3 → 4.5 |
| `checkpoint-lockdown-hardened` | Sniper and Brute only from Hard (`fromDifficulty`) |
| `brood` `pauseScale.byUp` | [1,1,1,0.9] → [1.4,1.2,1,0.9] |
| `warden-unit` | HP 2,400 → 2,200, by players 1/1.9/3.1/4.6; damage × 0.75 |
| `lockdown-core` | HP 4,500 → 3,500, by players 1/2/3.6/5.6; damage × 0.7 |
| `brood-claw`, `brood-maw` | HP 5,800 → 4,400 and 5,400 → 4,100, by players 1/1.5/2.2/3.1; damage × 0.65 |
| `specimen-zero` | HP 30,000 → 22,000, by players 1/1.75/3/4.7; damage × 0.65; `gapFrames` 30/24/18 → 48/42/36 |
| `foreman` / `retriever-claw`, `-head` | damage × 1.3 / × 1.5 |
| `acid-pool`, `spore-vent` `enemyMultiplier` | none → 3 |
| `combat.json` | `reviveCharges` [1,2,3,4] → **[2,2,3,4]** · `secondWind.hpFraction` 0.5 → 0.75 |
| `progression.json` | `xpMultiplier` 1.4/0.83/0.51/0.37 · `currencyMultiplier` 1.4/1.67/1.54/1.48 |
| `runs/*.json` | `waveEndHealFraction` 0.25 → 0.35 |

### What I did with the other reviews' numbers
| Proposal | Result |
|---|---|
| Two vents alone, team total kept; three in the hardened one | **kept** |
| `labs-survive-c1` 525 → 320 | **kept**: it now costs less than the Hunt alone (0.52 against 0.60 bars) |
| `labs-hold` 9.5 | **lower, 7.9**: at 8.8, teams still failed it 16 to 24% of the time |
| Hold without Mender or Hive Node | **rejected**: good solo bots won 34 of 103 before, and 32, 29 and 33 without them. It is the amount |
| Brood pauses and adds | **kept, pauses a bit longer** (1.4 / 1.2), and its hits had to come down too |
| Floor hurts enemies × 3 | **kept, watch it:** 14 to 28% of Biome 2 kills alone on Normal, over the 8 to 15% aimed for, and they pay nothing. Next try: 2 |
| Biome 3 boss damage +20 to 25% | **raised** to +30% and +50%: good bots still lose under half a bar to the last boss and almost never the run |
| Damage field per wave | **not needed now**: amount and boss hits were enough |
| Sniper and Brute only from Hard in the hardened Lockdown | **kept**. My copy left them out on every step, so Hard and up are a little easier here than they will be |

## 6. Changes
| # | Change | Why (evidence) | Kind | Size | Risk |
|---|---|---|---|---|---|
| 1 | Shared wave and boss values above, in one go | Normal 0/4/10/16% today; spikes in waves 5, 11, 12, 14 | obvious number, but only as a set with 2 and 3 | M | golden hash and tests change; "Normal is neutral" no longer holds |
| 2 | Difficulty rows for all steps, with new fields `budgetByPlayers` and `budgetByBiome` | four players won 0% where solo won 15% on the same row without mutations | new build work (small, worked in my copy) | S | |
| 3 | Closed tools per step (`systems.md` 3): even levels are hard-coded as mutation picks | an empty offer blocks every later pick | new build work | M | |
| 4 | **Second revive charge alone, back up at 75% health** | solo has no friends to stand it up; today it ends in Biome 1 | needs the user's choice (changes Q-038, Q-061) | S | runs alone get longer |
| 5 | Healing between waves 25 → 35% | helps those who get hit, hardly those who don't | needs the user's choice | S | |
| 6 | Threats for Hard, then A1 to A5 as in section 3 | steps must differ by more than amounts | new build work, user picks | L | re-measure each step when its threats land |
| 7 | Close-up melee: small pushes no longer cancel the attacks of big enemies, on every step; measure four Bulwarks again | section 4 | needs the user's choice | S | melee alone must not fall under guns |
| 8 | Retriever moves from `bosses.md` 9 before more damage | last boss stops almost no good run | new build work | S | |
| 9 | The Retriever's slam (28 → 42): check it reads as fair | biggest hit in the game | playtest | S | |

**Playtest should confirm:** wins per step and player count; waves where runs end (none over a third of all losses outside bosses); how many groups that beat Normal give up on Hard; whether solo players notice the second revive.

Raw output: `game/build/balance/difficulty/out/` (`s7-*` for Easy, Normal and the extras, `s6-*` for A2 and A3, `s8-*` for Hard, A1 and A3 with three players; `base-*` is today). Rows ready to paste: `final/difficulties-s8.json` there.
