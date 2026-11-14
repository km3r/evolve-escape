# Character: Triage

Status: Proposed · Owner: systems-designer · Last updated: 2026-11-14

## Pitch
A field-medicine trial subject whose skin vents a regenerative mist: weaker alone, but whoever stands near Triage keeps fighting.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/support` (the roster's first support; fills the empty role) |
| Playstyle push | auto-focused; positioning near allies is the skill |
| Tags favored | `family:bio` (starter), `effect:support`; offers lean ×2 to `strain:myo` (proposal; moves to `strain:cardio` once that strain has content) |
| Difficulty to play | easy |
| Unlock condition | **research 100** (80–150), `meta-unlocks.md` §2 (Q-114) |
| Mechanic plug-in | none. The aura reuses the mutation `aura` block (Taunt Gland) as a **new character field `aura`**, same shape and same aura tick (tech-architect: small loader + tick change, no new plug-in) |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Spore Pod** (auto, bio, area, Toxic) `(proposal)`: hands-free, so attention goes to positioning; corrode is a team verb; first `family:bio` starter. TBD (combat-designer): W1 solo clear speed with Spore Pod at −damage; fallback Attack Drone |
| Damage % | **−10% to −15%** (proposal −12%), step-3 pool |
| Support power | **+25% to +75%** (proposal +50%): scales the aura's ally value |
| Other stats | base · 4 weapon slots · no restrictions |

## Unique rules
1. **Mending mist** (aura, `effect:support` `effect:proximity`): allies within **6 u** (5–7) get **+0.5 HP/s** (0.3–0.8) `stat/hp-regen` × (1 + Triage's Support power), capped at **1.2 HP/s** (`max`). Triage gets a fixed **+0.5 HP/s** (`self`, not scaled; solo rule).
   - Intent: in range, an ally regains about one heal pickup (15% max HP) per ~30 s. Flat HP/s, so it never scales with max HP.
   - Same-stat auras don't stack on one player: strongest applies (existing aura rule). Two Triages don't double it.
   - Stops at once when Triage is out or downed (§5.6, §11.10). Out allies get nothing; regen never exceeds max HP.
   - Not a heal pickup and fires no trigger (no `on-hurt`, no lifesteal, no "on heal" effects). TBD (Cardio, post-slice): whether regen counts as a heal for heal-triggered effects (proposal: no; it's a stat).

## Growth
- Support power, HP regen and Max HP picks weighted up (proposal).
- No element fill. Myo lean: Myo 2 (+4 armor) keeps Triage alive near the front.
- **Exclusive implant: Stim Injectors** (Arms, `strain:myo`): an attack-speed aura, `content/mutations/stim-injectors.md`. Arms is the only body slot with no Myo implant today.
- Recipes as normal: Spore Pod → Rot Grinder (with Bone Saw).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Self regen 0.5 HP/s + Stim self value. Must be viable on Normal solo (balance metric: solo Normal clear rate within the character band vs Baseline) |
| 2–4 | Allies within 6 u regen; standing together vs splitting (Hold, Lockdown sectors) is a real choice. Pairs with Bulwark (both want the team close) |
| 2+ Triages | Strongest aura per stat applies; each keeps its own self value. Best spread over two groups |
| Out / downed | Aura stops at once; resumes on revive or stand-up. TBD (M5): a faster revive channel for Triage (revive markers land in M5) |

Camera: none. The aura ring is a faint owner-colour circle like Taunt Gland's (ui-ux: 4 rings in 4P must not hide telegraphs, pillar 1).

## Visual / audio identity
- Medical harness with IV lines into the back, pale mist venting from the shoulders. The mist must not use the heal-pickup shape or colour (`coop.md`).
- Soft hiss loop at low volume; no sound per regen tick.

## Worst combo
**4P turtle:** Triage + Stim Injectors + Bulwark (Taunt Gland) with the team stacked on the tank, everyone on Myo armor. Limits:
- Ally regen capped at 1.2 HP/s whatever the Support power; flat, not % of max HP.
- DR stays inside `playerDrCap` 0.65 (§5.10); regen doesn't touch it.
- Proximity cost: everyone stands in the crowd the tank pulls; Hard's enemy damage ×1.2 (Q-112).
- Check (balance): on Normal 4P, team HP restored by regen ≤ 30% of team damage taken per wave (proposal metric).

**Solo stall:** regen while stalling past the soft limit. Not a damage exploit: the spawn ramp raises pressure, and the hard limit ends the wave.

## Open / TBD
- TBD (combat-designer): Spore Pod as starter (above).
- TBD (balance-analyst): regen values, Support power start, cap, the 30% metric.
- TBD (tech-architect): character `aura` field (same `PlayerAuraDef`; the tick reads character + mutations).

## Review notes
