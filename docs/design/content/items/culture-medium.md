# Item: Culture Medium

Status: Proposed (rework of the approved 2026-11-05 version; user, 2026-12-25: "work on all of those") · Owner: systems-designer · Last updated: 2026-12-25

## Effect (player-facing text)
Each kill makes your bio weapons deal +8% damage for 6 s (up to 10 times).

## Rules (precise)
`trigger:on-kill` gives a `verb/buff` of +8% `stat/damage`, only for `family:bio`, 10 stacks at most; every kill refreshes them all for 360 frames. Any of your weapons can make the kill. Burn and corrode copy the damage of the hit that applied them (§4.6), so they grow too.

| Field | Value |
|---|---|
| Tags | none · `link/kill` |
| Rarity / tier | item tier 1 |
| Base price | 34 |
| Stackable | no (sold once) |
| Ownership in co-op | per player, your own kills |

## Intent
The bio family's item (Spore Pod, Acid Sprayer, Incinerator, Napalm Lance, Rot Grinder). The old +10% was worth nothing in the item lab. It joins the Kills theme with Feedback Loop, Volatile Samples and Quick-Release Heels.

## Interactions
Adds to other damage bonuses, not the family stat. Weak against a boss with few adds: kills keep it going.

## Worst combo
Napalm Lance with Blast Casing and Feedback Loop in a dense wave. **Limit:** sold once, 10 stacks, 6 s without a kill ends it.

## Open / TBD
- Playtest: is it noticeable?

## Review notes
