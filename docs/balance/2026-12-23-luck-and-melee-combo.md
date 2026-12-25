# Luck, and a real melee combo (2026-12-23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

User: "Fix Luck and give melee a real combo. Or should we do more weapons before fixing melee?"

**Order:** combo first, weapons next. The items work off `family:melee`, so every later melee weapon gets them. The gap in weapons is real too: the shop sells 2 basic melee weapons and both fire on their own. The approved slate (`weapons.md`) has five more; Sledge (aimed) and Riot Shield (knockback) add most.

## The melee loop
> **Superseded the same day** for Blood Pump and Spiked Harness: with the Sledge the loop was too strong. Current numbers: [Sledge and Riot Shield](2026-12-23-sledge-and-riot-shield.md).

Weapon healing is limited to 1.5% of max HP per second, and melee builds already reached it. More damage healed nothing, so nothing in a melee build could multiply. Now it can:

| Item | Price | Does |
|---|---|---|
| **Scar Tissue** (new) | 40 | Melee hits give +1 armor for 3 s (up to 12 times) |
| **Spiked Harness** (was up to 20 armor, 44) | 38 | Melee weapons deal +5% damage for each armor (up to 40) |
| **Blood Pump** (new) | 66 | Each armor lets your weapons heal you 2.5% faster (up to 40 armor) |

Hits give armor, armor gives damage, and damage heals.

| Build | Each part alone (Scar / Harness / Pump) | Together | More than the sum |
|---|---|---|---|
| After wave 3 | +7.1 / +9.0 / +9.7% | +49.5% | **+16.7 ± 5.7** |
| Late | +0.9 / −0.3 / +16.8% | +41.7% | **+20.7 ± 6.0** |
| Late, fighting up close | +2.1 / +14.6 / +23.1% | +76.7% | **+22.7 ± 4.0** |

**Strongest build over a well-chosen one** (aim: about 50%), hunted when Blood Pump cost 52 and Spiked Harness 44:

| Build | Before | Now |
|---|---|---|
| Melee, after wave 3 | +6% | **+48%** |
| Melee, late | not measured | **+49%** |
| Late mixed guns | +57% | +52% (the Crits set; none of the melee items) |

- Guns get nothing from the melee items (Blood Pump −0.6 ± 0.9% on the late gun build).
- **Two stronger versions were dropped:** Blood Pump with a flat bonus did the work alone (+19 to +36%), and at 6% per armor the set reached +107%.
- **Watch:** Blood Pump alone is worth +28% to a late melee build, a lot for 66.

## Luck (BUG-0015)
Each point, for the player who has it:

| Where | Per point |
|---|---|
| Level-up stat cards | 4% of cards move from the lowest tier to higher ones |
| Shop weapons | 3% move from the wave's lowest tier to higher ones; never a tier the wave can't sell |
| Items (shop and bonus) | rarity 2: 5% likelier, rarity 3: 10% likelier |
| Heal drops from your kills | +5% |

Whole Biome 1 runs, skilled solo bot, 400 each, starting with two tier II cards of one stat:

| Start with | Runs won | Waves cleared |
|---|---|---|
| nothing | 35.5 ± 2.4% | 4.75 |
| Luck +20 at half these rates (the design doc's) | 37.2% | 4.82 |
| **Luck +20, as built** | **41.2 ± 2.5%** | 4.99 |
| Damage +16% | 47.0 ± 2.5% | 5.28 |
| Max HP +16 | 50.0 ± 2.5% | 5.33 |

Luck is worth about half a damage card when the run is one biome, and it pays back over time, so it should close the gap in a full run. That isn't measured (no Biome 2 yet), and the gain over nothing is only about 1.6 times its error.

## Limits
Bots, Biome 1, solo. Bots don't choose Luck on purpose. How the melee loop feels, and whether it's readable, needs a playtest.

## Review notes
