# Weapon: Railgun

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-24

Units: world units (1 u = 1 m); frames at 60 fps (`combat-and-controls.md`). Numbers are proposals `(tune)`; data holds the real values (ADR-0003). Slate row #4 (`weapons.md`).

## Pitch
Line them up, watch the sight line brighten, and punch one slug through the whole queue.

## Identity
| Field | Value |
|---|---|
| Fire mode | aimed (right stick / RT focus / LMB held). Falls back to auto when idle |
| Targeting rule | aim direction, with pad aim assist (`combat-and-controls.md`). **Fallback:** `nearest` enemy in range and on screen |
| Role | lane damage: a piercing line, heavy single hits |
| Tags | `mode:aimed` · `family:firearm` · `delivery:beam` · `effect:pierce` · `tier:1`–`tier:4` |
| Element | none (can be filled) |
| Unique effects | **charge** (aimed shots charge automatically) → **pierce** |
| Power band | grows late: pierce pays off more as crowds get denser |
| Display (Q-067) | held; points where you aim |

## Behavior (aim states)
Charge happens on its own while aiming: no button, no release. Each aimed cycle is **charge 40 f → fire → recover 20 f = 60 f**.

| State | Does |
|---|---|
| **Aiming** | Charges for 40 f while a thin owner-color sight line grows along the beam path. Fires a **charged beam** in the current direction (it can turn during the charge). Pierces up to N enemies, 3 f hit-stop on each one hit |
| **Grace** (12 f) | Keeps charging in the last direction and fires if the charge finishes inside grace. **If grace ends mid-charge, the charge is lost** (no shot); the weapon is ready and fires its **uncharged fallback shot** at the next valid target, then runs fallback cooldowns (G08) |
| **Focus** (RT held) | Same as aiming, in the last aimed direction, for as long as RT is held. Good for a fixed lane in corridors |
| **Fallback** | **No charge.** An instant uncharged beam at the nearest enemy every 133 f (−55% rate). Stops at the first enemy (no pierce), no hit-stop, no sight line |

**Built vs spec** (2026-11-24): the plain/hand split is built (`unchargedPierce` 0; `chargedPierce` 4 = 5 enemies; `chargedDamageScale` 1.05), but the **40 f charge isn't**: by hand it fires instantly every 60 f. Issue 23 shows the charge as presentation only: the laser sight fills over the last `aimState.chargeFillFrames` 40 of the hand cooldown and glints when ready (Q-165 (b)). The real sim charge and its grace rule stay `TBD:`.

- Beam: instant, 0.35 u hit radius, visible 6 f then fades over 6 f. Stopped by cover (assumption).
- **State changes mid-cycle** (G08, `combat-and-controls.md`): the remaining cooldown rescales by the rate ratio (fallback → by hand × 0.45, by hand → fallback ÷ 0.45), so starting to aim never waits out the 133 f fallback cooldown and toggling gains nothing. Grace and focus are by-hand states, so a charge keeps building through them.
- Aim assist (Default ±8°) bends the beam onto the target nearest the aim line, and pierce continues along the bent line.

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage per hit (uncharged = charged base) | 42–48 | paper ≈45 DPS at 1/s ≈ **1.9×** the SMG's 24 |
| Charged damage multiplier | ×1.0–1.1 | charge is mostly about pierce; ×1.2 would be 2.25× before pierce |
| Pierce (charged) | 5 / 5 / 6 / 6 enemies (T1–T4; T1 range 4–6) | the unique payoff for aiming, on top of the 1.9×. +1 only at T3 so a saturated lane stays ≤ 3.6× T1 at T4 (3.0 × 6/5) |
| Rate | 1.0/s aimed (60 f); 0.45/s fallback (133 f) | fallback ≈0.85 eDPS (`weapons.md`) |
| Range | 14–16 u (long band) | reaches across most of the max-zoom frame |
| Proc coefficient | 0.8–1.0 per enemy hit | each pierced enemy is its own root hit; 5 × 0.8 = 4/s, near the SMG's 3.6 |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); rate flat; pierce as above | shared tier curve (`weapons.md`). T4: 3.0× single, 3.6× in a full lane |

**Element status:** none native. If filled, the status is implicit (`interactions.md` §4.3) on each enemy hit, pierced ones included: data `statusStacks` 1, `statusEvery` 1. Fallback shots apply it too (it's the element, not a unique effect).

## Upgrade hooks
- Scales with: Damage %, firearm damage, crit (big hits make crit swingy), attack speed (shortens both charge and recovery, in proportion), range. Pierce mutations add to N.
- Catches mutations on `mode:aimed`, `family:firearm`, `delivery:beam`, `effect:pierce`. Neural strain (+aimed burst) fits it.
- **Slice recipe:** Railgun + Tesla Coil → **Coilgun** (hybrid; a beam that chains Shock along its path, with a charge shot when aimed; `progression.md`).
- Characters: a Cryo Failure fill turns it into a line-chiller. Overclocked gives a shorter cycle.

## Co-op
| Players | Notes |
|---|---|
| 1 | The pure skill pick. Corridors with RT focus make it a no-attention lane |
| 2 | The partner herds enemies into a line (Bulwark Threat, Bone Saw holding a spot) and the Railgun cuts the queue |
| 3 | The beam pierces through enemies that teammates are also hitting; credit goes per target |
| 4 | Up to 4 charge lines at once. Shake stays inside the 0.3 player cap; the hit-stop cap (8 entities) may skip some |

- **Kill credit:** the Railgun owner, for every enemy it kills along the line.
- **Shared stacks:** filled statuses go into each enemy's shared slot, with a per-stack owner.
- **Out:** the charge is cancelled and the weapon stops. On revive it starts a fresh cycle.
- **Camera:** the beam isn't stopped by the hard wall, but fallback targets only on-screen enemies.
- **Friendly fire (Ascension 7 only):** the beam pierces through allies and damages them at the `difficulty.md` share (assumption).

## Feel
- Charged fire: 3 f hit-stop on each hit entity (cap: 1 per entity per 20 f, 8 entities at once). Shake 0.08–0.10 trauma (tune) under the 0.3 player cap. Recoil 0.1 u (the budget max).
- Uncharged fallback shot: no hit-stop, 0.03 trauma, a thinner beam.
- Sound: a rising whine over the 40 f charge, then a hard crack. Without the rising cue, a fallback shot reads as "uncharged".

## Readability
- Beam core: pale off-white (neutral), slim capsule texture. A filled element tints the core and adds its shape pattern along the beam.
- Owner: the sight line and the beam's edge glow in the owner color.
- **Must never look like the Sniper drone's laser** (enemy hue, solid). The Railgun sight line is owner-color and **dashed** (proposal for art).

## Worst combo
**Cryo Failure Railgun + Tesla Coil or Cattle Prod.** The filled Cryo plus Cryo Failure's +1 lays 2 chill stacks on up to 5 enemies per charged shot, and a teammate's arcs then Shatter the whole line.
- **Limits:** `freezeAt` 5, so 2 stacks per shot needs 3 shots (3 s) to freeze the line; the global re-freeze lockout (§4.4) keeps uptime ≤ 50%; Shatter needs frozen targets; the per-type cooldown is 0.5 s per target; stacks are consumed; depth 3; Cryo Failure has −damage; bosses never freeze (Frosted).
- **Closed:** a Coilgun from a *Cryo-filled* Railgun drops the fill, because the recipe's explicit `element:shock` is authoritative (`interactions.md` §6 fusion row). No self-Shattering Coilgun.

## Open / TBD
- `(prototype)` Auto-charge vs "hold to charge, release to fire" (that would need a button on pads, which clashes with RT focus). Smallest test: the aim bench, both variants, 5 testers.
- `(prototype)` Losing the charge when grace runs out: does it feel punishing on flick-aimers?

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** 45 paper = 1.88×; fallback 0.84×. **Adjust** the charged multiplier to ×1.0–1.1: at ×1.2 it's 2.25× before pierce.
- Pierce 5 is the lane payoff: 5.6× an SMG vs a lane of 3 at h=1, about 3.9× at h=0.7. Fine as the aim reward. Drop to 4 (+1/tier) only if the aim bench shows lane h > 0.7.
- **Risk:** a Cryo-filled Railgun → Coilgun that keeps the fill next to the recipe's Shock would be a self-Shattering piercing beam. Proposal: the recipe's listed elements win, and a fill survives only if the recipe lists none (systems-designer). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §6)
- **Open answered:** a recipe's explicit element list is authoritative; a parent's filled element survives only where the recipe says "inherits parent X's element" (or lists none, `progression.md` §3.3 rule 5). Coilgun lists `element:shock`, so a Cryo-filled Railgun's Cryo is dropped: no self-Shattering Coilgun. Matches balance's proposal.
- Freeze threshold `freezeAt` 5 and the global re-freeze lockout (§4.4) cover the line-chiller worst combo.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: charge lost at grace end (TP-m1-49, G08); hit-stop cap (TP-m1-77).
- Co-op: 4 charge lines.
- Tools: `step`.

**Revision 2026-11-04:** charged multiplier ×1.0–1.2 → ×1.0–1.1; tier ×1.5–1.7/2.2–2.6/3.2–3.8 → shared ×1.0/1.5/2.2/3.0, rate flat; pierce +1/tier (5→8) → 5/5/6/6, because +1 every tier gives a full-lane T4 of 4.8× T1 against the 3.0–3.6× band; element status implicit (§4.3), "pending" removed; Coilgun fill question closed (§6); freeze limits use `freezeAt` 5 + lockout. Left open: G08 (aim-state timing). Pierce 4 only if the aim bench shows lane h > 0.7 (balance).
**Revision 2026-11-04 (gaps):** applied QA gap decision G08: cooldown rescale on aim-state changes; charge lost at grace end, then an uncharged fallback shot.
