# Strain: Toxin (`strain:toxin`)

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

Weaken the big ones, spread through the small ones. Leans **control**: Corrode strips armor and makes enemies take more damage. Character lean: **Carrier**.

## Members
| Mutation | Kind | Slot | Card text |
|---|---|---|---|
| [Acid Jets](../mutations/acid-jets.md) | implant | Legs | Dashing sprays acid where you started. |
| [Antivenom Sac](../mutations/antivenom-sac.md) | implant | Torso | 4% less damage taken per corroded enemy near you (max 40%). |
| [Contagion Grips](../mutations/contagion-grips.md) | implant | Arms | Once a second, a corroded enemy you hit splashes acid on 3 nearby. |
| [Plague Eye](../mutations/plague-eye.md) | implant | Head | Your first hit on each enemy adds 3 Corrode. |
| [Incubator](../mutations/incubator.md) | implant | Head | +5% damage per corroded enemy near you (max 40%). **Only for `character/carrier`.** |
| [Caustic Serum](../mutations/caustic-serum.md) | serum | — | Toxic weapons: +15% damage. Blasts and clouds: 10% wider. |
| [Mutagen Serum](../mutations/mutagen-serum.md) | serum | — | +20% bio damage. -8% tech damage. |
| [Neurotoxin Serum](../mutations/neurotoxin-serum.md) | serum | — | Aimed weapons with no element become Toxic. |

## Set bonuses
| Count | Card text | Rule |
|---|---|---|
| **2** | Toxic hits add 1 more Corrode. | `stat/element-stacks` +1 on `element:toxic` hits. The cap stays 5 stacks per enemy, so it gets there sooner. |
| **3** | Corroded enemies you kill leave an acid pool. | `trigger:on-kill` with the target corroded when it died: an acid pool for 3 s, at most 4 per player. |

Numbers: `game/content/base/strains/toxin.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
Carrier, Contagion Grips and Toxin 3 together: a pack stays fully corroded. Limits: 5 stacks (15% weaker) per enemy across all players, 4 pools, the +60% vulnerability cap.

## Co-op
Corrode helps everyone who hits the enemy. Two Toxin players reach 5 stacks faster but no higher.

## Look
Chip `#9BE03A`, pictogram `canister` (`docs/art/style-guide.md` §5). Kit pieces are grey boxes until their review batch (Q-164).
