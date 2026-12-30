# Character: Meltdown

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

## Pitch
A walking reactor that never cooled down: get in close and let the room burn.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/tank` |
| Playstyle push | close range; standing in the crowd is the plan |
| Tags favored | `element:thermal`; offers lean to `strain:pyro` |
| Difficulty to play | easy |
| Unlock condition | research 80 |

## Starting kit
Incinerator. More max HP and a little armor, shorter weapon range. Numbers: `game/content/base/characters/meltdown.json`.

## Unique rules
1. **Enemies within 3 m of you catch fire.** Twice a second, a small Thermal hit and 1 Burn. It is a root event, so it can trigger reactions. A ring on the floor shows the reach.

Different from Bulwark: Bulwark draws enemies and takes less damage; Meltdown has no Threat and wants to be surrounded.

## Growth
Pyro 2 pays off at once, because everything near you burns. Exclusive implant: **Core Breach** (Torso).

## Co-op role
| Players | Notes |
|---|---|
| 1 | You light the crowd and spray it |
| 2–4 | Holds the front and sets up reactions: a Shock, Cryo or Toxic teammate reacts on every enemy near you. One ring per Meltdown |
| Out | The ring stops |

Camera: none.

## Visual / audio identity
A walking furnace: huge cream padded suit, a thick rust-brown ring collar like a tyre, a dark drum on the back. No bright orange or red on the body; the ring of fire does that. Model in the game, waiting for the user's art verdict; brief: `art-src/character/meltdown/brief.json`.

## Worst combo
Two or more Meltdowns side by side with Pyro 3. Limits: Burn caps at 5 stacks an enemy whoever applies it; the ring's own damage is small.

## Open / TBD
- TBD (user): is the ring easy to read with four players?

## Review notes
