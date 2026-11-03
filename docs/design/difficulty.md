# Difficulty

Status: Draft · Owner: difficulty-designer · Last updated: 2026-11-02

## Model
**Felt difficulty = enemy pressure − player power.** Both are tracked per wave.
- Player power comes from `balance-analyst` models (eDPS and survivability by wave, at different skill levels).
- Enemy pressure comes from the spawn budget, enemy stats and arena hazards.

Target shape: a sawtooth. Pressure rises within each wave, eases off in the shop, and the gap grows slowly across a biome before resetting a little at each new biome.

## Spawn budget (draft formula, to tune)
`budget(wave) = B0 × (1 + g)^(wave − 1) × playerMult(n) × tierMult`
- `B0`: wave-1 budget; `g`: growth per wave (assumption: 8–12%).
- Enemies are spent from the budget by their threat cost; spawns are spread across the wave with an intensity curve (a slow start, then a peak at 70–85% of the timer).
- **Alive cap:** the maximum enemies on screen, set by the performance budget (with tech-architect). When the cap is reached, the budget converts into elites instead of more bodies.

## Co-op scaling (starting values, tune with playtests)
| Knob | 1P | 2P | 3P | 4P |
|---|---|---|---|---|
| Spawn budget × | 1.0 | 1.6 | 2.1 | 2.6 |
| Enemy HP × | 1.0 | 1.1 | 1.2 | 1.3 |
| Elite chance × | 1.0 | 1.15 | 1.3 | 1.45 |
| Boss HP × | 1.0 | 1.7 | 2.3 | 2.9 |

Principle: more players means more enemies first, spongier enemies second. All values are assumptions to test.

## Difficulty tiers (concept)
Tiers change behavior, not just numbers. Draft ladder:
1. Base
2. Enemies gain one random elite trait per biome
3. Faster telegraphs (−15%)
4. Boss gains an extra attack in each phase
5. Shop rerolls cost more and locks are limited
…each tier with a one-line description shown to players.

## Assists (separate from difficulty; no achievement lock, as recommended)
Aim-assist strength · game speed 80–100% · telegraph length +25% · damage-taken scaler · auto-aim for aimed weapons (turns them into auto weapons at no penalty).

## Watch for
Run-ending spikes · late-run snowballing · death spirals · one player carrying, or one player becoming irrelevant, in co-op.

## Open / TBD
- Wave count per biome and wave length (run is ~30 min, 3 biomes: Q-009).
- Players out until wave end (Q-011): should spawns ease a little when only 1–2 of 4 players are left standing, to avoid sudden wipes? Draft: scale the *remaining* spawn budget by alive players at 50% weight.
- Target TTK bands per enemy archetype.

## Review notes
