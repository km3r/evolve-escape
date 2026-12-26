# Three weak items reworked, and the Brood's window

Status: Draft · Owner: balance-analyst · Last updated: 2026-12-25

Item lab, bots, the same seeds for every row. Power = how much tougher enemies the build can take than the reference. 110 runs a row (team: 24), so about ±0.02 (team ±0.07). "Before" is the shipped item.

## Items
| Build | No item | Before | Now | Now, against no item |
|---|---|---|---|---|
| **Power Cell** · auto and tech | 0.58 | 0.59 | 0.63 | **+9%** |
| · late mixed | 1.56 | 1.56 | 1.65 | **+6%** |
| · elements (one tech weapon) | 0.66 | 0.66 | 0.65 | nothing |
| **Culture Medium** · elements | 0.66 | 0.64 | 0.71 | **+8%** |
| · late melee (Rot Grinder) | 1.63 | 1.66 | 1.73 | **+6%** |
| **Hot Mic** · aimed guns | 1.08 | 1.09 | 1.15 | **+6%** |
| · late mixed | 1.56 | 1.59 | 1.60 | +3% |
| · aimed guns, team of 4 (one each) | 1.55 | 1.55 | 1.67 | **+8%** |

For scale, on the same builds: Feedback Loop (60) +6% and +4%, team +7%; Shared Battery (38) +3%, team +6%.

- **Power Cell** (21 -> 34): tech weapons gain +4% damage a second, up to +80%, from zero every wave. A version that charged on each dash did nothing measurable, even at +80% attack speed for 5 s: bots dash too rarely.
- **Culture Medium** (21 -> 34): each kill gives bio weapons +8% damage for 6 s, up to 10 times. At +5% it was within the noise.
- **Hot Mic** (30 -> 44): each crit makes you and allies within 6 m attack 5% faster for 4 s, up to 4 times. Six stacks were stronger in a team (+14%), so it stays at four.
- All three are sold once now; the first two could be stacked before.
- **The shop knows who they fit.** A bonus an item gives through a timed buff wasn't counted as "only for tech weapons", so the shop would have offered them to anyone. That is fixed, and also corrects Relay Sight and Ghost Step.

**Not tested:** real players; Hot Mic with only one owner in a team; prices in whole runs.

## The Brood's kill window
Share of fights where the second half dies before it's enraged. Average bots, two-biome runs, 60 seeds each.

| Players | Window before | Made | Window now | Made |
|---|---|---|---|---|
| 3 | 7 s | 51% | **9 s** | 65% |
| 4 | 6 s | 46% | **9 s** | 60% |

At 4 players it was 29% on 2026-12-23; the new implants raised it before this change. Wins (91-93%) and health lost stay the same.
