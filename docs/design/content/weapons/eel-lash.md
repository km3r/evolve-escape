# Weapon: Eel Lash

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

First batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/eel-lash.json`.

## Pitch
A living whip: you sweep it across the pack and the lightning does the rest.

## Identity
| Field | Value |
|---|---|
| Fire mode | **aimed**. The first aimed Shock weapon |
| Role | crowd: reaches past the Sledge without pushing anyone away |
| Tags | `mode:aimed` `family:bio` `delivery:strike` `element:shock` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/cone` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| By hand | a 110° sweep, 5 u deep, up to 5 enemies, one jolt stack each; jolt then arcs to 2 enemies nearby |
| Fallback (stick idle) | a 28° flick at the locked enemy: 1 target (Q-165 b) |
| Walls | block the lash |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 18 | 15–21 | several enemies per sweep |
| Rate | 1.5/s | 1.27–1.8 | a steady rhythm, faster than the Sledge |
| Reach | 5 u | 4.5–5.75 | further than any melee weapon |
| Proc coefficient | 0.5 | ±0.1 | up to 5 hits per sweep |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Upgrade hooks
- Scales with damage, bio damage, attack speed, range.
- Volt mutations: every hit is a jolt, so chain bonuses count for a lot.
- **Fusion (built):** Revolver → Stormshot. A second partner comes in a later batch.

## Co-op
1P: needs a second element for reactions. 2–4P: it jolts a whole pack at once, so a Cryo ally gets Shatter and a Thermal ally Overload. Kills go to the owner; the lash uses the Shock colour.

## Feel
The handle swings with the arm and the lash rolls across the cone, the tip last, then cracks (new cone look `whip`). A whoosh, then a crack.

## Worst combo
**Eel Lash with a Cryo ally in a four-player pack:** a sweep of Shatters. **Limits:** the re-freeze lockout, chains don't react, 5 targets.

## Open / TBD
- Playtest: does it feel different enough from the Sledge and the Incinerator?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
