# Evolved: Trapline

Status: Proposed · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-29

Second batch of the fusion plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). Units and power target as in `coilgun.md`. Data holds the real values: `game/content/base/weapons/trapline.json`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Frost Harpoon** (tier 2+) + **Cryo Mine Layer** (tier 2+) |
| Fee | standard |
| Hint on Frost Harpoon | an automatic Cryo tech weapon |
| Hint on Cryo Mine Layer | an aimed Cryo melee weapon |
| Elements | **`element:cryo` only** |
| Bans | `family:melee` or `family:tech` |

## Pitch
The mines are waiting. You bring the guests.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:hybrid` `family:melee` `family:tech` `delivery:strike` `delivery:deployable` `element:cryo` `effect:pierce` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 2/2 · element 1/2 · mode 1/1 |

## Behavior
| Part | Does |
|---|---|
| By hand | the harpoon, 9 u, through up to 5 enemies, yanking each up to 6 u toward you |
| Always | lays spiked mines between you and the nearest enemy (`weapon/trapline-mines`), at most 4; they burst for 2 chill stacks |
| Together | an armed mine in the way catches the enemy you're yanking and goes off. Works with any player's mines, and with a plain Frost Harpoon |
| Fallback (stick idle) | the mines only |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Numbers (at E3)
| Stat | Value | Intent |
|---|---|---|
| Harpoon damage | 50 | below a T4 Frost Harpoon: it hits more of them, and the mines finish the job |
| Mine damage | 34 | below a T4 mine |
| Mines a second | 0.8 | as the Mine Layer |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Mutations and items it catches
Melee and tech bonuses (the higher only), strike, deployable, Cryo and area.

## Co-op
1P: a trap you carry around. 2–4P: mines stay for everyone; the yank still goes to you, so stand where you want the fight.

## Feel
The harpoon's thunk and chain, then the crack of ice.

## Worst combo
**Trapline with Cryo mutations in a doorway:** a pack that is always frozen or being pulled. **Limits:** the re-freeze lockout, 4 mines, a throw a second, bosses immune.

## Open / TBD
- Playtest: do players lead enemies over the mines on purpose, or does it just happen?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
