# Biome 2 strength: first measurements (2026-12-23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

`run/two-biomes`, waves W1–W5 of Overgrown Labs (no bosses yet). Lab shopper, same seeds: 90 solo runs (`skilled`) and 40 four-player runs (`human-normal`). Tool: `evolve-runner lab shop --run run/two-biomes`.

## The planned step was far too small
Share of max HP lost per wave. Biome 1's seven fights average 0.57 solo and 0.49 with four players.

| Biome 2 setting | Players | W1 | W2 | W3 | W4 Hold | W5 Escape | Cleared, of those who got there |
|---|---|---|---|---|---|---|---|
| Budget ×1.5, HP ×1.1 (the plan) | solo | 0.12 | 0.11 | 0.10 | 0.34 | 0.01 | 22 of 22 |
| | 4 | 0.15 | 0.15 | 0.11 | 0.18 | 0.05 | 14 of 14 |
| ×2.6, HP ×1.6 | solo | 0.29 | 0.14 | 0.08 | 0.63 | 0.04 | 20 of 22 |
| | 4 | 0.31 | 0.23 | 0.23 | 0.45 | 0.07 | 14 of 14 |
| ×3.4, HP ×2.2 | solo | 0.40 | 0.19 | 0.11 | 0.83 | 0.18 | 18 of 22 |
| | 4 | 0.55 | 0.30 | 0.25 | 0.61 | 0.04 | 11 of 14 |
| **In the game: ×2.8–4.2 by wave, HP ×2** | solo | 0.36 | 0.12 | 0.13 | 0.77 | 0.07 | 19 of 22 |
| | 4 | 0.34 | 0.19 | 0.27 | 0.54 | 0.06 | 14 of 14 |

- Builds that beat Biome 1 have outgrown it: it takes about three times the enemies, at twice the health, to cost them what a calm Biome 1 wave did (Q-191).
- **Still easy:** Purge, the third wave and the Escape. More enemies barely change them, because a strong build ends a Purge faster and runs the Escape past them. Look at these first in a playtest.
- **Hold is the hard one.** Lower it first if Biome 2 feels unfair.

## Limits
- Few runs get this far (22 and 14), so one run is 5–7 points. Only the strongest builds arrive.
- Bots don't use the acid on purpose, and nobody has played it.

## Review notes

## Escape, both biomes (2026-12-23)
Doors broke far too fast, so the gas never mattered. Bots with the Escape as the only branch (120 solo and 40-60 team runs each; 700 for average solo, because few get that far):

| Biome 1 doors | Skilled 1P | Average 1P | Average 4P |
|---|---|---|---|
| Before (210/250/300) | 13 s, 0.03 of a health bar, 1 of 45 wiped | 17 s, 0.06, 0 of 15 | 15 s, 0.04, 0 of 21 |
| x1.6 | **18 s, 0.14, 3 of 45** | **27 s, 0.44, 3 of 15** | - |
| x2 | 23 s, 0.28, 4 of 45 | 30 s, 0.57, 4 of 15 | **about 26 s, 0.21, 2 of 34** |
| x3 | 27 s, 0.57, 12 of 45 | too few runs | 33 s, 0.40, 1 of 21 |

Shipped (bold): x1.6 solo, about x2 for teams. Runs won did not move beyond noise (skilled solo 33 -> 34 of 120; 4P 14 of 40 -> 22 of 60). 2P is thin: 5 teams reached it, 1 wiped. Biome 2's Escape went from 315/375/450 to 800/950/1150: 16-17 s -> 22 s solo and 28 s at 4P, 0.29 and 0.26 of a health bar.

**Watch:** average solo bots win under 1% of Biome 1 runs, before and after this change. Whether that is the bots or the game needs a person playing solo on Normal.

## The whole biome, with The Brood and both votes (2026-12-23)
90 skilled solo and 40 average 4P runs of `run/two-biomes`; health bars lost per wave (bots of players who got there).

| Wave | Solo | 4P |
|---|---|---|
| W1 Survive | 0.34 | 0.41 |
| W2 Purge | 0.19 | 0.28 |
| Choice 1: Hunt / Nest / Survive | 0.20 / 0.29 / 0.21 | 0.27 / 0.25 / 0.41 |
| The Brood | 0.63 | 0.36 |
| W4 Hold | 0.71 | 0.40 |
| Choice 2: Escape / hardened Nest / Hunt | 0.14 / 0.47 / - | 0.10 / 0.31 / 0.14 |
| Specimen Zero | 1.22 | 0.95 |

Reached Biome 2 and won: solo 22 of 90, then 12; 4P 14 of 40, then 12. The two Nest rows come from runs with the Nests as the only branches (24-29 solo runs, 13-14 teams) after a swap: the regular Nest had become the harder one (nest HP 1800 / 1500 -> 1300 / 2100, and more team health on the hardened one).

**Frame rate** (integrated AMD GPU, 1280x800, 4 players; average / slowest 1%): Biome 1 Hold 104 / 60 FPS, Biome 2 Hold 132 / 62, Escape 160 / 120, Specimen Zero 185 / 180. The desktop's processor is faster than an Ally's, so check there.
