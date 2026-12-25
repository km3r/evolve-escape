# Weapon: Acid Sprayer

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-24

Units: 1 unit = 1 m; frames at 60 fps (`combat-and-controls.md`). All numbers are proposals `(tune)`; values go in data (ADR-0003).

## Pitch
A pressurized acid hose: sweep a narrow stream through a line of enemies and paint the floor with pools that keep eating them.

## Identity
| Field | Value |
|---|---|
| Fire mode | aimed. Held, points where you aim (Q-067) |
| Targeting rule | right-stick direction / cursor; fallback `nearest` |
| Role | lane control + armor shred; mid-short range |
| Tags | `mode:aimed` `family:bio` `delivery:area` `element:toxic` `effect:pierce` `tier:1`–`4` |
| Tier range | 1–4 |
| Power band | flat; scales with skill (sweeping lines) more than with tier |

## Behavior
The stream is a pulse every **6 frames**: a narrow cone, half-angle 12–15°, length 5–6 units. Each pulse hits the nearest *pierce* enemies inside the cone (front to back). Walls stop the cone.

| Aim state | What it does |
|---|---|
| **Aiming** (stick past deadzone / LMB held) | full rate, cone, **pierce**, **pools** |
| **Grace** (12 frames after release) | same as aiming, in the last direction |
| **Focus** (RT held, stick idle) | same as aiming, locked to the last aimed direction, for as long as RT is held |
| **Fallback** | pulse every **13 frames** (−55%, in pairs), a **thin stream at the lock target, first enemy only**: no pierce, no pools. Status still applies (it's the element, not a unique effect, §4.3) |

**Plain shot vs hand shot** (Q-165 (b), 2026-11-24; `weapons.md`): the stream is data, `delivery/cone` `fallbackHalfAngleDegrees` **5** (4–10) and `fallbackTargets` **1** (1–3; balance-analyst confirms against the trap line). Pools are already hand-only in the build; **not built yet:** the fallback still fires the full 20° × 2 cone (Issue 23).

**State changes mid-cycle** (G08, `combat-and-controls.md`): the remaining pulse cooldown rescales by the rate ratio (fallback → by hand × 0.45; by hand → fallback ÷ 0.45). The 30 f pool counter follows the charge rule: grace and focus keep it building; **when grace ends it's lost** (fallback isn't continuous aimed spray) and restarts from 0 on the next aim.

**Friendly acid pool (unique effect):** after every **30 frames** of continuous aimed spray (aiming, grace and focus all count), a pool lands at the cone tip (or where a wall cut the stream).
| Pool | Value |
|---|---|
| Radius | 1.0–1.3 |
| Duration | 180–240 frames |
| Ticks | entry, then every 30 (zone rule, enemies only); each tick is a root event (§3); re-entry within 30 frames gives no extra tick `(assumption)` |
| Overlap | at most one pool tick per enemy per weapon copy |
| Cap | **3 pools per copy**; a 4th replaces the oldest |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage per pulse | 2.5–3 | ≈ 1.05–1.25× the SMG single target, ≈ 2.5–3× in a line (balance). **Cone: deliberately below the 1.9× paper target**, because a cone lands far more often than a bullet (higher *h*) |
| Pierce | 2 / 3 / 4 / 5 (T1–T4; +1 per tier) | |
| Pool tick | 2–3 damage + 1 corrode stack (its DoT snapshots the tick, §4.6) | |
| Status per pulse | 1 corrode stack (`statusStacks` 1, `statusEvery` 1) | |
| Rate | 10 pulses/s aimed; 4.5/s fallback | |
| Range | 5–6 (mid, low end) | |
| Proc coefficient | **0.1** per pulse hit; **0.1** per pool tick (zone tick = root event, §3) | 10/s × up to 2 targets × 0.1 ≈ 2 at T1 |
| Tier scaling | damage ×1.0 / 1.2 / 1.3 / 1.4 (T1–T4); rate flat; pierce as above | **below the shared curve** because pierce is a count scaler: with a saturated line, pack = 1.0 / 1.8 / 2.6 / 3.5× T1 (≤ 3.6). The shared ×3.0 with pierce 5 would be 7.5× |

**Element status:** corrode is implicit (`interactions.md` §4.3), also on fallback pulses; no `effect:status`. Corrode (`interactions.md` §4.9): **2 armor shred per stack** (`armorShredPerStack`, range 2–3; 5 stacks strip 10), floor 0, plus a small DoT that **snapshots the applying hit**: `dotFraction` 0.04 (0.03–0.05) of the pulse or pool tick after step 4, per stack per second (§4.6). At 2.5–3 per pulse the DoT is ≈ 0.1 DPS per stack: the shred is the job.

## Upgrade hooks
- **Recipe:** Acid Sprayer + Incinerator → **Napalm Lance** (`progression.md`).
- Scales with bio damage, Damage %, attack speed (pulse rate), `effect:pierce` mutations (pierce count), `mode:aimed` mutations, area and duration stats (pools), Toxic and `strain:toxin`.
- Neural strain "+15% aimed burst" applies to stream pulses, not pools (pools are lingering zones).
- **Overclocked:** heat per pulse cycle, never per target; pool ticks add none (§5.6, S-3).

## Co-op
| Players | Notes |
|---|---|
| 1 | pools hold a corridor while you turn to aim elsewhere |
| 2 | your corrode and an ally's share one corrode slot (per-stack owner, cap 5); a corroded line is the natural setup for an ally's Incinerator or Flare (Combust, credited to the trigger) |
| 3–4 | up to 12 pools if everyone carries it; dashed owner edges separate them. Pools never block or hurt players |

- **Credit:** pulse kills credit the sprayer; pool kills credit the pool's owner, also while out.
- **Owner out:** spray stops; pools tick to the end and keep crediting.
- **Camera:** off-screen pools keep ticking. The aim line stays on screen (the owner is always in frame).

## Feel
- No hit-stop (continuous weapon). Shake: none. Recoil: 0.02-unit visual wobble on the held nozzle.
- Audio: a looped hiss while firing (one loop per player, not per pulse); pool landing "splat".
- Hit flash: at most every 12 frames per enemy from this weapon (cap is 6); damage numbers merge (>10/s).

## Readability
- Stream: **round droplets** in the toxic core color, with an owner-color edge on the stream's outer droplets; plus the owner-color aim line.
- Pools: low-opacity toxic fill, **soft/dashed owner-color edge**, never the hostile jagged edge (Spitter pools).

## Worst combo
- **Acid Sprayer + Incinerator on one player:** two cones aimed the same way corrode and burn the same 3–5 enemies, so every one Combusts at the 0.5 s cooldown cap, and burn spreads into the corroded pools' crowd. It also gives most of **Napalm Lance**'s pitch ("a stream that can Combust on its own") without fusing.
- **Limits:** per-target Combust cooldown, ≤ 1 Combust blast per victim per 0.5 s (§4.3), Combust consumes both statuses, depth 3, short range (you stand near the crowd), two slots and full attention. **Napalm Lance must reach ≥ 1.3× the pair's pack eDPS in one slot** (recipe review, §8).

## Open / TBD
- Aim assist on cones: proposal: off for this weapon (`aimAssist: false` in data), since the cone is wider than the ±8° Default. Needs a check with the aim bench.
- Dropping the weapon (G24): live pools **persist**, credited by owner + weapon ID (`interactions.md` §5.6).
- Balance check: the lowered damage steps make T4 single target ≈ 1.4× T1. If that reads as a dead upgrade, the alternative is pierce +1 only at T3 and T4 with steeper damage (balance picks).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Adjust:** 35 single ≈1.46× and pierce 3 in a cone ≈4.4× in a line. Agreed that cones need < 1.9× paper. Proposed **2.5–3 per pulse, pierce 2 (+1/tier)**: ≈1.05–1.25× single, ≈2.5–3× in a line. Fallback 0.66× is fine.
- Self-Combust with Incinerator (worst combo #3) is bounded by the per-target cooldown plus the proposed per-victim Combust cap. **Napalm Lance must reach ≥1.3× the pair's pack eDPS in one slot.**
- Corrode needs numbers. Proposal: 2–3 armor shred per stack (5 stacks strip 10–15), plus a small DoT that snapshots the hit like burn. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §3, §5.5, §8)
- Pool ticks are **zone ticks = root events** (§3). `effect:status` not needed (corrode implied by `element:toxic`).
- Corrode from several players fills one slot (cap 5); shred = per-stack × stacks; "strongest only" applies to instance debuffs, not corrode (§5.5 clarified).
- Napalm Lance vs the pair: recorded in §8; recipe review must show ≥ 1.3× the pair per slot.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: pool cap 3/copy; aimed → fallback mid-spray (TP-m1-55, G08).
- Co-op: 4P × 3 pools readability (C5).
- Tools: aim-state overlay, `step`.

**Revision 2026-11-04:** damage 3–4 → 2.5–3; pierce 3 (+1/tier) → 2 (+1/tier: 2/3/4/5); tier ×1.0/1.5/2.1/2.8 → ×1.0/1.2/1.3/1.4, below the shared curve, because pierce +1/tier on the full ×3.0 gives 7.5× T1 in a line at T4 (band 3.0–3.6×); cone below 1.9× paper stated; element status implicit (§4.3), `effect:status` Open and "pending" removed; pool ticks = root events; Napalm Lance ≥ 1.3× bar noted. Left open: G08, G24.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G03 (corrode DoT snapshot 0.04), G22 (shred 2 per stack), G08 (cooldown rescale; pool counter lost at grace end), G24 (pools persist, owner + weapon ID).
