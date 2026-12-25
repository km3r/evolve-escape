# Mutation: Synapse Relay

Status: Approved (user, 2026-11-05) · **Revised 2026-12-10 per Q-177 (b), takes effect with N1 Issue 24** (card text, Rules, Interactions, Worst combo, Build note) · Owner: systems-designer · Last updated: 2026-12-10

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:volt` · `slot:head` |
| Tags | `mutation:implant` `strain:volt` `slot:head` |
| Exclusive | — |
| Card text | Your jolt chains reach much further and barely weaken as they jump. |

## Rules (revised 2026-12-10, Q-177 (b))
- **No jump bonus.** Relay no longer touches `stat/chain-jumps`. Jumps come from the jolt row (`jumps` 2 from Issue 24, `interactions.md` §16.5) plus Volt 2 (+1) = 3, the depth cap. Relay can never carry a jump that the cap wastes.
- `stat/chain-radius` and `stat/chain-damage`: flat player modifiers read by `status-logic/chain` for chains you start (added to the jolt row's `radius` and `damageShare`).
- **Share ceiling:** jolt `damageShare` + Relay's `chain-damage` ≤ **1.0** (the logic clamps at 1.0; anything above is wasted). If balance moves jolt's share, Relay's add moves with it.
- Each jump's damage = the previous hit × total share, so a high share is what makes Relay "the chain card": its chains stay strong all the way down.
- Chain jumps keep proc coefficient ×0.5 per step and `canReact: false` unless Volt 3.

| Value | Was (live data, 2026-11-13 implant pass) | Proposal | Range → balance | Intent |
|---|---|---|---|---|
| Jumps | +2 | **none** (modifier removed) | — | the cap is reached by base 2 + Volt 2 |
| Radius | +1.0 u | **+1.5 u** (2.5 → 4.0 u) | +1.25–2.0 u | chains find a target in loose packs, not only in blobs |
| Damage share | +0.6 | **+0.7** (0.3 → 1.0) | +0.6–0.7 | chains barely fall off; keep Relay ≥ 2× the best Volt serum on its build at the starting pick (implant bar, `docs/balance/2026-11-13-playtest-numbers.md` F1) |

Pack output per root hit H (pass 1 jolt: 2 jumps, 0.3 share): no Relay 0.39 H · Relay 2.0 H · Volt 2 (3 jumps) 0.42 H · Volt 2 + Relay 3.0 H. Today's live Relay (1 + 2 jumps, 0.4 + 0.6) gives 3.0 H alone, so Relay alone gets weaker and Volt 2 + Relay stays the same.

**Stats:** `stat/chain-jumps` stays registered: the Volt 2 set bonus is now its **only** source. Any future `chain-jumps` source is wasted while Volt 2 is held at base 2, so it needs a cap check in `interactions.md` before it is designed.

## Interactions
| With | How | Guard |
|---|---|---|
| Volt 2 (+1 jump) | base 2 + 1 = 3 jumps = the cap; Relay adds reach and share to all 3, **no jump wasted** | depth 3 |
| Volt 3 | jumps react, using the raw chain hit (no reaction floor, §16.5); with share ~1.0 that raw hit is close to the root hit | reaction cd 0.5 s per type; one reaction per application; depth |
| Tesla Coil | each arc's chain reaches further and hits harder; never +1 arc, never +1 jump | §6 row |
| Conduct (jolted targets) | a wider chain jolts more spread-out targets for Conduct's corrode jumps | Conduct `jumps` 3; corrode jumps `canReact: false` |
| Targeting Eye, Taunt Gland, Spotter Lens | same slot (Head) | slot rule |

## Worst combo
**Tesla Coil T4 (5 arcs) + Volt 2 + Relay** (rechecked 2026-12-10 with base jumps 2): jumps = 2 + Volt 2's 1 = **3** (the cap; Relay adds none). Up to 5 × 3 = 15 chain hits per pulse, 2 pulses/s: the same count as before. What changes is damage: at share 1.0 each jump equals its arc's hit, so a pack takes about 5 × 4 = 20 arc hits per pulse against 5 × 1.42 ≈ 7.1 without Relay (≈ 2.8×). Limits: depth 3, proc coefficient ×0.5 per jump (1 → 0.5 → 0.25 → 0.125), jolt only without Volt 3, 2,000 events/tick. With Volt 3 the chain hits can react at a near-root raw hit: 0.5 s per type per target, per-victim blast cap. **Balance check needed** (Tesla T4 pack band; S-4 re-run at share 1.0).

## Co-op
Per player. Chains from your hits apply your jolt stacks (owner = you); your Relay never changes an ally's chains. 1–4P the same; at 4P longer arcs add screen noise (chain arcs share one voice, §16.3).

## Build note (Issue 24; never before)
Lands in the **same change** as jolt `jumps` 2 / `damageShare` 0.3. Landing it earlier would drop Relay's jumps while jolt still has 1. Data list: `interactions.md` §16.10.

## Review notes
