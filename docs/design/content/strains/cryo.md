# Strain: Cryo-line (`strain:cryo`)

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

Coolant, liquid nitrogen, frost. Leans **control**: spread chill, make freezes last, make frozen enemies worth hitting for the whole team. Character lean: **Cryo Failure** (offer weight ×2, `economy-m2.md` §6).

## Members (slice)
| Mutation | Kind | Slot | Role in the strain |
|---|---|---|---|
| [Coolant Serum](../mutations/coolant-serum.md) | serum | — | fill: Cryo on element-less `mode:auto` weapons |
| [Hypothermic Serum](../mutations/hypothermic-serum.md) | serum | — | trade-off: Cryo damage for move speed |
| [Cryo-Lattice Implant](../mutations/cryo-lattice-implant.md) | implant | Arms | aimed crits burst into chill |
| [Frost Treads](../mutations/frost-treads.md) | implant | Legs | dashing leaves a chill patch |
| [Shard Spine](../mutations/shard-spine.md) | implant | Torso | **Cryo Failure only**: frozen kills throw ice shards |

## Set bonuses
| Count | Card text | Rule | Range → balance |
|---|---|---|---|
| **2** | Freezes you cause last 30% longer. | `stat/freeze-duration` +0.30 (`increased`). Same pool as Cryo Failure's +30%, **clamped at +100%** (`interactions.md` §4.4). "You cause" = you applied the chill stack that reached `freezeAt` | +20–30% |
| **3** | Enemies you freeze become **Brittle**: they take +20% damage from everyone. | `trigger:on-freeze` → `verb/apply-status` `status/brittle`. Brittle is a non-element **instance** status (`interactions.md` §4.5): vulnerability pool, `strongest` stacking, lasts while frozen/Frosted **+ a 60 f tail** | +15–25%; tail 30–90 f |

- **Tail:** Shatter, Thermal shock and Frostbite end the freeze when they consume chill. The tail makes sure the reaction's own damage (queued at depth +1) and the next hits still get Brittle.
- **Bosses:** Frosted counts as a freeze for `trigger:on-freeze` (§5.8), so Brittle applies for the Frosted window + tail. **Elites:** freeze ×0.5, so Brittle is shorter by itself.
- Losing a member through an implant replace below 2 or 3 removes the bonus (`progression.md` §3.4). Brittle instances already applied run out normally.

## Data sketch
```json
{ "id": "strain/cryo", "display": "Cryo-line",
  "bonuses": { "2": [ { "stat": "stat/freeze-duration", "op": "increased", "value": 0.30 } ],
               "3": [ { "on": "trigger:on-freeze", "do": [ { "verb": "verb/apply-status", "status": "status/brittle", "tailFrames": 60 } ] } ] } }
```
**New:** `trigger:on-freeze` (tag) and `status/brittle` (status row). Both registered in `interactions.md` §1 and §4.5.

## Interactions
| With | How | Guard |
|---|---|---|
| Cryo Failure's +30% freeze | same additive pool | +100% clamp |
| Flare mark, other vulnerability | Brittle sums with them in the pool | **+60% pool cap**; Brittle strongest-only across players |
| Re-freeze lockout | no freeze during lockout → no new Brittle | uptime ≤ 50% per enemy (§4.4) |
| Shatter (bosses ×0.5) | Shatter on a Brittle enemy gets +20% | pool cap; boss Shatter cd 2 s |

## Worst combo
**4 players, one boss:** 4 Cryo-line 3 sets + 4 Flare marks + corrode. Brittle (strongest only, 20%) + mark (strongest only, 25%) = 45%, under the 60% cap; Frosted is limited by the lockout. Solo: Cryo Failure + Cryo 2 + Cryo 3 + a Shock weapon → Shatter for +20% on every freeze, still 1 freeze per 2–2.5 s per target.

## Co-op
| Players | Notes |
|---|---|
| 1 | Brittle helps only you; the 2-set is the solo payoff |
| 2–4 | Brittle is a **team** debuff: the Cryo player sets it up, allies cash it in. Each player's set counts their own mutations only |
| Out | Brittle already applied runs its course; no new freezes from an out player |

## Kit pieces (art, Q-057)
Arms (Cryo-Lattice), Legs (Frost Treads), Torso (Shard Spine): frosted tubing, frost-rimed plates.

## Open / TBD
- TBD (balance): Brittle 20% vs Flare mark 20–25%: keep Brittle at or below the mark so the Flare stays the "focus" tool.

## Review notes
