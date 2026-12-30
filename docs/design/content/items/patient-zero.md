# Item: Patient Zero

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Effect (player-facing text)
Enemies you kill pass their burn, chill, jolt and corrode at full strength to 5 others nearby.

## Rules (precise)
`trigger:on-kill` → `verb/spread-status` with no `status` named: every element status the dead enemy had goes to its 5 nearest neighbours within 5 u, at 5 stacks. Burn and corrode keep the strength of the strongest stack on the dead enemy.

| Field | Value |
|---|---|
| Tags | none · `link/kill` `link/status` |
| Rarity | 3 |
| Base price | 60 |
| Stackable | no (sold once) |
| Ownership in co-op | your own kills; the status can come from anyone |

The exact numbers are in `game/content/base/items/patient-zero.json`.

## Intent
The first item that reads a status. Four mutations spread or feed on statuses, but Easy to Hard have no mutations. Works with one elemental weapon: a frozen enemy that dies freezes its neighbours, a burning one sets the pack alight.

## Interactions
Copies never react (§4.3), like every spread. Bosses and elites resist as usual; objective targets take nothing. In a team, one player's Cryo and another's kills work together. Pairs that react use the statuses up, so an enemy rarely dies with two.

## Worst combo
Napalm Lance or Incinerator with Volatile Samples in a dense wave: fire crosses the whole pack. **Limit:** 5 enemies per kill, 5 stacks per status, copies never react and never set off a reaction.

## Open / TBD
- Playtest: is it clear that the item did it?

## Review notes
