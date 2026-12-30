# Characters: balance review (2026-12-29)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-29

## Verdict
- **Too strong:** Breaker. It wins about twice as often as Baseline in a team and three times as often alone. Meltdown and Bulwark are high too, mostly alone.
- **Too weak:** Cryo Failure (never better than Baseline) and Swarm Host alone.
- **No reason to be picked:** Cryo Failure anywhere, Overclocked in a team, Baseline (SMG start, no rule).
- **Do the restrictions pay?** Breaker: too much. Swarm Host: in a team yes, alone no. Carrier: alone yes, in a team no, and not at all without a Corrode weapon.
- **Bigger than any character:** four players who fight up close win nearly every Normal run, as Breakers *or* Bulwarks. That is melee in groups, not Breaker.
- Four number changes below are tested and bring most characters into one band.

## Every character on Normal
Measured. Whole three-biome runs, `greedy-dps` bots, everything unlocked, same seeds. Share of runs won (average waves cleared of 21). Solo: skilled, 300 runs, ±5 to 6 points. Team: the character + Bulwark + Overclocked, average bots, 200 runs, ±7 (so Bulwark and Overclocked are doubled in their own rows). Last column: solo skilled with a starting weapon that doesn't suit it, next to Baseline with the same weapon.

| Character | Solo | Team of 3 | Unsuited start (Baseline with it) |
|---|---|---|---|
| Baseline | 19% (8.9) | 26% (11.8) | |
| **Breaker** | **55%** (15.1) | **50%** (15.0) | Bone Saw 46% (14%); it can only hold melee |
| Sightline | 48% (15.3) | 28% (12.3) | Bone Saw 21% (14%) |
| **Bulwark** | 47% (13.0) | 34% (12.2) | Railgun 73% (32%) |
| **Meltdown** | 46% (13.4) | 40% (13.5) | Railgun 68% (32%) |
| The Gambler | 37% (11.8) | 30% (12.3) | SMG 36% (19%) |
| Triage | 36% (11.9) | 41% (13.7) | Railgun 55% (32%) |
| Carrier | 32% (12.0) | 23% (11.6) | SMG 16% (19%) |
| Medic Specimen | 30% (10.7) | 39% (13.7) | Bone Saw 26% (14%) |
| Overclocked | 30% (12.0) | **20%** (10.8) | Sledge 16% (18%) |
| Twin | 29% (10.7) | 44% (14.2) | Bone Saw 23% (14%) |
| **Cryo Failure** | **17%** (8.7) | 25% (12.2) | Flare Pistol 24% (23%) |
| **Swarm Host** | **16%** (7.8) | 36% (13.2) | Bone Saw 15% (14%) |

- **Average bots alone win 0 to 4%** as anyone, so that cell says nothing about characters. It is a difficulty finding.
- **The starting weapon matters as much as the character.** Baseline wins 32% with a Railgun, 19% with the SMG, 14% with the Bone Saw. Bulwark and Meltdown do best with a gun they don't start with: their toughness helps any build.
- Where they lose: Biome 1 and the Biome 2 boss. Biome 3 stops almost nobody. Swarm Host already loses 13% of its runs in wave 2.
- Winning builds look alike. Where it is allowed, Sunlance is held by 26 to 77% of the winners, and Slag Hammer by 24 to 72%. For the builds review.

## Up close (`brawler`, average skill)
| | Won | Same character, standing off |
|---|---|---|
| Solo Baseline / Breaker / Bulwark / Meltdown | 2% / 28% / 15% / 11% | 0% / 4% / 2% / 1% |
| Team of 3 Baseline / Breaker / Bulwark (with Triage + Overclocked) | 24% / 42% / 50% | other team, don't compare |
| **Four Breakers** | **95%** | 47% |
| **Four Bulwarks** | **94%** | 59% |
| Four Baselines | 44% | 19% |

The earlier "four Breakers almost never win" (14% of Biome 1) is out of date. It used bots that keep their distance with hammers.
Likely reasons (data, not tested apart): every melee weapon held gives +2 armor and healing, so four give +8; and any push of 0.5 u cancels an enemy's attack (`enemies.md`). This belongs with the weapons and enemies changes, not with the characters.

## Four of a kind, average bots standing off (150 runs, ±8)
Bulwark 59% · Breaker 47% · Meltdown 45% · Swarm Host 31% · Baseline 19% · **Carrier 10%**. Corrode stops at 5 stacks per enemy for the whole team, so more Carriers add little.

## Do the restrictions pay?
| Character | What it gives up (data) | What it gets | Verdict |
|---|---|---|---|
| Breaker | 18 of 24 weapons, 22 of 24 fusions | +36 points alone, +24 in a team | pays too much; fusion is nearly closed to it (Arc Saw, Siege Ram only) |
| Swarm Host | 7 of 24 weapons, 12 of 24 fusions | -3 alone, +10 in a team | alone it only costs; the drones come too late |
| Carrier (tied by its rule) | nothing, but it needs Corrode (4 base weapons) | +13 alone, -3 in a team, -3 with an SMG | pays alone only |

Bots that stick to matching tags (`tag-focused`) do much worse in general, but there Carrier wins 11% to Baseline's 3%: its build does carry it. Swarm Host 2%, Cryo Failure 4%.

## Strongest builds (`lab hunt`, budget 240)
| Build | Typical | Good | Best |
|---|---|---|---|
| **Breaker** | 1.45 | 1.80 | **2.45** |
| Carrier (toxic) | 1.29 | 1.54 | 2.18 |
| Meltdown (fire) | 1.13 | 1.35 | 2.07 |
| Sightline (aimed) | 1.35 | 1.54 | 2.01 |
| Bulwark (melee tank) | 1.39 | 1.64 | 1.87 |
| Swarm Host (hive) | 0.81 | 1.13 | 1.57 |

No endless loop found. Second Heart is in five of the six best builds, Wide Charge in four; that is for the items review. On one and the same melee build (`lab score`), **Meltdown (1.56) beats Breaker (1.32)**; Baseline has 0.87.

## Before and after
Same seeds and teams. Overrides only, no file changed.

| Change | Solo | Team of 3 | Reading |
|---|---|---|---|
| **Breaker**: melee +40% → +25%, armor per kill 1 → 0.5 | 55 → 46% | 50 → 38% | works; four brawling 95 → 87% |
| … melee damage alone | 55 → 49% | not run | half the way |
| **Swarm Host**: 2 drones from the start, 6 at level 8 instead of 12 | 16 → **29%** | 36 → 37% | clearest fix: helps only where it was weak |
| **Cryo Failure**: damage -12% → 0, freezes +30% → +70% | 17 → **26%** | 25 → 36% | works |
| … damage alone | 17 → 20% | 25 → 32% | not enough |
| **Overclocked**: HP -12% → -5% | 30 → 32% | 20 → 32%* | fixes the team, leaves solo |
| … no HP loss | 30 → 41% | 20 → 33%* | more than needed |
| Meltdown: HP +25% → +10% | 46 → 39% | 40 → 36% | likely, inside the error |
| … armor per burning enemy 1.5 → 1 | 46 → 44% | 40 → 43% | nothing |
| … ring damage 6 → 4 (and per level 0.6 → 0.4) | 46 → 47% | 40 → 34% | nothing alone |
| Bulwark: armor 6 → 4 | 47 → 41% | 34 → 24%* | don't do it by itself |

*That team holds two of the character, and both were changed, so the effect of one is about half.

After the four main changes: solo 26 to 48% and team 23 to 44%, with Baseline at 19% and 26%.

## Is there room for the redesigns in `systems.md`?
| Character | Room | So |
|---|---|---|
| Bulwark (shield charge) | **none alone**, a little in a team | it must replace strength: armor 6 → 4 pays for a gain of about 6 points solo. Its 25% team shield would make groups of brawlers even safer: measure four Bulwarks again |
| Triage (visible heal) | **none** (36% / 41%) | same healing in total, only made visible. Faster revives add strength, so start small |
| Swarm Host (point the drones) | alone about 10 to 15 points, **none in a team** | the 2 early drones already use most of it. Build the pointing for feel; if it adds much, take the drones back to 1 |
| Twin (payoff on break, drone when alone) | alone about 5 to 10 points, **none in a team** (44%, second best) | the solo drone fits. The +30% damage after a break needs a smaller share (10% → about 7%, untested) |

## Not covered
- Easy, Hard, two players, a mixed team of 4, and people playing. Bots can't judge feel, and don't use Twin's link or The Gambler's prices on purpose.
- The four main changes together in one team, and `lab hunt` after them.
- Hunts for Overclocked, Cryo Failure, Triage, Medic, Twin, The Gambler and Baseline.
- With this many comparisons, a single difference near the error can be chance.

Raw output and scripts: `game/build/balance/characters/` (`q1.sh`, `q2.sh`, `q4.sh` to `q7.sh`; `python -X utf8 sum.py 'solo-*'`).

## Changes
Files are in `game/content/base/characters/`. The `rule` text on each card must follow the number.

| # | Change | Why (evidence) | Kind | Size | Risk |
|---|---|---|---|---|---|
| 1 | `swarm-host.json`: add `modifiers` `stat/drones` flat 2; `countModifiers[0].max` 12 → 8. Text: "Starts with 2 small drones and hatches one every 2 levels (max 6)" | solo 16 → 29%, team unchanged | obvious number | S | low |
| 2 | `cryo-failure.json`: `modifiers[0].value` -0.12 → 0 (or remove it); `modifiers[2].value` 0.3 → 0.7. Text: "70% longer", drop "Less damage" | solo 17 → 26%, team 25 → 36% | obvious number, but outside its spec (damage -10 to -15%, freeze +20 to +40%): tell the user | S | with Cryo 2 it reaches the +100% cap; four Cryo Failures not run |
| 3 | `breaker.json`: `modifiers[0].value` 0.4 → 0.25; `effects[0].do[1].value` 1 → 0.5. Text: "0.5 armor" | best in every column; 55 → 46%, 50 → 38% | needs the user's choice (a cut) | S | still among the strongest, and it gives up the most |
| 4 | `overclocked.json`: `modifiers[0].value` -0.12 → -0.05 | last in a team; 20 → 32% with two of them | obvious number, outside its spec (-10 to -15%) | S | low |
| 5 | Melee in groups: lower the armor per melee weapon held, or let it count once or twice only; plus the push rule in `enemies.md` | four Breakers 95%, four Bulwarks 94% up close | needs the user's choice; weapons and enemies own it | M | solo melee must not fall under guns |
| 6 | Baseline: choose any starting weapon (`systems.md`) | SMG 19%, Railgun 32%: gives it a reason to exist | needs the user's choice | S-M | Railgun becomes the usual pick |
| 7 | Carrier: enemies that die corroded burst whoever kills them, with a limit per second for the team | 23% in a team, 10% as four: allies steal its kills (judgment) | needs the user's choice, new work, untested | M | effect load with four |
| 8 | `meltdown.json`: `modifiers[0].value` 0.25 → 0.1 | 46 → 39%, 40 → 36%; beats Breaker at melee | needs the user's choice; inside the error | S | it wants to stand in the crowd; try 1 to 4 first |
| 9 | Bulwark: leave the number until the shield charge is built, then armor 6 → 4 | 47 → 41% with armor 4 | needs the user's choice | S | |
| 10 | Offer Breaker more fusions with two melee parents | 2 of 24 | new work | M | adds strength: after 3 and 5 |

**What a playtest should confirm:** pick rate per character; Swarm Host's losses before wave 6; Breaker's downs per run against its teammates' (0.8 to 1.4 and 2.4 with bots); how often a group goes all melee, and wins.
