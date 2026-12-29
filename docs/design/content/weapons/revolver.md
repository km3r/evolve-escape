# Weapon: Revolver

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

First batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/revolver.json`.

## Pitch
Pick a target, pull the trigger once, and watch the round carry on into the next one.

## Identity
| Field | Value |
|---|---|
| Fire mode | **aimed** |
| Role | slow, heavy single shots; pays for picking the right first target |
| Tags | `mode:aimed` `family:firearm` `delivery:projectile` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/projectile` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| By hand | one round, 28 u/s, stops at the first enemy and bounces once to the nearest other enemy within 5 u in line of sight, for 60% of the hit |
| Fallback (stick idle) | the same round at 45% rate, no bounce (Q-165 b) |
| The bounce | a follow-up hit: carries the weapon's element, never reacts, never bounces again (`verb/bounce-hit`) |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 36 | 30.6–43.2 | one round kills a Crawler |
| Rate | 1.2/s | 1.02–1.44 | each miss costs you |
| Reach | 12 u | 10.8–13.8 | as the Flare Pistol |
| Proc coefficient | 0.9 | ±0.1 | slow and heavy |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Upgrade hooks
- Scales with damage, firearm damage, attack speed and crit (few, big hits suit crit damage).
- No element of its own, so a fill serum gives it one.
- Ricochet Rounds adds a second bounce to the same enemy.
- **Fusion (built):** Eel Lash → Stormshot. A second partner comes in a later batch.

## Co-op
1–4P: kills and bounces go to the shooter. Each shot carries the owner's trail; the bounce is a short streak.

## Feel
Heavy-hit stop and shake by hand, a low bang, a star flash. Idle shots use the thin fallback look.

## Worst combo
**Four Revolvers with crit damage on Sightline:** big crits that hit two enemies. **Limits:** one bounce, 60%, a miss gives nothing.

## Open / TBD
- Playtest: is the bounce visible in a crowd?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
