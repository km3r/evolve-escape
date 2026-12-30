# Weapon: Security SMG

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: world units (1 u = 1 m); frames at 60 fps (`combat-and-controls.md`). Numbers are proposals `(tune)`; data holds the real values (ADR-0003). Slate row #1 (`weapons.md`).

## Pitch
A guard's sidearm you pried loose: a steady, chattering stream that keeps the nearest thing off you while your attention is somewhere else.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto. The right stick does nothing for it |
| Targeting rule | `nearest` enemy in range and on screen. Re-picks when the target dies or leaves range |
| Role | single target, steady. **The 1.00 reference** for auto eDPS (`weapons.md`) |
| Tags | `mode:auto` · `family:firearm` · `delivery:projectile` · `tier:1`–`tier:4` |
| Element | none (can be filled) |
| Power band | flat: strong start; late game depends on stats and mutations |
| Display (Q-067) | orbits the character; the muzzle turns toward its target |

## Behavior
| Item | Value |
|---|---|
| Cycle | 1 shot every 10 f (6/s) |
| Projectile | slim capsule, 22 u/s, life = range ÷ speed (≈30 f). No pierce. Stops on the first enemy or on cover |
| Spread | ±3° random per shot (assumption), so it reads as a stream, not a laser |
| No target | holds fire. First shot ≤10 f after a target enters range (no wind-up) |
| Dash | keeps firing (`weapons.md`) |

## Base numbers (tier 1)
| Stat | Range | M0 data | Why |
|---|---|---|---|
| Damage | 3–5 | 4 | low per hit: flat damage and procs are its scaling story |
| Rate | 5–7 /s | 6 | the "always shooting" feel |
| Range | 10–12 u (long band) | 11 | covers most of a 1P screen without reaching the edges |
| Projectile speed | 20–24 u/s | 22 | clearly faster than enemy bullets (6–12) |
| Proc coefficient | 0.5–0.6 | 0.6 | ≈3.6 proc-weighted hits/s, close to an aimed weapon's |
| Paper DPS | ≈24 | — | defines 1.00 |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); rate flat | — | shared tier curve (`weapons.md`); no count scaler |

**Element status:** none native. If filled, the element's status is implicit (`interactions.md` §4.3): data `statusStacks` 1, `statusEvery` 1. Proc coefficient > 0 gates it, doesn't scale it.

## Upgrade hooks
- **Recipe (Q-210, batch 2):** Security SMG + Needle Gun → **Viper**.
- Scales with: Damage %, firearm damage, attack speed, range, crit, and **flat damage** (big relative gain on a 4-damage hit; watch it).
- Catches mutations on `mode:auto`, `family:firearm`, `delivery:projectile` (e.g. firearm pierce +1).
- Element-less, so Cryo Failure, Thermal Core and element serums fill it (`progression.md` §3.3).
- **Slice recipe:** Attack Drone + Security SMG → **Gunship Drone** (auto; `family:tech`+`firearm`, `delivery:summon`; `progression.md`).
- Characters: Overclocked's heat gives +fire rate, so more hits and procs. Baseline and Bulwark use it as-is.

## Co-op
| Players | Notes |
|---|---|
| 1 | Everything targets you; the SMG is your safety net. No ownership questions |
| 2 | Two SMGs often pick the same nearest enemy and overkill it. Accepted: autos are about coverage, not efficiency |
| 3 | Most enemies in range already carry someone's stream; the owner trail is how you tell yours |
| 4 | Worst readability case: up to 16 SMGs (4 slots × 4 players) ≈ 96 capsules/s. Relies on owner trails and the player-VFX opacity setting |

- **Kill credit:** the player whose capsule lands the killing hit. Filled-element stacks go into the enemy's shared slot with a per-stack owner (§4.1).
- **Out:** stops firing at once; fires at once on revive.
- **Camera:** targets only on screen, so at max zoom (46 × 33 u, Q-066) it never shoots off-screen enemies. Capsules aren't stopped by the hard wall.

## Feel
- Recoil: 0.02 u visual kick per shot. **No hit-stop. No shake** (0 trauma).
- Hit flash follows the 1-per-enemy-per-6-f cap. Muzzle: 2-frame pale flash.
- Sound: a light tick. Audio should thin it at high rates (voice limit). Damage numbers merge above 10/s per player (ui-ux).

## Readability
- Shape: **slim capsule**, pale off-white core (neutral). A filled element swaps both shape and core (for example, a cryo shard).
- Owner: thin owner-color trail, about 0.4 u long (assumption).

## Worst combo
**Cryo Failure + Security SMG.** The fill gives it Cryo, and Cryo Failure adds +1 chill stack per Cryo application. That makes 2 stacks per hit × 6/s = 12 chill stacks/s on the nearest target, so it reaches `freezeAt` 5 in 3 hits (0.5 s). Add a teammate's Tesla Coil or Cattle Prod and that target Shatters on every freeze.
- **Limits:** the global re-freeze lockout (`max(90–120 f, last freeze)`, §4.4) holds freeze uptime ≤ 50% and blocks Shatter during lockout; single target (nearest, no pierce); stack cap 5; Shatter consumes every stack; the 0.5 s per-type reaction cooldown is shared; Cryo Failure has −damage; bosses never freeze (Frosted); elites freeze for ×0.5.
- Runner-up: Overclocked with 4 SMGs, more than 24 shots/s × 0.6 coefficient, floods on-hit procs. Limited by the coefficient, depth 3 and the 2,000/tick budget.

## Open / TBD
- TBD: does auto targeting need line of sight? `weapons.md` doesn't say. Proposal: nearest enemy in LOS, falling back to nearest overall.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible** as the 1.00 reference: 24 paper DPS; TTK Crawler 0.8 s (1P) / 1.1 s (4P), Brute 11.7 s.
- **Adjust tier scaling** to the shared curve: damage ×1.0/1.5/2.2/3.0 with rate flat. +0–5% rate per tier compounds to ×3.45 at T4.
- **Risk (burn model, not the SMG):** with M0 burn data (flat 4/s per stack, cap 5), a Thermal fill adds a weapon-independent 20 DPS, so a filled SMG ≈1.8×. Fix: burn stacks snapshot 8–12% of the hit.
- **Blocker (worst combo #1):** a Cryo Failure fill holds a single target frozen about 80% of the time. Needs the 90–120 f re-freeze lockout. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §4.3, §4.4)
- **Open answered:** the proc coefficient **gates** status stacks (> 0 applies full stacks), it doesn't scale them (§4.3). The freeze-lock guard exists: global re-freeze lockout `max(90–120 f, last freeze)` (§4.4), so freeze uptime ≤ 50%; `freezeAt` 5. "Elites ×0.5, bosses never freeze (Frosted)" confirmed in §5.8.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: Cryo-filled freeze lockout (TP-m1-34).
- Co-op: 16 SMGs readability (R13).
- Tools: `character`.

**Revision 2026-11-04:** tier scaling ×1.5–1.7/2.2–2.6/3.2–3.8 + 0–5% rate → shared curve ×1.0/1.5/2.2/3.0, rate flat; element status implicit (§4.3, `statusStacks`/`statusEvery`), "pending" removed; freeze-lock guard = §4.4 lockout with `freezeAt` 5 (Worst combo updated); answered Opens removed (coefficient gates; lockout; tier curve). Still open: LOS for auto targeting.
