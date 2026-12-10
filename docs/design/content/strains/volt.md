# Strain: Volt-line (`strain:volt`)

Status: Approved (user, 2026-11-05) · Synapse Relay lines revised 2026-12-10 per Q-177 (b), takes effect with N1 Issue 24 · Owner: systems-designer · Last updated: 2026-12-10

Tesla tech, stun, nerve stimulants. Leans **Shock and chains**, plus raw fire rate. Character lean: **Overclocked** (offer weight ×2, shared with Neural).

## Members (slice)
| Mutation | Kind | Slot | Role in the strain |
|---|---|---|---|
| [Overclock Serum](../mutations/overclock-serum.md) | serum | — | trade-off: attack speed above 50% HP, less below |
| [Galvanic Serum](../mutations/galvanic-serum.md) | serum | — | fill: Shock on element-less `family:melee` / `family:tech` weapons |
| [Ionized Serum](../mutations/ionized-serum.md) | serum | — | `element:shock` damage and rate |
| [Synapse Relay](../mutations/synapse-relay.md) | implant | Head | longer chains that barely weaken (reach + damage share; no jump since Q-177) |
| [Discharge Coil](../mutations/discharge-coil.md) | implant | Torso | **Overclocked only**: venting releases a shock pulse |

## Set bonuses
| Count | Card text | Rule | Range → balance |
|---|---|---|---|
| **2** | Your jolt chains jump to 1 more enemy. | `stat/chain-jumps` +1 (flat; read by `status-logic/chain` for chains **you** start). On Tesla Coil: +1 jump on the chains its arcs start, **not** +1 arc (`interactions.md` §6) | +1 (fixed) |
| **3** | Your chain jumps can trigger reactions. | Your jolt chain jumps apply jolt with `canReact: true` (`interactions.md` §4.3). Only chain jumps; reaction spreads and on-death spreads stay `canReact: false` | — |

- **Chain length is bounded by depth:** a root hit (depth 0) → jump 1 (d1) → jump 2 (d2) → jump 3 (d3, resolves, queues nothing). From Issue 24, base 2 (jolt row) + Volt 2 = 3 jumps, the most that can ever happen. Synapse Relay adds reach and damage share, not jumps (2026-12-10, Q-177 (b)), so no current card carries a wasted jump. Volt 2 is the only `chain-jumps` source; a new one needs a cap check first (`interactions.md` §16.9).
- **With Volt 3:** a jump that reacts queues the reaction at d+1. A reaction from jump 3 is dropped (depth 3 queues nothing); a reaction from jump 2 resolves at d3 but its spreads are dropped.
- Reactions from chain jumps obey everything else: the 0.5 s per-type cooldown per target (shared), one reaction per application (§4.8), the per-victim blast cap, Shatter only on frozen targets.

## Data sketch
```json
{ "id": "strain/volt", "display": "Volt-line",
  "bonuses": { "2": [ { "stat": "stat/chain-jumps", "op": "flat", "value": 1 } ],
               "3": [ { "stat": "stat/chain-can-react", "op": "set", "value": 1 } ] } }
```
**New:** stats `stat/chain-jumps` (flat, default 0, max 2) and `stat/chain-can-react` (flag stat, 0/1; read by `status-logic/chain`). No new verb.

## Interactions
| With | How | Guard |
|---|---|---|
| Tesla Coil, Cattle Prod, Coilgun, Shatter Baton jabs, Galvanic fills | every Shock hit starts a chain | depth 3, coeff ×0.5 per jump, budget |
| Cryo team (Cryo Failure, Cryo-line) | Volt 3 jumps Shatter frozen neighbours | lockout, 0.5 s cd, Shatter consumes |
| Thermal (Flare, Incinerator) | Volt 3 jumps can Overload | 0.5 s cd; per-victim blast cap |
| Toxic (Spore, Acid) | Volt 3 jumps can Conduct (corrode jumps don't react) | Conduct's own jumps `canReact: false` |

## Worst combo
**Galvanic Bone Saw + Volt 3 + Synapse Relay next to a Cryo Failure in a packed 4P wave** (`interactions.md` §8, S-4): every saw hit starts a 3-jump chain (base 2 + Volt 2) that can Shatter, and with Relay each jump hits at about the root hit (share ~1.0, raw hit, no reaction floor). Limits: chain jumps carry coeff ×0.5 per step, depth 3, per-target Shatter cd 0.5 s, re-freeze lockout (no Shatter during lockout), 2,000 events/tick. Sim S-4 must show no carry-over > 1 tick and ≤ 2 Shatters/s per target.

## Co-op
| Players | Notes |
|---|---|
| 1 | Volt 3 needs a second element of your own (Flare, Spore, a Cryo fill) |
| 2–4 | The cross-player combo strain: your chains react with allies' statuses; you get the credit and `on-reaction` |
| Out | Your chains stop with your weapons; chains in the queue still resolve |

## Kit pieces (art, Q-057)
Head (Synapse Relay), Torso (Discharge Coil): copper coils, spark gaps, insulator caps.

## Open / TBD
- TBD (tech): whether `chain-can-react` is a stat or a dedicated rule flag. A flag stat keeps it data-only.

## Review notes
