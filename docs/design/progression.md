# Progression: mutations + weapon fusion

Status: Draft (structure decided by the user 2026-11-03; numbers and content are proposals) · Owner: systems-designer · Last updated: 2026-11-03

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

- **Mutations** come from leveling up. They change your character *and* every weapon with a matching tag (e.g. "your `firearm` weapons pierce one extra enemy").
- **Fusion** turns two specific weapons into one **Evolved** weapon. It frees a slot (only 4 base slots), gives a new effect, and usually widens tag coverage, so it catches more of your mutations.
- **Setting:** serums are injected, implants are installed. Both are stolen lab tech, and implants are visible on your character.

## 2. Levels (decided)
- XP comes from every kill, at the full amount for every player (`core-loop.md`). Target: **~20 levels per run** (balance-analyst tunes the XP curve).
- Levels **alternate**:
  - **Odd levels: stat pick.** Choose 1 of 3 stat boosts (e.g. "+8% attack speed", "+3 armor", "+10 max HP"), Brotato-style.
  - **Even levels: mutation pick.** Choose 1 of 3 mutations, so **~10 mutations per run**, each a real turning point.
- **Reroll:** each pick can be rerolled for currency, with the cost rising per reroll, so it competes with shopping. (Proposal: rerolls apply to both stat and mutation picks.)
- Picks happen between waves, all players at once (`ui-ux.md`).

## 3. Mutations (decided structure)
### Two kinds
| | **Serums** | **Implants** |
|---|---|---|
| Limit | unlimited | **one per body slot**: Head, Arms, Torso, Legs (max 4) |
| Size | medium: stats, tag modifiers, element fills | **big**: behavior changes that define the build |
| Replacing | — | a new implant for a full slot replaces the old one (proposal: the old one is lost; the pick screen shows what you'd lose) |
| Visible | no | **yes**: shows on the character model (`docs/art/`) |
| Example | *Adrenal Serum*: +15% attack speed, +5% move speed | *Hydra Gland* (Arms): aimed weapons fire 2 extra weaker shots in a cone |

The 3 offers at a mutation level can mix serums and implants (proposal: usually 2 serums + 1 implant).

### Rules
- **Some mutations have trade-offs** (decided): most are pure upgrades, some are strong with a clear cost, e.g. *Thermal Core* (Torso): your weapons without an element apply Thermal; −10% max HP.
- **Element mutations only fill empty weapons** (decided): "Cryo Serum: your firearms *without an element* apply Cryo." They never add a second element. Fusion stays the only way to get two (Q-040).
- **Families with set bonuses at 2 and 3** (decided). Every mutation (serum or implant) belongs to a family; having 2 and then 3 of a family unlocks bonuses. With ~10 mutations per run, a player can complete about 2–3 sets.
- **Offers** (decided): one shared pool, **weighted toward the character's role and theme**, plus a few **character-exclusive** mutations.

### Families (draft; names are placeholders)
| Family | Theme | Leans toward | 2-set bonus (draft) | 3-set bonus (draft) |
|---|---|---|---|---|
| **Cryo-line** | coolant, nitrogen | control, Cryo | freezes last 30% longer | frozen enemies take +25% damage from all sources |
| **Pyro-line** | plasma, incineration | damage, Thermal | burn spreads on death | burning enemies explode at low HP |
| **Neural** | targeting, reflexes | aimed weapons | +15% aimed burst | every 5th aimed shot is a guaranteed reaction trigger |
| **Myo** | muscle, armor | tank, melee | +4 armor | taking a hit releases a shockwave (cooldown) |
| **Hive** | drones, swarms | tech, summons | +1 drone | drones copy your element |
| **Cardio** | blood, regeneration | support, sustain | +HP regen | your heals overheal into shields |
| **Toxin-line** | acids, pathogens | Toxic, DoT | corrosion stacks faster | corroded enemies spread corrosion on death |
| **Volt-line** | tesla, stun | Shock, chains | chains jump +1 | shock chains can trigger reactions |

### Mutation examples (draft)
| Mutation | Kind | Family | Effect |
|---|---|---|---|
| Neurotoxin Serum | serum | Toxin-line | your `bio` weapons without an element apply Toxic |
| Adrenal Serum | serum | Myo | +15% attack speed, +5% move speed |
| Cryo-Lattice Implant | implant (Arms) | Cryo-line | aimed crits release a cryo burst |
| Targeting Eye | implant (Head) | Neural | your auto weapons prefer the enemy your aimed weapon last hit (a rare **bridge**, Q-045) |
| Spring Tendons | implant (Legs) | Myo | your dash leaves a shockwave |
| Hive Spine | implant (Torso) | Hive | spawns a drone every wave; drones inherit your `tech` mutations |
| Thermal Core | implant (Torso) | Pyro-line | your weapons without an element apply Thermal; −10% max HP |
| Overclock Serum | serum | Volt-line | +25% attack speed while above 50% HP; −15% while below |

## 4. Fusion (decided structure)
| Rule | Decision |
|---|---|
| **Which pairs** | **Specific recipes only** (Vampire Survivors-style). Each weapon has **2–3 fusion partners**. |
| **Result** | A hand-made **Evolved** weapon with its own effect, look and sound. |
| **Requirements** | Both weapons **tier 2 or higher**, plus a **currency fee** (cheaper at special shops) |
| **Same weapon twice** | Combines into **one tier higher** (Brotato-style), using the same "fuse" action |
| **Re-fusion** | **Never**: Evolved weapons don't fuse again |
| **Tags** | **Each recipe decides.** Guideline: most results keep both parents' tags and elements, so fusion widens what your mutations touch. Designers may drop or add tags on purpose (e.g. to stop a stack from going unbounded). |
| **Auto + aimed parents** | **Hybrid**: fires automatically and gains an aimed bonus when you aim (e.g. a charge shot). Weaker than two full weapons; it frees a slot. |
| **Power** | **Evolved is its own top tier**, above tier 4. It doesn't tier up further; it grows through mutations. |
| **Hints** | Recipes are hinted (decided): a weapon shows "fuses with: a `tech` aimed weapon" until you discover the exact partner and result, then it's remembered across runs. |
| **Where** | In the shop (proposal). Irreversible (proposal). |

### Tiers
`Tier 1 (common) → Tier 2 → Tier 3 → Tier 4 (legendary) → Evolved (fusion only)`

### Recipe examples (draft)
| Parent A | Parent B | Evolved result | Mode | Tags kept |
|---|---|---|---|---|
| Railgun (aimed, firearm) | Tesla Coil (auto, tech, Shock) | **Coilgun**: the beam chains Shock along its path; charge shot when aimed | hybrid | firearm, tech, Shock, pierce |
| Bone Saw (auto, melee) | Spore Pod (auto, bio, Toxic) | **Rot Grinder**: spinning saws leave toxic spores | auto | melee, bio, Toxic |
| Acid Sprayer (aimed, bio, Toxic) | Incinerator (aimed, bio, Thermal) | **Napalm Lance**: a stream that triggers Combust on its own | aimed | bio, Toxic + Thermal |
| Attack Drone (auto, tech) | Security SMG (auto, firearm) | **Gunship Drone**: a drone with an SMG that inherits firearm mutations | auto | tech, firearm |
| Cattle Prod (auto, melee, Shock) | Cryo Grenade (aimed, firearm, Cryo) | **Shatter Baton**: aimed slam triggers Shatter in an area | hybrid | melee, Shock + Cryo |

### Content math
Each weapon has 2–3 partners, so there are roughly **1.25× as many recipes as base weapons** (each recipe uses two weapons). The launch target is **about 30 base weapons** (decided, Q-049), so ≈35–45 Evolved weapons. Each is a new model, VFX and sound, making this the biggest content cost in the game.

## 5. Elements and reactions
- One element per base weapon; two only via fusion (Q-040).
- Four elements make **six pairs**. Four reactions are drafted in `weapons.md`; proposals for the remaining two:
  - **Thermal + Shock → Overload:** an EMP burst that briefly stuns and strips shields (strong against Shield projectors and Medic bots).
  - **Cryo + Toxic → Frostbite:** leaves a lingering patch of acid-ice that slows and corrodes (area denial).

## 6. Aimed vs. auto in progression
- Mutations deepen what aimed weapons are good at: burst and unique effects (more pierce, bigger charge, ricochet).
- Others reward going wide with autos (count, coverage, procs).
- **A few rare bridge mutations** link the two (Q-045), e.g. *Targeting Eye*.

## 7. Other systems this touches
- **UI:** stat-pick and mutation-pick screens for 4 players at once; an implant body-slot display; fusion recipe hints and a preview in the shop.
- **Art:** implants are visible, so each needs a low-poly attachment per body slot (art-director to budget). Every Evolved weapon needs its own model and VFX.
- **Interactions:** tags `serum`, `implant`, `implant:<slot>`, `family:<x>`, `evolved`, `hybrid` (`interactions.md`).

## 8. Risks
| Risk | Watch for | Guard |
|---|---|---|
| Fused weapons catching every mutation | an Evolved weapon with 4+ tags plus matching serums | recipes decide tags; balance-analyst reviews every recipe |
| Self-reacting fused weapons | dual-element Evolved weapons triggering reactions every hit | reaction cooldown per target (proposal) |
| Choice overload between waves | stat pick + mutation pick + shop + fusion, times 4 players | alternating levels keep it to one pick per level; fast UI |
| Content cost | ~35–45 Evolved weapons + implant visuals | ~30 base weapons at launch (Q-049); add more in updates |
| Losing a good implant by accident | replacing a full slot | confirm step; show what is lost |

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- 4P leveling: ~28 levels / ~14 mutations vs ~20 / ~10 (Q-052).
- Hybrid tag membership; dual-family Evolved double-dip; no drone cap (Hive Spine ~18 drones, Swarm Host, Hive set).
- Element fill order (Cryo Serum vs Thermal Core vs Cryo Failure); do fills survive fusion; does a filled weapon still count as "without an element".
- Implant replacement: lost set bonus (show in confirm), Thermal Core HP revert (clamp current HP), Hive Spine drones stay?
- Fusion loses per-weapon state; does parent tier affect Evolved power? Implant and Evolved art scope (Q-057).
- Set bonuses with on-death spreads need the cascade guard (see interactions).
