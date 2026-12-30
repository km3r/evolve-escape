# Weapon: Leech Swarm

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-29

Third batch of the roster plan (`weapons.md`, Q-210; user 2026-12-29: "Start batch 3"). 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/leech-swarm.json`.

## Pitch
Let them do the biting. You just keep the jar open.

## Identity
| Field | Value |
|---|---|
| Fire mode | **auto**. The first weapon that heals without being melee |
| Role | steady damage spread over a pack, and a little health back |
| Tags | `mode:auto` `family:bio` `delivery:summon` `tier:1` (`tier:1`–`tier:4`) |
| Attack type | `delivery/leech` |
| Power band | flat; shared tier curve (×1 / 1.5 / 2.2 / 3) |

## Behavior
| Item | Value |
|---|---|
| Launch | one leech a second jumps at an enemy within 7 u: the one with the fewest of your leeches, then the nearest |
| Bites | twice a second for 4 s; ordinary weapon hits |
| When the host dies | it jumps to another enemy within 4 u, or waits on the floor until one comes |
| Limit | 8 out per weapon copy; at the limit the next launch waits |
| Held | leeches heal you for 2% of their damage (lifesteal, under the shared limit of 1.5% of max HP a second) |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 2.5 | 2.12–3 | small bites; four or five leeches are out at once |
| Rate | 1.0/s | 0.85–1.2 | one leech each time |
| Reach | 7 u | 6.3–8.05 | about the drone's |
| Proc coefficient | 0.35 | ±0.1 | fast, small hits |

Measured: `docs/balance/2026-12-29-weapon-batch-3.md`.

## Upgrade hooks
- Scales with damage, bio damage, summon bonuses, attack speed (more leeches, up to the limit), range.
- No element of its own, so a fill serum gives every bite one.
- **Fusions:** Needle Gun → Parasite, Auto-Turret → Leech Nest.

## Co-op
1–4P: your leeches heal only you. Each carries a ring in its owner's colour. They keep biting while you're down.

## Feel
A fat teal worm arcs onto its host and rides it, swelling with each bite. Quiet wet pops (auto weapon: no shake, no hit-stop).

## Worst combo
**Four jars with a filled element on a tight pack:** 32 leeches spreading it everywhere. **Limits:** 8 per copy, low proc coefficient, the healing limit.

## Open / TBD
- Playtest: do you notice the healing?
- Small bites barely get through armor (Brute). Fine as a weakness, or annoying?
- The model is a stand-in built from primitives; its own art comes after the design is approved (Q-057, Q-164).

## Review notes
