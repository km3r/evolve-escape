# Character: Sightline

Status: Proposed · Owner: systems-designer · Last updated: 2026-11-14

## Pitch
A targeting-implant trial: one eye replaced by a rangefinder. Shots you aim yourself hit hard and crit often; weapons that fire on their own are an afterthought.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/damage` (the roster's aimed specialist; differentiator 1, pillar 2) |
| Playstyle push | **aimed-focused**: hand-aim everything, let teammates cover the flanks |
| Tags favored | `mode:aimed`, crit; offers lean ×2 to `strain:neural` (proposal) |
| Difficulty to play | hard (needs the right stick all the time) |
| Unlock condition | **challenge `challenge/steady-hand`**: "Defeat the Warden Unit while you have the Neural 2-set bonus" (`meta-unlocks.md` §3, Q-114) |
| Mechanic plug-in | none: three stat modifiers with existing `filter` and `when: aimed` fields |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Railgun** (aimed, firearm, beam, pierce) `(proposal)`: the precision fantasy. TBD (combat-designer): W1 solo vs swarms with one slow aimed weapon; fallback Cryo Grenade (aimed area) |
| Hand-aimed damage | **+20% to +35%** (proposal +25%): `stat/damage` increased, filter `mode:aimed`, `when: aimed` |
| Hand-aimed crit | **+5% to +15%** (proposal +10%): `stat/crit-chance` flat, same filter and `when` |
| Auto damage | **−20% to −35%** (proposal −25%): `stat/damage` increased, filter `mode:auto` |
| Other stats | base · 4 weapon slots · no restrictions |

## Unique rules
1. **Steady hand.** Hits you aim **by hand** (aiming, grace or focus; `when: aimed`) get the damage and crit bonus. An aimed weapon's **idle fallback** gets neither (it isn't hand-aimed), so letting go of the stick costs twice.
2. **Tunnel vision.** Your `mode:auto` weapons deal less damage, including their summons and deployables (the filter reads the source's tags, §5.6).
3. **Hybrids** (`mode:hybrid`) count at half for both (§5.3): hand-aimed hits +12.5%, the auto part −12.5%.

## Growth
- Neural fits exactly: Neural 2 (+15% hand-aimed), Focus Serum (+8% crit hand-aimed), Hydra Gland (aimed projectiles), Neural 3 (reactions from aimed triggers).
- Crit picks weighted up (proposal).
- **Exclusive implant: Spotter Lens** (Head, `strain:neural`): hand-aimed crits mark the target, `content/mutations/spotter-lens.md`. Competes for Head with Targeting Eye and Synapse Relay (a real choice).
- Recipes: Railgun → Coilgun (hybrid: half bonus, half malus).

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
- All damage bonuses sit in the additive step-3 pool; crit chance clamps at 100%.
- Marks are an instance debuff: strongest only; mark + Brittle sum into the vulnerability pool capped at **+60%** (§5.5).
- Railgun pierce: each enemy is its own root hit with its coefficient; Spotter Lens holds **one** mark at a time.

**All-aimed loadout** (4 aimed weapons, no autos): intended. The cost is the idle fallback (≈ −55%) whenever the stick rests.

## Open / TBD
- TBD (combat-designer): Railgun as starter (above).
- TBD (balance-analyst): the three modifier values; the solo viability metric; crit excess past 100% (§5.1 TBD).

## Review notes
