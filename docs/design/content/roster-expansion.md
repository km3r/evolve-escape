# Roster expansion: four strains, seven characters

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

The plan for reaching the 1.0 minimum (Q-160 (b)) for characters and mutations. Decision: Q-220. **Batch 1 is built (2026-12-29, user: "Build batch one")**: its final card texts and numbers are in the data and each spec; the batch 1 tables below keep the first draft. Measured in `docs/balance/2026-12-29-pyro-toxin.md`. **Batch 2 is built too** (2026-12-29, user: "Start batch two"), measured in `docs/balance/2026-12-29-hive-cardio.md`; its tables below also keep the first draft. Batch 3 is an idea until approved.

| | Now | After batch 1 | After batch 2 | After batch 3 | 1.0 minimum |
|---|---|---|---|---|---|
| Characters | 6 | 8 | 10 | 13 | 12–14 |
| Strains | 4 | 6 | 8 | 8 | 8 |
| Serums | 10 | 16 | 22 | 22 | ~22 |
| Implants (incl. one exclusive per new character) | 21 | 31 | 41 | 44 | ~22, plus one per strain and slot (32 kit pieces) |
| Items | 45 | 45 | 45 | 45 | 35 |

**Batch 3 is built too (2026-12-29, user: "Start batch three")**: `docs/balance/2026-12-29-gambler-twin-breaker.md`.

## Rules used
- Every strain gets one implant per body slot that anyone can take, and three serums: an element or theme serum, a booster and a trade-off.
- Slots keep their job (`implant-expansion.md`): Head = what you hit, Arms = how you hit, Torso = staying alive, Legs = moving.
- Set bonuses are one short sentence.
- Everything does something solo.

## Strains
### Pyro (batch 1): set crowds on fire
**2:** +20% damage to burning enemies. **3:** Burning enemies you kill explode and set others on fire.

| Kind | Name | Card text |
|---|---|---|
| Head | Flashpoint | +8% crit chance. Crits set enemies on fire. |
| Arms | Magma Grips | Every 2 s, a hit leaves burning ground. |
| Torso | Cauterizer | Killing a burning enemy heals you a little. |
| Legs | Hot Soles | You leave a trail of fire as you run. |
| Serum | Kindling Serum | Firearms with no element become Thermal. |
| Serum | Volatile Serum | Reactions: +25% damage. |
| Serum (trade-off) | Accelerant Serum | Thermal weapons: +25% damage. -2 armor. |

### Toxin (batch 1): weaken the big ones, spread through the small ones
**2:** Toxic hits add 1 more Corrode. **3:** Corroded enemies you kill leave an acid pool.

| Kind | Name | Card text |
|---|---|---|
| Head | Plague Eye | Your first hit on each enemy adds 3 Corrode. |
| Arms | Contagion Grips | Every 2 s, a hit on a corroded enemy copies its Corrode to 3 nearby. |
| Torso | Antivenom Sac | 3% less damage taken per corroded enemy near you (max 30%). |
| Legs | Acid Jets | Dashing sprays acid where you started. |
| Serum | Neurotoxin Serum | Aimed weapons with no element become Toxic. |
| Serum | Caustic Serum | Toxic weapons: +15% damage, 10% wider blasts and clouds. |
| Serum (trade-off) | Mutagen Serum | +20% bio damage. -8% tech damage. |

### Hive (batch 2): small drones that fight for you
**2:** A small drone always fights beside you. **3:** Your drones take the element of your first weapon that has one.

| Kind | Name | Card text |
|---|---|---|
| Head | Hive Mind | Drones attack what you aim at, for +40% damage. |
| Arms | Hatchery Grips | Every 12th hit launches a drone for 8 s. |
| Torso | Hive Spine | When hit, release 2 drones for 6 s (5 s cooldown). |
| Legs | Drop Pods | Dashing drops a small turret for 5 s. |
| Serum | Royal Serum | Drones: +20% damage. |
| Serum | Pheromone Serum | +2% attack speed per drone out. |
| Serum (trade-off) | Brood Serum | +1 drone. -8% weapon damage. |

Cap: 6 drones per player (existing rule), so at most 24 on screen at 4 players.

### Cardio (batch 2): heal yourself, then the team
**2:** +0.3 HP per second. **3:** Below 30% HP, you and allies near you heal fast for 4 s (20 s cooldown).

| Kind | Name | Card text |
|---|---|---|
| Head | Vital Scanner | Your kills drop 50% more heals. |
| Arms | Transfusion Grips | Every 10th hit heals you and the nearest ally. |
| Torso | Second Heart | Heal fast after 4 s without being hit. |
| Legs | Pulse Boots | Dashing heals you and allies near you (3 s cooldown). |
| Serum | Plasma Serum | +10 max HP, +0.2 HP per second. |
| Serum | Vigor Serum | +15% damage above 70% HP. |
| Serum (trade-off) | Donor Serum | +30% Support power. -8% damage. |

The older draft bonus "healing past full becomes a shield" needs player shields in the core damage code, so it is replaced here.

## Characters
| Batch | Name | Role | Rule | Solo | Co-op | Starts with · lean | Unlock |
|---|---|---|---|---|---|---|---|
| 1 | **Meltdown** | tank | Enemies within 3 m catch fire. More HP, shorter range. | wade into crowds and let them burn | the front line; lights enemies up for teammates' reactions | Incinerator · Pyro | research 80 |
| 1 | **Carrier** | control | When a corroded enemy dies, its Corrode jumps to 2 more. Less damage. | infect one, watch the wave rot | corroded enemies are weaker for everyone | Acid Sprayer · Toxin | challenge: beat the Warden Unit with the Toxin 2-set |
| 2 | **Medic Specimen** | support | Picking up currency heals you and allies near you. | a pickup route is a healing route (half strength on yourself) | collects for the team | Security SMG · Cardio | **starter** |
| 2 | **Swarm Host** | control | No firearms. Hatches a drone every 2 levels (max 6). | grows its own army | bodies on every side of the arena | Attack Drone · Hive | research 120 |
| 3 | **The Gambler** | balanced | More luck. Shop prices swing up to 30% either way. | every shop is a hunt for the bargain | the same; prices are per player | Tesla Coil · none (Auto-Shotgun is itself an unlock) | challenge: end a wave holding 150 currency |
| 3 | **Twin** | support | You and your nearest ally share 10% of your base stats. | 5% of your own | stay close and both get stronger | Security SMG · Neural | research 100 |
| 3 | **Breaker** | damage | Melee only, +40% melee damage. Kills make you faster. | chains from kill to kill | clears what the tank gathers | Sledge · Myo | challenge: beat the Warden Unit with only melee weapons |

Each also gets one exclusive implant, as today's six do. Batch 1: **Core Breach** (Meltdown, Torso: when hit, the ring of fire flares to 6 m, 4 s cooldown) and **Incubator** (Carrier, Head: +3% damage per corroded enemy near you, max 30%).

Spare idea for a 14th: **Decoy** (tank): a dash leaves a copy of you that enemies attack for 2 s.

### Coverage at 13
| Role | Characters |
|---|---|
| Balanced | Baseline, The Gambler |
| Tank | Bulwark, Meltdown |
| Support | Triage, Medic Specimen, Twin |
| Damage | Overclocked, Sightline, Breaker |
| Control | Cryo Failure, Carrier, Swarm Host |

Every strain is some character's lean.

### Starters (Q-119)
Five, one per role: Baseline, Bulwark, Overclocked, Cryo Failure, and **Medic Specimen** when batch 2 lands. Triage stays an unlock. Done.

## Items
No new ones: the pool is already 10 over the target, and Pyro and Toxin need none. The work is **icons**: all items share one picture, and so do all serums (Q-169: vector pictograms). **Built in batch 1:** all 16 serums have their own. **Batch 2:** so do all 45 items.

## What it needs
| Need | For | Kind |
|---|---|---|
| Effect conditions "target has this status" and "first hit" | Pyro 3, Toxin 3, Cauterizer, Plague Eye, Contagion Grips, Carrier | new fields on the effect condition |
| Verbs: heal, copy a status to neighbours | Cauterizer, Contagion Grips, Carrier; Cardio later | plug-ins by ID |
| Trigger effects on characters (today only mutations, items, strains and weapons have them) | Meltdown, Carrier | a new field; check how effects are gathered first |
| A count of corroded enemies nearby | Antivenom Sac, Incubator | plug-in by ID |
| Drones that don't belong to a weapon | all of Hive, Swarm Host | built as a deployable kind with a gun, no core-loop change |
| A trigger for picking up currency | Medic Specimen | built: `trigger:on-pickup` |

| Prices per player, a link between players, "only these weapons" | The Gambler, Twin, Breaker | built: three small fields on characters |

**Weapon gaps (for the weapons session):** Breaker can make only one fusion (Siege Ram): the other melee fusions need a partner that is not melee. both Thermal weapons are aimed by hand, so there is **no automatic Thermal weapon** for Pyro. Hive has only the Attack Drone. No weapon heals, for Cardio.

## Worst combos to test in batch 1
Pyro 3 chain explosions in dense 4P waves · Carrier + Toxin 3 + Contagion Grips (corrode everywhere) · Antivenom Sac on a tank (`playerDrCap` 0.65) · Volatile Serum stacked with Neural 3 · Combust from Pyro + Toxin together · Cauterizer healing in swarms.

**Set odds:** measured. Off-lean 3-sets fall from 88% to 72% by wave 12, still above the ~65–70% goal of Q-142. At 8 strains they fell to 57%; batch 2 raised the held-strain weight from ×2.5 to ×4, which gives 63%.
