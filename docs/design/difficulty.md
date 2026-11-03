# Difficulty

Status: Draft (structure decided 2026-11-03; numbers are proposals) · Owner: difficulty-designer · Last updated: 2026-11-03

## Structure (decided)
- **Easy / Normal / Hard**, available from the start.
- **Ascension levels** unlock after a win (proposal: after the first Normal win). Each one stacks one named twist on top of the base mode.
- **One difficulty for the whole team.** No per-player difficulty and no per-player assists that change difficulty. Comfort and accessibility settings never change difficulty. **Input settings** (aim-assist strength, remapping, hold/toggle, deadzones) are per player; **visual settings** (shake, flashes, colorblind mode, text size) are global, because everyone shares one screen (Q-043).
- **No permanent power between runs**, so difficulty is never padded by meta upgrades. Every run is fair.

## Model
**Felt difficulty = enemy pressure − player power**, tracked per wave.
- Player power comes from `balance-analyst` models: eDPS and survivability by wave and skill level.
- Enemy pressure comes from the spawn budget, enemy stats, wave type, modifiers and arena hazards.

Target shape: a sawtooth. Pressure rises inside a wave, eases at the shop, and the gap grows across a biome, with a reset-and-climb at each new biome.

### Wave types change the math
Waves are variable (`core-loop.md`), so pressure is tuned per type:
| Type | Pressure source | Tuning knob |
|---|---|---|
| Survive | spawn budget over the timer | budget curve |
| Purge | quota size vs. spawn rate | quota + rate |
| Hunt | elite HP/behavior + escort spawns | elite tier, escort budget |
| Hold / Lockdown | spawns aimed at the objective | budget + objective HP |
| Escape | the closing arena + pursuers | seal speed |

Every untimed type has a **soft limit**: past it, spawns ramp hard, so waves can't stall.

## Spawn budget (draft formula, to tune)
`budget(wave) = B0 × (1 + g)^(wave − 1) × typeMult × playerMult(n) × modeMult × ascensionMult`
- Enemies are spent from the budget by threat cost. Spawns follow an intensity curve (slow start, peak at 70–85%).
- **Alive cap:** set by the performance budget. The spike showed 1,000+ enemies are affordable, so the cap is a readability choice, not a performance limit.

## Co-op scaling (starting values, to tune)
| Knob | 1P | 2P | 3P | 4P |
|---|---|---|---|---|
| Spawn budget × | 1.0 | 1.6 | 2.1 | 2.6 |
| Enemy HP × | 1.0 | 1.1 | 1.2 | 1.3 |
| Elite chance × | 1.0 | 1.15 | 1.3 | 1.45 |
| Boss HP × | 1.0 | 1.7 | 2.3 | 2.9 |
| Revive charges (run-wide start pool) | 1 | 2 | 3 | 3 |

More players means more enemies first, spongier enemies second. XP goes to everyone equally, so co-op doesn't dilute levels.

## Base modes (draft)
| Mode | Intent | Example knobs |
|---|---|---|
| Easy | learn the game; casual couch nights | −30% budget, longer telegraphs, +1 revive charge |
| Normal | the intended experience | baseline |
| Hard | for players who've won Normal | +30% budget, faster elites, fewer heal drops |

## Ascension (draft ladder; each adds one twist and has a one-line description)
1. Elites gain one random extra trait.
2. Telegraphs are 15% faster.
3. Shops have one fewer offer.
4. Bosses gain an extra attack per phase.
5. Revive charges cost double.
6. Choice points offer one fewer branch.
7. Friendly fire is on.
… up to ~10.

## Medium bullet density + universal dash
Enemy shots are a real dodge layer, readable and timed around the dash's cooldown. Ranged enemies must never fill the screen. Rule of thumb: at any moment a player should be able to see an escape lane.

## Watch for
Run-ending spikes · late-run snowballing · death spirals · one player carrying, or one becoming irrelevant · branch rewards that are always or never picked.

## Open / TBD
Dash numbers (tune in prototype) · revive channel time and extra-charge price · target TTK per enemy archetype.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Run length (Q-050) and co-op XP/currency scaling (Q-052).
- Ascension 2 breaks the telegraph floor; Ascension 5 is ambiguous; Ascension 6 removes the choice at 2-branch points.
- Scaling basis: count at wave start vs alive players (Q-053). Consider a 4P revive pool of 4.
- Co-op table lacks rows for Purge quota, Hold charge rate, vent HP, Hunt elite HP and currency.
- Returning HP at wave end is undefined. Ascension 7 friendly fire hurts the weaker player's teammates most.
