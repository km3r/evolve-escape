# Weapon: Frost Harpoon

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

Second batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Work on next batch"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/frost-harpoon.json`.

## Pitch
Spear a line of enemies, then drag them all to your feet.

## Identity
| Field | Value |
|---|---|
| Fire mode | **aimed**. The first weapon that moves enemies toward you |
| Role | picks who fights you: pulls shooters out of the back and enemies out of a wind-up |
| Tags | `mode:aimed` `family:melee` `delivery:strike` `element:cryo` `effect:pierce` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/beam` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| By hand | an instant spear, 8 u, through up to 3 enemies. Each takes 2 chill stacks and is **yanked** up to 4 u toward you, stopping 1.9 u away |
| The yank | a push in reverse (`interactions.md` §5.8): it interrupts wind-ups, elites move half as far, bosses and anchored enemies not at all; walls stop them, and an armed mine in the way catches them |
| Fallback (stick idle) | spears one enemy, chilled, no yank (Q-165 b) |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 24 | 20.4–28.8 | low for a melee weapon: the yank is the rest |
| Rate | 1.0/s | 0.85–1.2 | one throw, one reel |
| Reach | 8 u | 7.2–9.2 | further than any melee weapon, shorter than the guns |
| Proc coefficient | 0.8 | ±0.1 | single, heavy hits |

Measured: `docs/balance/2026-12-29-weapon-batch-2.md`.

## Upgrade hooks
- Scales with damage, melee damage, attack speed, range. The yank stays 4 u.
- Cryo mutations: two throws nearly freeze. Shaped for close-range partners: Bone Saw, Plasma Cutter, Cryo Mine Layer.
- **Fusions:** Revolver → Whaler, Cryo Mine Layer → Trapline.

## Co-op
1P: you decide what reaches you. 2–4P: it pulls enemies **to the thrower**, so it can clear a reviving friend's marker or bring trouble to a friend standing next to you. Kills go to whoever lands them.

## Feel
The spear flies out on a chain and reels back (new streak `harpoon`); enemies slide in over 0.16 s instead of jumping. A thunk, then the chain.

## Worst combo
**Four Harpoons on one enemy:** it never gets a wind-up off. **Limits:** by hand only, a throw a second each, elites at half, bosses and anchored enemies immune, the re-freeze lockout.

## Open / TBD
- Playtest: is the yank fun, or does it just bring trouble?
- In four-player games: does it annoy the person next to you?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
