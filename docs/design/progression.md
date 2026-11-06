# Progression: mutations + weapon fusion

Status: Draft (structure decided by the user 2026-11-03; numbers and content are proposals) · Owner: systems-designer · Last updated: 2026-11-04

Tags below use the closed registry in `interactions.md` §1.

## 1. The big picture
Two halves feed each other:

```
LEVEL-UPS (shared XP)                         SHOP (per-player currency)
  odd levels  -> stat pick                      buy weapons (tiers 1-4)
  even levels -> MUTATION pick                  combine 2 copies -> tier up
     |-- serums  (unlimited; stats, tags)       fuse a recipe pair -> EVOLVED weapon
     '-- implants (4 body slots; big effects)        (tier 2+ and a fee)
               |                                          |
               '----- mutations change every weapon ------'
                      that has the matching tag
```

- **Mutations** come from leveling up. They change your character *and* every weapon with a matching tag (e.g. "your `family:firearm` weapons gain `effect:pierce` +1").
- **Fusion** turns two specific weapons into one **Evolved** weapon. It frees a slot (only 4 base slots), gives a new effect, and usually widens tag coverage, so it catches more of your mutations.
- **Setting:** serums are injected, implants are installed. Both are stolen lab tech, and implants are visible on your character.

## 2. Levels (decided)
- XP comes from every kill; every player gets each kill's XP. **XP per kill scales by the run's player count** (Q-052) so every player ends around **~20 levels** at any player count. Proposal: `xpPerKill(n) = baseXP / spawnMult(n)` (spawnMult from `difficulty.md`); balance-analyst tunes the curve.
- Levels **alternate**:
  - **Odd levels: stat pick.** Choose 1 of 3 stat boosts (e.g. "+8% attack speed", "+3 armor", "+10 max HP"), Brotato-style.
  - **Even levels: mutation pick.** Choose 1 of 3 mutations, so **~10 mutations per run**, each a real turning point.
- **Reroll:** each pick can be rerolled for currency, with the cost rising per reroll, so it competes with shopping. Rerolls apply to both stat and mutation picks (proposal). A shared reroll pickup gives every player one free reroll token (proposal).
- Picks are **queued inside each player's shop panel** during the break, in level order (Q-051; `core-loop.md`). Unfinished picks carry over to the next break; nothing is auto-picked.

## 3. Mutations (decided structure)
### 3.1 Two kinds
| | **Serums** (`mutation:serum`) | **Implants** (`mutation:implant`) |
|---|---|---|
| Limit | unlimited | **one per body slot** (`slot:head/arms/torso/legs`, max 4) |
| Size | medium: stats, tag modifiers, element fills | **big**: behavior changes that define the build. **Always passive** (Q-055) |
| Replacing | — | see §3.4 |
| Visible | no | **yes**: one kit piece per strain per slot (Q-057, ~32 pieces) |
| Example | *Adrenal Serum*: +15% attack speed, +5% move speed | *Hydra Gland* (Arms): `mode:aimed` weapons fire 2 extra weaker shots in a cone |

The 3 offers at a mutation level can mix serums and implants (proposal: usually 2 serums + 1 implant). Offers use the player's own RNG stream.

### 3.2 Rules
- **Some mutations have trade-offs** (decided): most are pure upgrades, some are strong with a clear cost, e.g. *Thermal Core* (Torso): your element-less weapons get Thermal; −10% max HP.
- **Strains with set bonuses at 2 and 3** (decided; "strain" = mutation family, renamed so it doesn't clash with weapon families). Every mutation has exactly one `strain:` tag. With ~10 mutations, a player completes about 2–3 sets.
- **Offers** (decided): one shared pool, **weighted toward the character's role and theme**, plus a few **character-exclusive** mutations.

### 3.3 Element fills (order and lifetime)
1. A fill targets only weapons with **no element** that match its tag filter. It never adds a second element (Q-014, Q-040).
2. **First fill wins.** Fill sources are ranked by when you got them: character rule first (run start), then mutations in pick order. A weapon takes the element of the earliest matching source; a weapon bought later checks the sources in the same order.
3. A **filled element is a real element**: it applies statuses, triggers reactions, matches `element:` mutations, counts as "has an element" (so later fills skip it), and counts as that parent's element in fusion.
4. **Losing a source** (implant replaced): weapons filled by it lose the element and re-check the remaining sources in order.
5. **Fusion bakes it in:** an Evolved weapon that inherited a filled element keeps it as native. If a recipe drops all elements, the Evolved weapon is element-less and can be filled.
6. Hive strain 3 ("drones copy your element") is a fill on element-less summons and follows the same rules.

### 3.4 Implant replacement
Picking an implant for a full slot **replaces** the old one, after a confirm that lists what is lost:
- The old implant and **its strain count** are removed; a **set bonus** that drops below 2 or 3 is shown in the confirm and lost.
- **Max HP changes:** current HP clamps down if max HP drops; it never rises when max HP grows back (no free heal).
- **Summons** created by the old implant despawn.
- **Fills** from the old implant are removed (§3.3 rule 4).

### 3.5 Strains (draft; display names are placeholders)
Spreads, explosions and chains from set bonuses are follow-up events under the cascade rules (`interactions.md` §3).

| Strain | Theme | Leans toward | 2-set bonus (draft) | 3-set bonus (draft) |
|---|---|---|---|---|
| `strain:cryo` | coolant, nitrogen | control, Cryo | freezes last 30% longer | frozen enemies take +25% damage (vulnerability pool, capped) |
| `strain:pyro` | plasma, incineration | damage, Thermal | burn spreads on death | burning enemies explode at low HP |
| `strain:neural` | targeting, reflexes | aimed weapons | +15% aimed burst | reactions triggered by aimed hits deal +30% damage |
| `strain:myo` | muscle, armor | tank, `family:melee` | +4 armor | taking a hit releases a shockwave (cooldown) |
| `strain:hive` | drones, swarms | tech, summons | +1 summon (within the cap of 6) | element-less drones get your first element (a fill) |
| `strain:cardio` | blood, regeneration | support, sustain | +HP regen | heals overheal into shields (max 25% max HP, proposal) |
| `strain:toxin` | acids, pathogens | Toxic, DoT | corrosion stacks faster | corroded enemies spread corrosion on death |
| `strain:volt` | tesla, stun | Shock, chains | chains jump +1 | chain hits can trigger reactions |

### 3.6 Mutation examples (draft)
| Mutation | Kind | Strain | Effect |
|---|---|---|---|
| Neurotoxin Serum | serum | toxin | element-less `family:bio` weapons get Toxic |
| Adrenal Serum | serum | myo | +15% attack speed, +5% move speed |
| Cryo-Lattice Implant | implant (Arms) | cryo | aimed crits release a cryo burst |
| Targeting Eye | implant (Head) | neural | `mode:auto` weapons prefer the enemy your aimed weapon last hit (rare `effect:bridge`, Q-045) |
| Spring Tendons | implant (Legs) | myo | `trigger:on-dash`: leaves a shockwave |
| Hive Spine | implant (Torso) | hive | spawns a drone every wave (cap 6; extras refresh the oldest); drones inherit your `family:tech` mutations |
| Thermal Core | implant (Torso) | pyro | element-less weapons get Thermal; −10% max HP |
| Overclock Serum | serum | volt | +25% attack speed while above 50% HP; −15% while below |

## 4. Fusion (decided structure)
| Rule | Decision |
|---|---|
| **Which pairs** | **Specific recipes only.** Each weapon has **2–3 fusion partners**. |
| **Result** | A hand-made **Evolved** weapon (`tier:evolved`) with its own effect, **unique model** (Q-057), VFX and sound. |
| **Requirements** | Both weapons **tier 2 or higher**, plus a **currency fee** (cheaper at special shops). |
| **Power** | **Independent of parent tier**: tier 2 is only the gate. Proposal: parents above tier 2 refund 50% of the sell value of their extra tiers, so fusing high tiers isn't a trap. |
| **Per-weapon state** | **Consumed**: kill counters, stacking buffs and charge on the parents are lost; the Evolved weapon starts fresh. Elements (native or filled) carry per recipe (§3.3). |
| **Same weapon twice** | Combines into **one tier higher**, using the same "fuse" action. |
| **Re-fusion** | **Never**. |
| **Tags** | **Each recipe decides**, within the tag budget (`interactions.md` §5.4). Two families → the **higher** family stat applies, never both. |
| **Auto + aimed parents** | `mode:hybrid`: counts as both modes for mutations at **half strength** each. Weaker than two full weapons; it frees a slot. |
| **Character bans** | A player can't fuse into a result whose `family:` their character can't hold (`interactions.md` §5.2). |
| **Hints** | A weapon shows "fuses with: a `family:tech` `mode:aimed` weapon" until discovered; discovery is remembered across runs (presentation-only meta). |
| **Where** | In the shop. Irreversible. |

### Tiers
`tier:1 → 2 → 3 → 4 (legendary) → evolved (fusion only)`

### Recipe examples (draft; balance-analyst reviews each)
| Parent A | Parent B | Evolved result | Mode | Tags kept |
|---|---|---|---|---|
| Railgun (aimed, firearm) | Tesla Coil (auto, tech, Shock) | **Coilgun**: beam chains Shock along its path; charge shot when aimed | hybrid | `family:firearm`+`tech` (higher stat), `delivery:beam`, `element:shock`, `effect:pierce` |
| Bone Saw (auto, melee) | Spore Pod (auto, bio, Toxic) | **Rot Grinder**: spinning saws leave toxic spores | auto | `family:melee`+`bio`, `delivery:strike`+`area`, `element:toxic` |
| Acid Sprayer (aimed, bio, Toxic) | Incinerator (aimed, bio, Thermal) | **Napalm Lance**: a stream that can Combust on its own (alternating elements). **Guard: ≥ 1.3× the pair per slot** (notes below) | aimed | `family:bio`, `delivery:beam`, `element:toxic`+`thermal` |
| Attack Drone (auto, tech) | Security SMG (auto, firearm) | **Gunship Drone**: a drone with an SMG that inherits firearm mutations | auto | `family:tech`+`firearm`, `delivery:summon` (Swarm Host can't hold it) |
| Cattle Prod (auto, melee, Shock) | Cryo Grenade (aimed, firearm, Cryo) | **Shatter Baton**: aimed slam triggers Shatter in an area | hybrid | `family:melee`, `delivery:strike`+`area`, `element:shock`+`cryo` |
| Flare Pistol (aimed, firearm, Thermal, mark) | Cryo Mine Layer (auto, tech, deployable, Cryo) | **Cryoflare Beacon** (working name; M2 draft): the auto part seeds Cryo mines in enemy paths; aimed flares mark a target, and mines near a marked target detonate at once, so burn meets chill as Thermal shock | hybrid | `family:firearm`+`tech` (higher stat), `delivery:projectile`+`deployable`, `element:thermal`+`cryo` |

**Napalm Lance notes (registration guard, draft):**
- **Why a guard:** Acid Sprayer + Incinerator held on one player **already self-Combust** without fusing (two cones on the same 3–5 enemies; `interactions.md` §8, `acid-sprayer.md`). A Lance that only matches the pair is a dead recipe.
- **Rule:** Napalm Lance's pack eDPS in its one slot must be **≥ 1.3× the pair's pack eDPS per slot** (pair total ÷ 2), measured with both parents at the same tier and full aim, after the Incinerator/Acid cone fixes and snapshot burn. Recipe review (balance-analyst) must show it before the recipe counts as designed.
- TBD: the balance report words this as "≥ 1.3× the pair's pack eDPS in one slot", which can read as the pair's **total** (twice as high a bar). Proposal: per slot, since fusion's payoff is the freed slot; balance-analyst confirms.
- **Upper bound (the other side of the guard):** dual element on one weapon, so it must not react every hit. Guards: element alternation (`interactions.md` §4.1), 0.5 s per-type Combust cooldown, the per-victim blast cap and non-reacting spreads (`interactions.md` §3 zone-tick row, §4.3), tag budget (1 family, 1 delivery, 2 elements, 1 mode). Worst case to check: Lance + Overclocked heat (+40–60% rate) in a 4P pack.

**Cryoflare Beacon notes (draft):**
- **Elements split by part**, which counts as the alternation rule (`interactions.md` §4.1): flares are always Thermal, mines always Cryo; each hit carries one element. A self-reaction (Thermal shock) needs a flare hit and a mine hit on the same enemy and obeys the 0.5 s per-type cooldown. Thermal shock shred is pooled and floored at armor 0 (§5.5).
- **Mark** only from aimed flares (none on the auto part, none on fallback); it joins the shared vulnerability pool (+60% cap).
- **Tag budget:** exactly at the limit (2 family, 2 delivery, 2 element, 1 mode). Risk: catches firearm, tech, Thermal and Cryo mutations at once, plus mark × armor break on bosses in 4P. balance-analyst reviews before M2. Deployable cap: max 2 per weapon applies to mines unless the recipe spec raises it (TBD: combat-designer).

### Content math
Each weapon has 2–3 partners, so ≈1.25× as many recipes as base weapons. With **about 30 base weapons** (Q-049), that's ≈35–45 Evolved weapons, each with a **unique model** (Q-057): the biggest content cost in the game.

## 5. Elements and reactions
- One element per base weapon; two only via fusion (Q-040). Fills follow §3.3.
- Six reactions (Shatter, Combust, Conduct, Thermal shock, Overload, Frostbite) and the status rules live in `interactions.md` §4.

## 6. Aimed vs. auto in progression
- Mutations deepen what aimed weapons are good at: burst and unique effects (more pierce, bigger charge, ricochet).
- Others reward going wide with autos (count, coverage, procs).
- **A few rare bridge mutations** link the two (Q-045), e.g. *Targeting Eye*.

## 7. Other systems this touches
- **UI:** picks queued in the shop panel; implant body-slot display; replace confirm with lost set bonus; `hybrid` badge; recipe hints and highlight on recipe-completing offers.
- **Art (Q-057):** implants = one kit piece per strain per slot (~32); Evolved weapons = unique models (~35–45).
- **Interactions:** `mutation:`, `slot:`, `strain:`, `tier:evolved`, `mode:hybrid` (`interactions.md`).

## 7a. M2 slice content and numbers (Proposed, 2026-11-04)
| What | Where | Summary |
|---|---|---|
| **4 strains** | `content/strains/` | **Cryo-line, Myo, Volt-line, Neural**: one per slice character lean (Cryo Failure → Cryo, Bulwark → Myo, Overclocked → Volt + Neural) and Neural for aimed play (5 aimed + 3 hybrid slice weapons). Pyro, Toxin, Hive and Cardio wait for later content (Thermal and Toxic have native weapons; Hive has one summon weapon; Cardio has no support weapon in the slice) |
| **20 mutations** | `content/mutations/` | 10 serums + 10 implants (Head 3, Arms 2, Torso 3, Legs 2); 4 trade-offs (Hypothermic, Hypertrophy, Overclock, Reflex); 2 fill serums (Coolant: Cryo on autos; Galvanic: Shock on melee/tech); 1 bridge (Targeting Eye); exclusives: Shard Spine (Cryo Failure), Taunt Gland (Bulwark), Discharge Coil (Overclocked), Adaptive Cortex Serum (Baseline) |
| **10 items** | `content/items/` | 6 plain (4 family chips, Riot Vest, Magnet Glove) + 4 rule items (Minimalist Kit, Recipe Scanner, Lockbox, Ricochet Rounds) |
| **6 recipes** | `content/evolved/` | Coilgun, Rot Grinder, Napalm Lance, Gunship Drone, Shatter Baton, Cryoflare Beacon; power target ≈ 1.3–1.5× the stronger T4 parent per slot |
| **Numbers** | `content/economy-m2.md` | prices by tier + 7%/wave inflation, sell 40%, free combine and lock, fusion fee ≈ a T2 price, reroll curves (shop / stat pick / mutation pick), offer weights, XP curve `k × (L + 4)` to ~L20, stat-pick pool |

§3.5's strain table and §3.6's examples stay as the full-game drafts; the slice versions above replace them for M2 (Thermal Core and Neurotoxin Serum belong to Pyro/Toxin, not in the slice).

## 8. Risks
| Risk | Watch for | Guard |
|---|---|---|
| Evolved weapons catching every mutation | 4+ matchable tags plus matching serums | tag budget; recipe review |
| Self-reacting Evolved weapons | reactions every hit | element alternation; 0.5 s per-type cooldown |
| Drone floods | Hive Spine (~18 by the end), Hive 2, Swarm Host | cap 6 per player; extras refresh the oldest |
| Choice overload between waves | stat + mutation picks + shop + fusion × 4 | one pick per level; picks queued in the shop panel; carry-over |
| Content cost | ~35–45 unique Evolved models + ~32 implant pieces | ~30 base weapons (Q-049); AI-assisted pipeline (Q-058) |
| Losing a good implant by accident | replacing a full slot | confirm with what's lost |

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- 4P leveling: ~28 levels / ~14 mutations vs ~20 / ~10 (Q-052).
- Hybrid tag membership; dual-family Evolved double-dip; no drone cap (Hive Spine ~18 drones, Swarm Host, Hive set).
- Element fill order (Cryo Serum vs Thermal Core vs Cryo Failure); do fills survive fusion; does a filled weapon still count as "without an element".
- Implant replacement: lost set bonus (show in confirm), Thermal Core HP revert (clamp current HP), Hive Spine drones stay?
- Fusion loses per-weapon state; does parent tier affect Evolved power? Implant and Evolved art scope (Q-057).
- Set bonuses with on-death spreads need the cascade guard (see interactions).

**Revision 2026-11-03:** resolved XP scaling (Q-052), fill order and lifetime, implant replacement, fusion state and tier-independent power, hybrid/dual-family rules, drone cap, families → strains, Neural 3 reworded, art scope (Q-057); still open: refund for high-tier parents (proposal), all numbers (balance), per-recipe reviews.

**Revision 2026-11-03 (M1 Issue 1):** added the 6th slice recipe, Flare Pistol + Cryo Mine Layer → **Cryoflare Beacon** (hybrid, dual-element Thermal + Cryo, elements split by part, tag budget at the limit) as an M2 draft; needs balance-analyst review like every recipe.

**Revision 2026-11-04 (M2 Issue 1):** added §7a: the slice's 4 strains, 20 mutations, 10 items and 6 Evolved specs, plus the M2 economy proposal (`content/economy-m2.md`), all Proposed and registered in `interactions.md` §10. Napalm Lance guard: proposal to measure against both parents at **T4** (highest bar); per-slot wording still TBD for balance. Cryoflare Beacon deployable cap left TBD for combat-designer.

**Revision 2026-11-04:** Napalm Lance gets its registration guard (≥ 1.3× the Acid Sprayer + Incinerator pair per slot, since the pair already self-Combusts; `interactions.md` §8) plus its upper-bound guards; TBD on "per slot" vs "pair total" wording for balance-analyst.

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- **G02 (user decision):** M2 Issue 10 says buying a duplicate when a combine is possible offers the combine; the build rejects the buy with "no free weapon slot (sell one first)" when the loadout is full. Options: (a) buy auto-combines into the held twin (Brotato-like), (b) a prompt "buy and combine?", (c) keep sell-first. Proposal: (a).
- **G04:** max-HP gains and current HP. Riot Vest's spec raises current HP on purchase; the build doesn't (BUG-0004), and stat-card / mutation gains are unspecified. Proposal: every gain from a pick or purchase raises current HP by the gain; only the §3.4 implant-replace path clamps.
- **G07:** the fusion fee is paid before the refund, so a player short of the fee can't fuse even if the refund would cover it. Proposal: keep it; the fuse entry shows fee and refund.
