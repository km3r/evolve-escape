# Do the seven new abilities feel right? (2026-12-29)

Status: Report, proposals wait for the user · Owner: systems-designer · Tools: `evolve-runner run` on content copies with one rule removed or changed · Decision: Q-220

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

## Verdict and proposals
| Character | Unique | Useful | Open build | Coherent | Proposal |
|---|---|---|---|---|---|
| Meltdown | yes | weak | range loss works against guns | no reason to stay in the crowd | Drop the range loss. Each burning enemy near you gives armor |
| Carrier | yes | only with Corrode | **no** | yes | **Every** kill infects the 2 nearest; a corroded one still passes on all it had |
| Medic Specimen | yes | yes | yes | yes, but invisible | Every 8th pickup sends out one visible heal of the same total |
| Swarm Host | yes | yes | **no**: ban | yes | Drop the firearm ban, hatch a little slower |
| The Gambler | yes | not measurable | yes | only in the shop | Also roll one random bonus each wave |
| Twin | the link is, the effect is plain stats | yes | yes | yes, but invisible | Once a wave: if one of you would go out, the link breaks and saves them |
| Breaker | yes | yes | no, on purpose | yes | Keep: the one character locked to a weapon family |

## Trials of the four that need data only
Same seeds as above. New / today.

| Trial | Solo | Other weapon | Team of 3 |
|---|---|---|---|
| Meltdown: no range loss, +1.5 armor per burning enemy within 6 m (max 6) | 5.7 · 48% / 5.2 · 36% | 6.8 · 90% / 6.7 · 85% | 5.6 · 44% / 5.6 · 46% |
| Carrier: every kill gives 2 Corrode to the 2 nearest | 5.4 · 35% / 5.2 · 29% | SMG **5.3 · 39%** / 3.8 · 15% | 5.7 · 43% / 5.4 · 36% |
| Medic: every 8th pickup heals 4, allies 8 | 4.7 · 33% / 4.7 · 37% | 3.6 · 18% / 3.5 · 15% | 6.1 · 63% / 6.0 · 60% |
| Swarm Host: no ban | 4.5 · 40% / 4.0 · 27% | SMG 5.4 · 53% / not possible today | 5.9 · 60% / 5.7 · 62% |

Swarm Host with an SMG is a full wave above Baseline with the same gun, so without the ban it needs slower hatching. Carrier with an SMG is also a wave above; 1 stack instead of 2 is the first thing to try. The Gambler's roll and Twin's save need a small plug-in each and were not tried.
