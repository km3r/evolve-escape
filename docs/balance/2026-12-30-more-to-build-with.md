# More to build with: four items, two starts, and what tech is missing (2026-12-30)

Status: Report · Owner: balance-analyst · Last updated: 2026-12-30 · Decisions: Q-241, Q-242, Q-243

## Result
- **Four new items** give drones and turrets, automatic guns, elements and healing something to build on. They leave ordinary runs as hard as they were.
- **Every character has a second starting weapon** about as strong as its first; Baseline can take any. Bots keep the first, so older numbers still compare.
- **The items help tech, but don't fix it:** tech-only runs won 5% on Normal and Hard before, 9% now; runs with every weapon on sale win 34%.
- **Tech lacks protection, not damage.** Changing what drones and turrets shoot at gave nothing measurable. A little protection per tech weapon brings tech level with the rest.

All with bots, alone, 150 runs a cell, on each step with its own tools (gaps under about 11 points can be chance). Average bots on Easy and Normal, good bots on Hard. "Damage first" bots buy damage; "random" bots buy anything.

## Worth of the items
Item lab, 200 runs a cell, builds without mutations. % = how much tougher enemies the build can take.

| Item | Price | Tech, early / late | Automatic, late | Elements, early / late | Mixed, late |
|---|---|---|---|---|---|
| Docking Bay | 44 | **+14 / +14** | +10 | +2 / +2 | +3 |
| Autopilot | 30 | **+8 / +13** | **+15** | +2 / 0 | +3 |
| Patient Zero | 60 | +2 / +3 | +5 | **+11 / +13** | +4 |
| Crash Cart | 54 | +6 / +9 | +11 | +8 / +11 | +9 |
| *Feedback Loop* | 60 | +6 / +9 | +13 | +3 / +8 | +14 |
| *Riot Vest* | 38 | +6 / +7 | +4 | +9 / +9 | +6 |
| *Power Cell* | 34 | +27 / +30 | +8 | +1 / 0 | +6 |

- Three copies: Docking Bay +51% on tech, Autopilot +43% on automatic guns. So both stop at 3 per player.
- First tries that changed: Crash Cart healed 3 HP every 8 kills (+18 to +34%, far too much); Patient Zero passed on what the enemy had to 3 others (+3 to +6% on elements, too little for its price).
- Crash Cart was measured alone. What it does for a team's damage is not measured.

## Runs with one kind of weapon in the shop
Runs won, before → after the items.

| Shop sells | Easy, damage first / random | Normal, damage first / random | Hard, damage first / random |
|---|---|---|---|
| Tech | 80 → 70 / 61 → 66 | 7 → 13 / 7 → 8 | 1 → 5 / 5 → 11 |
| Automatic | 77 / 73 (before) | 12 → 15 / 11 → 16 | 2 → 7 / 14 → 16 |
| Everything | 85 → 89 / 79 → 79 | 29 → 26 / 23 → 25 | 43 → 44 / 47 → 39 |

Everything, Normal, random bots, 2 / 3 / 4 players: 24 / 15 / 15 before, 23 / 17 / 22 after.

The shop themes were set after these runs: Tech (Docking Bay, Power Cell), Elements (Patient Zero, Element Mixer) and Healing (Crash Cart, Field Drip), so a matching item shows up a little more often. Measured again with them: tech 77 / 64, 15 / 4, 7 / 7 (Normal and Hard together 8%, was 9%); everything 85 / 76, 27 / 27, 43 / 37 (33%, was 34%). The themes change nothing measurable. The team and one-change-at-a-time runs were not repeated.

## Second starting weapons
Runs won alone, damage-first bots: Normal / Hard.

| Character | Default | Second |
|---|---|---|
| Breaker | Sledge 41 / 55 | Cattle Prod 39 / 47 |
| Bulwark | Bone Saw 39 / 55 | Riot Shield 39 / 55 |
| Carrier | Acid Sprayer 28 / 57 | Needle Gun 29 / 49 |
| Cryo Failure | Security SMG 39 / 55 | Frost Harpoon 35 / 63 |
| Medic Specimen | Security SMG 39 / 58 | Needle Gun 35 / 57 |
| Meltdown | Incinerator 58 / 86 | Plasma Cutter 55 / 80 |
| Overclocked | Flare Pistol 37 / 61 | Revolver 36 / 63 |
| Sightline | Railgun 34 / 65 | Revolver 34 / 62 |
| Swarm Host | Attack Drone 72 / 59 | Leech Swarm 65 / 57 |
| The Gambler | Tesla Coil 47 / 57 | Gravity Gun 50 / 64 |
| Triage | Spore Pod 57 / 59 | Flare Pistol 54 / 65 |
| Twin | Flare Pistol 41 / 71 | Cryo Grenade 37 / 59 |

- Tried and dropped: Fumigator for Medic Specimen (21 / 49) and Eel Lash or Cattle Prod for Overclocked (22 / 45, 27 / 43) were too weak; Revolver or Flare Pistol for The Gambler (55 / 75, 62 / 77) too strong.
- **Baseline with each of 23 weapons, Normal:** 11 to 33%, the Security SMG 26%. Nothing beats the default by more than 7 points. The lowest are up-close weapons (Bone Saw, Riot Shield 11%), which these bots play from too far away. The Auto-Shotgun was not measured (it is locked at first).
- Meltdown is still far ahead on Hard (86%). It came along in this sweep; its armor was not looked at again, as you asked.

## What tech is missing
Tech-only runs fall early: on Hard, 107 of 142 lost runs ended before the first biome's boss was beaten. Tested in a throwaway copy, all with the new items, 600 runs a row (Normal and Hard, both kinds of bot):

| Change | Tech only | Every weapon on sale |
|---|---|---|
| none | 9% | 34% |
| Attack Drone shoots the furthest enemy | 10% | - |
| Auto-Turret planted where the dash ends (bots that dash a lot) | 13%, and the same bots without it 13% | - |
| Drone and turret shots go through one enemy | 11% | - |
| … and drones shoot the furthest | 14% | - |
| +10% tech damage per tech weapon held | 19% | - |
| +1 armor per tech weapon held | 24% | 37% |
| +2 armor per tech weapon held (what melee weapons give) | 39% | 40% |
| **A small shield: 1 point per tier of each tech weapon held, full again after 4 s without a hit** | **37%** | **37%** |
| The same with 5 points per weapon | 60% | - |

The two targeting ideas may still make the weapons feel different. They won't make tech win.

## Recommended, not taken (Q-243)
**Decided 2026-12-30: leave tech as is** (user). Tech is a helper for other builds, so a low tech-only win rate is accepted and not a target to fix. What was recommended:

| Target | Current | Proposed | Metric that confirms it |
|---|---|---|---|
| Tech weapons | no protection | **a small shield that recharges**, 1 point per tier of each tech weapon held, back after 4 s without a hit | tech-only 30 to 40% on Normal and Hard; everything on sale within 5 points of today |
| Swarm Host, if so | 72 / 59% | it would reach 84 / 73%: take a drone or its rate down with it | back to about 60% |

## Limits
- The shield is a rough prototype, measured alone only: no picture, no sound, nothing in the game.
- Bots don't run circles for the Fumigator, don't dash to place a turret, and don't set up freezes for a partner. Those weapons are worth more to people.
- Not measured: Crash Cart in teams with a healer, the items on Ascension 1 and up, characters' second weapons in teams.
- How it feels needs people: playtest scenario "New items, two starts".
