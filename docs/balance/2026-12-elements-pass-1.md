# Elements pass 1: Relay and floor check before the data lands (N1 Issue 24)
Status: Draft · Owner: balance-analyst (run by the Issue 24 builder) · Last updated: 2026-12-15

The Issue 24 row asks for this check before the `interactions.md` §16.5 numbers and the Synapse Relay change (Q-177 (b)) land. It was run on the real sim with the Issue 24 rule code in place (floor, per-stack Weaken), comparing two content copies:

- **old**: `game/content` as on `n1` (jolt 1 jump / share 0.4; Relay +2 jumps, +1.0 radius, +0.6 share).
- **new**: the §16.5 proposal values (chill 0.10, jolt 2 / 0.3, corrode `vulnerabilityPerStack` 0.03, Thermal shock 1.0, `reactionBaseFloor` 10) plus Relay per §16.10 (no jump, +1.5 radius, +0.7 share).

**Verdict:** the proposal values land unchanged. Relay at share 1.0 stays inside the checks that have numbers (Tesla T4 band, S-4). Two flags for balance-analyst below (F1 S-1 floor, F2 Relay near the top of the implant bar); no retuning was done here.

## Method
- Pack harness (`docs/balance/tools/pack-harness`), `pack` mode, 1P, `human-normal`, bot knobs `StandoffNear=0,StandoffFar=0.3,KiteRadius=0` (melee range for Tesla), warm-up 5 s.
- **Pack output** (the §16.9 question) needs targets that don't die, otherwise DPS is capped by how fast enemies arrive: `PACK_MIX=crawler` with crawler HP set to 1,000,000 in both copies, K = 10, 30 s × 6 seeds.
- **Real pack** (kill-limited, as in `2026-11-13-playtest-numbers.md`): default mix, K = 12, 60 s × 8 seeds.
- **S-4**: new harness mode `s4 <seconds> <seeds> [crawlers]` (4P, god mode, P1 Cryo Failure with the Security SMG, P2–P4 Bone Saw T4 + Galvanic + Ionized + Synapse Relay = Volt 3, crawlers topped up to 300). With normal crawlers every T4 saw hit kills, so no status lands and nothing reacts (0 reactions/s in both copies); the run below uses unkillable crawlers, the worst case for the queue.
- Volt 2 without Relay = Ionized + Galvanic (Galvanic fills nothing on the native-Shock Tesla, so it only counts for the set).

## Tesla Coil T4 + Volt 2 + Relay vs without Relay (pack output, unkillable pack)
| Build | old DPS | new DPS |
|---|---|---|
| Tesla T1 | 43.0 | 42.0 |
| Tesla T4 | 129.1 | 126.1 |
| Tesla T4 + Ionized | 164.0 | 158.9 |
| Tesla T4 + Volt 2 (Ionized + Galvanic) | 166.5 | 157.8 |
| **Tesla T4 + Volt 2 + Relay (Ionized + Relay)** | 246.5 | **237.4** |
| Tesla T4 + Relay only | 198.1 | 188.7 |

- With Relay vs without: **1.50×** total pack DPS (new; old 1.48×). The desk estimate of ≈ 2.8× counts chain hits only and assumes every arc chains; in play a jolt slot at 5 stacks gains no stacks, so the chain logic doesn't run on capped targets and most pulses don't chain. Total output is what the band reads.
- Tesla's T4 pack band (`weapons.md`: T4 ≤ 3.6× T1): **3.0×** weapon alone (new). Within.
- Volt 2's extra jump adds ~0 here (157.8 vs Ionized alone 158.9), for the same reason (capped jolt doesn't chain).
- S-4 re-run at share 1.0: see below; pass.

## Relay without Volt 2 vs the implant bar
| Build | old | new | new gain | best Volt serum gain (Ionized) | Relay ÷ serum |
|---|---|---|---|---|---|
| Tesla T1, unkillable pack | 66.0 | 62.9 | **+50%** | +26% | 1.9× |
| Tesla T4, unkillable pack | 198.1 | 188.7 | +50% | +26% | 1.9× |
| SMG + Tesla T1, real pack | 61.9 | 59.4 | **+32%** | +10% | 3.2× |
| SMG + Cattle Prod T1, real pack | 53.8 | 52.5 | +30% | +7% | 4.3× |

- Implant bar: +17–41% (`2026-11-14-m4-balance-pass.md`), and Relay ≥ 2× the best Volt serum on its build (`synapse-relay.md`). On real packs Relay is +30–32%, inside the bar and 3–4× Ionized. On a Tesla-only build against a pack that never dies it is +50% (above the bar's top) and 1.9× Ionized (just under 2×). Old Relay was +53% there; the change makes it slightly weaker, as intended.

## S-4 at share 1.0 (unkillable 300-crawler pack, 60 s × 3 seeds)
| Copy | reactions/s | Shatters/s | max Shatters/s per target | longest carry-over | queue peak | dropped |
|---|---|---|---|---|---|---|
| old | 1.0 | 1.0 | 1 | 0 ticks | 26 | 0 |
| new | 1.1 | 1.1 | 1 | 0 ticks | 23 | 0 |

Pass (no carry-over > 1 tick; ≤ 2 Shatters/s per target).

## Also seen: S-1, the reaction floor on Spore Pod + Incinerator
| Build | old real pack | new real pack | old unkillable | new unkillable |
|---|---|---|---|---|
| Spore Pod + Incinerator T1 | 44.5 | 48.9 (+10%) | 140.0 | 232.3 (+66%) |
| Spore Pod + Incinerator T4 | 79.8 | 82.9 (+4%) | 470.7 | 746.4 (+59%) |
| SMG + Flare T1 (control, one element) | 40.2 | 40.2 | 57.7 | 57.7 |
| Flare + Cryo Grenade T1 | 46.0 | 44.3 | 113.5 | 116.7 |

## Flags (not retuned here)
| # | Flag | Spec lever |
|---|---|---|
| F1 | **S-1 floor:** against a pack that never dies, Spore Pod + Incinerator gains +59–66% from the floor (zone ticks Combust at floor × tier). Real packs are kill-limited (+4–10%). Check against the band on elites and bosses | §16.9: floor 6–8, or the floor on weapon hits only (not zone ticks) |
| F2 | **Relay on a Tesla-only build** sits at +50% (above the +41% bar top) against long-lived packs; 1.9× Ionized (target ≥ 2×). Real packs are inside | §16.9: share add 0.6 (share 0.9) if over |
| F3 | Not run in this pass: dual-element Evolved self-reactions with the floor (§5.4 band), 4P boss time-to-kill with Weaken, `affinity/element-complement` share of early offers (≤ ~50%) | Issue 27 balance pass |

## Reproduce
```
dotnet build docs/balance/tools/pack-harness -c Release
# content copies: game/content (old) and a copy with the §16.5 + Relay values (new); crawler hp 1e6 for the unkillable runs
PACK_MIX=crawler EVOLVE_CONTENT=<copy> docs/balance/tools/pack-harness/bin/Release/net10.0/evolve-pack-harness pack relay.cfg 30 6 human-normal 10
EVOLVE_CONTENT=<copy> .../evolve-pack-harness pack relay.cfg 60 8 human-normal 12
EVOLVE_CONTENT=<copy> .../evolve-pack-harness s4 60 3 300
```
`relay.cfg` rows: `label | tesla-coil | - | ionized-serum+synapse-relay | 0 | 4 | StandoffNear=0,StandoffFar=0.3,KiteRadius=0` (and the variants in the tables).
