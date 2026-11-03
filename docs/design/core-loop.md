# Core loop

Status: Draft · Owner: systems-designer · Last updated: 2026-11-02

## Loops at three scales
| Scale | Loop | Length (assumption) |
|---|---|---|
| Moment | move → dodge telegraphs → aim / let autos work → collect drops | seconds |
| Wave | spawn pressure builds → survive the timer → wave ends, drops get pulled in | 30–90 s |
| Between waves | level-up choices → shop (buy / sell / reroll / lock) → ready up | 30–60 s (players control it) |
| Biome | N waves → elite wave → boss | ~8–12 min |
| Run | 3 biomes, each ending in a boss → result | ~30 min (Q-009, decided) |
| Meta | unlock characters, weapons, items and difficulty tiers | across runs |

## Wave flow (draft)
1. Arena state is set (hazard layout or wave modifier announced).
2. Spawns ramp up following the spawn budget (see `difficulty.md`).
3. Drops: per-player currency, experience (separate from currency; it feeds mutations), shared team pickups (heals, rerolls; Q-008), occasional consumables.
4. Timer ends → the rest of the enemies die or flee → pickups are pulled in.
5. Players who were out (0 HP) return for the shop (Q-011).

## Between waves (draft)
1. **Mutation choices** for each player who levelled: pick 1 of 3 (draft, Q-014).
2. **Shop**, with all players acting at once:
   - Offers: weapons, and maybe stat items (Q-016).
   - Actions: buy, sell, reroll (cost rises with each use), lock an offer for the next shop, and **fuse** two owned weapons (`progression.md` §3).
   - Co-op: per-player shop panels and wallets; gifting between players is TBD.
3. **Ready up**: the wave starts once everyone is ready (an optional timer avoids waiting on one slow player).

## Run economy levers (owned here, tuned by balance-analyst)
- Currency income per wave and per enemy.
- Shop price growth per wave.
- Reroll base cost and how it grows.
- Interest or carry-over (does saving currency pay off?), TBD.
- Sell-back ratio.

## Open / TBD
- Keeping the break between waves fast: level-up + shop + fusion for 4 players at once.
- Are there choices between waves outside the shop, such as event rooms or branching paths? This could serve pillar 4. Potential cost: L.

## Review notes
