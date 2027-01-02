# BUG-0019: Breaker with one Frost Harpoon is a broken build on Easy and Normal

Severity: S3 minor (balance; filed because 0.2 Issue 7 files every build that gets there with one or two pieces)
Status: Open. No fix before the retune (Q-261) and the Frost Harpoon's verdict (0.2 Issue 12)
Found: 2027-01-01 · Build/version: 0.1.1 · Frequency: on average over 130 builds; 20 to 29% of ordinary Breaker runs end up holding what it needs

## Setup
Players: 1 · Devices: bots (good player) · Characters: Breaker · Build/items: an ordinary finished build, its last weapon swapped for a Frost Harpoon of the same tier · Wave/arena: last biome of Easy or Normal · Seed/replay: any

## Repro steps
```
dotnet run --project docs/balance/tools/bots-v2/one-change -c Release -- given game/content normal character/breaker weapon/frost-harpoon 130 8 1.06
```
(Easy: scale 1.12.)

## Expected
One piece doesn't take an ordinary build past twice what the step's ordinary build handles (the bar in `docs/balance/2027-01-01-broken-builds.md`).

## Actual
| Strength next to the step's ordinary build | As shopped | With a Frost Harpoon |
|---|---|---|
| Breaker, Normal | 1.36× | **2.82×** (2.51 to 3.18) |
| Breaker, Easy | 1.56× | **2.18×** (1.92 to 2.47) |
| Breaker, Hard | 1.00× | 1.37× (1.25 to 1.50) |
| Meltdown, Normal | 1.34× | 1.91× (1.68 to 2.18) |
| Bulwark, Normal | 1.12× | 1.69× (1.50 to 1.90) |
| All characters, Normal | 0.99× | 1.53× (1.34 to 1.73) |

## Notes
- It lifts every character, so the weapon is the main suspect, not Breaker. It is a melee weapon with a reach of 8 m, pierces, pulls, chills, and gives armor and lifesteal just for holding it.
- Part of it may be the pilot: a bot with melee weapons keeps the distance of its longest one, so a Frost Harpoon also keeps it out of harm.
- Related: BUG-0018.
