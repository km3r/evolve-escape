# Character: Twin

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

## Pitch
Half of an experiment, looking for the other half.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/support` |
| Playstyle push | stay close to someone |
| Tags favored | `effect:support` `effect:proximity`; offers lean to `strain:neural` |
| Difficulty to play | easy |
| Unlock condition | research 100 |

## Starting kit
Security SMG. No other changes. Numbers: `game/content/base/characters/twin.json`.

## Unique rules
1. **You and the nearest ally within 8 m each get 10% of the other's base stats**: max HP, damage, attack speed, move speed. Base means the character alone: no items, mutations or picks.
2. **Alone: 5% of your own.**

A stat that is a bonus counts as 100% plus the character's own, so an ordinary ally gives +10% damage. When max HP changes with the link, HP keeps its share, so linking neither hurts nor heals. The link holds on to its ally until another is 1.5 m nearer. A line on the floor shows it.

## Growth
Nothing grows by itself; it makes a good teammate better. Exclusive implant: **Synced Cortex** (Head).

## Co-op role
| Players | Notes |
|---|---|
| 1 | +5% of its own base stats, always |
| 2 | One partner, linked while within 8 m |
| 3–4 | One partner at a time: the nearest. Two Twins can hold the same ally, who gets the larger share, not both |
| Out | The link ends at once for both |

Camera: none.

## Visual / audio identity
Split down the middle: one half white, the other dark steel-blue, with one big ball shoulder on the dark side. The link line, not the body, shows the partner's colour. Model in the game, waiting for the user's art verdict; brief: `art-src/character/twin/brief.json`.

## Worst combo
Four Twins: each gets 10% from one other, never more. Shares read character data only, so there is no loop.

## Open / TBD
- TBD (user): do you feel the link, or only see the line?

## Review notes
