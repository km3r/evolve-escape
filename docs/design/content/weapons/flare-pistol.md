# Weapon: Flare Pistol

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-24

Units: world units (1 u = 1 m); frames at 60 fps (`combat-and-controls.md`). Numbers are proposals `(tune)`; data holds the real values (ADR-0003). Slate row #6 (`weapons.md`).

## Pitch
Light up the big one: your flare sets it burning and paints it for the whole team to unload on.

## Identity
| Field | Value |
|---|---|
| Fire mode | aimed (right stick / RT focus / LMB held). Falls back to auto when idle |
| Targeting rule | aim direction, with pad aim assist. **Fallback:** `nearest` enemy in range and on screen |
| Role | single-target damage plus team support (mark) |
| Tags | `mode:aimed` · `family:firearm` · `delivery:projectile` · `element:thermal` · `effect:status` · `tier:1`–`tier:4` |
| On-hit effects | burn (implicit from `element:thermal`, `interactions.md` §4.3); mark (aimed only: `status/mark` through an explicit `verb/apply-status`, §4.5; this is what `effect:status` is for) |
| Unique effect | **mark** (`status/mark`) |
| Power band | flat solo; gets better with more players (mark value scales with allies' damage) |
| Display (Q-067) | held; points where you aim |

## Behavior (aim states)
Flare projectile: teardrop flame, 18 u/s, no pierce, stops on the first enemy or on cover. Cycle 30 f (2/s).

| State | Does |
|---|---|
| **Aiming** | Full rate toward the aim direction. Each hit applies **burn + mark** |
| **Grace** (12 f) | Same, in the last direction |
| **Focus** (RT held) | Same, in the last aimed direction |
| **Fallback** | Pairs 6 f apart every 133 f (−55% average rate, `fallback.volley` 2) at the lock target. **Burn only, no mark** |

**Plain shot vs hand shot** (Q-165 (b), 2026-11-24): built as specced (mark via `if.aimed`). Issue 23 adds only the shared Live/Idle cues: laser + tip reticle on the first enemy on the line, owner-colour tracer by hand, greyed small flares and `shot/fallback` sound idle.

**State changes mid-cycle** (G08, `combat-and-controls.md`): the remaining cooldown rescales by the rate ratio (fallback → by hand × 0.45; by hand → fallback ÷ 0.45), so the next aimed shot never waits out the 67 f fallback cooldown and toggling gains nothing.

**Mark** (`status/mark`, `interactions.md` §4.5; aimed hits only):
- The target takes **+20–25% damage from all players' sources**, the owner included. It goes into the **shared vulnerability pool** (§5.5: one pool per enemy, **capped at +60%**; one instance per enemy, `strongest` stacking).
- Lasts **240 f** (4 s), and each aimed hit refreshes it.
- **One active mark per Flare Pistol** (source data `maxActiveTargets: 1`): marking a new target moves the mark, so it's a "pick the target" tool, not a blanket damage buff.
- Bosses and elites take the full mark (there's no resist flag for it). The pool cap still applies.

## Base numbers (tier 1)
| Stat | Range | M0 data | Why |
|---|---|---|---|
| Damage | **14–16** (burn is a hit snapshot, `interactions.md` §4.6, G03) | 6 | see eDPS check below. M0's 6 is already 1.33× under the old flat burn |
| Rate | 2/s aimed; 0.9/s fallback | 2 | |
| Range | 11–13 u (long band) | 12 | |
| Projectile speed | 16–20 u/s | 18 | slower and chunkier than the SMG; still faster than enemy bullets |
| Burn per hit | `statusStacks` = 1 (data) | 1 | |
| Mark | +20–25% vulnerability, 240 f, `maxActiveTargets` 1 | — | unique effect on top of the paper DPS |
| Proc coefficient | 1.0 | 1.0 | low hit rate |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); rate flat; mark +2–3% per tier, max 30% | — | shared tier curve (`weapons.md`). Mark strength isn't a count scaler |

eDPS check (balance, snapshot burn `dotFraction` 0.10 = 10% of the hit after step 4 per stack per second, §4.6): at 14–16, aimed ≈ **1.7×** (≈ **2.0×** with the mark), fallback ≈ **0.95×**.

**Element status:** burn is implicit (`interactions.md` §4.3): data `statusStacks` 1, `statusEvery` 1; fallback shots apply it too. The mark is the only explicit status.

## Upgrade hooks
- Scales with: Damage %, firearm damage, Thermal element bonuses, attack speed, crit (direct hit only; burn ticks don't crit).
- Catches mutations on `mode:aimed`, `family:firearm`, `delivery:projectile`, `element:thermal`. Pyro strain (burn spreads on death) fits it.
- **Slice recipe:** **Flare Pistol + Cryo Mine Layer (draft, progression.md)**.
- Characters: Cryo Failure doesn't fill it (it already has Thermal). Overclocked's rate gives more burn stacks, but the mark doesn't change.

## Co-op
| Players | Notes |
|---|---|
| 1 | The mark is a +20–25% self-buff on one chosen target (Brute, Shield projector). Still worth aiming |
| 2 | The partner's autos hit the marked target only if it's their nearest. Aimed partners can focus it on purpose |
| 3 | Thermal burn plus a teammate's Spore Pod or Acid Sprayer gives Combust; with Cryo it gives Thermal shock (cross-player combos) |
| 4 | Several Flare players marking one boss: the strongest mark only, plus the pool cap of +60% with Cryo strain 3 etc. |

- **Kill credit:** direct hit to the shooter. Burn ticks go to the stack owner (most damage in the killing tick). The mark gives no credit (it's a modifier).
- **Shared stacks:** burn uses the enemy's shared Thermal slot with a per-stack owner and snapshot.
- **Out:** stops firing. Its burn keeps ticking and crediting the owner. **The mark stays until it expires** (assumption: like DoT, it's already on the enemy).
- **Camera:** none special. Fallback targets on-screen enemies only.

## Feel
- No hit-stop (light shot). Shake 0. Recoil 0.05 u. A soft "pop", with a sizzle on hit.
- Applying a mark plays a short bright flare-up on the target and a distinct "tag" sound, so allies hear a new target.

## Readability
- Shape: **teardrop flame**, thermal core color. Owner-color trail.
- **Mark:** a flare halo over the target, readable from across the screen by all players, plus a small owner-color pip that shows whose mark it is. The halo must not use the enemy-hue danger language (art-director).

## Worst combo
**Flare burn + a teammate's Spore Pod cloud (Toxic) in a packed crowd.** Every Flare hit on a corroded enemy Combusts, the explosion spreads burn, and Pyro 2 (burn spreads on death) chains it on.
- **Limits:** a single-target projectile at 2/s; the 0.5 s per-type reaction cooldown (shared); Combust consumes both statuses; depth 3; 2,000/tick budget.
- Mark stacking (4 Flare players + Cryo strain 3) is held by strongest-only and the +60% cap.

## Open / TBD
- Allied **autos** don't prefer marked targets: that's the Laser Designator's job (slate #30).
- Data: M0 `flare-pistol.json` damage 6 → 14–16 when Issue 14 lands (owner of the data change: Issue 14).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Adjust:** M0's damage 6 is **not** ⅓ of target. M0 burn (4/s per stack, cap 5, shared refresh) saturates at 20 DPS even at 2 hits/s, so M0 is already 1.33×. At 15–18 it's 2.2× aimed, 2.7× with the mark and **1.45× on fallback** (burn still saturates at 0.9/s).
- **Proposed:** damage **14–16 if burn becomes a hit snapshot** (10% of the hit per stack per second): aimed ≈1.7× (≈2.0× with mark), fallback ≈0.95×. **10–12 if burn stays flat.**
- Mark: **plausible** (+20–25%, one per weapon, max 30% at T4). The 4P boss pool with Cryo 3 stays under the +60% cap. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1, §4.5, §9)
- **Registration: the mark is `status/mark`**, a non-element status (§4.5): one instance per enemy, strongest only, `pool: vulnerability`, applied by an explicit `verb/apply-status`. The weapon carries **`effect:status`** (for the mark only; burn is implied by `element:thermal`). "One mark per weapon" = source data `maxActiveTargets: 1`.
- Mark applies to all player damage, owner included (matches the spec); stays until expiry when the owner is out.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: fallback never marks (TP-m1-15, 50).
- Co-op: 2 Flares strongest-only, ≤ +60% (TP-m1-87).
- Tools: status inspector.

**Revision 2026-11-04:** damage 15–18 → 14–16 (snapshot burn; the flat-burn branch was later dropped); tier ×1.5–1.7/2.2–2.6/3.2–3.8 → shared ×1.0/1.5/2.2/3.0, rate flat; eDPS check replaced with balance's numbers; mark registered as `status/mark` (§4.5) for all players, `maxActiveTargets: 1`, `effect:status` tag added for the mark only (burn implicit, §4.3); "pending" removed; answered Opens closed (all-player mark, one mark per weapon). Left open: G03, G08. *(Both closed by the gaps revision below.)*
**Revision 2026-11-04 (gaps):** applied QA gap decisions G03, G08: damage 14–16 under snapshot burn (flat-burn 10–12 branch dropped); cooldown rescale on aim-state changes.
