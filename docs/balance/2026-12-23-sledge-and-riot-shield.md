# Sledge and Riot Shield (2026-12-23)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-12-23

User: "Start both, Sledge and Riot Shield". Specs: `docs/design/content/weapons/sledge.md`, `riot-shield.md`.

## The weapons on their own
Four of one weapon, no items, neutral character. Power = how tough enemies get before the build falls (0.10 is about 10%).

| Weapon | Tier 1 | Tier 3 | Damage per second (T1) |
|---|---|---|---|
| Riot Shield | 0.70 | 1.12 | 45 |
| Bone Saw | 0.68 | 1.02 | 72 |
| Railgun | 0.63 | 1.16 | 109 |
| Cattle Prod | 0.60 | 0.99 | 77 |
| **Sledge** | **0.59** | **1.01** | 83 |
| Every other weapon | 0.37–0.53 | 0.81–1.06 | 42–73 |

Tier 3 was measured with the Sledge hitting 6 enemies (now 4). Riot Shield was measured at +3 armor (now +2), so both are now a little weaker than shown.

## Changes to the melee loop
With a Sledge, the loop from this morning ([luck and melee combo](2026-12-23-luck-and-melee-combo.md)) reached **+88%** over a well-chosen build. The target is about 50%. What changed:

| | Before | Now |
|---|---|---|
| Blood Pump | 2.5% faster healing per armor, price 66 | **2%, price 84** (1.5% since the [fusions](2026-12-23-melee-fusions.md)) |
| Spiked Harness | +5% melee damage per armor | **+3.5%** |
| Sledge | 6 enemies per swing | **4** |
| Riot Shield | +3 armor while held | **+2**, like every melee weapon |

| Build | Together | More than the sum |
|---|---|---|
| Melee, after wave 3 | +32.7% | **+15.4 ± 5.5** |
| Melee, late | +37.6% | **+12.8 ± 5.9** |
| Melee, late, up close | +59.0% | **+22.2 ± 3.8** |
| Sledge and Riot Shield, late, up close | +59.9% | **+19.0 ± 3.9** |

**Strongest Sledge build found: +44%** over a well-chosen one. In absolute strength it is level with the best gun build (2.59 against 2.67).

**How sure is that?** Not very. Hunts of nearly the same numbers gave +71 to +88%, and one version gave +55%, so read a single hunt as ± 15 points. The other melee builds weren't hunted again at the final numbers; every change made them weaker than their +48% and +55%.

Tried and dropped: an armor cap of 25 (late builds were already full, so Scar Tissue did nothing), and halving Cryo-Lattice for melee (the hunter found another route).

## Whole runs
Biome 1, before the last item changes:

| | Before the two weapons | With them |
|---|---|---|
| Won, solo skilled | 35.5 ± 2.4% | 33.2 ± 2.4% |
| Won, 4 players (same 150 seeds) | 52.7% | 60.0% |
| Ends with a fused weapon, 4 players (same seeds) | 14.0% | 10.2% |

Bots held a Sledge or a Riot Shield in about a quarter of runs each. **Fusions get a little rarer**, because neither weapon has a fusion partner yet.

## Also fixed
Elites with the first elite trait took full knockback instead of half (Spring Tendons too).

## Limits
Bots aim the Sledge with the average aiming share, never on purpose at a pack. How it feels on a stick, and whether the shield pushes enemies out of your own saws, needs a playtest.

## Review notes
