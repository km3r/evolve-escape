# Weapon: Cattle Prod

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: world units (1 u = 1 m); frames at 60 fps (`combat-and-controls.md`). Numbers are proposals `(tune)`; data holds the real values (ADR-0003). Slate row #11 (`weapons.md`).

## Pitch
Anything that gets too close gets a crackling jab, and the jolt jumps to whatever is standing next to it.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto. The right stick does nothing for it |
| Targeting rule | `nearest` enemy within reach, on screen and in line of sight |
| Role | close defense; Shock applier for Shatter, Overload and Conduct |
| Tags | `mode:auto` · `family:melee` · `delivery:strike` · `element:shock` · `tier:1`–`tier:4` |
| On-hit effect | jolt (implicit from `element:shock`, `interactions.md` §4.3; no `effect:status`) |
| Power band | strong early; later it's a reaction enabler more than a damage source |
| Display (Q-067) | orbits the character; it lunges out to the target and snaps back |

## Behavior
| Item | Value |
|---|---|
| Strike | the prod extends to the target over 3 f, **hits on frame 3**, holds 3 f, retracts over 6 f. It hits **only the chosen target** (no arc) |
| Cycle | 1 strike every 24–30 f |
| No target in reach | doesn't strike (no whiffs). The first strike lands ≤3 f after an enemy enters reach |
| Jolt | each hit adds jolt. Jolt's chain to nearby enemies is jolt status behavior (status data), resolved as a follow-up at depth +1 with coefficient ×0.5 (`interactions.md` §3). Chain hits apply jolt but **don't react** unless Volt strain 3 (§4.3) |
| Dash | keeps striking, and reach is measured from the current position |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage | 10–13 | |
| Rate | 2.0–2.5/s (24–30 f) | |
| Paper DPS | 25–30 ≈ **1.05–1.25×** the SMG (≈ 1.2–1.3× with the jolt chain) | a short-range premium: you have to let enemies close |
| Reach | 2.5–3.0 u (short band) | just beyond Crawler contact, so it hits as they arrive |
| Jolt per hit | `statusStacks` 1, `statusEvery` 1 (data) | |
| Proc coefficient | 0.8–1.0 | moderate hit rate, single target |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); rate flat; reach fixed | shared tier curve (`weapons.md`); no count scaler |

**Element status:** jolt is implicit (`interactions.md` §4.3).

**Jolt chain (proposal for the jolt row in `statuses.json`; systems owns the row):**
| Field | Value |
|---|---|
| `chainJumps` | 1 |
| `chainRange` | 2.5 u |
| `chainDamageFraction` | 0.3–0.5 of the applying hit (after step 4) |
| Coefficient | parent × 0.5 (§3) |
| `canReact` | false (Volt 3 sets true) |

Same numbers on every Shock source (Tesla Coil arcs included), since the chain belongs to jolt, not the weapon.

## Upgrade hooks
- Scales with: Damage %, melee damage, Shock bonuses, attack speed, crit. Reach is unaffected by range stats unless a mutation says so (assumption; it keeps melee meaning melee).
- Catches mutations on `mode:auto`, `family:melee`, `delivery:strike`, `element:shock`. Volt strain (chains +1; chain hits can react) and Myo fit it.
- **Slice recipe:** Cattle Prod + Cryo Grenade → **Shatter Baton** (hybrid; `family:melee`, `delivery:strike`+`area`, `element:shock`+`cryo`; `progression.md`).
- Characters: **Bulwark**'s Threat and armor bring enemies into reach and keep you alive there. Cryo Failure doesn't fill it (native Shock), but it Shatters that character's other Cryo-filled weapons' chill. Overclocked gives more strikes and so more jolt chains.

## Co-op
| Players | Notes |
|---|---|
| 1 | A panic button for the space around you. Pair it with your own Cryo for Shatter |
| 2 | Cross-player Shatter: the partner chills, you jolt. Whoever's hit completes the pair gets the reaction credit |
| 3 | Jolt chains can jump onto enemies teammates are fighting. Each chain hit credits you |
| 4 | Melee crowds around a Bulwark: up to 4 prods striking the same few enemies. A strike is a short line, so clutter stays low |

- **Kill credit:** the striker. Chain hits from jolt credit the player who applied that jolt stack.
- **Shared stacks:** jolt uses the enemy's shared Shock slot with a per-stack owner. A teammate's Shock adds to it.
- **Out:** stops at once. Pending chain follow-ups already queued still resolve and credit the owner (assumption).
- **Camera:** none (short range).

## Feel
- No hit-stop (auto weapon). Shake 0. A 2 f hit flash under the per-enemy cap. Recoil: a 0.05 u forward kick on the model.
- Sound: a sharp buzz-snap, plus a smaller tick per chain jump (audio thins it at high rates).

## Readability
- Strike: a **zigzag bolt** in shock core color from the prod tip to the target, with an owner-color edge (strike arc rule).
- Chain jumps: thinner zigzags with **no** owner edge (follow-ups; keeps clutter down) (assumption, art confirms).

## Worst combo
**Cryo Failure: a Cryo-filled Bone Saw + Cattle Prod on one player.** The saw ring lays 2 chill stacks per hit on everything around you, so each enemy reaches `freezeAt` 5 in 3 saw hits, and the prod Shatters whichever frozen enemy it strikes. Jolt chains spread more Shock into the chilled ring, and Volt 3 lets those chain hits react too. The result is a self-contained melee Shatter blender.
- **Limits:** the global re-freeze lockout (§4.4: uptime ≤ 50%, no Shatter during lockout); chain hits don't react without Volt 3; the per-type reaction cooldown (0.5 s per target, shared); Shatter consumes every stack, so it has to re-freeze; chain follow-ups ×0.5 coefficient; depth 3; Cryo Failure has −damage; bosses never freeze (Frosted; Shatter ×0.5, 2 s cooldown).

## Open / TBD
- TBD: line of sight for auto targeting (same question as Security SMG).

## Review notes
- **2026-12-22 (user: melee is "way underpowered compared to the risk of getting close"; main session):** damage 11 → **15**, targets 1 → **2** (nearest first), reach 2.8 → **3.2 u**. **While held:** +2 armor, and melee hits heal 1% of their damage. The tables above show the old numbers. Report: `docs/balance/2026-12-22-melee-and-items.md`.

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** 26 paper ≈1.08× at 2.5–3 u reach.
- Jolt chain has no numbers. Proposal: 1 jump, 2.5 u, 30–50% of the hit, coefficient ×0.5. That lands the Prod at ≈1.2–1.3×.
- Shatter scales from the triggering hit (11.5), so the bursts are modest. The real risk is **freeze-lock control**, not damage (worst combo #1). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §4.3, §4.4)
- **Jolt chain hits apply jolt but don't trigger reactions** by default (Volt strain 3 lifts it), so a chain can't Shatter frozen neighbours on its own. Chain numbers stay in the jolt status data (balance's 1 jump / 2.5 u / 30–50% / ×0.5 fits).
- Freeze-lock guarded by the global re-freeze lockout (§4.4).

### 2026-11-03 qa-lead (M1 batch check)
- Edge: jolt chains never Shatter (TP-m1-37).
- Co-op: cross-player Shatter credit (TP-m1-40).
- Tools: `status`.

**Revision 2026-11-04:** tier ×1.5–1.7/2.2–2.6/3.2–3.8 → shared ×1.0/1.5/2.2/3.0, rate flat; jolt chain proposed as data (1 jump, 2.5 u, 30–50% of the hit, ×0.5, `canReact` false) for the jolt status row; element status implicit (§4.3), `effect:status` wording and "pending" removed; Worst combo uses `freezeAt` 5 + lockout and non-reacting chains. Still open: LOS for auto targeting.
