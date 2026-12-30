# Character: Cryo Failure

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
A cryo-sleep experiment that never fully thawed: everything you fire comes out freezing, at the cost of raw damage. Set up the freeze; let your team break it.

## Identity
| Field | Value |
|---|---|
| Archetype | control |
| Playstyle push | auto-focused, wide coverage (spread chill everywhere) |
| Tags favored | element-less weapons (they take the fill), `element:cryo`; offers weighted toward `strain:cryo` (proposal) |
| Difficulty to play | medium (the payoff is reactions, which need a second element) |
| Unlock condition | available at start (Q-114, 2026-11-14; `content/meta/meta-unlocks.md` §2) |
| Mechanic plug-in | none: the fill is data on the character (`verb/fill-element`), reused by serums in M2 (Issue 20) |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Security SMG** `(proposal)`: element-less, so it shows the fill at once (Issue 20's manual check uses it) |
| Damage % | **none since 2026-12-30** (Q-237; −12% before). *Older:* **−10% to −15%** (was −10 to −20%; narrowed now that the re-freeze lockout exists; balance batch check) (step-3 additive pool; also lowers reactions this player triggers, since reaction damage scales from the triggering hit after step 4, §4.2/§4.9, and the burn or corrode stacks this player applies, since each stack **snapshots** the applying hit after step 4, §4.6. Chill and jolt deal no damage, so the fill itself isn't weakened) |
| Other stats | base |
| Weapon slots | 4 (base) |

## Unique rules
1. **Cryo fill.** Every weapon of yours **with no element** gets `element:cryo`. It's a character fill: **rank 1** in fill order (`progression.md` §3.3), so later Thermal/Toxic serums can't override it. A filled Cryo is a real element (statuses, reactions, `element:` mutations, fusion). Summons and deployables of a filled weapon carry its element.
2. **Deep chill.** **+1 chill stack** on every Cryo application you make (filled or native), clamped to the status stack cap. Flat, added after the weapon's own stacks (`interactions.md` §4.3). At the cap a new application only refreshes the duration; chill is non-damaging, so stack owners don't change (§4.7).
3. **Long freeze.** Freezes you cause last **+60% to +80%** longer (70% since 2026-12-30, Q-237; 30% before). Freeze duration is one additive pool (with Cryo strain 2's +30% later), clamped at **+100%** (`interactions.md` §4.4). "You cause" = you applied the stack that reached the freeze threshold. With Deep chill, a 1-stack weapon freezes a fresh enemy in 3 hits instead of 5.
4. **Freeze cycle (global rules, `interactions.md` §4.4; this character changes none of them):**
   | Step | Rule |
   |---|---|
   | Freeze | at **`freezeAt` = 5 chill stacks** (= the stack cap; range 4–5). Base 60 f × (1 + pool) → Cryo Failure alone ≈ 78 f; elites ×0.5; bosses become Frosted instead |
   | While frozen | no move, attacks or contact damage; a wind-up in progress is cancelled. More chill refreshes the chill duration but **never extends the freeze** |
   | Freeze ends | thaw, or a reaction consumes the chill (Shatter, Thermal shock, Frostbite); chill drops to 0 |
   | **Re-freeze lockout** | that enemy can't freeze again for `max(90–120 f, the freeze's length)`, also after Shatter consumed it. Chill still stacks and slows but is **held at `freezeAt − 1` (4)**; the first application after the lockout freezes. Shared by all players and sources |
   | Result | freeze uptime ≤ 50% per non-boss enemy; no Shatter during lockout |
5. **Native elements stay.** A Shock, Thermal or Toxic weapon keeps its own element. So Cryo Failure reacts only by **combining two weapons** (or with allies), never on every hit of one weapon.

## Growth
- Every neutral weapon in the shop is a Cryo weapon for you: neutral weapons are worth more to Cryo Failure than to anyone else.
- Native-element weapons are the reaction partners: Cattle Prod / Tesla Coil (Shatter), Flare Pistol / Incinerator (Thermal shock), Spore Pod / Acid Sprayer (Frostbite).
- Fusion bakes the fill in (§3.3 rule 5): fusing filled SMG + Attack Drone gives a Cryo Gunship Drone.
- **M2:** exclusive mutation **Shard Spine** (Torso; frozen kills throw ice shards: a solo payoff without a reaction partner). Offers lean ×2 to `strain:cryo`; fill serums (Coolant, Galvanic) are never rolled (dead-offer filter, `economy-m2.md` §6). Rot Grinder and Coilgun drop the Cryo fill (explicit recipe elements).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Needs one native non-Cryo weapon to cash in reactions; otherwise slows and freezes only. Must be viable on Normal solo |
| 2–4 | The team's combo enabler: chill on everything, allies' Shock/Thermal/Toxic hits trigger the reactions and get the credit (`coop.md`). Chill stacks keep their owner |
| 2+ Cryo Failures | Freeze lock risk (see below) |

## Visual / audio identity
- Frost-crusted cryo pod harness, breath vapor, ice on one arm; filled weapons show the Cryo core color and crystal-shard projectile shape (`weapons.md` readability).
- Crackling ice on hit; a soft glassy chime when an enemy freezes from your stack.

## Worst combo
**Slice:** SMG + Bone Saw + Railgun + Attack Drone all filled Cryo, plus a Cattle Prod or Tesla Coil: everything freezes, the Shock weapon Shatters every crowd. Limits:
- Shatter needs **frozen** and **consumes all stacks** of both, so each enemy must be refrozen from 0.
- **0.5 s per-target, per-type reaction cooldown**, shared by all players.
- Tesla Coil arcs at most N targets per pulse; Shatter is single-target and a follow-up (depth +1, budget). Jolt chain jumps apply jolt with `canReact: false`, so a chain never Shatters frozen neighbours (§4.3).
- −damage lowers both the hits and the Shatter they trigger.
- **Global re-freeze lockout** (rule 4, `interactions.md` §4.4): after a freeze ends, that enemy can't freeze again for `max(90–120 f, the freeze's length)`, also when Shatter consumed the freeze. Freeze uptime on any non-boss enemy is ≤ 50% (balance: 36–42% at 90–120 f, about 1 Shatter per 2–2.5 s per target instead of 2/s), and there's no Shatter during the lockout.
- Bosses: never freeze; **Frosted** at the threshold (move slow, counts as frozen for Shatter), Shatter ×0.5 with a 2 s per-boss cooldown (§5.8). Elites freeze for ×0.5.
- Weapon count: that build uses 5 weapons; with 4 slots it's 3 Cryo + 1 Shock.

**Co-op freeze lock:** 2–4 Cryo Failures (or one + Cryo strain) would keep whole crowds frozen. Guarded by the **global** re-freeze lockout above: it's shared across players, so more Cryo players freeze faster but never longer than 50% of the time. Balance-analyst confirms with sim test S-2 (`interactions.md` §8).

## Open / TBD
- Balance: `freezeAt` 5 (adopted from the balance batch check; 4 would make the +1 the whole plan), `refreezeMinFrames` 90–120, base freeze 60 f. Confirm with sim test S-2.
- Settled (`interactions.md` §4.6, Proposed): Frostbite's patch corrode snapshots the **triggering** hit (stored on the patch) and belongs to the triggering player, so this player's −damage lowers it only when they trigger the Frostbite.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Blocker until the re-freeze lockout exists (worst combo #1).** Filled high-rate autos refreeze a single target in 0.33 s (SMG at 2 stacks/hit), which is ≈80% freeze uptime solo and ≈100% with 2+ Cryo sources.
- **Proposed:** a 90–120 f lockout after a freeze ends, also started when Shatter consumes the freeze. That gives 36–42% uptime and about 1 Shatter per 2–2.5 s per target instead of 2/s. Freeze threshold 5, base freeze 60 f; the +100% duration clamp is fine.
- **Damage −10 to −20% → −10 to −15%.** The fill is worth a lot (frozen enemies deal no contact damage), but with the lockout it no longer needs a big malus. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 qa-lead (M1 batch check)
- Edge: lockout, uptime ≤ 50% (TP-m1-34, 88).
- Co-op: 2+ Cryo Failures (S-2, C1).
- Tools: `status`, inspector.

**Revision 2026-11-04:** damage −10 to −20% → **−10 to −15%** confirmed in the body. Added rule 4 "Freeze cycle": freeze at 5 stacks, base 60 f (+30% ≈ 78 f), re-freeze lockout `max(90–120 f, freeze length)` incl. after Shatter, chill held at 4 during lockout, uptime ≤ 50% (`interactions.md` §4.4). The balance blocker is cleared on paper; S-2 must confirm. Then applied QA gap decisions G05–G07 / DR clamp (none touch this character); checked against §4.4/§4.6/§4.7: −damage now also noted as lowering this player's burn/corrode snapshots, while-frozen row completed, lockout hold written as `freezeAt − 1`, at-cap chill refresh, jolt chains can't Shatter. Frostbite patch corrode snapshot settled in `interactions.md` §4.6 (triggering hit); TBD removed.

### 2026-12-30 ladder check (Q-237)
- 34% alone on Ascension 3 against Baseline's 43%: the only character below it. The damage penalty is gone and freezes last 70% longer. With Cryo 2 the pool reaches its +100% clamp.
