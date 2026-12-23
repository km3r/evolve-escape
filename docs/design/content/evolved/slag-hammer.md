# Evolved: Slag Hammer

Status: Approved (user, 2026-12-23: "Build all three") · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-23

User (2026-12-23): "Design fusions for both weapons" (Sledge, Riot Shield). Units and power target as in `coilgun.md`. Decision: **Q-186**.

## Recipe
| Field | Value |
|---|---|
| Parents | **Sledge** (tier 2+) + **Incinerator** (tier 2+) |
| Fee | standard |
| Hint on Sledge | "fuses with an `element:thermal` `mode:aimed` weapon" |
| Hint on Incinerator | "fuses with a `family:melee` `mode:aimed` weapon" |
| Elements | **`element:thermal` only (explicit)**; a filled Sledge loses its fill |
| Bans | `family:melee`. The Incinerator's `family:bio` is dropped |

## Pitch
Knock the pack back, and set fire to the ground they have to cross to reach you again.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:aimed` `family:melee` `delivery:strike` `delivery:area` `element:thermal` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 2/2 · element 1/2 · mode 1/1 |
| Held | **While held:** +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Behavior
| Part | Does |
|---|---|
| By hand | a 100° swing, 3.6 u deep, up to 6 enemies, pushed 2.4 u along the aim. Each hit burns |
| Fire | each swing that hits leaves **burning ground** where it landed: radius 2 u, 210 f, at most 3 patches. Enemies are pushed past it and must come back through it |
| Fallback (stick idle) | a tap on one enemy: it burns, but leaves no fire |

## Numbers (at E3)
| Stat | Value | Range | Intent |
|---|---|---|---|
| Swing damage | 160 | 140–170 | 1.3× a T4 Sledge hit |
| Rate | 0.9/s | 0.8–1 | as the Sledge |
| Fire damage per tick | 24 | 18–28 | every 30 f; the zone does its work while you back off |
| Proc coefficient | swing 0.9, fire 0.2 |  | as parents |

Built 2026-12-23: `game/content/base/weapons/slag-hammer.json`; the leftover effect also grows with the fusion level (`scalesWithWeapon`). Measurements: `docs/balance/2026-12-23-melee-fusions.md`.

## Mutations and items it catches
Melee items, Trigger Grip, strike and area (Wide Charge makes the fire bigger, Blast Casing makes it hotter), Thermal serums, aiming mutations at full value. It is the first Thermal melee weapon.

## Co-op
Fire is a friendly zone with the owner's edge colour. A Toxic teammate turns it into Combust; a Cryo teammate gets Thermal Shock. Credit follows the reaction rules.

## Feel
The Sledge's thump with a hiss on top. The fire must read as **yours**, not as an enemy hazard: owner edge, never hostile red.

## Worst combo
**Fire patches + a Toxic teammate in a four-player pack:** repeated Combusts on a crowd that can't leave. **Limits:** 3 patches, the 0.5 s Combust cooldown per target, spread burn never reacts.

## Open / TBD
- The Incinerator on its own is already this strong up close (1.31 against 1.30 in the test), so for a brawler the gain is the freed slot, armor and knockback.
- Model (built, waiting for the user's review): the Sledge's head with a glowing core and a fuel tank on the handle.

## Review notes
