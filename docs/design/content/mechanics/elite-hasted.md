# Mechanic: Elite trait: hasted

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units and frames: `combat-and-controls.md`. Numbers are ranges; data holds the value (`elite-traits/`). Registry entry `elite-trait/hasted` in the `elite-traits` registry (not a tag; the elite carries `enemy:elite`). Elite base package (HP ×2.25, range 2.0–2.5; ×3 threat cost; size, resists, ring, drops): `elite-armored.md`. Elite chance (4% base in Biome 1): `difficulty.md` (G23).

## Problem it solves
It makes kiting and positioning harder without making attacks unfair. It tests movement skill and dash timing, not reaction speed. It keeps pillar 1: telegraphs stay exactly as long as the base enemy's.

## Rules
- **Move speed +30% to +50%** (40 start) on the archetype's base move speed.
- Hasted elites count in the **one enemy move-speed pool** (registered, `interactions.md` §5.1): haste, chill, and difficulty/ascension speed mods (Hard's "faster elites" if that means move speed). Final = base × (1 + Σ). So chill counters haste directly. Freeze and stun override to 0.
- **Pool bounds:** ≥ 0.5 × base; **≤ 5.4 u/s** (0.9 × base player speed 6 u/s, read from the player stat registry). A walking player can still outpace every chaser. Bulwark's malus was narrowed to −5 to −8% (5.5–5.7 u/s), so it stays above the cap and the 0.85 alternative isn't needed.
- **Changes movement only, never attacks.** Unchanged: wind-up, active and recovery frames, attack cooldowns, Lunger dash speed and length, bullet speed, Sentry turn rate, Bloater fuse. The 24 f floor is never in play.
- Animation: the move loop speeds up; wind-up poses stay time-scaled to the base telegraph.
- **Not allowed on static enemies** (Sentry): the trait would be blank, so the roll rerolls.

| Archetype | Base → hasted (40%), u/s | What it changes |
|---|---|---|
| Crawler | 3 → 4.2 | the swarm closes faster |
| Lunger | 3.5 → 4.9 | more lunges per minute (less chase time) |
| Bloater | 2 → 2.8 | contact fuses happen more often |
| Brute | 2.2 → 3.1 | closes gaps; same 42 f arc |
| Guard, Shield projector | 2.8–3 → 3.9–4.2 | regains LOS and keeps up with packs faster |
| Sniper drone | 4 → 5.4 (5.6 clamped to the cap) | relocates faster |

## Player-facing explanation
"Hasted elites run faster, but their attacks still wind up just as long."

## Interactions
| Interacts with | How | Guard / cap |
|---|---|---|
| Chill | subtracts in the same pool | pool floor ≥ 0.5 × base (§5.1) |
| Freeze, stun | stop it (override to 0; elite ×0.5 duration, §5.8); a wind-up in progress is interrupted (`enemies.md`) | — |
| Telegraphs, attack timers | none | automated check: wind-ups equal the base frames (Issue 21) |
| Hard "faster elites" | same pool | 5.4 u/s cap |
| Ascension 1 second trait | hasted + armored / explosive | cap holds |
| Camera wall | enemies aren't bound by it; players are | speed cap keeps escape possible |
| Attack tokens (Lunger 2, Guard 3, 1 laser per player; `enemies.md`) | unchanged | — |

## Co-op
Elite chance × 1.0 / 1.15 / 1.3 / 1.45 for 1–4P (`difficulty.md`). Targeting is unchanged (60 f re-pick, Threat, crowding), but a hasted enemy reaches a newly picked target faster, so tanks pulling Threat feel it most. Out players are never targets.

## Readability
Stretched speed smear behind it and a faster run cycle (style guide §8). Audio: faster footstep cadence (audio-designer). Its telegraphs look identical to the base enemy's on purpose.

## Worst case
**Hasted elite Lungers on Hard with Ascension 1 (armored too) in a 4P Crawler mass:** chasing at the 5.4 u/s cap, so kiting barely works and lunges come back to back, all inside the dash's 90 f cooldown. Guards: the speed cap, the Lunger token (2 per player), unchanged 36 f wind-ups.

## Cost
Content S · code S (move-speed modifier + pool) · UI none · art S (smear overlay) · test S (telegraph equality is automatable).

## Smallest test
1 player, flat arena: 6 Lungers, normal vs hasted at +30 / 40 / 50%. Log dash success, damage taken and kiting distance; the automated check confirms equal wind-ups.

## Alternatives considered
- Faster attacks (shorter wind-ups / cooldowns): rejected; it breaks the floor and pillar 1.
- No cap: rejected; a chaser faster than the player turns kiting into a trap.

## Open / TBD
- What Hard's "faster elites" means (movement? spawn rate?), for difficulty-designer. If it's movement, it goes in the same pool under the same 5.4 u/s cap.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** movement-only, telegraphs unchanged, and chill shares the pool (a direct counter).
- **Risk:** the 5.4 u/s cap is set from base player speed. Bulwark at −10% or more (≤5.4) is outrun. Use a 5.1 u/s (85%) cap, or limit Bulwark to −5 to −8% (`bulwark.md`). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1, §5.1)
- **Registered:** `elite-trait/hasted` (registry ID, not a tag). The **enemy move-speed pool** is a global rule in §5.1: one additive pool (chill, haste, difficulty mods), ≥ 0.5 × base, ≤ 0.9 × player base speed, movement only. Freeze/stun override to 0.
- Bulwark narrowed to −5 to −8% move speed so it stays above the cap; 0.85 vs 0.9 cap left TBD for balance.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: wind-ups == base (TP-m1-22, 63).
- Co-op: vs Bulwark speed.
- Tools: speed in inspector.

**Revision 2026-11-04:** `elite-trait/hasted` registry entry; hasted counts in the one enemy move-speed pool (§5.1, registered), bounds ≥ 0.5 × base and ≤ 5.4 u/s; cap kept at 5.4 (not 5.1) because Bulwark was narrowed to −5 to −8%; freeze/stun override to 0 and interrupt wind-ups; token row lists all three tokens; elite HP ×2.0–2.5 pending G23. Still open: Hard "faster elites" meaning, G23.
**Revision 2026-11-04 (gaps):** applied QA gap decision G23: elite HP ×2.25, ×3 threat, 4% base chance.
