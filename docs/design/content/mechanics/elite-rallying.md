# Mechanic: Elite trait: rallying, and elites with two traits

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-30

Registry entry `elite-trait/rallying` (`elite-traits/rallying.json`). Elite base package: `elite-armored.md`.

## Problem it solves
The other traits change one enemy. This one makes you choose a target: the elite first, or the faster pack.

## Rules
- **From Ascension 1.** Every enemy within **5 u** of it walks **25% faster**, never itself. Several never add up.
- Walking only, in the one enemy move-speed pool and under its 5.4 u/s cap (`interactions.md` §5.1). Attacks and warnings don't change.
- Sign: orange dashed ring on the floor at its reach, turning slowly (still with reduced motion), and a small mark under everyone it drives on.
- Answer: kill it first, or lead the pack out of its ring.

## Two traits (Ascension 4 and 5)
- `eliteTraits: 2` on the step's row. Every elite carries a **pair**: both traits in full (armor adds up under its cap, both speed bonuses share the pool and cap).
- Pairs are built when the game loads, from every two traits; an enemy either trait can't go on never gets the pair.
- Sign: the first trait's overlay on the body, the second one's colour on the ring under it.
- Worst case: hasted + rallying elites in a Crawler mass. Guard: the 5.4 u/s cap, below a player's 6.
- 1 to 4 players: elite chance grows with the team as before.
