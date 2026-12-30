# Weapon: Gravity Gun

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

Third batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/gravity-gun.json`.

## Pitch
Everyone in the pile. Now.

## Identity
| Field | Value |
|---|---|
| Fire mode | **aimed**. The second weapon that moves enemies, and the first that moves them where you choose |
| Role | sets up everyone else's area damage |
| Tags | `mode:aimed` `family:tech` `delivery:area` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/lob` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| By hand | lobs an orb over cover onto the aim point. Every enemy within 4 u that it can see is dragged up to 4 u to the middle, then the orb bursts (1.8 u) |
| The heap | the nearest goes to the middle, the rest around it with room for their bodies, so they stay together |
| The drag | the push rules (`interactions.md` §5.8): it interrupts wind-ups, elites move half as far, bosses and anchored enemies not at all; walls and armed mines stop them |
| Fallback (stick idle) | the burst only, at a target in sight (Q-165 b) |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 15 | 12.8–18 | low: the heap is the point |
| Rate | 0.75/s | 0.637–0.9 | a throw every 1.3 s |
| Reach | 9 u | 8.1–10.3 | as the Cryo Grenade |
| Proc coefficient | 0.5 | ±0.1 | one hit on each |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Upgrade hooks
- Scales with damage, tech damage, attack speed, range and explosion size (Wide Charge makes the pull bigger too).
- No element of its own.
- **Fusions:** Eel Lash → Storm Well, Fumigator → Vacuum.

## Co-op
1P: sets up your own weapons. 2–4P: the best team weapon in the game: one player heaps them up, everyone else unloads. It can also pull enemies off a revive marker.

## Feel
A rising hum, then strokes close in on the middle and the pack slides into it. The aim shows the pull's reach as a thin ring.

## Worst combo
**Two Gravity Guns taking turns with a friend's grenades:** a pack that never leaves the pile. **Limits:** by hand only, a throw every 1.3 s, elites at half, bosses immune.

## Open / TBD
- Playtest in four-player games: does it break up what other players were doing?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
