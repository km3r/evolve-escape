# Weapon: Fumigator

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

Third batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/fumigator.json`.

## Pitch
Keep running. The floor does the rest.

## Identity
| Field | Value |
|---|---|
| Fire mode | **auto**. The first weapon that rewards moving |
| Role | punishes everything that chases you |
| Tags | `mode:auto` `family:tech` `delivery:area` `element:toxic` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/trail` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| Trail | while an enemy is within 9 u, a cloud (1.7 u) at your feet 2.5 times a second; each stays 5 s, 10 per copy |
| In the gas | every enemy takes one tick per half second and a corrode stack, however many of your clouds overlap |
| Standing still | adds nothing: it's the same spot |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 7 | 5.95–8.4 | per tick |
| Rate | 2.5/s | 2.12–3 | close enough that the trail has no gaps |
| Reach | 9 u | 8.1–10.3 | only decides when it runs |
| Proc coefficient | 0.2 | ±0.1 | zone ticks: low |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Upgrade hooks
- Scales with damage, tech damage, area size and Toxic. Attack speed only helps until the trail is solid.
- Movement speed is worth more here than anywhere else.
- **Fusions:** Gravity Gun → Vacuum, Plasma Cutter → Backdraft.

## Co-op
1P: run a loop and they follow you through it. 2–4P: your trail helps everyone it crosses; four trails can cover a lot of floor, so each is drawn faintly.

## Feel
A soft hiss and a green ribbon on the floor. No shake or hit-stop (auto weapon).

## Worst combo
**Fumigator with a Thermal ally:** Combust along the whole trail. **Limits:** one tick timer per copy, the 0.5 s Combust cooldown per target, both statuses are used up.

## Open / TBD
- Shooters that keep their distance never enter it. Is that a fair weakness?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
