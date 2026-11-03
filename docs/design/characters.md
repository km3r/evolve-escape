# Characters (test subjects)

Status: Draft (direction decided 2026-11-03) · Owner: systems-designer · Last updated: 2026-11-03

## Direction (decided)
- Characters are escaped **test subjects**. Each has:
  1. **Stat modifiers + rules**, Brotato-style (e.g. "+50% melee damage, can't equip firearms").
  2. For **some** characters, a **simple unique mechanic** (one sentence to explain; e.g. "gains a heat gauge that boosts fire rate").
  3. A **team-role lean**: tank, support, damage or control.
- **No signature active ability.** Everyone has the same **universal dash** (`combat-and-controls.md`).
- **~20 characters at launch.** Unlocked through a **mix**: a starter set, some via challenges, some via a between-runs currency.
- **No permanent power between runs.** Unlocks add options, never strength.

## Stats (~15+, Brotato-like; draft list and names)
| Group | Stat | Notes |
|---|---|---|
| Survival | Max HP | |
| | HP Regen | per second |
| | Lifesteal | % chance to heal on hit |
| | Armor | damage reduction (diminishing formula, `interactions.md`) |
| | Dodge | % chance to avoid a hit (capped) |
| Offense | Damage % | applies to everything |
| | Firearm damage | weapon family |
| | Melee damage | weapon family |
| | Bio damage | bio & chem family, elements |
| | Tech damage | drones, turrets, deployables |
| | Attack speed % | |
| | Crit chance | |
| | Range | |
| Utility | Move speed | |
| | Dash cooldown | universal dash |
| | Luck | rarity of shop offers, drops |
| | Pickup range | currency magnet |
| Team | **Support power** | strength of heals, shields and buffs on allies (`coop.md`) |
| | **Threat** (proposal) | how much enemies prefer to target you (tank role) |

Damage-family stats map to the four weapon families (`weapons.md`). Names are working titles; lab-themed names can come later.

## Team roles
| Role | Leans on | Example rule ideas |
|---|---|---|
| Tank | Max HP, Armor, Threat | "Enemies near you target you first; +30% armor" |
| Support | Support power, Regen | "Your heals also grant attack speed; −20% damage" |
| Damage | damage stats, Crit | "Aimed weapons +40% damage; −1 weapon slot" |
| Control | elements, Range | "Elemental effects last 50% longer; slower move speed" |

Roles are a lean, not a lock: any character can run any build. They help a co-op team cover each other.

## Character concept seeds (for reaction; ~5 per role at launch)
| Name (working) | Role | Rule / mechanic |
|---|---|---|
| **Subject 01 "Baseline"** | any | No modifiers. The starter and tutorial character. |
| **Bulwark** | tank | +armor, enemies prefer to target you, −move speed |
| **Medic Specimen** | support | heals pulse to allies within range when you pick up currency |
| **Overclocked** | damage | heat gauge: firing builds heat for +fire rate; overheating stuns you briefly |
| **Cryo Failure** | control | all your hits apply cryo; −damage |
| **Swarm Host** | control | can't use firearms; spawns a drone per 2 levels |
| **The Gambler** | damage | +luck, shop prices randomize each visit |
| **Twin** | support | links with the nearest ally: you both share 10% of your stats |

## Weapon slots
Base **4 slots**; some characters have more or fewer (a rule lever; e.g. a specialist with 2 slots and +damage).

## Leveling up
XP comes from every kill and goes to everyone equally. Levels alternate (decided): **odd levels give a stat pick** (1 of 3), **even levels give a mutation pick** (1 of 3 serums or implants), so ~20 levels give ~10 stat picks and ~10 mutations per run (`progression.md`).

## Balance between characters
- Each character is balanced to be **viable on Normal solo** and to contribute to a 4-player team.
- The balance-analyst tracks win rate and pick rate per character once playtests run; outliers get rule changes before number changes.
- Support and tank characters need solo viability (e.g. self-heals still work solo; threat matters less).

## Unlocks (mix, decided)
- **Starters (decided, Q-046):** 4, one per role.
- **Challenges:** "Win with any tank", "Reach biome 2 with only melee weapons", …
- **Research data** (between-runs currency, name TBD): earned every run, spent in a hub or menu on characters, weapons, items and cosmetics.

## Open / TBD
Exact stat list and names · challenge list · character-exclusive mutations per character.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Cryo Failure ("all hits apply cryo") breaks Q-040 / fill-empty; with any Shock weapon it Shatters every hit.
- Twin's 10% stat share is circular (use base stats); Twin + Twin loops.
- Swarm Host (no firearms) vs Gunship Drone (tech + firearm): define how character restrictions read tags.
- Threat and Support power are traps in solo; Overclocked self-stun needs a telegraph and cap; The Gambler's random prices vs lock.
- Duplicate characters allowed; identity via player color (owner call).
