# Weapon: Bone Saw

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: world units (1 u = 1 m); frames at 60 fps (`combat-and-controls.md`). Numbers are proposals `(tune)`; data holds the real values (ADR-0003). Slate row #9 (`weapons.md`).

## Pitch
Surgical blades whirl around you. Walk into the crowd and let them do the work.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto (always on). The right stick does nothing for it |
| Targeting rule | none: the saws orbit all the time and hit whatever they touch |
| Role | crowd and close defense; rewards standing in the swarm |
| Tags | `mode:auto` · `family:melee` · `delivery:strike` · `tier:1`–`tier:4` |
| Element | none (can be filled) |
| Power band | grows with crowd density; strong with tanky characters |
| Display (Q-067) | **the saws are the orbit display**; there's no separate model |

## Behavior
| Item | Value |
|---|---|
| Saws | 2 / 2 / 3 / 3 (T1–T4), evenly spaced |
| Orbit | radius 1.1–1.3 u around the player's centre; saw hit radius 0.4 u, so the hit band is ≈0.7–1.7 u, which covers Crawler contact distance (≈0.8 u) |
| Spin | 1 revolution per 60 f at base. Attack speed scales the spin, **capped at 2.5 rev/s** (assumption: above that the ring reads as a solid disc) |
| Hit rule | **each saw hits a given enemy at most once per revolution** (with 2 saws, a hit every 30 f at base). Decided (G16, `combat-and-controls.md` Weapon hit rules); the numbers below use it |
| Heat | a revolution is a **continuous** cycle: it adds Overclocked heat **only if a saw hits ≥ 1 enemy** that revolution. A spin that hits nothing adds no heat, so the 60 f cool-down starts when the fight moves away (G06, `interactions.md` §5.11) |
| Cover | saws pass through cover (assumption: they're short-range and always on) |
| No knockback | it grinds, it doesn't push (Riot Shield's job) |
| Dash | keeps spinning; the saws move with you |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage per saw hit | 7–9 | |
| Hits per enemy | 2/s (2 saws × 1 rev/s) | |
| Single-target DPS | 14–18 ≈ **0.6–0.75×** the SMG | the trade-off: weak alone, strong in the swarm |
| Crowd DPS | ×N enemies in the band (3–6 in a dense wave ≈ 2–4×) | balance measures per wave |
| Proc coefficient | 0.3–0.4 | many hits across many targets |
| Status per hit (if filled) | `statusStacks` 1, `statusEvery` 1 (data; raise `statusEvery` if balance needs a throttle) | |
| Tier scaling | damage ×1.0 / 1.5 / 1.5 / 2.0 (T1–T4) with saws 2 / 2 / 3 / 3; spin rate flat | lowered damage steps because the saw count rises: total 1.0 / 1.5 / 2.25 / 3.0× T1, single and pack (inside 3.0–3.6×) |

**Element status:** none native. If filled, the status is implicit (`interactions.md` §4.3) on every saw hit. The low coefficient gates it (> 0) but doesn't scale it, so a filled saw is the slice's top status spreader.

## Upgrade hooks
- Scales with: Damage %, melee damage, attack speed (spin, up to the cap), crit, flat damage. Range stats don't widen the orbit (assumption).
- Catches mutations on `mode:auto`, `family:melee`, `delivery:strike`. Myo strain (armor, shockwave on hit taken) fits a "stand in it" build.
- Element-less, so Cryo Failure, Thermal Core and element serums fill it.
- **Slice recipe:** Bone Saw + Spore Pod → **Rot Grinder** (auto; spinning saws leave toxic spores; `family:melee`+`bio`, `delivery:strike`+`area`, `element:toxic`; `progression.md`).
- Characters: **Bulwark** (Threat pulls enemies in, armor keeps you up) is the natural pair. Overclocked spins faster, up to the cap.

## Co-op
| Players | Notes |
|---|---|
| 1 | Everything comes to you, so it gets full value. Kite in circles and let the band catch chasers |
| 2 | A Bulwark with saws is the anchor, and the partner shoots into the clump around them |
| 3 | Allies standing close (pack bonus) overlap rings. Saws pass through allies harmlessly |
| 4 | Up to 4 players × 3 saws in a huddle. The owner-color rims are essential, and so is the player-VFX opacity setting |

- **Kill credit:** the saw's owner.
- **Shared stacks:** filled statuses go into the enemy's shared slot with a per-stack owner.
- **Out:** the saws vanish with the player (it's a weapon, not a summon). They come back on revive, already spinning.
- **Camera:** none (the ring moves with the player). Enemies don't avoid the ring (assumption).
- **Friendly fire (Ascension 7 only):** saws hit allies in the band at the `difficulty.md` share (assumption).

## Feel
- No hit-stop. Shake 0. Hit flash obeys the 1-per-enemy-per-6-f cap (a saw hit every 30 f is well inside it).
- Sound: a constant low whir (loops; it doesn't stack per saw) plus a wet "zip" per hit, thinned by audio at high counts.

## Readability
- Saws: toothed discs, pale off-white core (neutral), **owner-color rim**. A filled element tints the core and adds its shape motif to the teeth.
- A faint motion-blur arc in owner color behind each saw. No full ring decal (that would read as a zone).

## Worst combo
**Cryo Failure + Bone Saw + Cattle Prod** (same player): every enemy in the band takes 2 chill stacks per saw hit, reaches `freezeAt` 5 in 3 hits (≈ 1 s), and the prod Shatters them in turn. With a Tesla Coil teammate it's a ring of Shatters.
- **Limits:** the global re-freeze lockout (§4.4: uptime ≤ 50%, no Shatter during lockout); the `statusEvery` throttle if needed; the hit rule (once per saw per revolution); spin cap 2.5 rev/s; 0.5 s per-type reaction cooldown; Shatter consumes; Cryo Failure has −damage; bosses never freeze (Frosted).
- Runner-up: Bulwark Bone Saw parked in a choke during a Hold objective, where enemies queue into the band. Intended synergy; watch it in the slice playtest.

## Open / TBD
- `(prototype)` Does the 3rd saw at T3 read as a real upgrade when T3 damage equals T2? Smallest test: 1 player, flat arena, Crawler waves, T2 vs T3.

## Review notes
- **2026-12-22 (user: melee is "way underpowered compared to the risk of getting close"; main session):** damage 8 → **14**, saws 2 → **3** at every tier (the data never followed the 2/2/3/3 plan), orbit 1.2 → **1.6 u**, saw radius 0.4 → **0.5 u**, so the hit band is 1.1–2.1 u plus the enemy's own radius. **While held:** +2 armor, and melee hits heal 1% of their damage (each copy counts; lifesteal is capped at 1.5% of max HP per second). The tables above show the old numbers; combat-designer to fold these in. Report: `docs/balance/2026-12-22-melee-and-items.md`.

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** 0.67× single, ≈3× in a 4–5 enemy band.
- **Adjust tier:** the 3rd saw at T3 (+50% hits) on top of ×1.7–1.9 / ×2.4–2.8 damage gives 2.6–2.9× / 3.6–4.2× single, above the curve. Proposed damage ×1.0/1.5/1.5/2.0 with saws 2/2/3/3, which gives 1.0/1.5/2.25/3.0.
- **Risk:** under flat burn data, a Thermal-filled saw adds 20 DPS to every enemy in the band (≈6.75× SMG in a crowd). A hit-snapshot burn fixes it. It's the slice's top status spreader, so Cryo Failure needs the re-freeze lockout. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §4.3, §4.4)
- **Open answered:** statuses ignore the coefficient's size (it gates, doesn't scale), so a filled saw is the top status spreader, as feared. Guards: the global re-freeze lockout (§4.4) and the per-weapon `statusEvery` throttle (data) if balance needs it.

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G16 (decision):** Issue 15 says "at most once per spin per enemy"; this spec says once **per saw** per revolution (2 hits/s with 2 saws). The two halve or double the DPS, and the Issue 15 test asserts the Issue text. Pick one.
- Related: `overclocked.md` G06 asks whether a spin that hits nothing is a heat cycle.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: idle-spin heat (G06); spin cap (TP-m1-53).
- Co-op: 4 overlapping rings (C5).
- Tools: `heat`.

**Revision 2026-11-04:** tier damage ×1.4–1.5/1.7–1.9/2.4–2.8 → ×1.0/1.5/1.5/2.0 with saws 2/2/3/3 (T4 = 3.0× T1); element status implicit (§4.3, `statusStacks`/`statusEvery`), coefficient gates; "pending" removed; Worst combo uses `freezeAt` 5 + lockout. Left open, not decided here: G16 (hit rule) and G06 (idle-spin heat). *(Both closed by the gaps revision below.)*
**Revision 2026-11-04 (gaps):** applied QA gap decisions G06, G16: once per saw per revolution; a revolution that hits nothing adds no Overclocked heat.
