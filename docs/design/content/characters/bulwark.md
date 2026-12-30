# Character: Bulwark

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
A walking blast door: slow, armored, and the thing every enemy wants to hit first, so the team can work behind it.

## Identity
| Field | Value |
|---|---|
| Archetype | tank |
| Playstyle push | auto-focused, close range (enemies come to you) |
| Tags favored | `delivery:strike`, `effect:aura`, `family:melee`; offers weighted toward `strain:myo` (proposal) |
| Difficulty to play | easy |
| Unlock condition | available at start (Q-070) |
| Mechanic plug-in | none (stat modifiers, the general Threat rule, and one dash effect) |

## Starting kit
| Item | Value (ranges for balance-analyst) |
|---|---|
| Starting weapon | **Bone Saw** (auto, melee, strike, no element) `(proposal)`: orbiting saws reward standing in the crowd you pull in. Alternative: Cattle Prod (adds Shock for team combos) |
| Armor | **+3 to +5** flat over base (was +5 to +7 until the shield charge, +5 to +10 before that; at k = 15, +10 = 40%; balance batch check). Armor reduction `a/(a+15)` (`interactions.md` §5.1, §5.10; proposal). Intent: roughly 20–30% less hit damage at wave 1 (metric: W1 damage taken vs Baseline −25 ±5%) |
| Threat | **+100% to +200%** over base (targeting score = distance ÷ Threat) |
| Move speed | **−5% to −8%** (was −8 to −15%; additive %, clamp −50%) → 5.5–5.7 u/s at base 6. Must stay above the hasted-elite cap (5.4 u/s = 0.9 × base, `interactions.md` §5.1), or hasted chasers outrun the tank. **Alternative** (balance): keep a bigger malus and lower the haste cap to 0.85 (5.1 u/s); that's the §5.1 `TBD 0.85` line, not this spec's call |
| Weapon slots | 4 (base) |
| Restrictions | none |

## Unique rules
0. **Shield charge (Q-236).** Your dash is a shield charge: where it ends, enemies within **2.5 u** (2-3) are shoved **2 u** (1.5-2.5; enough to stop a Brute's swing) and take a little damage, and you and allies within **5 u** take **25% less damage for 2 s**. Ready again **3 s** after a charge; a dash before that is only a dash. The charge is data: `trigger:on-dash-end` with `cooldownFrames`. Its reduction joins the same clamp as armor and Threat (`playerDrCap`).
   - Shows as five plates on the floor in front: dark after a charge, lit one by one, all lit = ready. Everyone covered wears a ring in Bulwark's colour.
1. **"Enemies want you."** High Threat: enemies re-picking a target (every 60 frames) prefer Bulwark unless another player is much closer. Applies to **melee and shooters alike** (`combat-and-controls.md`, enemy targeting).
2. **Threat damage reduction** (general Threat rule, solo value from `characters.md`): damage from a **`targeted` attack** (data field, `interactions.md` §1 and §6) by an enemy **currently targeting you** is reduced by a Threat-derived %. Range: Bulwark's start Threat gives **10–20%**; clamp **30%** (proposal; formula proposal `min(30%, 10% per +100% Threat)`, balance).
   - **`targeted` only, in every player count (G21).** In solo every enemy targets you, so every *targeted* attack is reduced, but untargeted ones never are.
   - Never reduced: arena hazards, zones without a source enemy, and `targeted: false` attacks (Bloater burst, explosive bursts: they hit a spot). Combat-designer sets `targeted` per attack.
   - **Order: `interactions.md` §5.10** (this spec changes none of it): i-frames → dodge → armor `a/(a+15)` → Threat DR → **combined clamp** 1 − (1 − armor)(1 − Threat DR) ≤ **`playerDrCap` 0.65** (range 0.65–0.70, combat registry data) → min 1 for a non-dodged hit. Multiplicative with armor, not additive; dodge stays outside the clamp.

## Growth
- Armor and Threat stat picks are weighted up in Bulwark's offers (proposal).
- No element fill; Bulwark's weapons keep native elements or stay neutral until a mutation fills them.
- **M2:** exclusive mutation **Taunt Gland** (Head; +Threat, allies within 6 u take 10% less damage, self 5%). Offers lean ×2 to `strain:myo`; Myo 3's shockwave is registered with a 90 f cooldown (`strains/myo.md`), which closes the "Later (M2)" TBD below.

## Co-op role
| Players | Threat | Threat DR |
|---|---|---|
| 1 | All enemies target you anyway; Threat's only value is the DR | applies to all `targeted` attacks (not bursts, hazards or sourceless zones) |
| 2 | Most enemies pick you; the crowding penalty still sends some to the partner | applies only vs enemies targeting you |
| 3–4 | You hold the front; teammates aim in peace. Crowding penalty keeps 1 Bulwark from taking literally everything | same |
| 2+ Bulwarks | Threat is relative: two Bulwarks split aggro like two Baselines, each still gets DR vs its own attackers | same |

Camera: Bulwark is slow, so the shared camera framing it never drags faster than the team; no special camera rule.

## Visual / audio identity
- Widest silhouette of the slice: riot-plate shoulders, hunched, heavy steps. Reads as "tank" in grayscale at max zoom.
- Low metallic clank on hits taken (distinct from the default hurt sound) so teammates hear the tank is soaking.

## Worst combo
**In the slice:** Bulwark + Bone Saw + Cattle Prod + Tesla Coil: Threat pulls every enemy into three close-range autos and the coil aura; with armor + Threat DR, Bulwark barely takes damage while the team free-aims. Limits:
- Threat DR clamps at 30% and only reduces `targeted` attacks; armor uses a diminishing formula; armor × Threat DR is clamped at **`playerDrCap` 0.65** (§5.10), so late Bulwark at 19 armor + 30% DR (≈ 69% raw) takes 35% of each non-dodged hit, min 1; −move speed means Bulwark can't kite. Check (balance): late-wave Bulwark damage taken > 0 in the sim.
- The targeting crowding penalty spreads enemies, so allies still face some pressure.
- Aura hits at most N targets per tick (Tesla Coil spec).
**Later (M2):** Myo strain (+4 armor, shockwave when hit) farms "on taking a hit" triggers off the aggro it draws. Guard: the shockwave cooldown (Myo 3) and the cascade rules; TBD: register when the Myo strain is specced.

## Open / TBD
- TBD: Threat DR formula (balance-analyst): proposal `DR = min(30%, 10% per +100% Threat)` (balance batch check), so start Threat gives 10–20%.
- Settled (`interactions.md` §5.10): damage order and the combined clamp `playerDrCap` 0.65 (balance may tune within 0.65–0.70 in data).
- `targeted` per enemy attack: registered as a data field; values per attack (combat-designer). Slice: contact, lunge, sweep and all bullets targeted; Bloater and explosive bursts not (`interactions.md` §9).
- Threat vs shooters: cleared in `interactions.md` §6 (melee and shooters alike, per `combat-and-controls.md`).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Adjust armor +5 to +10 → +5 to +7.** At k=15, +5 = 25% and +10 = 40%; the intent is 20–30%.
- **Adjust move speed −8 to −15% → −5 to −8%.** At −10% or more (≤5.4 u/s), hasted elites (5.4 u/s cap) outrun Bulwark. The alternative is a haste cap at 85% (5.1 u/s).
- **Risk:** armor × Threat DR is unclamped. Late game (19 armor = 56%, Threat DR 30%) reaches ≈69%, plus dodge. Proposed clamp: combined armor × Threat DR at 65–70% (dodge separate). Threat DR = min(30%, 0.1 per +100% Threat). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 qa-lead (M1 batch check)
- Edge: Threat DR on `targeted` only (TP-m1-66, G21).
- Co-op: Threat pull with bots (C5).
- Tools: breakdown shows DR.

**Revision 2026-11-04:** armor +5 to +10 → **+5 to +7** and move speed −8 to −15% → **−5 to −8%** confirmed in the body, with the haste-cap 0.85 alternative noted as a §5.1 call. G21: Threat DR reads `targeted` only in every player count (solo "applies to all enemy damage" removed). Threat DR formula proposal `min(30%, 10% per +100% Threat)` adopted as the TBD. Combined armor × DR clamp referenced as pending (combined DR clamp, m1-qa-gaps), not set here. Then applied QA gap decisions G05–G07 / DR clamp: rule 2 and worst combo use the §5.10 order (i-frames → dodge → armor → Threat DR → `playerDrCap` 0.65 → min 1); "pending" removed.

### 2026-12-30 redesign (Q-236, approved by the user)
- The always-on part got smaller (armor), the part you do got bigger. The dash cooldown items make you dash more often, never charge more often.
