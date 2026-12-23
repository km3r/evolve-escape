# Evolved: Rot Grinder

Status: Approved (user, 2026-11-05) · Owner: systems-designer (recipe and tags; combat feel → combat-designer, Review notes) · Last updated: 2026-12-23

Units, frames and power target as in `coilgun.md` (≈ 1.3–1.5× the stronger parent at T4 per wave, one slot).

## Recipe
| Field | Value |
|---|---|
| Parents | **Bone Saw** (tier 2+) + **Spore Pod** (tier 2+) |
| Fee | standard |
| Hint on Bone Saw | "fuses with a `family:bio` `mode:auto` weapon" |
| Hint on Spore Pod | "fuses with a `family:melee` `delivery:strike` weapon" |
| Elements | **`element:toxic` only (explicit)**. A filled Bone Saw (Cryo Failure, Coolant, Galvanic) loses its fill |
| Bans | `family:melee` or `family:bio` bans (none in the slice) |

## Pitch
Rusted saws that spin through the crowd, shedding clouds of spores that keep eating armor after you've moved on.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:melee` `family:bio` `delivery:strike` `delivery:area` `element:toxic` `tier:evolved` |
| Tag budget (§5.4) | family 2/2 · delivery 2/2 · element 1/2 · mode 1/1 |
| Family stat | higher of melee / bio |

## Behavior
| Item | Value |
|---|---|
| Saws | **3**, orbit 1.2–1.4 u, 1 rev / 60 f (attack speed scales it, cap 2.5 rev/s); each saw hits an enemy at most once per revolution (G16). Every hit: corrode (implicit) |
| Spores | each revolution in which a saw hits ≥ 1 enemy drops **1 spore cloud** at the last enemy hit: radius 1.4–1.6 u, 180–210 f, ticks entry + every 30 f (zone rule; root events), Toxic |
| Cloud cap | **3 per copy** (oldest fades), one tick timer per enemy per copy (Spore Pod rules) |
| Heat (Overclocked) | a revolution that hits is one cycle (G06); cloud ticks add none |

## Numbers (ranges → balance)
| Stat | Range | Intent |
|---|---|---|
| Saw damage per hit | 1.0–1.2× a T4 Bone Saw saw hit | the core |
| Cloud tick damage | 0.5–0.7× a T4 Spore Pod tick | clouds are mostly corrode + zone |
| Proc coefficient | saw 0.3–0.4; tick 0.2 | as parents |
| Total | ≈ 1.3–1.5× T4 Bone Saw per wave in packs | power target |

## Mutations it catches
Melee and bio (higher only), strike, area, toxic, `mode:auto` (Reflex malus; Targeting Eye: saws don't target, clouds drop at the last enemy hit, so no effect). Hypertrophy Serum, Surgical Steel, Culture Medium.

## Co-op
Corrode stacks into the shared slot (cap 5, owner per stack); shred helps everyone. Clouds are friendly zones with the owner-colour dashed edge.

## Worst combo
**Rot Grinder clouds + any Thermal (Incinerator, Flare, Napalm Lance ally) in a 4P 300-enemy pack:** the S-1 Combust loop with a saw ring on top. Limits: ≤ 2 Combusts/s/target, consumes both, spread burn doesn't react, ≤ 1 blast per victim per 0.5 s, 3 clouds per copy, 2,000 events/tick. S-1 gets a Rot Grinder variant.

## Open / TBD
- TBD (balance): drop clouds per revolution vs per N saw hits (`statusEvery`-like throttle) if 2.5 rev/s floods the cap.

## Review notes
- **2026-12-23 (user: "buff Rot Grinder too"; main session):** the saws only shed spores when they touch someone, so at a distance the fusion had lost everything its Spore Pod parent did. It now also **lobs a spore cloud at the nearest enemy** on its own (`weapon/rot-grinder-spores`: 0.7/s, 7.5 u, 13.5 per tick at E3, about a T4 Spore Pod, at most 2 clouds). Saws: damage 46 → **54**, orbit 1.8 → **2 u**, saw 0.55 → **0.6 u**. Shed cloud: 5 → **10** per tick, 1.5 → **1.7 u**, cap 3 → **2** (4 clouds in all, two timers), and its damage now grows with the fusion level. Lobbed clouds are bio only, so they never heal through the melee lifesteal. Power 0.90 → 0.99 at a distance, 1.13 → 1.21 up close. Report: `docs/balance/2026-12-23-melee-fusions.md`.
- **2026-12-22 (user: melee is "way underpowered compared to the risk of getting close"; main session):** damage 18 → **46**, orbit 1.3 → **1.8 u**, saw radius 0.45 → **0.55 u**, and the same while-held bonus, so it stays ahead of a tier 4 Bone Saw. The spore cloud is unchanged. Report: `docs/balance/2026-12-22-melee-and-items.md`.

### 2026-11-04 systems-designer → combat-designer (feel questions; please answer here)
- Cloud at the last enemy hit vs at the player: which reads better in a melee scrum?
- 3 saws at T-independent power: is the ring readable next to a Bulwark's other strike weapons?
