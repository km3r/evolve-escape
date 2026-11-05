# Mutation: Galvanic Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:volt` |
| Tags | `mutation:serum` `strain:volt` |
| Exclusive | — (not rolled for Cryo Failure: dead-offer filter) |
| Card text | Your melee and tech weapons with no element become Shock. |

## Rules
- **Fill** (`verb/fill-element` `element/shock`, filter `any: [family:melee, family:tech]`): element-less matching weapons get `element:shock` (§3.3). Slice: Bone Saw, Attack Drone.
- Fill rank = pick order: a weapon already filled (Coolant Serum earlier) keeps its element.
- Shock fills start jolt chains (`status-logic/chain`) from each qualifying hit.

## Interactions
| With | How | Guard |
|---|---|---|
| Bone Saw (coeff 0.3–0.4, many hits) | the slice's biggest chain spreader | depth 3, ×0.5 per jump, budget; `statusEvery` throttle if needed |
| Volt 2 / Synapse Relay / Volt 3 | longer chains that can react | max 3 jumps (depth); reaction cd |
| Coolant Serum | Saw/Drone take the earlier fill | first fill wins |
| Fusion | Gunship Drone inherits a Shock-filled drone's element; Rot Grinder drops it | recipe element list |
| Cryo teammate | a Shock-filled saw ring Shatters frozen enemies near you | lockout, cd |

## Worst combo
**S-4:** Galvanic Bone Saw (T4, 3 saws, 2.5 rev/s) + Volt 3 + Synapse Relay in a packed 4P wave with a Cryo Failure: ≈ 7.5 saw hits/s per enemy band, each starting a 3-jump chain that can Shatter. Limits: chain coeff ×0.5 per step, depth 3, Shatter cd 0.5 s per target, lockout, 2,000 events/tick. Pass: no carry-over > 1 tick, ≤ 2 Shatters/s/target.

## Co-op
Per player; the jolt it spreads lets allies Overload/Conduct/Shatter.

## Review notes
