# BUG-0018: Meltdown with one Tesla Coil is a broken build on Hard

Severity: S3 minor (balance; filed because 0.2 Issue 7 files every build that gets there with one or two pieces)
Status: Open. No fix before the retune (Q-261) and Meltdown's verdict (0.2 Issue 14)
Found: 2027-01-01 · Build/version: 0.1.1 · Frequency: on average over 195 builds; single builds vary widely

## Setup
Players: 1 · Devices: bots (good player) · Characters: Meltdown · Build/items: an ordinary finished Hard build, its last weapon swapped for a Tesla Coil of the same tier · Wave/arena: biome 3 on Hard · Seed/replay: any

## Repro steps
```
dotnet run --project docs/balance/tools/bots-v2/one-change -c Release -- given game/content hard character/meltdown weapon/tesla-coil 195 8
```

## Expected
One piece doesn't take an ordinary build past twice what the step's ordinary build handles (the bar in `docs/balance/2027-01-01-broken-builds.md`).

## Actual
| Build | Handles enemies ... as tough as the step's ordinary build does |
|---|---|
| Meltdown as shopped | 1.33× (1.23 to 1.45) |
| With a Tesla Coil | **2.05×** (1.86 to 2.26) |

## Notes
- No endless loop: at most 296 effects wait at once on Hard, and none are thrown away.
- The coil is handed over at the replaced weapon's tier, mostly 3 or 4. Runs that chase it in the shop reach 1.4 to 1.6×, so in real play it takes money as well.
- Suspected: Meltdown's ring burns everything near it, the coil adds shock to the same enemies, and the reactions come free. Not tested apart.
- On Ascension 5 the closest pair is Meltdown with Backdraft and Panic Button: 1.67× (1.51 to 1.86), under the bar.
