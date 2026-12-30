# Character: Triage

Status: Proposed (rule 1 is new since the approval of 2026-11-14; direction approved, Q-236) · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
A field-medicine trial subject whose skin vents a regenerative mist: weaker alone, but whoever stands near Triage keeps fighting.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/support` (the roster's first support; fills the empty role) |
| Playstyle push | auto-focused; positioning near allies is the skill |
| Tags favored | `family:bio` (starter), `effect:support`; offers lean ×2 to `strain:cardio` (moved from Myo on 2026-12-29, now that Cardio has content) |
| Difficulty to play | easy |
| Unlock condition | **research 80** (70–120), `meta-unlocks.md` §2 (Q-114) |
| Mechanic plug-in | none: `trigger:on-pulse` with `verb/heal` (`mostHurt`), and the `stat/revive-speed` stat. *Until 2026-12-30:* the aura reused the mutation `aura` block (Taunt Gland) as a **new character field `aura`**, same shape and same aura tick, plus a new aura param *selfScaleShare* (tech-architect: small loader + tick change, no new plug-in) |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Spore Pod** (auto, bio, area, Toxic) `(proposal)`: hands-free, so attention goes to positioning; corrode is a team verb; first `family:bio` starter. TBD (combat-designer): W1 solo clear speed with Spore Pod; its cloud cap wastes attack speed past ~+16% (F10) |
| Damage % | **−8% to −10%** (proposal −9%) while Spore Pod is the starter; recheck after F10 |
| Support power | **+25% to +35%** (proposal +30%) |
| Other stats | base · 4 weapon slots · no restrictions |

## Unique rules
1. **Mending mist (since 2026-12-30, Q-236):** every **4 s** one heal for whoever has lost the largest share of their HP within **6 u**, you included: a teammate **5 HP** (4-6), you **1.5 HP** (1-2), × (1 + Support power). Nobody hurt = nothing. Shown as a strand of mist and the number. About the total the old aura gave, but it lands where it is needed.
   - Several Triages: nobody is healed by two mists in the same 4 s (`restFrames`), so the second one tends the next most hurt player. They never add up on one person, like the old aura. Same limits as the old aura: live waves only, nobody who is out, never past max HP, no trigger.
2. **Steady hands:** you revive **twice as fast** (`stat/revive-speed`; with several revivers the fastest counts).

*Old rule, replaced (kept for the numbers and QA answers):*
- **Mending mist** (aura, `effect:support` `effect:proximity`): allies within **6 u** (5–7) get **+0.35 HP/s** (0.3–0.4) `stat/hp-regen` × (1 + Triage's Support power), capped at **0.9 HP/s** (0.8–1.0, `max`). Triage gets **0.35 HP/s** (0.35–0.4) × (1 + Support power ÷ 2) (*selfScaleShare* 0.5: `characters.md` "self-heals at half rate", so Support power is never dead solo).
   - Start values: ally 0.46 HP/s, self 0.40 HP/s. Flat HP/s, never % of max HP.
   - **Stacking (G15, as built):** per player and per stat, the aura value is the **largest** of the candidates (their own *self* if they hold the aura, and each other holder's *ally* value in range), **never a sum**. Two Triages near each other each get max(own self, the other's ally value).
   - **When it ticks (G19):** on every live wave tick, for players who are up (incl. exited Escape players and boss breathers), before the objective check; never in the prep break, breaks, or after the wave's end tick (pull-in, results). HP is a float; the bar floors, so 0.46 HP/s shows as whole points.
   - Stops at once when Triage is out or downed (§5.6, §11.10). Out allies get nothing; regen never exceeds max HP.
   - Not a heal pickup and fires no trigger (no `on-hurt`, no lifesteal, no "on heal" effects). TBD (Cardio, post-slice): whether regen counts as a heal (proposal: no; it's a stat).

**Sustain target (decided here, T1):** on Normal 4P, team HP restored by regen ≤ **40%** of team damage taken per wave at typical spacing and ≤ **70%** in a full turtle; per-player HP lost per wave with a Triage stays within **15 points** of the same team without one. A support should visibly keep people alive; the turtle pays with proximity, and difficulty keeps its bands. The start values above land at ≈ 39% / 70% (balance desk check); the sim confirms.

## Growth
- HP regen and Max HP picks weighted up (proposal). Support power picks **not** weighted up until the SP stat cards are reviewed (balance T2).
- No element fill. Myo lean: Myo 2 (+4 armor) keeps Triage alive near the front.
- **Exclusive implant: Stim Injectors** (Arms, `strain:myo`): an attack-speed aura, `content/mutations/stim-injectors.md`. Arms is the only body slot with no Myo implant today.
- Recipes as normal: Spore Pod → Rot Grinder (with Bone Saw).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Self regen 0.40 HP/s (Support power counts at half) + Stim self value. Must be viable on Normal solo (balance metric: solo Normal clear rate within the character band vs Baseline) |
| 2–4 | Allies within 6 u regen; standing together vs splitting (Hold, Lockdown sectors) is a real choice. Pairs with Bulwark (both want the team close) |
| 2+ Triages | Largest candidate per stat (own self or another's ally value), never a sum. Best spread over two groups |
| Out / downed | Aura stops at once; resumes on revive or stand-up. TBD (M5): a faster revive channel for Triage (revive markers land in M5) |

Camera: none. The aura ring is a faint owner-colour circle like Taunt Gland's (ui-ux: 4 rings in 4P must not hide telegraphs, pillar 1).

## Visual / audio identity
- Medical harness with IV lines into the back, pale mist venting from the shoulders. The mist must not use the heal-pickup shape or colour (`coop.md`).
- Soft hiss loop at low volume; no sound per regen tick.

## Worst combo
**4P turtle:** Triage + Stim Injectors + Bulwark (Taunt Gland) with the team stacked on the tank, everyone on Myo armor. Limits:
- Ally regen capped at 0.9 HP/s whatever the Support power; flat, not % of max HP; never summed across sources.
- DR stays inside `playerDrCap` 0.65 (§5.10); regen doesn't touch it.
- Proximity cost: everyone stands in the crowd the tank pulls; Hard's enemy damage ×1.2 (Q-112).
- Check (balance): the sustain target above (≤ 40% typical, ≤ 70% turtle, ≤ 15-point HP-lost gap).

**Solo stall:** regen while stalling past the soft limit. Not a damage exploit: the spawn ramp raises pressure, and the hard limit ends the wave.

## Open / TBD
- TBD (combat-designer): Spore Pod as starter (above).
- TBD (balance-analyst): confirm the sustain target in the sim; solo Normal clear rate within ±10 points of Baseline.
- TBD (tech-architect): character `aura` field (same `PlayerAuraDef`; the tick reads character + mutations) and *selfScaleShare* (self × (1 + SP × share)).

## Review notes

**Revision 2026-11-14 (balance + QA notes), systems-designer:** T1 answered: suggested ranges adopted (ally 0.35, SP +30%, max 0.9) and the sustain target set at ≤ 40% typical / ≤ 70% turtle / ≤ 15-point gap (my call; no user question). T2 answered: self 0.35 × (1 + SP/2); SP picks not weighted up. T3 / **G15 answered**: largest candidate per stat, never a sum (as built). T4 answered: damage −8 to −10%. **G19 answered**: live wave ticks only, players up, float HP. Cost 100 → 80.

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

### 2026-11-14 main session (M4 Issue 12 built)
Interpretations (no spec text changed):
- `characters/triage.json` carries the spec's numbers; the character `aura` uses the mutation `PlayerAuraDef` plus `selfScaleShare` (self × (1 + SP × share), capped at `max`; 0 keeps the old fixed self value, so Taunt Gland is unchanged). Start values: ally 0.455, self 0.4025 HP/s.
- G15 as built: one candidate list per player per stat (own character aura, own mutation auras, each other holder's ally values in range), largest wins. Range is centre to centre, ≤ 6.0 counts.
- "Stops at once": when a holder of a **character** aura goes out, auras are re-evaluated on that tick (allies lose regen and Stim the same tick). Mutation-only holders (Taunt Gland) keep the old next-tick refresh, so existing hashes don't move.
- G19 needed no new code: regen already runs only in live wave steps (before the objective check); breaks, the prep break and results don't step the arena. HP stays float.
- Stat-pick leans: Max HP and HP regen cards lean ×2 to Triage (Support power not weighted, T2). Greybox model (no presentation file yet).

### 2026-12-30 redesign (Q-236, approved by the user)
- Why: 0.4 HP a second could not be seen, and it overlapped with Medic Specimen (heals from pickups, everyone at once). Now Medic feeds the group and Triage picks up the one who is about to fall.
