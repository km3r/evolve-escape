# Broken builds: how easily do they happen? (2027-01-01)

Status: Report, tool built; the bar is Proposed (Q-264) · Owner: balance-analyst · Last updated: 2027-01-01 · Issue 7 of `docs/plan/issues/0.2-rounded-set.md` · Related: `2027-01-01-build-hunter.md`

## Result
1. **Ascension is within the limit (5% of runs) for average players and over it for good ones:** 1 to 2% against 3 to 8%. From Ascension 3, good players are at 6 to 8%.
2. **Easy to Hard is over its stricter limit (1%) nearly everywhere:** about 4% on Easy, 3 to 5% on Normal, 1 to 2% on Hard.
3. **Three causes stand out:** the **Frost Harpoon** on Easy and Normal (most of all with Breaker), **Meltdown** from Hard up, and the **Backdraft** fusion on Ascension.
4. **Two builds get there with a single piece:** Meltdown with a Tesla Coil on Hard (`BUG-0018`), and Breaker with a Frost Harpoon on Easy and Normal (`BUG-0019`).
5. **No endless trigger loops.**

Bots compare builds well but predict people badly. Which builds stand out is worth more here than the exact percentages.

## The bar: twice the step's ordinary build (Q-264)
The roadmap suggested "still wins at 1.5× the step's toughness". That would call every finished build broken, because builds outgrow their step by far: on Hard an ordinary one still wins half its last biomes at 10× the toughness.

So strength is measured next to **the step's ordinary build**, and broken means **handling enemies twice as tough as that build does**. At 1.5× the bar sits inside ordinary luck: 8% of Hard and 20% of Ascension 5 builds pass it.

## How often
Builds: 390 finished ones a step and shopper, 13 characters, 95% margin. Runs: builds × the share of solo ladder runs that reach the last biome.

| Step | Ordinary build wins half at | Broken builds: average / good | **Broken runs: average / good** | Limit |
|---|---|---|---|---|
| Easy | 4.1× | 4% (3 to 7) / 4% (3 to 7) | **4% / 4%** | 1% |
| Normal | 2.8× | 6% (4 to 9) / 3% (2 to 6) | **5% / 3%** | 1% |
| Hard | 10.0× | 2% (1 to 4) / 2% (1 to 4) | **1% / 2%** | 1% |
| Ascension 1 | 8.6× | 4% (2 to 6) / 3% (2 to 5) | **1% / 3%** | 5% |
| Ascension 2 | 7.8× | 4% (3 to 7) / 4% (3 to 7) | **1% / 4%** | 5% |
| Ascension 3 | 8.1× | 7% (5 to 10) / 7% (5 to 10) | **2% / 6%** | 5% |
| Ascension 4 | 6.7× | 11% (8 to 15) / 9% (7 to 13) | **2% / 8%** | 5% |
| Ascension 5 | 6.1× | 9% (7 to 13) / 11% (8 to 15) | **1% / 8%** | 5% |

Average players' runs will read higher once the bots' retreat habit is fixed, because more of them will reach the end (`2027-01-01-lockdown-and-stacking.md`).

## What causes the excess
| Cause | Where | Evidence |
|---|---|---|
| **Backdraft** (Plasma Cutter + Fumigator) | Ascension | In 390 ordinary A3 and A5 builds, those holding it handle 69% tougher enemies than the same characters without it. Handed to ordinary builds of every character it takes them from 1.08 to 1.38× on A5 and from 1.01 to 1.39× on A3. Slag Hammer, tested the same way, changes nothing |
| **Meltdown** | Hard and up | 12% of its builds are broken on Hard, 13% on A1, 20 to 30% on A2 to A5: three to six times the average. Without it good players would still be at 5 to 7% from A3 |
| **Frost Harpoon**, and **Breaker** with it | Easy, Normal | Handed to ordinary Normal builds of every character it takes them from 0.99 to 1.53×; Breaker from 1.36 to 2.82×. 22% of Breaker's builds are broken on both steps, 0 to 2% from A3. Nearly every top plan on these steps chases it |
| Triage, Twin, Carrier, The Gambler | A4, A5 | 7 to 18%; not looked into further |

- **Ascension builds also differ more**, by 45 to 70% against 35% on Hard: fusions and serums give luck more to work with.
- Backdraft's trail burns for 4.5 s over a 2.2 m radius, up to 8 patches. That it stacks on crowds is a guess, not tested.

## On purpose and by accident
The hunted builds that matter. *On purpose*: share of 24 runs chasing it that end broken. *By accident*: share of ordinary runs with that character that hold its needed pieces anyway.

| Step | Build | Strength | On purpose | By accident | Needs (rare ones) |
|---|---|---|---|---|---|
| Easy | Breaker, Cattle Prod | 2.4 | **58%** | 20% | Frost Harpoon, Scar Tissue (0) |
| Normal | Breaker, Sledge | 3.1 | **79%** | **29%** | Frost Harpoon (0) |
| Normal | Breaker, Cattle Prod | 2.7 | **75%** | 12% | Frost Harpoon, Cattle Prod, Plasma Cutter (0) |
| Hard | Meltdown, Incinerator | 1.6 | 33% | 0.7% | 2 Tesla Coils, 4 max HP, Blood Pump, 2 range, Firing Solution, Wide Charge (2) |
| Hard | Meltdown, Incinerator | 1.4 | 25% | 6% | Tesla Coil, Blood Pump, 2 max HP (1) |
| A3 | Meltdown, Plasma Cutter | 1.8 | 38% | 7% | Backdraft, Scar Tissue, Crash Cart, 2 Lead Aprons, Riot Vest (1) |
| A3 | Meltdown, Incinerator | 1.5 | 25% | 6% | 2 Riot Vests, Volatile Samples, Lead Apron, Wide Charge, Blood Pump, Coolant Serum (2) |
| A5 | Meltdown, Plasma Cutter | 1.8 | 50% | 5% | Backdraft, Panic Button, Blood Pump, 2 Hollow Needles (2) |
| A5 | Meltdown, Incinerator | 1.6 | 38% | 0.5% | 9 different pieces, among them Scar Tissue, Blood Pump and 2 Vigor Serums (1) |

- **On Normal, Breaker with a Frost Harpoon takes neither work nor luck:** three of four runs that try get there, and more than one in four that don't.
- Chasing the best Meltdown plan gives a broken build in **one run in two to four**. Q-250 asked for work *and* some luck; that is too easy.
- From Hard up, **every other character's best plan** ends broken in 0 to 17% of runs: about as often as not planning at all.

### One or two pieces
| Build | As shopped | With one | With two |
|---|---|---|---|
| Breaker, Normal | 1.36 | **2.82** (2.51 to 3.18), Frost Harpoon | - |
| Breaker, Easy | 1.56 | **2.18** (1.92 to 2.47), Frost Harpoon | - |
| Meltdown, Hard | 1.33 | **2.05** (1.86 to 2.26), Tesla Coil | - |
| Meltdown, A3 | 1.48 | 1.72 (1.55 to 1.90), Backdraft | 1.83 (1.65 to 2.02), + Scar Tissue |
| Meltdown, A5 | 1.36 | 1.64 (1.48 to 1.81), Backdraft | 1.67 (1.51 to 1.86), + Panic Button |

The first three are over the bar. A1, A2 and A4 were not hunted; their neighbours were.

## Trigger loops
None on any step. Up to 1,229 effects waited at once (A3); the game works through 2,000 a tick and throws some away only above 20,000, which never happened. The 13 builds that passed 400 were all on Ascension. The biggest in the hunts were Carrier and Triage with several toxic serums: bursts when many enemies die together, which then run out.

## Recommendation (after the recorded runs and verdicts, Q-261)
1. **Frost Harpoon and Backdraft first:** two weapons that lift every character, and their verdicts are due in Issue 12.
2. **Then Meltdown** (Issue 14): its own strength, and what Tesla Coil does with it.
3. **Look at Breaker again** once the Frost Harpoon is settled; without it that character may be fine.
4. Measure again after each. Don't make enemies tougher for this: that moves ordinary builds as much as broken ones.

## Limits
- **Finished builds come from runs without fights**, with the income of runs in which nobody is hurt. They see all waves, so they are slightly rich.
- **All fights are flown by the good bot, alone.**
- **Reaching the last biome** is taken from ladder runs without a character, so a strong character's share of broken runs is understated.
- **On Easy and Normal the scale is less certain** (1.1 ± 0.25), so strengths there could be a quarter lower. Breaker on Normal stays over the bar even then; on Easy it would drop to 1.8×.
- One fight is noisy. Builds near the bar are fought six more times, the others once.

## Run it again
```
dotnet run --project game/tools/Evolve.Runner -c Release -- broken --step a5 --hunt game/build/hunt --out game/build/broken
dotnet run --project docs/balance/tools/bots-v2/one-change -c Release -- given game/content a5 any weapon/backdraft 195 8
```
About 5 to 10 minutes a step on 9 threads. Tests: `BrokenBuildsTests` (odds match real bot runs for three simple builds; a planted crown that breaks a build alone shows).
