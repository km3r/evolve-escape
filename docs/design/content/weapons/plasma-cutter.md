# Weapon: Plasma Cutter

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

First batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Build batch 1"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/plasma-cutter.json`.

## Pitch
It never stops cutting. Stand next to something big and it melts.

## Identity
| Field | Value |
|---|---|
| Fire mode | **auto**. The first automatic Thermal weapon |
| Role | single target up close: big enemies, elites, bosses |
| Tags | `mode:auto` `family:melee` `delivery:strike` `element:thermal` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/strike` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| Attack | five cuts a second on the nearest enemy within 3 u |
| Burn | every cut adds a burn stack (cap 5), so a target is at full burn after a second |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 8 | 6.8–9.6 | small cuts, many of them |
| Rate | 5/s | 4.25–6 | burn reaches its cap fast |
| Reach | 3 u | 2.7–3.45 | as the Cattle Prod; the risk is standing close |
| Proc coefficient | 0.4 | ±0.1 | fast hits, so each one procs less |

Measured: `docs/balance/2026-12-29-weapon-batch-1.md`.

## Upgrade hooks
- Scales with damage, melee damage, attack speed. Flat damage bonuses are worth a lot on small, fast hits.
- Feeds the melee loop (Scar Tissue) faster than any other melee weapon, one target at a time.
- **Fusion (built):** Auto-Shotgun → Dragon's Breath. A second partner comes in a later batch.

## Co-op
1–4P: brings burn without aiming, so a Toxic ally gets Combust and a Cryo ally Thermal Shock on whatever it is cutting. Credit goes to the owner.

## Feel
A short hot beam to the target and a steady, quiet fizz (auto weapon: no shake, no hit-stop, no hit sound).

## Worst combo
**Flat-damage items on four Cutters:** each bonus counts 20 times a second. **Limits:** one target each, 3 u reach.

## Open / TBD
- Playtest: is it clear that it wants a big target, not a crowd?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
