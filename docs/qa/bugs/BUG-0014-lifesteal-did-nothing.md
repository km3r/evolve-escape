# BUG-0014: Lifesteal did nothing

Severity: S2 (a level-up card with no effect)
Status: Fixed 2026-12-22 on `n1`
Found: 2026-12-22, by the item lab: runs with and without lifesteal were identical · Frequency: always

## What happened
`stat/lifesteal` was offered as a level-up card (+1 / +2 / +3%), but nothing in the sim read it.

## Fix
- Weapon hits and weapon clouds heal their owner by the lifesteal for that weapon, on the damage that reached the enemy's HP. Not status damage, reactions, chain hits, objective targets or shields.
- Capped at 1.5% of max HP per second (`combat.json` `lifestealCap`).
- The cards are now **+0.2 / +0.4 / +0.6%**. In the item lab, 1.5% lifesteal let a late build handle 61% tougher enemies, so the old numbers would have broken the game the moment they worked.

## Tests
`ItemLabTests`: melee heals, the cap, and `Every_stat_card_changes_something`, which fails if a card's stat isn't read by anything.
