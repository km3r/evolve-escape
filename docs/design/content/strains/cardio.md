# Strain: Cardio (`strain:cardio`)

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

Heal yourself, then the team. Leans **support**. Character lean: **Medic Specimen**.

## Members
| Mutation | Kind | Slot | Card text |
|---|---|---|---|
| [Pulse Boots](../mutations/pulse-boots.md) | implant | Legs | Dashing heals you and allies near you 4 HP (3 s cooldown). |
| [Second Heart](../mutations/second-heart.md) | implant | Torso | Heal 3 HP per second after 4 s without being hit. |
| [Transfusion Grips](../mutations/transfusion-grips.md) | implant | Arms | Every 10th hit heals you and the nearest hurt ally 1 HP. |
| [Vital Scanner](../mutations/vital-scanner.md) | implant | Head | Enemies you kill drop heals twice as often. Heals give you 50% more. |
| [Stim Drip](../mutations/stim-drip.md) | implant | Arms | Picking up currency: you and allies near you attack 15% faster for 3 s. **Only for `character/medic-specimen`.** |
| [Donor Serum](../mutations/donor-serum.md) | serum | — | +30% Support power. -8% damage. |
| [Plasma Serum](../mutations/plasma-serum.md) | serum | — | +10 max HP. +0.2 HP per second. |
| [Vigor Serum](../mutations/vigor-serum.md) | serum | — | +15% damage above 70% HP. |

## Set bonuses
| Count | Card text | Rule |
|---|---|---|
| **2** | +0.3 HP per second. | `stat/hp-regen` +0.3. Regeneration triggers nothing. |
| **3** | Hit below 30% HP: you and allies near you heal fast for 4 s (20 s cooldown). | `trigger:on-hurt` with your HP at 30% or less after the hit: `verb/buff` gives you and allies within 6 u +6 HP per second for 4 s. The old idea (overheal becomes a shield) needs player shields in the damage code, so it was dropped (Q-220). |

Numbers: `game/content/base/strains/cardio.json`; measured in `docs/balance/2026-12-29-hive-cardio.md`.

## Worst combo
Four Cardio 3 players side by side. Limits: 20 s cooldown each; the boost is keyed, so it never stacks.

## Co-op
The heals reach allies who stand near you. Alone, every piece still heals you.

## Look
Chip `#B86A9A`, pictogram `pump` (`docs/art/style-guide.md` §5). Kit pieces are grey boxes until their review batch (Q-164).
