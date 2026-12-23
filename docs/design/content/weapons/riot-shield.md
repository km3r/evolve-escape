# Weapon: Riot Shield

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

Slate row #10 (`weapons.md`). User (2026-12-23): "Start both, Sledge and Riot Shield". 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/riot-shield.json`.

## Pitch
Whatever gets in your face gets the shield in its own.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto: bashes the nearest enemies in reach |
| Role | defence: keeps contact enemies off you |
| Tags | `mode:auto` · `family:melee` · `delivery:strike` · `tier:1`–`tier:4` |
| Attack type | `delivery/strike` with `knockback` |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |
| Power band | the lowest damage of any melee weapon, and the best at keeping you alive |

## Behavior
| Item | Value |
|---|---|
| Bash | hits the 2 nearest enemies in reach |
| Shove | 1.2 u away from you, at most **once per 2 s per enemy** for each shield, so it can't hold one in place |
| Interrupts | the shove stops a wind-up |
| Limits | elites half as far; bosses and anchored enemies not at all |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 16 | 13–20 | about two thirds of Bone Saw in a fight |
| Rate | 1.5/s | 1.2–1.8 |  |
| Reach | 2.6 u | 2.3–3 | just past contact |
| Shove | 1.2 u | 0.8–1.6 | out of contact, still within reach |
| Proc coefficient | 0.9 | 0.8–1 |  |

## Upgrade hooks
- Scales with damage, melee damage, attack speed (bashes, not shoves), crit.
- Its armor feeds Spiked Harness and Blood Pump.
- **Fusions (Proposed, Q-186):** Auto-Shotgun → Breacher; Sledge → Siege Ram.

## Co-op
- 1P: a safety net. 2–4P: a Bulwark with a shield holds a doorway or a revive marker.
- Kills go to the owner. Two players' shields each have their own 2 s timer.

## Feel
- No hit-stop or shake (auto weapon). A short, flat clank. A thick bar shows the bash.

## Worst combo
**Four shields at different tiers:** a normal enemy can be shoved every half second and never finishes a wind-up. **Limits:** only the 2 nearest enemies, very low damage, copies of one tier combine, elites and bosses resist.

## Open / TBD
- Playtest: does it push enemies out of your own Bone Saw too often?
- It doesn't block bullets. TBD: should it?

## Review notes
