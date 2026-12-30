# The Gambler, Twin and Breaker (2026-12-29)

Status: Report · Owner: balance-analyst · Tools: `evolve-runner run`, `lab implants`, `lab hunt`, `economy` · Decision: Q-220

**Verdict:** all three play within the range of the roster. Two things to watch: **a team of only Breakers almost never wins** with bots, and Breaker has the **highest ceiling** of any build hunted so far.

## Whole runs of Biome 1, Normal
Waves cleared (of 7) · share of runs won. Solo 64 runs with skilled bots; teams 40 runs with average bots. Error: about ±0.5 waves; ±10 points on a solo win rate, ±15 on a team's.

| P1 plays | Solo | 2 players | 3 players | 4 players |
|---|---|---|---|---|
| Baseline | 4.1 · 22% | 3.1 · 8% | 5.4 · 45% | 6.6 · 72% |
| **The Gambler** | 4.0 · 19% | 2.4 · 5% | 5.2 · 32% | 6.4 · 65% |
| **Twin** | 4.6 · 31% | 4.3 · 28% | 6.3 · 65% | 6.8 · 82% |
| **Breaker** (armor +2) | 4.3 · 12% | not rerun | not rerun | 6.5 · 75% |
| Breaker before the armor | 3.8 · 11% | 3.0 · 8% | 5.4 · 57% | 6.5 · 72% |

Teammates: Overclocked at 2; Bulwark and Overclocked at 3; Bulwark, Cryo Failure and Overclocked at 4.

- **Twin** is as strong as the other supports (Triage 82%, Medic Specimen 78% at four players).
- **The Gambler** is a little below Baseline everywhere, inside the error. Bots buy what they want and ignore the price, so they get none of the skill in the character. A person should do better.
- **Four of a kind** (32 runs): Baseline 44%, Twin 62%, Swarm Host 22%, **Breaker 3%** (3.8 waves, so mostly stopped around the Warden Unit). Four players with no gun all have to stand in the same place. Armor +3 gave 6%, so armor does not solve it. Left as it is: a person should try it first.

## Implants
| Implant | First | Mk II | How |
|---|---|---|---|
| Wrecking Knuckles (Breaker) | +14% | +19% | power on a new reference build `brawler`, ±7, 120 runs |
| Jackpot Gland (The Gambler) | about 8 currency a wave | about 14 | calculated: 4% of ~40 kills a wave, on top of ~59 earned; 64 solo runs with it won as often as without |
| Synced Cortex (Twin) | no measurable change | not measured | 40 runs at four players: 68% against 75% for Twin then, inside the error |

Other implants give about +3 to +23%. Wrecking Knuckles Mk II was +38% at first; its slam is smaller now.

## Broken combinations
`lab hunt`, budget 240:

| Build | Typical | Good | Best |
|---|---|---|---|
| Melee tank (Bulwark) | 1.39 | 1.64 | 1.87 |
| **Breaker** (before the armor) | 1.27 | 1.64 | **2.24** |
| Fire, acid (batch 1) | | | 1.85 to 1.87 |

A good Breaker build equals a good melee tank build; the very best one is 20% stronger. It is made of older pieces that keep it alive (3 Riot Vests, Scar Tissue, Cryo Lattice, Spiked Harness), and no new piece is in it. Not a broken loop, but the first place to look if Breaker feels unfair in play. The armor added afterwards raises this a little; the hunt was not repeated.

Load: longest event queue 50 (limit 20,000), nothing dropped.

## Changed on the way
- Breaker: armor +2.
- Wrecking Knuckles Mk II: radius 3.2 → 2.9, damage 30 +3 a level → 24 +2 a level.
- Twin: HP keeps its share when the link starts or ends. At first a run began at 100 of 105 HP.
- The Gambler starts with a Tesla Coil, since the planned Auto-Shotgun is itself an unlock.

## High Roller (150 currency)
A solo player has earned about 48 after wave 1, 100 after wave 2 and 158 after wave 3. So the challenge costs three waves without shopping early on, or a pause later in a run.

## Not covered
Biome 2 and 3, Hard, and people playing. Luck's own value was measured on 2026-12-23.
