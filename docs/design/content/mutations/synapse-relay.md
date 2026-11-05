# Mutation: Synapse Relay

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:volt` · `slot:head` |
| Tags | `mutation:implant` `strain:volt` `slot:head` |
| Exclusive | — |
| Card text | Your jolt chains jump to 1 more enemy, reach further, and hit harder. |

## Rules
- `stat/chain-jumps` +1 (flat). Total jumps = jolt row `jumps` (1) + bonuses, **max 3** (depth limit, `strains/volt.md`).
- Chain radius +0.5 u (2.5 → 3.0 u) and `damageShare` +0.1 (0.4 → 0.5), as player modifiers read by `status-logic/chain` for chains you start.
- Chain jumps keep coefficient ×0.5 per step and `canReact: false` unless Volt 3.

| Value | Range → balance |
|---|---|
| Jumps | +1 |
| Radius | +0.3–0.5 u |
| Damage share | +0.05–0.15 |

**New:** stats `stat/chain-jumps`, `stat/chain-radius`, `stat/chain-damage` (flat adds to the jolt row's values, per owner).

## Interactions
| With | How | Guard |
|---|---|---|
| Volt 2 (+1 jump) | 3 jumps total = the depth cap | extra jumps wasted; card shows "max 3" |
| Volt 3 | jumps react | reaction cd; depth |
| Tesla Coil | +1 jump on each arc's chain, never +1 arc | §6 row |
| Targeting Eye | same slot (Head) | slot rule |

## Worst combo
Tesla Coil T4 (5 arcs) + Volt 2 + Relay: up to 5 × 3 = 15 chain hits per pulse, 2 pulses/s. Each jump coeff ×0.5 (0.35 → 0.175 → 0.09 → 0.04), jolt only (no reaction without Volt 3). Budget-safe; the S-4 sim includes it.

## Co-op
Per player. Chains from your hits apply your jolt stacks (owner = you).

## Review notes
