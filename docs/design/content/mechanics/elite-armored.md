# Mechanic: Elite trait: armored

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units and frames: `combat-and-controls.md`. Numbers are ranges; data holds the value (`elite-traits/`, M1 Issue 21). Elite chance and its scaling belong to `difficulty.md`.

## Problem it solves
Elites need variety that changes **what you do**, not just how long it takes. Armored rewards bringing armor shred (corrode, Thermal shock) and cross-player element play. It serves pillar 3 (shop choices: shred has value) and co-op depth.

## Elite base package (shared by all traits; proposal, set with difficulty-designer)
| Rule | Value |
|---|---|
| Tag | `enemy:elite` (registered). The trait is an entry in the **`elite-traits` registry** (`elite-trait/armored`), not a tag |
| Traits | one per elite (Ascension 1 adds one); rolled on the `EliteTraits` RNG stream; invalid rolls reroll (per-archetype exclusions in each enemy spec) |
| HP | **× 2.25** (range 2.0–2.5; was 2–3) (`difficulty.md` G23) |
| Spawn cost and chance | an elite costs **×3 threat** (`eliteThreatMult`, range 2–4), so elites replace pressure instead of adding it; base elite chance **4%** per spawned enemy in Biome 1 (range 2–6%), ×1.5 per later biome, × the co-op multiplier (`difficulty.md` G23) |
| Size | 1.2× visual scale and body radius. **Attack shapes, ranges and timings never scale** |
| Resists | `interactions.md` §5.8: freeze and stun duration ×0.5 (re-freeze lockout as normal), knockback/pull/throw distance ×0.5; wind-ups are still interrupted (`enemies.md`) |
| Look | notched hostile ground ring + trait shader overlay (style guide §8) |
| Drops | heals/rerolls more often (`enemies.md`) |

## Rules
- **+6 to +10 flat armor** (8 start; was +8 to +12, 10 start), added to the archetype's base armor.
- **Total armor cap 15** (base + trait; was 20). That's 50% at `armorConstant` 15. Shred removes armor from the capped value.
- Reduction = armor ÷ (armor + 15) (`stats.json`): Crawler 0 → 8 = **35%**; Brute or Sentry 5 → 13 = **46%**; a Brute rolled at base 8 hits the cap (15 = 50%).
- It's a % reduction, so it doesn't punish fast, small hits (only the min-1 clamp does). At 8 armor it works like ≈ 1.5× effective HP that **shred removes**.
- **Shred:** corrode and Thermal shock reduce **total** armor (base + trait) through the shared per-enemy pool; the floor is 0 (`interactions.md` §5.5). A fully shredded armored elite takes full damage. Corrode shred: **2 per stack** (`armorShredPerStack`, range 2–3, `interactions.md` §4.9; status data), so a full 5-stack corrode strips **10**: armored Crawler 8 → 0 (0%), Brute/Sentry 13 → 3 (**17%**), a capped 15 → 5 (**25%**). Add one Thermal shock break (−5) and even a capped elite reaches 0.
- Armor applies to hits, DoT ticks (as the sim already does) and reaction damage (step 6). If the target is also shielded, the shield absorbs the **post-armor, post-clamp** amount (step 8, `status/shield`, `interactions.md` §2).

## Player-facing explanation
"Plated elites shrug off damage. Corrode or Thermal shock strip the plates, and you can watch them fall off."

## Interactions
| Interacts with | How | Guard / cap |
|---|---|---|
| Corrode (Toxic) | shreds 2 armor per stack (max 10) | one slot (cap 5) across players, shred pool, floor 0 |
| Thermal shock | armor break −5 (4–6) for 240 f (§4.9) | one instance (strongest), same pool, floor 0 |
| Enemy shield (`status/shield`) | armor first, then the clamp, then the shield absorbs | step 8 order (§2) |
| Fast low-damage weapons (SMG, Bone Saw, Tesla Coil) | same % loss; min-1 clamp only near 1–2 damage | clamp |
| Shatter, Combust, other reactions | reduced by armor | — |
| Base-armored archetypes (Brute, Sentry) | stack: 46% at the start values | total ≤ 15 armor (50%) |
| Ascension 1 second trait | armored + hasted is a fast tank | enemy speed pool cap 5.4 u/s (`elite-hasted.md`) |

## Co-op
Elite chance × 1.0 / 1.15 / 1.3 / 1.45 for 1–4P (`difficulty.md`). Shred pools sum across players (up to the floor), so mixed-element teams strip armor faster: intended co-op depth. Players who are out don't matter to the trait; their corrode stacks keep ticking.

## Readability
Dark plated facets with a metallic rim. **Overlay strength = current ÷ max armor** (proposal), so plates visibly fall away as it's shredded (needs a per-instance float: tech-architect / art-director). Audio: a duller hit sound while armor > 50% of its max (audio-designer).

## Worst case
**Armored elite Brute inside a Shield projector bubble vs a Cryo Failure team** with no native Thermal or Toxic weapons: 46–50% reduction, no shred source, no Overload. Guards: armor cap 15, elite HP ×2.25 (not ×3), freeze still works (×0.5), the projector is killable. Balance: ≈ 12 s vs a 4×T1 loadout at 1P; bounded, intended "bring shred" pressure at W4+.

## Cost
Content S · code S (stat modifier + overlay flag) · UI S (breakdown already shows armor) · art S (overlay) · test S. It multiplies across 8 archetypes with no new behaviour.

## Smallest test
Console `spawn brute 1 elite armored`. Baseline with SMG vs Acid Sprayer (corrode): log TTK and read the plate overlay from across a 4-bot screen. Pass: elite TTK ≤ 6 s vs the team's median loadout at W4 (balance metric).

## Alternatives considered
- Flat damage reduction per hit (Brotato-style): rejected, because it punishes fast autos and makes aimed burst strictly better (pillar 2 trap).
- Element immunity: rejected, too binary for one-element builds.

## Open / TBD
- Overlay strength as a per-instance float (tech-architect / art-director).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible concept:** % reduction doesn't punish small hits (slice minimum ≈1.75 after 50%, above the min-1 clamp).
- **Adjust:** with elite HP ×2–3 on top, armored = 3.3–5× base EHP (armored elite Brute ≈1,050 raw at 1P). Proposed **elite HP ×2.0–2.5, armored +6–10 (8 start), archetype total cap 15 (50%)**.
- Corrode shred is undefined. Proposal: 2–3 armor per stack, so a 5-stack corrode (10–15) can fully strip an armored Crawler and most of an armored Brute. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1, §2, §5.5, §5.8)
- **Registered as a content ID** in an `elite-traits` registry (`elite-trait/armored`), not a tag; `enemy:elite` stays. Slice mutations filter on `enemy:elite` only (agrees with your Open).
- Shield order: the shield absorbs at **step 8** (after the clamp), not 6.5; "post-armor amount" still holds.
- Shred: corrode stacks fill one slot (cap 5) across players; Thermal shock is one instance (strongest); both sum in the shred pool, floor 0. Armor cap recorded as 15–20 (balance proposes 15).
- Elite base package resists (freeze/stun ×0.5, knockback ×0.5) adopted in the aligned §5.8 table.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: shred to floor 0; cap (TP-m1-62, 87).
- Co-op: shield + armor (C4).
- Tools: `spawn … elite armored`.

**Revision 2026-11-04:** armor +8–12 (10) → +6–10 (8); total cap 20 → 15 (50%); examples now 35% / 46%; elite HP ×2–3 → ×2.0–2.5 pending `difficulty.md` (G23); shield absorbs at step 8 after the clamp; trait is an `elite-traits` registry entry; resists point to §5.8; corrode 2–3 shred per stack adopted as the proposal; mutation-filter question closed (`enemy:elite` only). Still open: G23.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G22, G23: corrode shred 2 per stack (example math: 5 stacks strip 10 → 17% / 25% left on Brute / capped); elite HP ×2.25, ×3 threat, 4% base chance.
