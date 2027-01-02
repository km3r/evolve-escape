# Build hunter: the strongest builds on a step (2027-01-01)

Status: Report, tool built · Owner: balance-analyst · Last updated: 2027-01-01 · Issue 6 of `docs/plan/issues/0.2-rounded-set.md` · Related: `2027-01-01-broken-builds.md`

## Result
1. **Two characters stand out, each on its own steps.** **Breaker** with a Frost Harpoon on Easy and Normal (1.5 to 1.9× an ordinary build), **Meltdown** with Incinerator or Plasma Cutter from Hard up (1.6 to 1.9×).
2. **From Hard up, no other character has a plan that beats good ordinary shopping.** Their best plans land at 0.8 to 1.2×; the top tenth of ordinary builds lands at 1.7× (Hard) and 2.1× (Ascension 5). Taking what the shop offers is about as strong as forcing a plan.
3. **Frost Harpoon is the piece to have early:** all ten of the best Normal plans chase it, whoever plays.
4. **Tesla Coil carries Meltdown on Hard:** without it those builds drop from 1.9× and 1.6× to about 0.7×.

Bots compare builds well but predict people badly: read the order, not the exact strength.

## How it works
- `evolve-runner hunt --step hard` searches over **plans**, not finished builds: a character, a start, and the weapons, items, mutations and stats to chase. A bot then shops for the plan in a real run without fights, so every build is one the shop and level-ups really offered (locks, slots, unique limits, prices and step tools all hold).
- **Strength:** the finished build fights the step's real last biome while enemies get 12% tougher every 10 s, until it falls. Over 78 builds a step this agreed with plain runs at fixed strength at r = 0.76 (Hard) and 0.84 (Ascension 5). The lab's short fights managed 0.47 and 0.56. That comparison was made before the test's upper limit was lifted.
- Plans start random and improve a piece at a time. The last ten are played again on 24 fresh seeds, so a lucky run doesn't count.
- **Quick** takes about a minute, `--long` 7 to 9 minutes on 9 threads, `--rounds 200` a night. The same seed gives the same result.

## The strongest builds
Strength: 1.0 = the step's ordinary build. *Over 2×* = share of 24 fresh runs that end twice as strong as it. Found by the long search, about 2,600 plans a step. ± is 95%.

| Step | Character, start | Chases | Strength | Over 2× | What makes it work (strength without it) |
|---|---|---|---|---|---|
| Easy | Breaker, Cattle Prod | Frost Harpoon, Riot Vest, Scar Tissue, threat, max HP | **1.57** ± 0.20 | 17% | Frost Harpoon (0.98), Scar Tissue (1.34) |
| Normal | Breaker, Cattle Prod | Frost Harpoon, Docking Bay, Black Budget, HP regen | **1.94** ± 0.26 | 50% | Frost Harpoon (1.11), Cattle Prod (1.47) |
| Normal | Breaker, Sledge | Frost Harpoon, Riot Vest, Surgical Steel, lifesteal | **1.91** ± 0.27 | 29% | Frost Harpoon (1.36) |
| Hard | Meltdown, Incinerator | Tesla Coil, Spiked Harness, Hot Mic, Pain Loop, Quick-Release Heels, range, max HP, attack speed | **1.87** ± 0.44 | 46% | 2 Tesla Coils (0.75), 4 max HP picks (1.39), Blood Pump (1.40) |
| Hard | Meltdown, Incinerator | Tesla Coil, Spiked Harness, Hot Mic, Pain Loop, HP regen | **1.62** ± 0.41 | 50% | Tesla Coil (0.69), Blood Pump (1.36) |
| Hard | Breaker, Sledge | Frost Harpoon, Crash Cart, Element Mixer, Panic Button, range, crit chance | 1.13 ± 0.21 | 13% | 2 Frost Harpoons (0.58), 3 range picks (0.87) |
| A3 | Meltdown, Plasma Cutter | Tesla Coil, Cattle Prod, Hot Mic, Arc Gauntlets, Adrenal and Vigor Serum, Cauterizer, lifesteal | **1.78** ± 0.45 | 33% | Backdraft (1.11), Scar Tissue (1.14), Crash Cart (1.45) |
| A3 | Meltdown, Incinerator | Auto-Turret, Tesla Coil, Riot Vest, Phase Lining, Arc Gauntlets, three serums, lifesteal | **1.73** ± 0.35 | 29% | 2 Riot Vests (1.22), Volatile Samples (1.24), Lead Apron (1.25) |
| A3 | Medic Specimen, Needle Gun | Tesla Coil, Patient Zero, Adrenal Serum, Pulse Boots, Hive Mind, Cryo-Lattice | 1.16 ± 0.21 | 8% | Riot Vest (0.85), Scar Tissue (0.91) |
| A5 | Meltdown, Plasma Cutter | Tesla Coil, Attack Drone, Riot Vest, Hollow Needles, Feedback Loop, Flashpoint, Piston Grips | **1.74** ± 0.47 | 38% | Backdraft (1.04), Panic Button (1.23), Blood Pump (1.41) |
| A5 | Meltdown, Incinerator | Tesla Coil, Riot Vest, Patient Zero, Brood and Vigor Serum, Backup Cortex | **1.67** ± 0.45 | 46% | Scar Tissue (0.82), Blood Pump (0.93), 2 Vigor Serums (1.24) |
| A5 | Medic Specimen, Security SMG | Fumigator, Quick-Release Heels, Feedback Loop, Mutagen Serum, damage | 1.13 ± 0.23 | 21% | Pain Loop (0.90), Scar Tissue (1.02) |
| A5 | Triage, Spore Pod | Wide Charge, Scar Tissue, Crash Cart, Cauterizer, crit chance | 1.08 ± 0.18 | 8% | Scar Tissue (0.77), Crash Cart (0.83) |

These say the most; each step's own ten are in the tool's output. The odds report puts Easy and Normal on their own scale, so Breaker reads higher there (2.4 to 3.1×).

- **Why Meltdown** (read from its rules and the parts list, not tested apart): its ring sets everything within 3 m alight without a weapon slot, and each burning enemy gives it armor. Tesla Coil adds the second element, so reactions come for free. Close-range pieces (Blood Pump, Riot Vest, Scar Tissue) then pay for standing there.
- The same support pieces turn up under most strong Ascension builds: **Crash Cart, Scar Tissue, Riot Vest, Lead Apron, Blood Pump**. All keep you alive; damage takes care of itself by then.

## Recommendation
Settle the Frost Harpoon in Issue 12 and Meltdown in Issue 14. Meltdown was already far ahead in the 2026-12-30 sweeps, and it is ahead again with a search that had all 13 characters to choose from. No content was changed here.

## Limits
- A plan bends the `sensible` shopper, it doesn't replace it: a human who forces a narrow combination harder may get further.
- The pilot is the *good* bot, alone. Team builds are not searched.
- Ten plans a step get 24 fresh runs each; the differences among those near 1.0 are noise.
- It rates the last biome only. A plan that is strong late but rarely gets there is flattered.

## Run it again
```
dotnet run --project game/tools/Evolve.Runner -c Release -- hunt --step hard --long --out game/build/hunt
```
Tests: `BuildHuntTests` (finds a planted overpowered pair; same seed, same builds; every build keeps to the rules; runs without fights match real ones).
