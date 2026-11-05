# M2 content specs: review digest

Status: Draft · Owner: main session (digest only; each spec's owner is in the spec) · Last updated: 2026-11-04

A one-page summary of the M2 Issue 1 specs for the creative director's review. Every spec is **Proposed**; the full text is in `docs/design/content/<type>/<name>.md`. "Built" = already in the game as data (M2 Issues 5–7, 11); "pending" = needs an engine piece first (`interactions.md` §10.5).

## The 4 questions for you
| # | Question | Proposal |
|---|---|---|
| 1 | **Which 4 strains?** Cryo, Myo, Volt, Neural (fit Cryo Failure, Bulwark, Overclocked, and aiming). Thermal and Toxic weapons get no strain support in the slice | keep; alternative: Pyro instead of Neural |
| 2 | **Baseline exclusive?** Adaptive Cortex Serum (+3% damage per strain held), or none (pure reference) | give it Adaptive Cortex |
| 3 | **Can items be sold?** | no: items are permanent; rule items are one per player |
| 4 | **Napalm Lance guard:** ≥ 1.3× its two parents, measured per slot vs T4 parents? | yes, per slot (balance-analyst confirms) |

## Strains (set bonuses at 2 and 3 mutations)
| Strain | Leans | 2-set | 3-set |
|---|---|---|---|
| **Cryo** | Cryo Failure, control | Freezes last 30% longer (built) | Frozen enemies become Brittle: +20% damage taken (pending) |
| **Myo** | Bulwark, tank, melee | +4 armor (built) | Taking a hit releases a shockwave, once per 1.5 s (pending) |
| **Volt** | Overclocked, Shock chains | Chains jump to 1 more enemy (pending) | Chain jumps can trigger reactions (pending) |
| **Neural** | Overclocked, aimed weapons | Aimed weapons +15% damage while aimed (pending) | Hand-aimed reactions +30% damage (pending) |

## Mutations (20)
Serums stack without limit; implants fill one of 4 body slots (head, arms, torso, legs).

| Mutation | Kind · strain | Card text | Status |
|---|---|---|---|
| Adrenal Serum | serum · Myo | +15% attack speed, +5% move speed | built |
| Hypertrophy Serum | serum · Myo · trade-off | Melee +20% damage; firearms −8% | built |
| Hypothermic Serum | serum · Cryo · trade-off | Cryo weapons +15% damage; −4% move speed | built |
| Coolant Serum | serum · Cryo | Element-less auto weapons become Cryo | built |
| Ionized Serum | serum · Volt | Shock weapons +15% damage, +10% attack speed | built |
| Galvanic Serum | serum · Volt | Element-less melee and tech weapons become Shock | built |
| Reflex Serum | serum · Neural · trade-off | Aimed weapons +12% attack speed; auto −8% damage | built |
| Focus Serum | serum · Neural | Aimed weapons +8% crit while aimed | pending ("while aimed") |
| Overclock Serum | serum · Volt · trade-off | +25% attack speed above 50% HP, −15% below | pending (HP condition) |
| Adaptive Cortex Serum | serum · Neural · **Baseline only** | +3% damage per strain held | pending (per-count) |
| Reactive Plating | torso · Myo | Each hit taken: +3 armor for 3 s, up to 3× | built |
| Spring Tendons | legs · Myo | Dash ends in a shockwave that pushes enemies back | built (fires at dash start, no push yet) |
| Taunt Gland | head · Myo · **Bulwark only** | +50% Threat; allies within 6 m take 10% less damage | pending (ally aura) |
| Cryo-Lattice Implant | arms · Cryo | Hand-aimed crits burst into frost | pending (crit condition) |
| Frost Treads | legs · Cryo | Dashing leaves a chilling frost patch | pending (player-made zone) |
| Shard Spine | torso · Cryo · **Cryo Failure only** | Kills on frozen enemies burst into 3 seeking shards | pending (on-freeze kill) |
| Discharge Coil | torso · Volt · **Overclocked only** | Venting releases a 4 m shock pulse | pending (on-vent trigger) |
| Synapse Relay | head · Volt | Chains +1 jump, further and harder | pending (chain stats) |
| Hydra Gland | arms · Neural | Aimed projectiles fire 2 extra weaker shots | pending (behaviour) |
| Targeting Eye | head · Neural · rare | Auto weapons focus your last aimed target | pending (behaviour) |

## Shop items (10)
| Item | Effect | Tier |
|---|---|---|
| Ballistics Chip | Firearms +10% damage | 1 (the current placeholder data says +20% and +10% rate: will follow the spec) |
| Culture Medium | Bio +10% damage | 1 |
| Power Cell | Tech +10% damage | 1 |
| Surgical Steel | Melee +10% damage, +1 armor | 1 |
| Riot Vest | +2 armor, +8 max HP | 1 |
| Magnet Glove | +40% pickup range, +3% move speed | 1 |
| Lockbox | End of wave: +10% of unspent currency (max 15) | 2 · unique |
| Minimalist Kit | +10% damage per empty weapon slot | 2 · unique |
| Recipe Scanner | Fusion fees −40%; shows exact partners | 2 · unique |
| Ricochet Rounds | Projectiles bounce once to an enemy within 4 m (40%) | 3 · unique |

## Evolved weapons (6 recipes; both parents tier 2+, plus a fee)
| Evolved | Parents | Pitch | Status |
|---|---|---|---|
| Coilgun | Railgun + Tesla Coil | Aim: a charged slug that jolts every enemy it passes; idle: zaps whoever is close | built (aimed part only) |
| Rot Grinder | Bone Saw + Spore Pod | Saws that shed armor-eating spore clouds | spec |
| Napalm Lance | Acid Sprayer + Incinerator | A burning acid jet that melts, then ignites, a line of enemies | spec |
| Gunship Drone | Attack Drone + Security SMG | Your drone grows a gun and hoses the closest enemy | spec |
| Shatter Baton | Cattle Prod + Cryo Grenade | Jabs on its own; aim for a freezing slam that shatters jolted enemies | spec |
| Cryoflare Beacon (working name) | Flare Pistol + Cryo Mine Layer | Auto seeds coolant mines; your aimed flare sets them all off as Thermal shock | spec |

## Economy (proposals, `economy-m2.md`)
| Thing | Value |
|---|---|
| Weapon price T1 / T2 / T3 / T4 | 20 / 44 / 90 / 185, +7% per wave |
| Sell | 40% of the current price |
| Shop reroll | 3 at wave 1, +50% per reroll in a break, +0.5 per wave |
| Stat / mutation pick reroll | 0.5× / 1.5× the shop reroll |
| Fusion fee | 40 base (about a T2 weapon), +7% per wave |
| Shop stock | 4 cards per player, about 1 in 3 an item |
| XP | ~20 levels per run; odd levels stat pick, even mutation pick |

## What approval unlocks
Approving lets the build continue: the 10 items (Issue 9), the other 5 Evolved weapons (Issue 12), the pending engine pieces (conditions like "while aimed", chain stats, two-part hybrid weapons) so the pending mutations and set bonuses work, then the M2 playtest build (Issue 17).
