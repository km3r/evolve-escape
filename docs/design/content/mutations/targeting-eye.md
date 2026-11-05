# Mutation: Targeting Eye

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:neural` · `slot:head` · **rare** |
| Tags | `mutation:implant` `strain:neural` `slot:head` `effect:bridge` |
| Exclusive | — (offer weight ×0.35: rare bridge, Q-045) |
| Card text | Your auto weapons focus the enemy you last hit with an aimed weapon. |

## Rules
- When a **hand-aimed** hit lands (aiming, grace, focus; not fallback), that enemy becomes your **focus target** for **120 f** (refreshed by each such hit; one focus per player).
- Your `mode:auto` weapons, summons and deployables **prefer** the focus target over their own rule while it's in their range, on screen and in line of sight; otherwise they use their rule (`nearest`, …). Tesla Coil: the focus target is always one of its N arcs if inside the aura. Bone Saw: no targeting, no effect. Mine Layer: leads at the focus target.
- **Hybrids:** a hybrid's hand-aimed hits **set** the focus; its **own** auto part does **not** follow it (a bridge needs two different weapons; resolves the `interactions.md` §6 TBD row as proposed).
- Focus dies with the target or at expiry; nothing carries over.

| Value | Range → balance |
|---|---|
| Focus duration | 90–180 f |

**New:** plug-in `behaviour/targeting-eye` (a targeting preference hook in auto target selection). Not expressible with the current verbs.

## Interactions
| With | How | Guard |
|---|---|---|
| Flare mark | autos pile onto the marked target | mark + pool cap +60% |
| Railgun | focus = one of the pierced enemies (the first) | proposal: the first enemy hit |
| Synapse Relay | same slot (Head) | slot rule |
| Threat / crowding | none (player targeting, not enemy targeting) | — |

## Worst combo
Flare mark + Targeting Eye + 3 autos on a boss: all fire focuses one marked target. That's the M1 Baseline worst combo, made reliable; bounded by the vulnerability cap and no damage bonus of its own. Risk is the opposite: autos ignoring the crowd that's hurting you. The 120 f expiry and range check keep it local.

## Co-op
Per player: each player's focus only steers their own autos.

## Review notes
