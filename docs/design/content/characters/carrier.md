# Character: Carrier

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

## Pitch
Harmless to touch, terrible to stand next to: infect one and watch it spread.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/control` |
| Playstyle push | aimed spray into the front of a pack, then let it travel |
| Tags favored | `element:toxic`, `family:bio`; offers lean to `strain:toxin` |
| Difficulty to play | medium |
| Unlock condition | challenge **Outbreak**: beat the Warden Unit with the Toxin 2-set |

## Starting kit
Acid Sprayer. No other changes. Numbers: `game/content/base/characters/carrier.json`.

## Unique rules
1. **Corroded enemies you kill burst**: Toxic damage that grows with your level, and their Corrode, as many stacks as they had, for everything within 3 m. The copies never trigger a reaction by themselves. What a burst kills does not burst again (no effect sets itself off).

Different from Cryo Failure: that one stops enemies, this one softens them.

## Growth
Toxin 2 fills the stacks faster; Toxin 3 adds pools under the same kills. Exclusive implant: **Incubator** (Head).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Kill the weak ones first: their Corrode lands on the strong ones |
| 2–4 | Every teammate hits softened enemies. Only your own kills pass it on, whoever corroded them |

Camera: none.

## Visual / audio identity
A round bone-coloured hazard helmet with a dark window, two fat dull-olive canisters standing on the back. Never a pointed hood. No bright green on the body. Model accepted by the user (2026-12-29); brief: `art-src/character/carrier/brief.json`.

## Worst combo
With Contagion Grips and Toxin 3: a pack at full Corrode all the time. Limits: 5 stacks per enemy, +60% vulnerability cap, one burst per kill.

## Open / TBD
- TBD (user): do the bursts read, or are they only noise?

## Review notes

### 2026-12-29 ability review (user: abilities should be unique, useful, coherent; "some forced builds is okay, just should be meaningful and balanced")
- Tied to Corrode on purpose, so it has to pay: bursts instead of a quiet jump to two enemies, and no damage penalty. Numbers: `docs/balance/2026-12-29-character-feel.md`.
