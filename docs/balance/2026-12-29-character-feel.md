# Do the seven new abilities feel right? (2026-12-29)

Status: Report, changes built · Owner: systems-designer · Tools: `evolve-runner run` on content copies with one rule removed or changed · Decision: Q-220

User's request: abilities should "feel unique, useful abilities, mostly not forcing a specific build, and coherent".

## How much each rule does
Biome 1, Normal. Waves cleared (of 7) · share of runs won, with the rule and with only that rule removed. Same seeds, 120 runs a cell. Solo: skilled bots, own starting weapon. "Other weapon": solo with a starting weapon that does not suit the character. Team: 3 players with human-normal bots, the tested character next to Bulwark and Overclocked. A difference under about 0.5 waves or 12 points can be chance. Bots can't judge feel.

| Character | Solo: with / without | Other weapon: with / without | Team: with / without |
|---|---|---|---|
| Meltdown | 5.2 · 36% / 5.1 · 34% | Railgun 6.7 · 85% / 6.6 · 80% | 5.6 · 46% / 5.1 · 38% |
| Carrier | 5.2 · 29% / 5.0 · 28% | SMG 3.8 · 15% / 3.7 · 13% | 5.4 · 36% / 5.3 · 41% |
| Medic Specimen | 4.7 · 37% / 4.1 · 27% | Bone Saw 3.5 · 15% / 3.2 · 9% | 6.0 · 60% / 5.7 · 50% |
| Swarm Host | 4.0 · 27% / 3.2 · 13% | Bone Saw 3.4 · 11% / 2.9 · 3% | 5.7 · 62% / 5.2 · 38% |
| The Gambler | 3.8 · 18% / 3.3 · 12% | SMG 4.8 · 33% / 4.5 · 27% | 5.2 · 37% / 5.2 · 45% |
| Twin | 4.7 · 34% / 4.0 · 25% | Bone Saw 3.6 · 13% / 3.2 · 9% | 6.2 · 62% / 5.8 · 50% |
| Breaker (speed on kills) | 4.4 · 18% / 4.2 · 14% | melee only | 5.6 · 54% / 5.4 · 48% |
| *Triage, for scale* | 4.8 · 38% / 3.9 · 16% | | 6.2 · 64% / 5.4 · 39% |
| *Overclocked, for scale* | 5.7 · 53% / 5.1 · 40% | | |
| *Baseline* | 4.3 · 23% | | |

## How often it happens (24 bot runs each)
- Carrier: 81% of its kills were corroded with the Acid Sprayer, 22% with an SMG. Two base weapons deal Corrode.
- Medic Specimen: about 30 pickups a minute at 0.5 HP each, so 15 HP a minute in slivers too small to see.
- Swarm Host: 41% of its damage comes without a weapon. Its firearm ban removes 5 of the 15 base weapons.
- Breaker: at 5 or 6 speed stacks for 58% of the fighting time.

## Decision
First proposal: open up Carrier and Swarm Host. The user: "some forced builds is okay, just should be meaningful and balanced. can be more than just one." So Carrier, Swarm Host and Breaker stay tied to a kind of build, and each must pay for it.

| Character | Problem | Built |
|---|---|---|
| Meltdown | no reason to stay in the crowd | +1.5 armor per burning enemy within 6 m (max 9); range loss removed (with it, the armor changed nothing) |
| Carrier (forced: Corrode) | its rule was worth nothing | what dies corroded bursts: Toxic damage and its Corrode to all within 3 m; no damage penalty |
| Medic Specimen | useful but invisible | the same healing in one visible portion every 8th pickup |
| The Gambler | nothing outside the shop | one big random bonus each wave (first try at half the size: no difference) |
| Twin | plain stats | once a wave the link breaks instead of one of the two going out |
| Breaker (forced: melee) | won less than Baseline | kills also give +1 armor each (max 6, 4 s) |
| Swarm Host (forced: no firearms) | none | unchanged |

## After
200 runs a cell, otherwise as above. Error: about ±0.3 waves, ±7 points (solo). Baseline: solo 4.5 · 27%, team 5.7 · 51%.

| Character | Solo: before → now | Other weapon: before → now | Team of 3: before → now |
|---|---|---|---|
| Meltdown | 5.2 · 36% → 5.6 · 44% | 6.7 · 85% → 6.7 · 88% | 5.6 · 46% → 5.5 · 42% |
| Carrier | 5.2 · 29% → 5.7 · 44% | 3.8 · 15% → 4.2 · 20% | 5.4 · 36% → 5.7 · 44% |
| Medic Specimen | 4.7 · 37% → 4.6 · 34% | 3.5 · 15% → 3.7 · 19% | 6.0 · 60% → 6.1 · 63% |
| The Gambler | 3.8 · 18% → 4.4 · 26% | 4.8 · 33% → 5.2 · 44% | 5.2 · 37% → 5.4 · 44% |
| Twin | 4.7 · 34% → 4.8 · 36% | 3.6 · 13% → 3.5 · 13% | 6.2 · 62% → 6.2 · 62% |
| Breaker | 4.4 · 17% → 5.4 · 40% | melee only | 5.6 · 54% → 6.0 · 61% |
| Swarm Host | 4.0 · 24% (unchanged) | | 5.7 · 59% (unchanged) |

- Four Breakers: 3% → 14% won. Four Carriers: 23%. Four Meltdowns: 50%.
- **Twin's save changes nothing for bots**, which don't stay close on purpose or play on after it. Alone, Twin has no save. For people to judge.
- Meltdown is still no better than Baseline in a team of bots.

## Strongest builds (`lab hunt`, budget 240)
| Build | Typical | Good | Best |
|---|---|---|---|
| Carrier (`toxic`), before → now | 1.14 → 1.29 | 1.33 → 1.54 | 1.85 → 2.18 |
| Breaker (`brawler`), before → now | 1.27 → 1.45 | 1.64 → 1.80 | 2.24 → **2.45** |
| Melee tank (Bulwark), for scale | 1.39 | 1.64 | 1.87 |

Breaker's best build is the strongest hunted so far. The "before" was measured without its base armor. For the big balance pass, not tuned here.

## With `main` merged in (24 base weapons, Biome 3)
120 runs a cell, same method. Error about ±9 points (solo).

| Character | Solo | Team of 3 |
|---|---|---|
| Baseline | 4.7 · 32% | 6.1 · 61% |
| Meltdown | 5.6 · 48% | 6.2 · 65% |
| Carrier | 5.7 · 46% | 6.2 · 61% |
| Medic Specimen | 4.8 · 36% | 6.4 · 74% |
| The Gambler | 4.7 · 34% | 5.8 · 47% |
| Twin | 5.3 · 46% | 6.6 · 76% |
| Swarm Host | 4.2 · 36% | 6.3 · 74% |
| Breaker | 5.9 · 60% | 6.4 · 77% |

Breaker gained most: 6 basic melee weapons instead of 4. For the big balance pass.

## Not covered
Biomes 2 and 3, Hard, and people playing.
