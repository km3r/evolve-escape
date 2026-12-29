# Strain: Pyro (`strain:pyro`)

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

Set crowds on fire. Leans **damage**: light many enemies, then let the fire finish them. Character lean: **Meltdown**.

## Members
| Mutation | Kind | Slot | Card text |
|---|---|---|---|
| [Cauterizer](../mutations/cauterizer.md) | implant | Torso | Burning enemies you kill heal you 1 HP. |
| [Flashpoint](../mutations/flashpoint.md) | implant | Head | +10% crit chance. Crits set enemies on fire. |
| [Hot Soles](../mutations/hot-soles.md) | implant | Legs | You leave a trail of fire as you run. |
| [Magma Grips](../mutations/magma-grips.md) | implant | Arms | Every 2 s, a hit leaves burning ground. |
| [Core Breach](../mutations/core-breach.md) | implant | Torso | When hit, burst into flames (6 m, 4 s cooldown). **Only for `character/meltdown`.** |
| [Accelerant Serum](../mutations/accelerant-serum.md) | serum | — | Thermal weapons: +25% damage. -2 armor. |
| [Kindling Serum](../mutations/kindling-serum.md) | serum | — | Firearms with no element become Thermal. |
| [Volatile Serum](../mutations/volatile-serum.md) | serum | — | Reactions: +25% damage. |

## Set bonuses
| Count | Card text | Rule |
|---|---|---|
| **2** | +20% damage to burning enemies. | `stat/damage` +20% (additive pool) when a weapon hit lands on a burning enemy. Any burn counts, a teammate's too. |
| **3** | Burning enemies you kill explode and set others on fire. | `trigger:on-kill` with the target burning when it died: an area hit with Burn. An explosion's own kills do not explode again in the same chain (`interactions.md` §3), but enemies it set on fire can when they burn out. |

Numbers: `game/content/base/strains/pyro.json`; measured in `docs/balance/2026-12-29-pyro-toxin.md`.

## Worst combo
A dense 4-player wave with several Pyro 3 players: rolling explosions. Limits: no self-trigger in a chain, depth 3, small base damage, elites and bosses only take the hit.

## Co-op
Each player's set counts their own mutations. Burning enemies set up Combust, Overload and Thermal shock for the team.

## Look
Chip `#FF7A1A`, pictogram `vent` (`docs/art/style-guide.md` §5). Kit pieces are grey boxes until their review batch (Q-164).
