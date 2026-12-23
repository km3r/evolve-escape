# BUG-0015: Luck does nothing

Severity: S2 (a level-up card with no effect)
Status: Open
Found: 2026-12-22, while checking every stat after BUG-0014 · Frequency: always

## What happens
`stat/luck` is offered as a level-up card (+5 / +10 / +15), but nothing in the sim reads it.

## Expected
`docs/design/content/economy-m2.md` §2 and §8: about 1% per point moves shop offers from tier 1 toward higher tiers, and stat cards toward tier III (numbers TBD, balance-analyst).

## Options
1. Build the rule in the shop and pick rolls.
2. Take the card out of the pool until then.

`ItemLabTests.Every_stat_card_changes_something` lists Luck as the one known dead card. Take it off that list when it works.
