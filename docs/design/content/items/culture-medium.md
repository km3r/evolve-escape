# Item: Culture Medium

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
Bio weapons deal +10% damage.

## Rules (precise)
`stat/bio-damage` +0.10 (family stat, step 3). DoT stacks snapshot the applying hit (§4.6), so burn and corrode from bio weapons grow with it too.

| Field | Value |
|---|---|
| Tags | none |
| Rarity / tier | item tier 1 |
| Price range | 18–24 base |
| Stackable | yes, additive |
| Ownership in co-op | per player |

## Intent
Bio family item (Spore Pod, Acid Sprayer, Incinerator, Napalm Lance, Rot Grinder).

## Interactions
Family stat; DoT snapshot.

## Worst combo
Napalm Lance + copies: hit and snapshot both scale. Linear; the Lance's upper bound (`napalm-lance.md`) is checked with full stat stacks.

## Open / TBD

## Review notes
