# Weapon: Tesla Coil

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 unit = 1 m; frames at 60 fps (`combat-and-controls.md`). All numbers are proposals `(tune)`; values go in data (ADR-0003).

## Pitch
A crackling coil on your back that arcs into anything that gets too close: a "get off me" bubble that rewards standing in the crowd.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto. The coil orbits the character (Q-067); arcs start from it |
| Targeting rule | the **nearest N** enemies inside the aura radius, measured from the owner (on screen); ties by entity ID |
| Role | close-range crowd coverage + Shock setup |
| Tags | `mode:auto` `family:tech` `delivery:area` `element:shock` `effect:aura` `tier:1`–`4` |
| Tier range | 1–4 |
| Power band | flat; best in dense waves, weak vs lone ranged enemies |

## Behavior
| Item | Value |
|---|---|
| Aura radius | 3.5–4 (short) around the owner |
| Pulse | every **30 frames**: N instant arcs (lightning lines) to the nearest N enemies in the radius. No arc if none are in range |
| Arcs (N) | 3 / 3 / 4 / 5 (T1–T4) |
| Arc travel | instant; walls block an arc (line-of-sight check) `(assumption)` |
| Chain | the coil itself doesn't chain; jolt does (proposal in the jolt row: 1 jump, 2.5 u, 30–50% of the hit, ×0.5; see `cattle-prod.md`). Chain hits apply jolt but don't react unless Volt 3 (§4.3); the arcs themselves are root events and do react |
| Lingering | none |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage per arc | 5–7 | 10–14 DPS single target, 30–42 vs 3+ enemies: per-wave eDPS near the SMG's 24 in typical packs, worse vs lone targets |
| Status per arc | 1 jolt stack (`statusStacks` 1, `statusEvery` 1) | |
| Rate | 2 pulses/s | |
| Range | 3.5–4 (short) | |
| Proc coefficient | **0.35** per arc (an aura tick is a root event, §3) | 2/s × 3 arcs × 0.35 ≈ 2.1 weighted hits/s |
| Tier scaling | damage ×1.0 / 1.5 / 1.7 / 2.1 (T1–T4); pulse rate flat; arcs as above; **radius flat** | **below the shared curve** because arcs are a count scaler: pack (≥ 5 targets) = 1.0 / 1.5 / 2.27 / 3.5× T1 (≤ 3.6). Arcs 3/3/4/5 on the full ×3.0 would be 5.0×. One count scaler only, so the old radius +0.2/tier is dropped |

**Element status:** jolt is implicit (`interactions.md` §4.3); no `effect:status`.

## Upgrade hooks
- **Recipe (Q-210, batch 2):** Auto-Turret + Tesla Coil → **Tesla Tower**.
- **Recipe:** Railgun + Tesla Coil → **Coilgun** (`progression.md`).
- Scales with tech damage, Damage %, attack speed (pulse rate), radius/area stats, `effect:aura` mutations, Shock and `strain:volt` (Volt 2 = **+1 jump on the jolt chains its arcs start, not +1 arc**, §6; Volt 3 lets chain hits react).
- **Overclocked:** an aura pulse is a **continuous** cycle: it builds heat **only if it hits ≥ 1 enemy** (§5.11, G06), and stops during a vent; chain jumps and reactions add none (§5.6). A coil with no one in range lets the 60 f cool-down start.
- Fits Bulwark / Threat builds: enemies come to you.

## Co-op
| Players | Notes |
|---|---|
| 1 | defensive core: pairs with a long-range aimed weapon |
| 2 | ally Cryo (Cryo Grenade, Mine Layer, Cryo Failure fills) sets up Shatter; ally Toxic (Spore, Acid) sets up Conduct. The coil owner triggers and gets credit |
| 3 | overlapping auras pick targets independently, so they often focus the same nearest enemies (fine: faster kills) |
| 4 | jolt from several players shares one jolt slot (per-stack owner). Aura rings must stay faint so four don't cover the floor |

- **Credit:** arc kills credit the owner. Reactions credit the coil owner when the arc lands the second element.
- **Owner out:** the aura **stops at once** (§5.6). Jolt already applied plays out per status rules.
- **Weapon dropped or sold** (G24, §5.6): the aura stops at once; applied jolt stays.
- **Camera:** the aura moves with the owner and is always in frame.

## Feel
- No hit-stop on arcs (only reactions get hit-stop). No shake.
- Audio: a low coil hum while enemies are in range, a sharp crack per pulse (one per pulse, not per arc).
- Hit flash per arc, within the 6-frame cap (pulses are 30 frames apart, so no conflict).

## Readability
- Arcs: **zigzag bolts** (shock shape), shock core color, 6-frame lifetime, thin owner-color glow at the coil end.
- Aura radius: a faint **dashed owner-color ring** at ~20% opacity, shown only while the coil has targets `(assumption; art confirms)`. Never the hostile jagged edge.

## Worst combo
- **Cryo Failure (or a Cryo teammate) + Tesla Coil in a dense crowd:** cryo-filled SMG / Bone Saw / drones freeze the pack (+1 chill stack per application), and every coil pulse Shatters each frozen enemy among its N targets, several bursts per second around the player.
- **Limits:** the global re-freeze lockout (§4.4: uptime ≤ 50%, no Shatter during lockout), Shatter needs frozen and consumes chill, 0.5 s per-target cooldown, N arcs per pulse, chain hits don't react, short radius, bosses never freeze (Frosted; Shatter ×0.5, 2 s cooldown), elites ×0.5 freeze. Cryo Failure keeps native Shock on the coil, so it doesn't self-Shatter.
- Also: Tesla + Spore Pod/Acid → **Conduct** on every corroded arc target; corrode jumps to 3 nearest enemies within 3 u, jolted ones first, then any (§4.9; depth 3, budget).

## Open / TBD
- Do arcs need line of sight? Proposal: yes (consistent with walls blocking projectiles).
- Balance check: T4 single target is 2.1× T1 (arcs don't stack on one enemy). Fits "weak vs lone targets"; confirm on the bench.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible at T1:** 0.5× single, ≈1.5× vs 3 enemies.
- **Adjust tier:** +1 arc per tier on top of the damage curve makes the T4 pack value 5.6× T1 (curve: 3.0). Proposed arcs **3/3/4/5**, or damage ×1/1.3/1.7/2.2 if it keeps +1 arc per tier.
- Shatters from a 6-damage arc are small, so the risk is control (freeze-lock on N frozen targets per pulse), not damage. That's covered by the re-freeze lockout. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §4.3, §6)
- **Volt 2 "+1 chain jump" = +1 jump on the jolt chains your arcs start, not +1 arc** (the chain is jolt's behaviour, so it means the same on every Shock weapon). M2 strain spec confirms.
- Jolt chain hits apply jolt but **don't react** unless Volt 3. Aura arcs are root events and do react. `effect:status` not needed (jolt implied by `element:shock`).

### 2026-11-03 qa-lead (M1 batch check)
- Edge: ≤ N arcs, ties by ID, LOS (TP-m1-58).
- Co-op: aura stops on out.
- Tools: `spawn dummy`.

**Revision 2026-11-04:** arcs 3→6 (+1/tier) → 3/3/4/5; tier damage ×1.0/1.5/2.1/2.8 → ×1.0/1.5/1.7/2.1, below the shared curve, because arcs 3/3/4/5 on the full ×3.0 still give 5.0× T1 at T4 (band 3.0–3.6×); radius +0.2/tier → flat (one count scaler); Volt 2 = +1 chain jump (registered); jolt chain numbers referenced; pulse = Overclocked heat cycle; element status implicit (§4.3), `effect:status` Open and "pending" removed. Still open: arc LOS.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G06 (pulse heats only on a hit), G22 (Conduct jumps), G24 (drop stops the aura).
