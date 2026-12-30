# Item: Crash Cart

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Effect (player-facing text)
Every 10th kill heals whoever is hurt most nearby. Anyone you heal: +20% damage for 5 s.

## Rules (precise)
Every 10th `trigger:on-kill` → `verb/heal` with `mostHurt` within 8 u: 1 HP for you or 3 HP for a teammate, × (1 + Support power). The new `trigger:on-heal` → `verb/buff` with `toHealed`: +20% damage for 5 s on whoever gained the HP, refreshed by the next heal. **Every heal of yours counts**: Triage's mist, the Medic's ring, Cardio mutations, and a heal pickup you collect (for everyone it heals). Not regeneration, weapon healing or the heal between waves.

| Field | Value |
|---|---|
| Tags | none · `link/kill` `link/heal` |
| Rarity | 2 |
| Base price | 54 |
| Stackable | no (sold once) |
| Ownership in co-op | you heal; whoever is healed gets the bonus. Two owners' bonuses don't add up on one player |

The exact numbers are in `game/content/base/items/crash-cart.json`.

## Intent
The first item about healing others, and one that makes healing worth something at full speed: a healer raises the team's damage. Alone, the most hurt player is you.

## Interactions
Nobody hurt = no heal and no bonus. The kill that heals can't set itself off again (§3). Healing already at its most (Triage's pause per player) is unchanged.

## Worst combo
Triage and Medic Specimen both with one: three or four players at +20% nearly always. **Limit:** one stack of +20% per player, whoever the healers are; a heal must restore HP to count.

## Open / TBD
- Playtest in a team: does the healed player notice they hit harder?

## Review notes
