# Character: Twin

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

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
**Flare Pistol** (Security SMG until 2026-12-30: an automatic weapon with an aiming strain; the pistol's marks also help the partner). No other changes. Numbers: `game/content/base/characters/twin.json`.

## Unique rules
1. **You and the nearest ally within 8 m each get 8% of the other's base stats**: max HP, damage, attack speed, move speed. Base means the character alone: no items, mutations or picks.
2. **Once a wave, if one of the two would go out, the link breaks instead**: they stay up with 30% HP and a moment of invulnerability. The link is back next wave.
3. **When it breaks, both hit 30% harder for 6 s** (Q-236). Both wear an amber ring that closes in as it runs out.
4. **Alone, a small drone is your other half** (Q-236): it fights for you, and once a wave it saves you, back at 10% HP instead of 30%, and is gone until the next wave. No share of your own stats any more (4-5% before): drone and save are worth more. Only when nobody else is in the run (from the start, or because they left it); with a team, a Twin out of reach has no link.

A stat that is a bonus counts as 100% plus the character's own, so an ordinary ally gives +8% damage. When max HP changes with the link, HP keeps its share, so linking neither hurts nor heals. The link holds on to its ally until another is 1.5 m nearer. A line on the floor shows it.

## Growth
Nothing grows by itself; it makes a good teammate better. Exclusive implant: **Synced Cortex** (Head).

## Co-op role
| Players | Notes |
|---|---|
| 1 | a drone, one save a wave at 10% HP |
| 2 | One partner, linked while within 8 m |
| 3–4 | One partner at a time: the nearest. Two Twins can hold the same ally, who gets the larger share, not both |
| Out | The link ends at once for both. Two Twins on one ally can save them twice; the lowest player's link goes first |

Camera: none.

## Visual / audio identity
Split down the middle: one half white, the other ochre (#B08A4E), with one big ball shoulder on the ochre side. The link line, not the body, shows the partner's colour. Model accepted by the user (2026-12-29), the ochre too (2026-12-30); brief: `art-src/character/twin/brief.json`.

## Worst combo
Four Twins: each gets 8% from one other, never more. Shares read character data only, so there is no loop.

## Open / TBD
- TBD (user): do you feel the link, or only see the line?

## Review notes

### 2026-12-29 ability review (user: abilities should be unique, useful, coherent; "some forced builds is okay, just should be meaningful and balanced")
- Rule 2 added: sharing stats alone could not be felt. The line on the floor now also says whether the save is still there. Numbers: `docs/balance/2026-12-29-character-feel.md`.

### 2026-12-30 redesign (Q-236, approved by the user)
- Breaking it on purpose is a gamble with 30% HP left, once a wave: allowed.

### 2026-12-30 colour (user: "twin is bad color, dark side blends in with surroundings")
- The dark steel-blue half is now ochre #B08A4E. Checked on the Containment, Labs and Warehouse floors. Approved by the user (2026-12-30: "keep the ochre").
