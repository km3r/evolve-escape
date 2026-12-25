# BUG-0015: Luck does nothing

Severity: S2 (a level-up card with no effect)
Status: Fixed (2026-12-23)
Found: 2026-12-22, while checking every stat after BUG-0014 · Frequency: always

## What happens
`stat/luck` is offered as a level-up card (+5 / +10 / +15), but nothing in the sim reads it.

## Expected
`docs/design/content/economy-m2.md` §2 and §8: about 1% per point moves shop offers from tier 1 toward higher tiers, and stat cards toward tier III (numbers TBD, balance-analyst).

## Fix
Luck now moves stat card and shop weapon tiers up, makes rarer items likelier and makes your kills drop heals more often (`World.Luck.cs`; numbers in `stat-picks.json`, `shop.json` and `progression.json`). The card says so when selected.

Tests: `LuckTests`; `ItemLabTests.Every_stat_card_changes_something` now allows no dead card.
