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

### 2026-11-14 balance-analyst (`/new-content` step 4, desk check): **Revise numbers**
Method: hand model on the 2026-11-13 pack data (Baseline SMG 23.4 DPS, Spore Pod 21.0), the `difficulty.md` HP-lost bands (20–40% per wave, waves ≈ 55 s), human-normal in-range share 40% (typical) / 90% (turtle) `(assumption)`. Sketch seed 20261114; no sim (the character `aura` isn't built).
| # | Sev. | Finding | Suggested range |
|---|---|---|---|
| T1 | High | **4P sustain overshoots the spec's own 30% metric.** At 0.5 × (1 + 0.5) = 0.75 HP/s an ally regains ~16 HP/wave typical, ~37 turtle; with Triage's self 28 HP, team regen ≈ **64% (typical) / 98% (turtle)** of damage taken at the design bands. The metric only passes today (~25%) because bots lose 60–100% HP per wave; it fails as difficulty reaches its bands. Intent ("1 pickup per 30 s") and the 30% cap can't both hold | ally **0.3–0.4** (0.35), Support power start **+25–35%** (+30%), `max` **0.8–1.0**. Gives 41% / 72%. Either accept that or set the metric to ≤ 40% typical, ≤ 70% turtle (support fantasy; Hard ×1.2 dmg). Design call → systems-designer |
| T2 | Med | **Support power is dead in solo and weak in co-op.** Self is fixed, so solo SP cards do nothing, against `characters.md` ("scales your self-heals at half rate"). A 12% SP card in 4P ≈ +0.09 HP/s team at 50% range share, about 0.3× a 0.35 regen card: a trap, and the spec weights it up | self **0.35–0.4** × (1 + SP/2); don't weight SP up until SP cards are reviewed |
| T3 | Med | **Self + received aura.** "Each keeps its own self value" lets 2 Triages reach 0.5 + 0.75 = 1.25 HP/s, past `max` | per player: max(own self, strongest received ally), never the sum |
| T4 | Low | **Starting DPS lowest on the roster.** Spore Pod × 0.88 ≈ 18.5 DPS = 0.79× Baseline (Cryo Failure 0.90×). Spore Pod T2–T4 bug (F10) and its cloud cap (attack speed past +16% wasted, see Stim Injectors) | damage **−8% to −10%** while Spore Pod is the starter; recheck after F10 |
Solo: self 0.5 HP/s ≈ +27% EHP per wave, +62% on a 125 s boss (vs Bulwark ≈ +40–65%). Fine. Not strictly better than any starter (no-permanent-power check passes).
Confirm: Normal 4P per-player HP lost with and without a Triage (target gap ≤ 15 points); team regen/damage-taken ratio from the heal sweep; solo Normal clear rate within ±10 points of Baseline.

### 2026-11-14 qa-lead (new-content QA check; cases TP-m4-55 to 89 in `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G15** "Each keeps its own self value" vs "strongest applies": the built aura tick takes one max per stat over the holder's *self* and every other holder's *ally* value, so Triage A near Triage B (SP +50%) gets 0.75 HP/s, not 0.5 + 0.75. Proposal: keep the built rule and reword the 2+ Triages row and rule 1.
- **G19** When regen ticks is unstated: objective-met tick, wave-end pull-in, break, boss immune breather, Escape exit; and how 0.5 HP/s (1/120 HP per tick) shows. Proposal: live wave ticks only; HP float, display floors.
- Testable as written: 6 u range (centre to centre, ≤ 6.0 in range as built), cap 1.2, out/down/dropped stop, exited Triage still auras (§11.11), regen fires no triggers. Cases 55–65, E29–E32, R17–R20, charter C4.
