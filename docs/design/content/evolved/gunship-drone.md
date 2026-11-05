# Evolved: Gunship Drone

Status: Approved (user, 2026-11-05) · Owner: systems-designer (recipe and tags; combat feel → combat-designer, Review notes) · Last updated: 2026-11-04

Units, frames and power target as in `coilgun.md`.

## Recipe
| Field | Value |
|---|---|
| Parents | **Attack Drone** (tier 2+) + **Security SMG** (tier 2+) |
| Fee | standard |
| Hint on Attack Drone | "fuses with a `family:firearm` `mode:auto` weapon" |
| Hint on Security SMG | "fuses with a `family:tech` `delivery:summon` weapon" |
| Elements | no native element. **Inherits a parent's filled element**: if both parents are filled, the one from the **earliest-ranked fill source** (`progression.md` §3.3) wins; it is baked in as native. No fill → element-less, fillable |
| Bans | **Swarm Host can't hold it** (no `family:firearm`, §5.2); none in the slice |

## Pitch
Your drone grows a gun: a heavier gunship that hovers at your shoulder and hoses down whatever is closest.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:tech` `family:firearm` `delivery:summon` `tier:evolved` (+ inherited `element:`) |
| Tag budget (§5.4) | family 2/2 · delivery 1/2 · element 0–1/2 · mode 1/1 |
| Family stat | higher of tech / firearm |

## Behavior
| Item | Value |
|---|---|
| Count | **1 gunship** (1 summon toward the cap of 6; weapon summons kept first) |
| Idle / engage | orbits 1.5 u; drifts ≤ 3 u toward its target, leash 4.5 u |
| Fire | SMG stream from the drone: 1 shot / 10 f (6/s), 22 u/s, range 10 u from the drone, `nearest` to the drone; stops on first enemy |
| Durability | untargetable, no HP (as Attack Drone) |
| Owner stats | live (§5.6): Damage %, higher family stat, crit, attack speed, fills. Each shot is an Overclocked cycle |

## Numbers (ranges → balance)
| Stat | Range | Intent |
|---|---|---|
| Damage per shot | 1.3–1.5× a T4 SMG shot | one slot ≈ 1.3–1.5× T4 SMG per wave |
| Proc coefficient | 0.5 | as Attack Drone |

## Mutations it catches
Firearm **and** tech family mutations/items (higher stat only), `delivery:summon`, `mode:auto`, an inherited or filled element. Not: Ricochet Rounds (source tags are `delivery:summon`, not `projectile`).

## Co-op
Kill credit to the owner. Owner out: 5 s grace, then dormant (§5.6). Drone shots use the owner trail.

## Worst combo
**Cryo Failure Gunship + 4 other fills:** the M1 "6 Cryo drones" risk becomes 1 strong Cryo drone, so fusing **lowers** the summon count. The risk is the opposite: a Cryo Gunship at 6/s chilling one target (12 stacks/s with Deep chill) → bounded by the re-freeze lockout and single target.

## Open / TBD
- TBD (balance): one heavy gunship vs two light ones. One keeps the summon cap simple and the model unique.

## Review notes

### 2026-11-04 systems-designer → combat-designer (feel questions; please answer here)
- Leash 4.5 u vs Attack Drone 4 u: OK, or should the gunship stay closer (it's the bigger read)?
- Should it get a small "suppressive" unique effect, or stay a plain heavier stream?
