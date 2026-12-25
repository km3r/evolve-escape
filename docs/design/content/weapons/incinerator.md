# Weapon: Incinerator

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-24

Units: 1 unit = 1 m; frames at 60 fps (`combat-and-controls.md`). All numbers are proposals `(tune)`; values go in data (ADR-0003).

## Pitch
A short, wide flamethrower: wade into the pack, sweep fire through everything in front of you, and leave it burning.

## Identity
| Field | Value |
|---|---|
| Fire mode | aimed. Held, points where you aim (Q-067) |
| Targeting rule | right-stick direction / cursor; fallback `nearest` |
| Role | close-range crowd burst + burn |
| Tags | `mode:aimed` `family:bio` `delivery:area` `element:thermal` `effect:pierce` `tier:1`–`4` |
| Tier range | 1–4 |
| Power band | strong early in packs; risky (short range) against Brutes and Bloaters |

**vs Acid Sprayer:** Incinerator is wider, shorter and hits more targets per pulse, with no lingering zone. Acid Sprayer reaches further and leaves pools.

## Behavior
A pulse every **6 frames**: a wide cone, half-angle 25–30°, length 3.5–4 units. Each pulse hits the nearest *pierce* enemies inside the cone. Walls stop it. Nothing lingers on the ground.

| Aim state | What it does |
|---|---|
| **Aiming** | full rate, wide cone, **pierce** |
| **Grace** (12 frames) | same, in the last direction |
| **Focus** (RT held) | same, locked to the last aimed direction |
| **Fallback** | pulse every **13 frames** (−55%, in pairs), a **narrow jet at the lock target**: no wide cone. Burn still applies (§4.3) |

**Plain shot vs hand shot** (Q-165 (b), 2026-11-24; `weapons.md`): the jet is data, `delivery/cone` `fallbackHalfAngleDegrees` **6** (4–10) and `fallbackTargets` **2** (1–3; was "first enemy only" here: balance-analyst picks 1 or 2 against the trap line). **Not built yet:** the build fires the full 28° × 3 cone on fallback; Issue 23 fixes it. Live/Idle cues: cone indicator + tip reticle by hand; idle pulses drawn ×0.6 width with a grey edge.

**State changes mid-cycle** (G08, `combat-and-controls.md`): the remaining pulse cooldown rescales by the rate ratio (fallback → by hand × 0.45; by hand → fallback ÷ 0.45), so toggling gains nothing.

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage per pulse | 2.5–3 | with snapshot burn ≈ 1.2× the SMG single target, ≈ 5× in a pack, ≈ 0.6× fallback (balance). **Cone: deliberately below the 1.9× paper target**, because a wide cone has very high hit efficiency. Still the best pack weapon, paid for by 3.5–4 u range |
| Pierce | 3 / 4 / 5 / 6 (T1–T4; +1 per tier, **max 6** including pierce mutations) | |
| Status per pulse | 1 burn stack (`statusStacks` 1, `statusEvery` 1) | burn caps at 5 stacks (§4.1), so the cap is reached in ~0.5 s and extra pulses refresh the duration; a strictly stronger stack replaces the weakest (§4.7) |
| Rate | 10 pulses/s aimed; 4.5/s fallback | |
| Range | 3.5–4 (short) | the price of the crowd damage |
| Proc coefficient | **0.08–0.1** per pulse hit | 10/s × up to 3 targets × 0.1 = 3 at T1; the highest-volume slice weapon, so the lowest coefficient |
| Tier scaling | damage ×1.0 / 1.3 / 1.6 / 1.8 (T1–T4); rate flat; pierce as above | **below the shared curve** because pierce is a count scaler: saturated pack = 1.0 / 1.73 / 2.67 / 3.6× T1. The shared ×3.0 with pierce 6 would be 6.0× |

**Element status:** burn is implicit (`interactions.md` §4.3), also on fallback pulses; no `effect:status`. Burn is a **hit snapshot** (`interactions.md` §4.6, G03): `dotFraction` 0.10 (0.08–0.12) of the pulse after step 4, per stack per second; the figures above use it.

## Upgrade hooks
- **Recipe:** Acid Sprayer + Incinerator → **Napalm Lance** (`progression.md`).
- Scales with bio damage, Damage %, attack speed, `effect:pierce` (pierce count), `mode:aimed` mutations, Thermal and `strain:pyro` (burn spread on death, low-HP explosions).
- Range stats stretch the cone length only, never the angle `(assumption)`.
- **Overclocked:** heat per pulse cycle, never per target (§5.6). Proc-flood sim test **S-3** (§8): coefficient-weighted hits/s ≤ 2× the SMG at max heat.

## Co-op
| Players | Notes |
|---|---|
| 1 | strong vs Crawler packs; you must dash out of Brute sweeps and Bloater bursts |
| 2 | pairs with an ally's Spore Pod or Acid Sprayer for Combust (credit goes to whoever lands the second element) |
| 3 | burn stacks from several players share the one burn slot, each stack keeps its owner's snapshot |
| 4 | four flamers in one pack is the noisiest case: hit-flash and number merging must hold; player-VFX opacity setting applies |

- **Credit:** pulse kills credit the owner; burn kills credit the stack owner with the most damage in the killing tick (§5.7), also while out.
- **Owner out:** firing stops; burn already applied keeps ticking and crediting.
- **Camera:** short range keeps the effect near the owner, so it never leaves the frame.

## Feel
- No hit-stop (continuous). Shake: none from pulses. Recoil: 0.02-unit wobble on the held nozzle.
- Audio: one roaring loop per player while firing; a soft ignite "whump" when a target reaches max burn stacks (rate-limited by audio).
- Hit flash at most every 12 frames per enemy from this weapon. Damage numbers merge.

## Readability
- Flame: **teardrop** particles (thermal shape), thermal core; a thin owner-color rim on the cone's outer edge, plus the owner-color aim line.
- Burning enemies show the burn status look (art), not the owner; ownership of burn isn't shown (too noisy).

## Worst combo
- **Overclocked + Incinerator + Acid Sprayer in a 4P crowd:** heat gives +fire rate on two 10-pulse/s cones, each hitting 3–5 targets, so on-hit procs scale with rate × targets (proc flooding, interactions.md §8), and Combust fires on every target at its cooldown.
- **Limits:** low coefficient (0.08–0.1), heat per cycle, follow-ups ×0.5, depth 3, the 2,000 per-tick budget, the Overclocked vent, burn cap 5, ≤ 1 Combust blast per victim per 0.5 s (§4.3), pierce max 6, and the short range.
- Also: Incinerator + Cryo Failure's filled weapons → Thermal shock armor break every 0.5 s per target (armor floor 0 limits it).

## Open / TBD
- Aim assist on cones: proposal: off (`aimAssist: false`); aim-bench check.
- Napalm Lance must reach ≥ 1.3× the pair's pack eDPS in one slot (see `acid-sprayer.md`).
- Balance check: the lowered damage steps make T4 single target ≈ 1.8× T1. Alternative: pierce +1 only at T3 and T4 with steeper damage (balance picks).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Outlier (highest in the slice):** 3.75 × 10 pulses × pierce 5 ≈ 187 DPS, plus flat burn 20 × 5 targets. That's ≈290 DPS ≈ **12× an SMG** vs a pack at T1. Single target 2.4×; fallback 1.54× (burn saturates).
- **Proposed:** 2.5–3 per pulse, **pierce 3** (+1/tier, max 6), burn as a hit snapshot. That gives ≈1.2× single, ≈5× in a pack and ≈0.6× fallback. Still the best pack weapon, paid for by 3.5–4 u range.
- Overclocked multiplies whatever this lands at by ≈1.3. Fix the numbers before the Overclocked tests. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §8, §5.6)
- `effect:status` not needed (burn implied by `element:thermal`). Overclocked heat is per pulse cycle, never per target. Proc-flood sim test **S-3** (§8): coefficient-weighted hits/s ≤ 2× the SMG at max heat.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: cone = geometry (TP-m1-56); burn model G03.
- Co-op: S-3 proc flood (C3).
- Tools: `--report cascade`.

**Revision 2026-11-04:** damage 3.5–4 → 2.5–3; pierce 5 (+1/tier) → 3 (+1/tier, max 6); tier ×1.0/1.5/2.1/2.8 → ×1.0/1.3/1.6/1.8, below the shared curve, because pierce 3→6 on the full ×3.0 gives 6.0× T1 in a pack at T4 (band 3.0–3.6×); cone below 1.9× paper stated; element status implicit (§4.3), `effect:status` Open and "pending" removed; heat per cycle + S-3 noted. Left open: G03, G08.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G03 (burn snapshot 0.10), G04 (full slot: stronger replaces weakest), G08 (cooldown rescale).
