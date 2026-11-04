# Weapon: Spore Pod

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 unit = 1 m; frames at 60 fps (`combat-and-controls.md`). All numbers are proposals `(tune)`; values go in data (ADR-0003).

## Pitch
A bio launcher that lobs pods into the nearest crowd. Each pod bursts into a slow toxic cloud that eats armor while you keep moving.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto. Orbits the character (Q-067) and fires from its orbit slot |
| Targeting rule | `nearest` (on screen, in range) |
| Role | zone / crowd softener (armor shred for the team) |
| Tags | `mode:auto` `family:bio` `delivery:area` `element:toxic` `tier:1`–`4` |
| Tier range | 1–4 |
| Power band | weak single target, strong in packs; rises with team size (corrode helps everyone) |

## Behavior
| Step | Frames | Detail |
|---|---|---|
| Cooldown | 90 (range 75–105) | then picks the nearest enemy |
| Lob | 18 | arcs to the target's position **at fire time** (no lead, no homing); ignores enemies and walls in flight |
| Cloud | 210–240 | radius 1.6–2.0; a **friendly zone** (enemies only) |
| Ticks | entry, then every 30 | per the zone rule (Issue 4) applied to enemies. Each tick is a root event (`interactions.md` §3). Re-entering within 30 frames gives no extra tick `(assumption)` |
| Overlap | — | an enemy is ticked by **at most one cloud per weapon copy** (one tick timer per enemy per copy). Two copies, or two players, tick separately |
| Cap | **3 clouds per copy** | a 4th replaces the oldest (it fades over 12 frames). Natural uptime ≈ 2.5, so the cap rarely bites |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage per cloud tick | 4–5 (3–4 if the sim runs hot) | ≈ 8–10 DPS per enemy inside. With ≈ 2.5 clouds alive, balance puts it at ≈ 1.2–1.8× the SMG per wave, plus corrode |
| Status per tick | 1 corrode stack (`statusStacks` 1, `statusEvery` 1) | corrode is the real payload |
| Rate | 0.57–0.8 pods/s | |
| Range | 7–8 (mid) | |
| Proc coefficient | **0.2** per tick (zone ticks are root events, §3) | ≈ 2–4 coefficient-weighted hits/s in a pack, near the SMG's 3.6 |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); cadence flat; radius ×1.0 / 1.0 / 1.04 / 1.08 | shared tier curve (`weapons.md`). Radius is a count scaler: ≈ ×1.17 area at T4, so a dense pack ≈ 3.5× T1 (≤ 3.6) |

**Element status:** corrode is implicit (`interactions.md` §4.3); no `effect:status`. Corrode (`interactions.md` §4.9; systems owns the row): **2 armor shred per stack** (`armorShredPerStack`, range 2–3; 5 stacks strip 10), floor 0, plus a DoT that **snapshots the applying cloud tick**: `dotFraction` 0.04 (0.03–0.05) of the tick after step 4, per stack per second (§4.6; ≈ 0.18 DPS per stack at 4–5 per tick). Shred is the payload.

## Upgrade hooks
- **Recipe:** Bone Saw + Spore Pod → **Rot Grinder** (`progression.md`).
- Scales with bio damage, Damage %, area/radius stats, attack speed (cooldown), Toxic and `strain:toxin` mutations (faster corrode, spread on death).
- Duration stats lengthen clouds but **not** the cap.
- **Overclocked:** each pod lob is an attack cycle (builds heat, stops during a vent); cloud ticks add none (§5.6).

## Co-op
| Players | Notes |
|---|---|
| 1 | clouds soften Brutes and Guards for your other weapons |
| 2 | corrode from both players goes into the enemy's one corrode slot (per-stack owner, cap 5); armor shred sums in one pool, floor 0 (§5.5) |
| 3 | overlapping clouds from different players each tick; the owner edge tells whose is whose |
| 4 | worst clutter case: up to 12 Spore clouds if everyone takes it. Player-VFX opacity setting applies |

- **Credit:** a cloud kill credits the cloud's owner (§5.7), also while the owner is out.
- **Owner out:** no new pods; existing clouds tick to the end and keep crediting the owner.
- **Camera:** clouds that leave the frame keep ticking. They are never targets, so no edge indicator.
- **Friendly fire (Ascension 7):** TBD whether friendly zones join FF (`difficulty.md`). Default: never hurts players.

## Feel
- No hit-stop, no shake (trauma 0). Launch: soft "thup", 0.03-unit visual kick on the orbiting pod.
- Burst: low puff on landing; ticks are silent except a quiet hiss (audio mixes it under).
- Hit flash on ticks at most every 30 frames per enemy (within the 6-frame cap).

## Readability
- Pod in flight: **round droplet** (toxic shape), toxic core, owner-color trail.
- Cloud: soft puffs at low opacity, **soft/dashed owner-color edge**. Never the hostile jagged/stripe edge (`enemies.md`), so it can't be mistaken for Spitter acid.

## Worst combo
- **Spore Pod + any Thermal source (Incinerator, Flare Pistol) in a packed crowd:** a burning enemy gets corrode from the next cloud tick → Combust → burn spreads → the next tick re-corrodes the neighbors → Combust again. Each cloud tick is a **new root event**, so the depth limit resets every 30 frames and the loop runs as long as the clouds last.
- **Limits (accepted as intended synergy, §3):** the 0.5 s per-target Combust cooldown (≤ 2 Combusts/s per target), Combust consuming both statuses, **spread burn doesn't react** (§4.3), **≤ 1 Combust blast per victim per 0.5 s**, the 3-cloud cap and cloud duration. Sim test **S-1** (`interactions.md` §8) sets the pass bar.
- Also: Spore + Tesla Coil → Conduct on every arc tick (see `tesla-coil.md`).

## Open / TBD
- Dropping the weapon (G24): live clouds **persist**, credited by owner + weapon ID (`interactions.md` §5.6).
- Optional targeting variant "skip enemies already inside your own cloud" would be a new targeting-rule value; not proposed for the slice.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible-high:** the spec's eDPS counts one cloud. About 2.5 clouds alive (partly overlapping) gives ≈1.2–1.8× SMG per wave, plus corrode. Keep tick damage 4–5 only if the sim agrees; fallback range 3–4.
- **Blocker (worst combo #2):** with Thermal, each cloud tick re-corrodes burning enemies at the Combust cooldown cadence (30 f). That loop is self-sustaining. If Combust explosions hurt neighbours, damage grows with density: 8–15 neighbours → 75–270 DPS per enemy, no input.
- **Limit:** each enemy takes Combust explosion damage at most once per 0.5 s (shared), and burn from a Combust spread doesn't check reactions. Sim it in a 4P 300-enemy pack. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §3, §4.3, §8)
- **Zone ticks registered as root events** (§3). The cross-tick Combust loop is **accepted** with these limits: per-target 0.5 s cooldown, consumes both, **spread burn doesn't react** (all follow-up status applications, §4.3), **≤ 1 Combust blast per victim per 0.5 s**, 3 clouds per copy. Sim test **S-1** (§8) defines the pass criteria.
- `effect:status` not needed: corrode is implied by `element:toxic`.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: Combust loop S-1 (C2, TP-m1-44).
- Co-op: clouds credit while owner out.
- Tools: event-queue overlay.

**Revision 2026-11-04:** tier ×1.0/1.5/2.1/2.8 → shared ×1.0/1.5/2.2/3.0; radius +0.15/tier → ×1.0/1.0/1.04/1.08 (+0.15/tier gave ≈4.7× T1 at T4 in a dense pack); eDPS note updated to balance's 1.2–1.8× (tick fallback 3–4); element status implicit (§4.3), `effect:status` Open and "pending" removed; zone ticks = root events and Combust-loop limits per §3/§4.3 (S-1); lob = Overclocked heat cycle. Left open: G24.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G03 (corrode DoT snapshot 0.04), G22 (shred 2 per stack), G24 (clouds persist, owner + weapon ID).
