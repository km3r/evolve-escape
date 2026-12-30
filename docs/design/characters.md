# Characters (test subjects)

Status: Draft (direction decided 2026-11-03). **"Team roles" role registry: Proposed 2026-11-13** (debrief C3) · Owner: systems-designer · Last updated: 2026-12-30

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

## Choice of start (built 2026-12-30)
Each character can start with one of **two weapons**, Baseline with **any** weapon the profile has unlocked. Picked at character select (LB / RB), one player at a time, kept by retry and "same team again". The second weapon is another way to play the same rule, about as strong as the first. Data: `startingWeapons` (the default, and always what bots use), `startingChoices`, `startingAny`. Win rates: `docs/balance/2026-12-30-more-to-build-with.md`.

| Character | Default | Or | What changes |
|---|---|---|---|
| Baseline | Security SMG | any | try a weapon before you build on it |
| Breaker | Sledge | Cattle Prod | automatic, two at a time; heals by hitting |
| Bulwark | Bone Saw | Riot Shield | pushes instead of cutting |
| Carrier | Acid Sprayer | Needle Gun | corrodes from a distance, without aiming |
| Cryo Failure | Security SMG | Frost Harpoon | aimed: yanks them in, chilled |
| Medic Specimen | Security SMG | Needle Gun | weakens targets for the team |
| Meltdown | Incinerator | Plasma Cutter | automatic, one target, very close |
| Overclocked | Flare Pistol | Revolver | few heavy shots |
| Sightline | Railgun | Revolver | faster, no pierce |
| Swarm Host | Attack Drone | Leech Swarm | leeches that heal it |
| The Gambler | Tesla Coil | Gravity Gun | aimed, from a distance |
| Triage | Spore Pod | Flare Pistol | aimed: marks targets for the team |
| Twin | Flare Pistol | Cryo Grenade | freezes packs for the partner |

## Stats (~15+, Brotato-like; draft list and names)
| Group | Stat | Notes |
|---|---|---|
| Survival | Max HP | current HP clamps when max drops |
| | HP Regen | per second |
| | Lifesteal | % chance to heal on hit |
| | Armor | damage reduction `a/(a+15)` (diminishing); combined with Threat DR multiplicatively and clamped at `playerDrCap` 0.65, dodge separate (`interactions.md` §5.10) |
| | Dodge | % chance to avoid a hit (max 60%, proposal) |
| | Heal drop chance (`stat/heal-drop-chance`, new 2026-11-13) | % more heal drops from **your** kills (Q-108; `coop.md` "Heal pickups"); no source yet |
| | Heal pickup power (`stat/heal-pickup-power`, new 2026-11-13) | % more healing **you** get from heal pickups; no source yet |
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
| | **Threat** | how much enemies prefer to target you (melee and shooters alike, `combat-and-controls.md`); **solo value:** also gives % damage reduction against **`targeted` attacks** from enemies currently targeting you (proposal; `interactions.md` §6). In solo that's every targeted attack; bursts, hazards and sourceless zones are never reduced |

Names are working titles; lab-themed names can come later.

## Team roles
| Role (ID) | Display | Leans on | Example rule ideas |
|---|---|---|---|
| `role/balanced` | Balanced | nothing in particular | no modifiers (Baseline) |
| `role/tank` | Tank | Max HP, Armor, Threat | "Enemies near you target you first; +30% armor" |
| `role/support` | Support | Support power, Regen | "Your heals also grant attack speed; −20% damage" |
| `role/damage` | Damage | damage stats, Crit | "`mode:aimed` weapons +40% damage; −1 weapon slot" |
| `role/control` | Control | elements, Range | "Statuses last 50% longer; slower move speed" |

Roles are a lean, not a lock. Every support effect has a self-version or reduced solo effect (`coop.md`).

**Role registry (Proposed 2026-11-13, debrief F09/C3; rule 9).** Roles are rows in `registries/roles.json`, not strings in code: `id`, `display`, `blurb` (one line for the select Details), `accent` (select-screen colour). A character's `role` field holds a role ID. "Any" is retired as both ID and word: Baseline becomes **`role/balanced`, shown "Balanced"** (upper-cased where the select screen upper-cases labels). Roles are **not tags**: no mutation, item or offer filters on them (offers lean by `strainLean`). A 6th role = one row. Unknown role IDs fail the content lint.

## Character concept seeds (for reaction; ~5 per role at launch)
| Name (working) | Role | Rule / mechanic | Solo | Notes |
|---|---|---|---|---|
| **Subject 01 "Baseline"** | balanced | No modifiers. Starter and tutorial character. | — | |
| **Bulwark** | tank | +armor, +Threat, −move speed; the **dash is a shield charge**: it shoves enemies away and covers the team near it for 2 s, every 3 s (Q-236; `content/characters/bulwark.md`) | the same; Threat DR applies to every **`targeted`** attack (all enemies target you), never to untargeted bursts, hazards and zones (G21) | Threat DR clamp 30%; combined clamp `playerDrCap` 0.65; the charge has its own 180 f cooldown |
| **Medic Specimen** | support | picking up currency pulses a heal to allies in range | the pulse heals you at 50% | pulse cooldown (proposal 1 s) |
| **Overclocked** | damage | heat gauge: firing builds heat for +fire rate; at 100% you **vent** | same | **Telegraph:** gauge flashes and an audio tick from 80% heat. **Vent:** weapons stop and −50% move speed for **≤ 45 frames** (36–45, proposal 42); dash still works at full distance; the vent latches at 100% and a dash only delays it (`interactions.md` §5.11). **Cooldown:** after a vent, heat can't pass 90% for **300 frames** (the global self-disable lockout). Spec: `content/characters/overclocked.md` |
| **Cryo Failure** | control | **element-less weapons get Cryo** (a character fill, first in order); +1 chill stack per Cryo application and +70% freeze duration (Q-237) | same | Native-element weapons keep their own element, so a Shock weapon doesn't Shatter every hit; reactions still obey the 0.5 s per-type cooldown. **Freeze at 5 chill stacks**; after any freeze ends (incl. Shatter) the **global re-freeze lockout** `max(90–120 f, freeze length)` holds chill at 4, so freeze uptime ≤ 50% per enemy (`interactions.md` §4.4). Bosses: Frosted, not frozen (§5.8). Spec: `content/characters/cryo-failure.md` |
| **Meltdown** (Q-220, Proposed) | tank | enemies within 3 m catch fire, and each burning enemy near it gives armor; more HP. Exclusive: Core Breach. Spec: `content/characters/meltdown.md` | wades into crowds | research unlock |
| **Carrier** (Q-220, Proposed) | control | corroded enemies you kill burst: damage and their Corrode for everything within 3 m. Exclusive: Incubator. Spec: `content/characters/carrier.md` | the wave rots by itself | challenge unlock "Outbreak" |
| **Medic Specimen** (Q-220, Proposed) | support | every 8th currency pickup sends out a heal, allies get more. Exclusive: Stim Drip. Spec: `content/characters/medic-specimen.md` | a pickup route is a healing route | **starter** |
| **Swarm Host** (Q-220, Proposed) | control | **the drones go where you aim** (Q-236); starts with 1 small drone, one more every 2 levels (max 6); no firearms. Exclusive: Carapace Nest. Spec: `content/characters/swarm-host.md` | the swarm guards you or hunts, not both | research unlock |
| **Swarm Host** | control | can't use `family:firearm`; gains a drone every 2 levels (cap 6; extras refresh the oldest) | same | Can't hold **Gunship Drone** (`family:tech`+`firearm`) by the restriction rule |
| **The Gambler** (Q-220, Proposed) | balanced | a random bonus each wave; more Luck; every shop card costs up to 30% more or less than normal, and a locked card keeps its price. Exclusive: Jackpot Gland. Spec: `content/characters/the-gambler.md` | same | challenge unlock "High Roller" |
| **Breaker** (Q-220, Proposed) | damage | only melee weapons, +melee damage; each kill makes it faster and tougher. Exclusive: Wrecking Knuckles. Spec: `content/characters/breaker.md` | dives in and out | challenge unlock "Bare Hands" |
| **Twin** (Q-220, Proposed) | support | shares 8% of base stats both ways with the nearest ally; once a wave the link breaks to keep one of the two up, and both hit 30% harder for 6 s (Q-236). Exclusive: Synced Cortex. Spec: `content/characters/twin.md` | a small drone holds the link: one save a wave, back at 10% HP | research unlock |
| **Triage** (M4, Proposed) | support | every 4 s one heal for whoever is hurt most within 6 u (scales with Support power); revives twice as fast; −damage (Q-236). Exclusive: Stim Injectors (attack-speed aura). Spec: `content/characters/triage.md` | heals itself, a little | research unlock (`meta-unlocks.md`) |
| **Sightline** (M4, Proposed) | damage | hand-aimed hits +damage and +crit; `mode:auto` weapons −damage. Exclusive: Spotter Lens (hand-aimed crits mark). Spec: `content/characters/sightline.md` | same | challenge unlock "Steady Hand" |
| **Twin** | support | links to the nearest ally in range (proposal 8 units): each gives the other **10% of their BASE stats** (character base only; no items, mutations or picks) | a weak self-echo: +5% of own base stats (proposal) | Received shares are never shared onward, so Twin + Twin is fine: each gets 10% of the other's base, no loop |

## Weapon slots
Base **4 slots**; some characters have more or fewer (e.g. a specialist with 2 slots and +damage).

## Leveling up
Every player gets each kill's XP, scaled per kill by the run's player count (Q-052). Levels alternate: **odd = stat pick**, **even = mutation pick**, so ~20 levels give ~10 stat picks and ~10 mutations at any player count (`progression.md`). Before W1 each player also takes a starting implant and a starting serum, weighted by the character's strain lean and exclusives (Q-110, `progression.md` §2.1), so a character's identity shows from the first wave.

## Balance between characters
- Each character is balanced to be **viable on Normal solo** and to contribute to a 4-player team.
- The balance-analyst tracks win rate and pick rate per character once playtests run; outliers get rule changes before number changes.
- Team stats (Threat, Support power) must never be a dead stat in solo (see the stat table).

## Unlocks (mix, decided)
- **Starters (Q-046):** 4, one per role. **Slice (Q-114, 2026-11-14):** Baseline, Bulwark, Cryo Failure and Overclocked start; Triage (research) and Sightline (challenge) are the unlocks (`content/meta/meta-unlocks.md`). With 5 roles, the full-game starter count is Q-119.
- **Challenges:** "Win with any tank", "Reach biome 2 with only `family:melee` weapons", …
- **Research data** (between-runs currency, name TBD): spent on characters, weapons, items and cosmetics.

## Open / TBD
Exact stat list and names · challenge list. Character-exclusive mutations: slice set Proposed (M2): Shard Spine (Cryo Failure), Taunt Gland (Bulwark), Discharge Coil (Overclocked), Adaptive Cortex Serum (Baseline) (`content/mutations/`, `progression.md` §7a); M4 (Proposed): Stim Injectors (Triage), Spotter Lens (Sightline).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Cryo Failure ("all hits apply cryo") breaks Q-040 / fill-empty; with any Shock weapon it Shatters every hit.
- Twin's 10% stat share is circular (use base stats); Twin + Twin loops.
- Swarm Host (no firearms) vs Gunship Drone (tech + firearm): define how character restrictions read tags.
- Threat and Support power are traps in solo; Overclocked self-stun needs a telegraph and cap; The Gambler's random prices vs lock.
- Duplicate characters allowed; identity via player color (owner call).

**Revision 2026-11-03:** resolved Cryo Failure as a first-rank fill, Twin base-only share without re-sharing, Swarm Host vs Gunship Drone via the restriction rule, solo value for Threat and Support power, Overclocked vent telegraph and cooldown, Gambler lock price, duplicates allowed; still open: all numbers (balance), Threat vs shooters (combat).

### 2026-11-03 systems-designer (M1 Issue 1, registration)
- Overclocked row: vent "~0.8 s" → **36–45 f, capped at 45 f**; after-vent "6 s" → **300 f** (the global self-disable lockout). Source: `content/characters/overclocked.md`. To fold into the body in the next owner pass.
- Threat vs shooters: cleared (melee and shooters alike, `combat-and-controls.md`; `interactions.md` §6).
- Cryo Failure row: freeze now guarded by the global re-freeze lockout (`interactions.md` §4.4); bosses Frosted, not frozen (§5.8).

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G21 (alignment):** the Bulwark row says Threat DR "applies to everything" in solo; `interactions.md` §6 and `bulwark.md` limit it to `targeted` attacks, so Bloater and explosive bursts and zones aren't reduced even solo. Tests follow §6. The combined armor × DR clamp is still a 65–70% range (balance).

### 2026-11-06 ui-ux-designer (character select, `ui-ux.md` §6)
- The select column shows per character: role, stat modifiers (signed, ≤ 3 lines), a **short rule** (≤ 60 characters; full rule in a Details modal), starting weapon, strain lean, and for locked characters the unlock condition + progress. Proposed data fields: `role`, `statMods` (structured), `ruleShort`, `startingWeapon`, `strainLean`, `unlock` (type, text, progress), `bio`. Please confirm or rename; Overclocked and Cryo Failure need their unlock conditions settled for M4 (their specs have TBD proposals).
- Locked characters are shown (silhouette + condition) to give goals between runs; duplicates stay allowed; a "Random" tile picks among unlocked only.

**Revision 2026-11-13 (M3 playtest F09, F14):** roles become a data registry (`role/balanced` "Balanced" replaces "any"); starting picks noted under Leveling up. ui-ux §6 field `role` now holds a role ID (display from the registry). Proposed.

**Revision 2026-11-04:** folded the registration notes into the body: Overclocked vent ≤ 45 frames and 300-frame lockout (was ~0.8 s / 6 s); Cryo Failure row now states freeze at 5 stacks + the global re-freeze lockout and boss Frosted; Threat vs shooters removed from Open/TBD (decided: yes, `combat-and-controls.md`, `enemies.md`). G21: Bulwark row and the Threat stat row limit DR to `targeted` attacks. Combined DR clamp left pending (m1-qa-gaps). Then applied QA gap decisions G05–G07 / DR clamp: Armor stat row and Bulwark row use the §5.10 order and `playerDrCap` 0.65; Overclocked row notes the vent latch and full dash distance (§5.11); TBD removed from Open.
