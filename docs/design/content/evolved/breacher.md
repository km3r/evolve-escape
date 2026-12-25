# Evolved: Breacher

Status: Approved (user, 2026-12-23: "Build all three") · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-23

User (2026-12-23): "Design fusions for both weapons" (Sledge, Riot Shield). Units and power target as in `coilgun.md`. Decision: **Q-186**.

## Recipe
| Field | Value |
|---|---|
| Parents | **Riot Shield** (tier 2+) + **Auto-Shotgun** (tier 2+) |
| Fee | standard |
| Hint on Riot Shield | "fuses with a `family:firearm` `mode:auto` weapon" |
| Hint on Auto-Shotgun | "fuses with a `family:melee` `mode:auto` weapon" |
| Elements | inherits the earliest fill (both parents have no element) |
| Bans | `family:melee` or `family:firearm` |
| Unlock | the Auto-Shotgun is a research unlock (30), so this recipe appears once it's unlocked |

## Pitch
A shield with a shotgun behind it: it slams the nearest enemy and blasts whoever stands behind.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:auto` `family:melee` `family:firearm` `delivery:strike` `delivery:area` `tier:evolved` |
| Tag budget (§5.2) | family 2/2 · delivery 2/2 · element 0–1/2 · mode 1/1 |
| Family stat | higher of melee / firearm |
| Held | **While held:** +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Behavior
| Part | Does |
|---|---|
| Bash | hits the 3 nearest enemies within 2.8 u, and shoves each 1.4 u away (once per 2 s per enemy) |
| Blast | each bash also fires a point-blank blast around the first enemy hit: 2.2 u, 120% of the bash, everyone except that enemy |

## Numbers (at E3)
| Stat | Value | Range | Intent |
|---|---|---|---|
| Bash damage | 66 | 58–72 | 1.4× a T4 Riot Shield bash |
| Rate | 1.5/s | 1.2–1.7 | as the shield |
| Blast | 120% of the bash | 100–130% | the crowd damage the shield lacks |
| Proc coefficient | bash 0.9, blast 0.4 |  | the blast is a follow-up hit |

Built 2026-12-23: `game/content/base/weapons/breacher.json`. Measurements: `docs/balance/2026-12-23-melee-fusions.md`.

## Mutations and items it catches
Melee **and** firearm bonuses (the higher only), strike and area: the Explosions items (Blast Casing, Wide Charge) work on the blast. Hypertrophy Serum's firearm penalty doesn't apply while melee is higher.

## Co-op
Fully automatic, so it suits whoever is reviving or holding a doorway. The blast never hurts teammates.

## Feel
A clank and a boom as one sound. The blast is a short flash behind the target, not a screen effect (auto weapon: no shake or hit-stop).

## Worst combo
**Breacher with the full Explosions set on Bulwark:** bash, blast and bigger blasts without aiming. **Limits:** follow-up hits never trigger another blast, one blast per bash, 2.2 u base radius.

## Open / TBD
- It gives the Auto-Shotgun its first partner; that was the only weapon in the shop that couldn't be fused.
- Should "breach" also stop bullets from the front? Not proposed: it would be a new mechanic.
- Model (built, waiting for the user's review): the shield with two short barrels through the window.

## Review notes
