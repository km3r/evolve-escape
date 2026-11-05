# Strain: Neural (`strain:neural`)

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

Targeting implants, reflex boosters, optic grafts. Leans **aimed play** (pillar 2: "your hands, your build"). It's the strain that pays for right-stick attention. Character lean: **Overclocked** (×2, shared with Volt); **Baseline** gets its exclusive here.

## Members (slice)
| Mutation | Kind | Slot | Role in the strain |
|---|---|---|---|
| [Focus Serum](../mutations/focus-serum.md) | serum | — | aimed crit chance |
| [Reflex Serum](../mutations/reflex-serum.md) | serum | — | trade-off: aimed rate for auto damage |
| [Adaptive Cortex Serum](../mutations/adaptive-cortex-serum.md) | serum | — | **Baseline only**: damage per strain held |
| [Targeting Eye](../mutations/targeting-eye.md) | implant | Head | **bridge** (rare): autos follow your aim |
| [Hydra Gland](../mutations/hydra-gland.md) | implant | Arms | aimed projectiles fire 2 extra shots |

## Set bonuses
| Count | Card text | Rule | Range → balance |
|---|---|---|---|
| **2** | Aimed weapons deal +15% damage while you aim them. | `stat/damage` +0.15 `increased`, filter `mode:aimed`, **when** aimed by hand (aiming, grace, focus; never fallback). `mode:hybrid`: half (+7.5%), on its aimed part's hits | +12–18% |
| **3** | Reactions you trigger with a hand-aimed hit deal +30% damage. | `stat/reaction-damage` +0.30, **when** the triggering hit was aimed by hand. Reaction damage = `damageFraction` × triggering hit after step 4 × (1 + reaction-damage pool), then steps 6–8 (`interactions.md` §4.2) | +20–35% |

- "Aimed by hand" is the existing `aimed: true` condition (`extending.md`, aiming rules), now also usable on modifiers (**new:** conditional modifiers `when`, `interactions.md` §1 data fields).
- The 2-set is a step-3 additive bonus, so the triggering hit is already +15% when Neural 3 applies; the 3-set adds to the reaction's own pool. Expected stack on a hand-aimed Overload from a Flare: hit +15%, reaction +30%.
- A `mode:hybrid` hit by hand counts at half (§5.3): +15% reaction damage.

## Data sketch
```json
{ "id": "strain/neural", "display": "Neural",
  "bonuses": { "2": [ { "stat": "stat/damage", "op": "increased", "value": 0.15, "filter": { "all": ["mode:aimed"] }, "when": { "aimed": true } } ],
               "3": [ { "stat": "stat/reaction-damage", "op": "increased", "value": 0.30, "when": { "triggerAimed": true } } ] } }
```
**New:** `stat/reaction-damage` (percent, additive pool used only by reaction damage); modifier `when` conditions (`aimed`, `triggerAimed`).

## Interactions
| With | How | Guard |
|---|---|---|
| Aimed slice weapons (Railgun, Flare, Cryo Grenade, Acid, Incinerator), Napalm Lance | full bonus by hand | step-3 additive pool |
| Hybrids (Coilgun, Shatter Baton, Cryoflare Beacon) | half strength, aimed part only | §5.3 |
| Fallback shots | nothing | `aimed` condition |
| Reactions from teammates' statuses | your hand-aimed trigger gets +30% | per-type cooldown; per-victim blast cap |

## Worst combo
**Napalm Lance + Neural 3 + Overclocked:** a hand-aimed dual-element stream that self-Combusts with +15% hits and +30% Combust damage, at +60% rate. Limits: Combust ≤ 2/s per target (0.5 s cd), the per-victim blast cap, burn cap 5, fallback carries Toxic only (no self-Combust idle, `napalm-lance.md`). Balance: the Lance's ≥ 1.3× guard is measured without Neural; check the upper end with it.

## Co-op
| Players | Notes |
|---|---|
| 1 | Pure skill reward |
| 2–4 | The "precision player next to a chill auto player" pairing (vision differentiator 1). Neural 3 rewards hand-aimed triggers on allies' statuses |
| Out | Nothing persists |

## Kit pieces (art, Q-057)
Head (Targeting Eye), Arms (Hydra Gland): optic lenses, wiring along the forearm.

## Open / TBD
- TBD (balance): 2-set +15% vs the aimed eDPS table (`weapons.md`): it lifts median-skill aimed eDPS from ≈1.30 to ≈1.50. Check that autos stay worth it per wave.

## Review notes
