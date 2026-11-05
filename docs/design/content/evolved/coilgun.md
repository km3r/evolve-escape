# Evolved: Coilgun

Status: Approved (user, 2026-11-05) · Owner: systems-designer (recipe and tags; combat feel → combat-designer, Review notes) · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps. Numbers are ranges + intent; data holds values. Power target for every Evolved weapon: **per-wave eDPS ≈ 1.3–1.5× the stronger parent at T4, in one slot** (`weapons.md` Hybrid; `economy-m2.md` §4).

## Recipe
| Field | Value |
|---|---|
| Parents | **Railgun** (tier 2+) + **Tesla Coil** (tier 2+) |
| Fee | standard fusion fee (`economy-m2.md` §4) |
| Hint on Railgun | "fuses with a `family:tech` `element:shock` weapon" |
| Hint on Tesla Coil | "fuses with a `family:firearm` `mode:aimed` weapon" |
| Elements | **`element:shock` only (explicit)**. A Cryo-filled Railgun's fill is dropped (`interactions.md` §6 fusion row): no self-Shattering Coilgun |
| Bans | blocked for characters that can't hold `family:firearm` or `family:tech` (none in the slice) |

## Pitch
A charged rail slug wrapped in lightning: aim it and it punches through the line, jolting every enemy it passes; leave it and it zaps whoever is close.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:hybrid` `family:firearm` `family:tech` `delivery:beam` `element:shock` `effect:pierce` `tier:evolved` |
| Tag budget (§5.4) | family 2/2 · delivery 1/2 · element 1/2 · mode 1/1 · + pierce |
| Dropped from parents | `delivery:area`, `effect:aura` (Tesla): it is not an aura, so `effect:aura` mutations don't catch it |
| Family stat | higher of firearm / tech |

## Behavior (parts)
| Part | Does |
|---|---|
| **Auto** (always) | every 30 f: an **arc beam** to the nearest enemy within 6–7 u, pierce 2. Every hit applies jolt (implicit) and starts a jolt chain |
| **Aimed** (by hand) | Railgun cycle: 40 f charge → **charged beam**, 14–16 u, pierce 6; every enemy hit gets jolt (`statusStacks` 2) and starts a chain ("chains along its path"). Charge rules as the Railgun (grace, focus, lost at grace end) |
| Idle | auto part only (hybrid: no fallback penalty, no aimed part) |

## Numbers (ranges → balance)
| Stat | Range | Intent |
|---|---|---|
| Aimed beam damage per hit | 0.70–0.80× a T4 Railgun hit | the lane payoff stays aimed |
| Auto arc damage per hit | 0.40–0.50× a T4 Tesla Coil's pack eDPS share | idle Coilgun ≈ 0.45× a T4 Tesla: idling a hybrid is weak on purpose |
| Proc coefficient | aimed 0.8 per enemy; auto 0.35 | as parents |
| Total (by hand) | ≈ 1.3–1.5× T4 Railgun per wave | power target |

## Mutations it catches
Firearm and tech items/stats (higher family only), `element:shock` (Ionized Serum, Volt sets), `mode:hybrid` = aimed and auto at **half** (Neural 2, Focus, Reflex; Cryo-Lattice on alternate aimed crits). Not: Hydra Gland (beam), Ricochet (beam), `effect:aura`.

## Co-op
Credit per enemy to the owner. 4 Coilguns = 4 sight lines + up to 4 × 6 chain origins per shot; chains apply the owner's jolt stacks, `canReact: false` unless Volt 3. Shared-screen: the auto arc is short-range, so it never pulls attention across the screen.

## Worst combo
**Coilgun + Volt 3 + Synapse Relay + a Cryo Failure ally:** a charged shot through 6 frozen enemies Shatters each (root hits), and 6 chains of 3 jumps can Shatter neighbours. Limits: Shatter per target cd 0.5 s, re-freeze lockout, chain coeff ×0.5 per jump, depth 3, budget; bosses Frosted ×0.5 + 2 s cd. Included in sim S-4.

## Open / TBD
- TBD (combat): where the auto arc fires **while aiming** (nearest to you, or along the aim line) (`interactions.md` §5.3 TBD).

## Review notes

### 2026-11-04 systems-designer → combat-designer (feel questions; please answer here)
- Auto arc while aiming: nearest enemy, or does it follow the aim?
- Does the charged beam's 3 f hit-stop per enemy still read with 6 chain arcs going off at once?
- Model (Q-057): reads as Railgun body + Tesla coil windings?
