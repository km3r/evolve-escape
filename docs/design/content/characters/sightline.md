# Character: Sightline

Status: Approved (user, 2026-11-14) · Owner: systems-designer · Last updated: 2026-11-14

## Pitch
A targeting-implant trial: one eye replaced by a rangefinder. Shots you aim yourself hit hard and crit often; weapons that fire on their own are an afterthought.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/damage` (the roster's aimed specialist; differentiator 1, pillar 2) |
| Playstyle push | **aimed-focused**: hand-aim everything, let teammates cover the flanks |
| Tags favored | `mode:aimed`, crit; offers lean ×2 to `strain:neural` (proposal) |
| Difficulty to play | hard (needs the right stick all the time) |
| Unlock condition | **challenge `challenge/steady-hand`**: "Defeat the Warden Unit while a player has the Neural 2-set bonus" (`meta-unlocks.md` §3, Q-114) |
| Mechanic plug-in | none: three stat modifiers with existing `filter` and `when: aimed` fields (`aimed: false` is the one new condition value) |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Railgun** (aimed, firearm, beam, pierce) `(proposal)`: the precision fantasy. TBD (combat-designer): W1 solo vs swarms with one slow aimed weapon; fallback Cryo Grenade (aimed area) |
| Hand-aimed damage | **+20% to +35%** (proposal +25%): `stat/damage` increased, filter `mode:aimed`, `when: aimed` |
| Hand-aimed crit | **+5% to +15%** (proposal +10%): `stat/crit-chance` flat, same filter and `when` |
| Auto damage | **−20% to −25%** (proposal −25%; −20% if solo Normal clear rate is below the band): `stat/damage` increased, filter `mode:auto`, **`when: { aimed: false }`** |
| Other stats | base · 4 weapon slots · no restrictions |

## Unique rules
1. **Dead eye** (renamed from "Steady hand", G20). Hits you aim **by hand** get the damage and crit bonus. An aimed weapon's **idle fallback** gets neither, so letting go of the stick costs twice: ≈ −65% for Sightline (Baseline ≈ −55%).
   - **"By hand" is the hit's origin flag (G16, `interactions.md` §13.2):** set when the shot fires (stick past deadzone, 12 f grace, RT focus; mouse while fire is held). Projectiles in flight, lobs, and the zones, pools and deployables they leave carry it, so a hand-thrown grenade landing after grace still counts, and a fallback shot never does.
2. **Tunnel vision.** Your `mode:auto` weapons deal less damage, including their summons and deployables (the filter reads the source's tags, §5.6). The malus never applies to a hand-aimed hit.
3. **Hybrids** (`mode:hybrid`, half strength §5.3; G17): a **hand-aimed** hit gets +12.5% and no malus; a fallback or auto-part hit gets −12.5% and no bonus. So a hand-aimed Coilgun nets +12.5%, not 0.
4. Crit chance past 100% is wasted (the card shows the cap).

## Growth
- Neural fits exactly: Neural 2 (+15% hand-aimed), Focus Serum (+8% crit hand-aimed), Hydra Gland (aimed projectiles), Neural 3 (reactions from aimed triggers).
- Crit picks weighted up (proposal).
- **Exclusive implant: Spotter Lens** (Head, `strain:neural`): hand-aimed crits mark the target, `content/mutations/spotter-lens.md`. Competes for Head with Targeting Eye and Synapse Relay (a real choice).
- Recipes: Railgun → Coilgun (hybrid: rule 3).
- Hydra Gland never applies to the Railgun (a beam).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Weak autos mean you must aim and kite. Must be viable on Normal solo (balance metric: solo Normal clear rate within the character band vs Baseline) |
| 2–4 | The team's precision damage and (with Spotter Lens) its spotter: the mark buffs everyone's damage on that target. Pairs with Bulwark or Triage, who keep enemies off |
| 2+ Sightlines | Marks: one per player, strongest only per enemy (§5.5), so 4 Sightlines mark 4 targets, never +4× on one |

Camera: none. Long-range aim doesn't move the camera; the hard wall applies.

## Visual / audio identity
- Lean, crouched stance; one oversized ocular implant with a lens glint toward the aim direction (reads which way Sightline aims).
- Rangefinder "ping" on a hand-aimed crit (low volume; audio-designer sets the priority in 4P).

## Worst combo
**Boss burst (4P):** Sightline with Railgun, Focus Serum ×3, Neural 2/3, Spotter Lens, plus an ally's Flare marks and Cryo-line 3 Brittle on the boss. Limits:
- All damage bonuses sit in the additive step-3 pool; crit chance clamps at 100% (excess wasted); Spotter Lens adds +0.35 crit multiplier on hand-aimed hits (additive to the 1.5 base).
- Marks are an instance debuff: strongest only; mark + Brittle sum into the vulnerability pool capped at **+60%** (§5.5).
- Railgun pierce: each enemy is its own root hit with its coefficient; Spotter Lens holds **one** mark at a time.

**All-aimed loadout** (4 aimed weapons, no autos): intended. The cost is the idle fallback (≈ −65% for Sightline) whenever the stick rests.

## Open / TBD
- TBD (combat-designer): Railgun as starter (above).
- TBD (balance-analyst): solo Normal clear rate vs Baseline (±10 points) per skill tier; hand-aim share (expect ≥ 50%).
- TBD (tech-architect): the hit origin flag replaces the owner's live aim state for `when: aimed` (G16); `when: { aimed: false }`.

## Review notes

**Revision 2026-11-14 (balance + QA notes), systems-designer:** balance pass kept (+25%, +10% crit, −25% auto; −20% fallback lever); fallback cost ≈ −65%; crit excess wasted. **G16 answered**: every aimed condition reads the hit's origin flag, set at fire time and carried by projectiles, lobs, zones and deployables. **G17 answered**: auto malus has `when: { aimed: false }`; hand-aimed hybrid hits net +12.5%. **G20 answered** (name clash): rule 1 renamed "Dead eye".

### 2026-11-14 balance-analyst (`/new-content` step 4, desk check): **Pass; one fix in Spotter Lens**
Method: hand model; Railgun hand 47.25 × pierce × accuracy vs idle 45 × 0.45 (`aimFallbackRate`), crit ×1.5, skill novice/median/high = hand-aim 15/35/90%, accuracy 40/65/90% `(assumption)`; calibrated to 2026-11-13 pack (SMG+Rail 61.3). Seed 20261114.
| Build | Novice | Median | High |
|---|---|---|---|
| Hand-aimed hit | ×1.31 | ×1.31 | ×1.31 |
| All-aimed loadout | ×1.06 | ×1.19 | ×1.30 |
| 50/50 aimed/auto | ×0.91 | ×0.97 | ×1.03 |
- **Ranges are sane.** All-aimed median +19% sits beside Overclocked; no starter is strictly beaten. Keep +25% (+35% puts high skill at ×1.39: don't). Keep crit +10%. Auto malus: keep −25%; go to **−20%** if the solo Normal clear rate is below the band.
- **The idle fallback still works.** The `mode:auto` filter never touches an aimed weapon's fallback, and the fallback isn't penalised. Releasing the stick drops you to 0.34× your hand rate (Baseline 0.45×). Spec text "≈ −55%" should read "≈ −65% for Sightline". Coilgun: idle arc −12.5% (hybrid).
- **Crit is bounded.** With the 1.5× crit multiplier, 100% crit is at most ×1.46 over base; reaching it hand-aimed needs ~+75% from picks. Excess past 100%: **wasted** (simplest; card shows the cap). Boss burst: additive pool × ≤ 1.5 × ≤ 1.6 vuln. Not a blocker; the boss per-hit cap stays TBD.
- Bookkeeping: `interactions.md` §13.2 Hydra row says extra shots ×0.35; data is 0.6 since 2026-11-13. Railgun is a beam, so Hydra never applies to it.
Confirm: solo Normal clear rate vs Baseline (±10 points) per skill tier; hand-aim share for Sightline players (expect ≥ 50%).

### 2026-11-14 qa-lead (new-content QA check; cases TP-m4-55 to 89 in `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G16** "Hand-aimed" isn't pinned to the hit: the built `when: aimed` reads the owner's **current** aim state at hit time, while Spotter Lens's `if: aimed` reads the hit's own flag. A lob, slow shot, pool or zone tick fired by hand and landing after grace loses +25% / +10% crit but can still mark (and the reverse). Proposal: every aimed condition reads the hit's origin flag; deployables and zones carry the placing shot's flag.
- **G17** Hybrids: the −25% `mode:auto` malus has no `when`, so at 50% it hits every Coilgun hit; a hand-aimed hit nets 0, not "+12.5%". Proposal: the malus applies to hybrids only on fallback hits, or state the net per aim state.
- **G20** Name clash: rule 1 "Steady hand" = the unlock challenge's name. Proposal: rename the rule (e.g. "Dead eye").
- Input classification is testable: pad stick past deadzone / 12 f grace / RT focus = by hand; KB+M only while LMB is held (+12 f); "trigger fires" stick-only = fallback. Cases 69–75, E22–E25, R15–R16.

### 2026-11-14 main session (M4 Issue 12 built)
Interpretations (no spec text changed):
- G16 for every aimed condition: `when: { aimed }` modifiers are swapped at hit time to match the hit's origin flag (`World.HitModifiers`). Projectiles and lobs already carried it; zones (weapon and effect zones), their ticks' events and mines now carry the placing shot's flag; area damage reads its cause's flag. While the flag agrees with the live aim state the live list is used unchanged, so the stats panel still shows "while aiming" values.
- This changes behaviour for existing content too (Neural 2, Focus Serum, aimed pools and lobs landing after the stick went idle). The golden hash is unchanged; the 50-seed biome-1 sweep changes only through this rule (checked by switching it off), so `SimVersion` is 2.
- Character modifiers now go through the same conditional path as mutation modifiers (plain ones unchanged, in order), so `when` works on characters. `when: { aimed: false }` was already supported.
- Hybrids: the existing half-strength filter gives +12.5% hand-aimed / −12.5% otherwise (G17). Crit chance is clamped by the stat's max (1).
- Crit-chance picks lean ×2 to Sightline. Greybox model.
