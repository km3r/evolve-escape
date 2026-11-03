# Characters (test subjects)

Status: Draft (direction decided 2026-11-03) · Owner: systems-designer · Last updated: 2026-11-03

## Direction (decided)
- Characters are escaped **test subjects**. Each has:
  1. **Stat modifiers + rules**, Brotato-style (e.g. "+50% melee damage, can't use `family:firearm`").
  2. For **some** characters, a **simple unique mechanic** (one sentence to explain).
  3. A **team-role lean**: tank, support, damage or control.
- **No signature active ability.** Everyone has the same **universal dash** (`combat-and-controls.md`).
- **~20 characters at launch.** Unlocked through a **mix**: a starter set, challenges, and a between-runs currency.
- **No permanent power between runs.** Unlocks add options, never strength.
- **Duplicates allowed:** several players may pick the same character; player color and shape marker carry identity (`ui-ux.md`).

## Rules on rules
- Character rules read **tags only** (`interactions.md` §1), never item names.
- **Restriction rule:** a character that "can't use `family:X`" can't hold **any** weapon with `family:X`, including Evolved weapons that have it as a second family (`interactions.md` §5.2).
- A character's **element rule is a fill** and ranks first in fill order (`progression.md` §3.3).
- Every character mechanic that spawns summons uses the shared cap of 6 per player.

## Stats (~15+, Brotato-like; draft list and names)
| Group | Stat | Notes |
|---|---|---|
| Survival | Max HP | current HP clamps when max drops |
| | HP Regen | per second |
| | Lifesteal | % chance to heal on hit |
| | Armor | damage reduction (diminishing formula, `interactions.md`) |
| | Dodge | % chance to avoid a hit (max 60%, proposal) |
| Offense | Damage % | applies to everything |
| | Firearm / Melee / Bio / Tech damage | one per `family:`; dual-family Evolved weapons use the higher |
| | Attack speed % | |
| | Crit chance | |
| | Range | |
| Utility | Move speed | |
| | Dash cooldown | universal dash |
| | Luck | rarity of shop offers, drops |
| | Pickup range | pulls currency only toward the nearest player |
| Team | **Support power** | strength of heals, shields and buffs on allies; **solo value:** also scales your self-heals and shields at half rate (proposal) |
| | **Threat** | how much enemies prefer to target you; **solo value:** also gives flat damage reduction against enemies currently targeting you (proposal), which in solo is all of them |

Names are working titles; lab-themed names can come later.

## Team roles
| Role | Leans on | Example rule ideas |
|---|---|---|
| Tank | Max HP, Armor, Threat | "Enemies near you target you first; +30% armor" |
| Support | Support power, Regen | "Your heals also grant attack speed; −20% damage" |
| Damage | damage stats, Crit | "`mode:aimed` weapons +40% damage; −1 weapon slot" |
| Control | elements, Range | "Statuses last 50% longer; slower move speed" |

Roles are a lean, not a lock. Every support effect has a self-version or reduced solo effect (`coop.md`).

## Character concept seeds (for reaction; ~5 per role at launch)
| Name (working) | Role | Rule / mechanic | Solo | Notes |
|---|---|---|---|---|
| **Subject 01 "Baseline"** | any | No modifiers. Starter and tutorial character. | — | |
| **Bulwark** | tank | +armor, +Threat, −move speed | Threat's damage reduction applies to everything | |
| **Medic Specimen** | support | picking up currency pulses a heal to allies in range | the pulse heals you at 50% | pulse cooldown (proposal 1 s) |
| **Overclocked** | damage | heat gauge: firing builds heat for +fire rate; at 100% you **vent** | same | **Telegraph:** gauge flashes and an audio tick from 80% heat. **Vent:** weapons stop and −50% move speed for ~0.8 s; dash still works. **Cooldown:** after a vent, heat can't pass 90% for 6 s (proposal) |
| **Cryo Failure** | control | **element-less weapons get Cryo** (a character fill, first in order); +1 chill stack per Cryo application and +30% freeze duration; −damage | same | Native-element weapons keep their own element, so a Shock weapon doesn't Shatter every hit; reactions still obey the 0.5 s per-type cooldown |
| **Swarm Host** | control | can't use `family:firearm`; gains a drone every 2 levels (cap 6; extras refresh the oldest) | same | Can't hold **Gunship Drone** (`family:tech`+`firearm`) by the restriction rule |
| **The Gambler** | damage | +luck; shop prices randomize each visit (proposal ±30%) | same | **Locked offers keep the price they were locked at.** Uses the player's own RNG stream |
| **Twin** | support | links to the nearest ally in range (proposal 8 units): each gives the other **10% of their BASE stats** (character base only; no items, mutations or picks) | a weak self-echo: +5% of own base stats (proposal) | Received shares are never shared onward, so Twin + Twin is fine: each gets 10% of the other's base, no loop |

## Weapon slots
Base **4 slots**; some characters have more or fewer (e.g. a specialist with 2 slots and +damage).

## Leveling up
Every player gets each kill's XP, scaled per kill by the run's player count (Q-052). Levels alternate: **odd = stat pick**, **even = mutation pick**, so ~20 levels give ~10 stat picks and ~10 mutations at any player count (`progression.md`).

## Balance between characters
- Each character is balanced to be **viable on Normal solo** and to contribute to a 4-player team.
- The balance-analyst tracks win rate and pick rate per character once playtests run; outliers get rule changes before number changes.
- Team stats (Threat, Support power) must never be a dead stat in solo (see the stat table).

## Unlocks (mix, decided)
- **Starters (Q-046):** 4, one per role.
- **Challenges:** "Win with any tank", "Reach biome 2 with only `family:melee` weapons", …
- **Research data** (between-runs currency, name TBD): spent on characters, weapons, items and cosmetics.

## Open / TBD
Exact stat list and names · challenge list · character-exclusive mutations · TBD: does Threat redirect enemy shooters too (combat-designer).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Cryo Failure ("all hits apply cryo") breaks Q-040 / fill-empty; with any Shock weapon it Shatters every hit.
- Twin's 10% stat share is circular (use base stats); Twin + Twin loops.
- Swarm Host (no firearms) vs Gunship Drone (tech + firearm): define how character restrictions read tags.
- Threat and Support power are traps in solo; Overclocked self-stun needs a telegraph and cap; The Gambler's random prices vs lock.
- Duplicate characters allowed; identity via player color (owner call).

**Revision 2026-11-03:** resolved Cryo Failure as a first-rank fill, Twin base-only share without re-sharing, Swarm Host vs Gunship Drone via the restriction rule, solo value for Threat and Support power, Overclocked vent telegraph and cooldown, Gambler lock price, duplicates allowed; still open: all numbers (balance), Threat vs shooters (combat).
