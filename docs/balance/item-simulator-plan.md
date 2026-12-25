# Item simulator plan

Status: Proposed · Owner: balance-analyst (build: tech-architect) · Last updated: 2026-12-22

How we get item numbers from measurements before any new item ships. Items: `docs/design/content/item-expansion.md` (Q-185). Brief: `docs/plan/item-design-session.md`.

> **Built 2026-12-22** as `evolve-runner lab` (user: "make the bots help realistically balance the items … combos, broken combos, fair cost, and feeling of building out a build"). First results: [2026-12-22-item-lab.md](2026-12-22-item-lab.md). Changes from the plan: one gauntlet score instead of separate damage and HP measures, a combo screen, a broken-build hunter, and run-feel measures. Not done: item worth in 2–4 player teams, prices after Biome 1.

## What today's simulator can and can't do (measured 2026-12-22, `n1`)

| Question | Finding |
|---|---|
| Do bots buy items? | **Barely.** Solo average bots, 200 Biome 1 runs per style: 0.4 items per run (damage-first), **0** (tag-focused), **0** (fusion-seeking). Skilled solo, 100 runs: 1.1. Average 4P teams, 40 runs: 7.5 per team |
| Why? | `greedy-dps` only scores plain damage, attack speed and crit bonuses, so of today's shop it can only buy the 4 family chips. It ignores downsides and every item with a rule. `tag-focused` looks for tags our items don't have. `fusion-seeking` skips items |
| Can a free item's effect be seen? | **Yes.** Three free Riot Vests at the start, same 200 seeds: wins +9 points (± 2). One Ricochet Rounds (+1 ± 1) and three Surgical Steels (+0.5 ± 1) are inside the noise |
| Is winning a good enough measure? | **No.** Average solo bots win 0.5% of Biome 1 (skilled 25%, average 4P 27.5%), so most items can't move it. We need finer measures |
| Is "waves cleared" usable? | **No, it's wrong.** `BotRunner` counts wave-end events and reports up to 15 in a run of 7 waves. Win rates don't use it |
| Do bots use what items reward? | **Partly.** Average bots aim by hand 35% of the time. Bots only dash to cross boss beams, so a dash item would measure as nearly worthless |
| Can candidates be tried safely? | Almost: content already loads in packs, but there is no way to load a test pack from the command line |
| Is it fast enough? | **Yes.** 600 solo runs took under 40 s here. All 18 candidates on 4 builds at 300 seeds is roughly 25 minutes solo (estimate) |

## What to build

| Step | Build | Answers |
|---|---|---|
| **1. Trustworthy measures** | Fix the wave count. Record per player: damage per second, HP lost per minute, time alive, money in and left at every break, each item bought and when | "Did this item do anything?" |
| **2. Item trial** | `evolve-runner items`: the same seeds with and without an item, on set builds. Tries 1 and 3 copies, and the pairs listed as risks. Candidates live in a test pack (`item-lab`) that the game never loads | What an item is worth on each build, per 20 currency |
| **3. Bots that use items** | A buyer that values every item from step 2, including downsides. Two play styles: one that aims by hand most of the time, one that dashes often. Existing bots stay as they are, so old results still compare | Pick rate, and win rate when picked |
| **4. Shop check** | The shop probe as a runner command, on the real shop rules including steering: useful cards per shop, money left per wave, how often each item is offered and bought | Does the bigger pool fix "nothing to buy"? |

**Set builds for step 2:** aimed firearms, auto and tech, melee tank, mixed elements; each as it looks after wave 3, when the slots fill up. The 1P numbers set the price; 2P, 3P and 4P checks catch items that are only good, or too good, in a team.

**Not building:** steering in `ShopOddsModel`. The real shop is fast enough to measure directly, so a second copy of its rules would only drift.

## Pass marks for an item (proposal)

| Check | Pass |
|---|---|
| Value for its price | within ±30% of the middle item on at least one build |
| Not automatic | bought in under 60% of the shops that offer it and can afford it |
| Not dead | bought in over 15% of them |
| Trade-offs are real | an item with a downside is worse than nothing on at least one build |
| Stacks | a third copy is worth no more than the first |
| Team size | value at 4P within half to double its 1P value |

Shop targets stay as in the playtest debrief: under 20% of shops after wave 4 with at most one useful card, and a median under 59 currency left after wave 6.

## What it won't tell us
- **Whether an item is fun or its card is clear.** That needs playtests.
- **Late-run prices.** Only Biome 1 (7 waves) exists, so an expensive item like Black Budget can only be estimated for waves 8–18.
- **Exact human value.** Bots rank items against each other; they don't predict your win rate.

## Guard rails
- The recorded test run (`game/tools/golden-hash.txt`) must not change: new measures only read the run, and new bot behaviour is off for existing bots.
- Every new command gets tests and a line in `game/README.md`.

## Review notes
