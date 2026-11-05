# Strain: Myo (`strain:myo`)

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

Muscle grafts, bone plating, tendons. Leans **tank** and `family:melee`: stand in the crowd, take the hits, hit back. Character lean: **Bulwark** (offer weight ×2).

## Members (slice)
| Mutation | Kind | Slot | Role in the strain |
|---|---|---|---|
| [Adrenal Serum](../mutations/adrenal-serum.md) | serum | — | attack speed + move speed |
| [Hypertrophy Serum](../mutations/hypertrophy-serum.md) | serum | — | trade-off: melee damage for firearm damage |
| [Spring Tendons](../mutations/spring-tendons.md) | implant | Legs | dashing lands a shockwave |
| [Reactive Plating](../mutations/reactive-plating.md) | implant | Torso | taking hits builds armor |
| [Taunt Gland](../mutations/taunt-gland.md) | implant | Head | **Bulwark only**: more Threat, nearby allies take less damage |

## Set bonuses
| Count | Card text | Rule | Range → balance |
|---|---|---|---|
| **2** | +4 armor. | `stat/armor` +4 flat. Armor reduction `a/(a+15)`, combined DR clamp `playerDrCap` 0.65 (`interactions.md` §5.10) | +3 to +5 |
| **3** | Taking a hit releases a shockwave (once every 1.5 s). | `trigger:on-hurt` → `verb/spawn-area` circle 2.5 u around you: damage `10 + 2 × armor`, knockback 1 u. **Cooldown 90 f** per player. Area tags `family:melee` `delivery:area`; coefficient 0.5; root event | damage `8–12 + 1.5–2.5 × armor`; radius 2–3 u; cooldown 90–120 f |

- `trigger:on-hurt` fires on a **non-dodged `hit`** from an enemy that dealt ≥ 1 damage after the §5.10 order. Zone ticks, hazards and i-framed or dodged hits don't fire it. One firing per damage instance.
- The shockwave is a **root event** (a player effect caused by an enemy action, which itself sits outside the queue, §3). It never hurts players. Knockback follows §5.8 (elites ×0.5, bosses immune, Sentry immune).
- Damage scales with **armor** (the tank's stat), read live when it fires. It also takes the melee family stat at step 3.

## Data sketch
```json
{ "id": "strain/myo", "display": "Myo",
  "bonuses": { "2": [ { "stat": "stat/armor", "op": "flat", "value": 4 } ],
               "3": [ { "on": "trigger:on-hurt", "cooldownFrames": 90,
                        "do": [ { "verb": "verb/spawn-area", "shape": "circle", "radius": 2.5, "tags": ["family:melee", "delivery:area"],
                                  "damage": { "base": 10, "perStat": { "stat": "stat/armor", "amount": 2 } }, "procCoefficient": 0.5 },
                                { "verb": "verb/knockback", "distance": 1.0 } ] } ] } }
```
**New:** `trigger:on-hurt` (tag); effect field `cooldownFrames`; damage param `perStat` (an extension of the existing damage params, not a new verb).

## Interactions
| With | How | Guard |
|---|---|---|
| Bulwark Threat | more enemies hit you → more triggers | 90 f cooldown: ≤ 0.67 shockwaves/s whatever the Threat |
| Reactive Plating | both on `on-hurt`; plating raises armor → bigger shockwave | plating 3 stacks max; armor diminishing; cooldown |
| Melee mutations (Hypertrophy) | shockwave has `family:melee` | step-3 pool |
| `trigger:on-hit` effects of yours | the shockwave's hits can proc them at coefficient 0.5 | depth 3, no self-trigger |

## Worst combo
**Bulwark + Myo 3 + Reactive Plating + 19 armor in a 300-enemy 4P pack:** constant hits, so the shockwave fires on every cooldown: 10 + 2 × 28 armor ≈ 66 damage, 2.5 u, every 1.5 s. Limited by the fixed cooldown (Threat can't speed it up), the DR clamp (Bulwark still takes ≥ 35% of each hit), and armor's diminishing value. Balance: shockwave eDPS ≤ ~0.5× a T4 weapon at max armor (proposal).

## Co-op
| Players | Notes |
|---|---|
| 1 | Every enemy targets you; the shockwave fires on cooldown in most waves |
| 2–4 | With Bulwark Threat the tank fires it constantly; for a non-tank Myo player it fires less (crowding penalty) |
| Out | Out players take no hits, so nothing fires |

## Kit pieces (art, Q-057)
Legs (Spring Tendons), Torso (Reactive Plating), Head (Taunt Gland): exposed muscle grafts, bone plates.

## Open / TBD
- TBD (balance): scaling with armor vs with level. Armor keeps it a tank reward; a non-tank Myo player at 5–8 armor gets a weak but useful wave.

## Review notes
