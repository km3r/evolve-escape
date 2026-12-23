# How often a run reaches a fusion (2026-12-23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

User: "let's make it slightly more likely to reach fusions."

## Result
A shop card that would fuse with a held weapon right now (both tier 2+) is now **twice as likely** (`shop.json` `steer/fuses-now`). Nothing else changed: no prices, no weapons.

Biome 1 runs, same seeds. 600 players in 150 four-player runs, 300 solo runs.

| | Fused, 4 players | Fused, solo skilled | Won, 4 players | Won, solo |
|---|---|---|---|---|
| Before | 23.7% | 12.7% | 54.0% | 30.7% |
| **Twice as likely (shipped)** | **30.5%** | **15.7%** | 54.7% | 28.0% |
| Three times | 34.2% | 19.3% | 50.0% | 30.3% |
| Fee 40 → 30 only | 27.7% | 15.7% | 56.7% | 30.7% |
| Twice, and fee 40 → 32 | 34.2% | 17.7% | 52.0% | 28.0% |

Error: about ± 1.8 points (4 players) and ± 2 points (solo) on fused, ± 4 and ± 2.7 on won. The win rates don't differ beyond that.

## The earlier number was wrong
This morning's reports said about 1 player in 10 ends with a fusion. The lab's shopper never used the shop's FUSE IN and didn't fuse a partner it had just bought. It does both now (`BuildPolicy.TakesFusions`).

## Where players stop (4 players, before the change)
| Furthest a player got | Players |
|---|---|
| Never held two weapons that fuse | 28% |
| A pair, both tier 1 | 11% |
| One of the two at tier 2 | 18% |
| Ready, but not enough money for the fee | 14% |
| Ready with the money, but spent it on something else or ran out of run | 6% |
| Fused | 24% |

- The shopper doesn't plan for a fusion. A player who chases one has it ready around wave 7 to 8 (`evolve-runner odds`), about when Biome 1 ends, so longer runs will reach many more.
- The Gunship Drone is over a third of all fusions.

## If it's still too rare
Raise the weight to 3, or lower the fee to about 32. Either gives 34% with four players.

## Review notes
