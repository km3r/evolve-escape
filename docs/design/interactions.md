# Interactions: tag registry, formula order, interaction matrix

Status: Draft · Owner: systems-designer · Last updated: 2026-11-03

This is the control center for system interactions. Every mechanic, weapon, item, stat, status and enemy trait must be registered here before it counts as designed (CLAUDE.md, rule 4).

## 1. Tag registry (closed list)
Effects refer to **tags**, never to specific item names. The list below is **closed**: any tag not in it is invalid, and the content lint fails the data build (validator: tech-architect, ADR-0003). Adding a value means editing this table first (systems-designer).

| Namespace | Values | Applies to | Definition | Count per thing |
|---|---|---|---|---|
| `mode:` | `auto` | weapon | Picks its own targets and fires without input | exactly 1 mode per weapon |
| | `aimed` | weapon | Fires toward the right stick (or the cursor while fire is held, Q-056); falls back to auto at a penalty when idle (Q-005) | |
| | `hybrid` | weapon (Evolved only) | From an auto + aimed recipe. Counts as **both** `mode:auto` and `mode:aimed` for mutations, at **half strength** for each (§5.3) | |
| `family:` | `firearm`, `melee`, `bio`, `tech` | weapon | Weapon family; sets which family damage stat applies (`characters.md`). `melee` = the "melee & tools" family, **not** a range rule | 1; 2 only on Evolved (higher stat only, §2) |
| `delivery:` | `projectile` | weapon, enemy attack | Spawns objects that travel (incl. harpoons, lobs) | 1–2 |
| | `beam` | weapon, enemy attack | Instant line or continuous ray | |
| | `area` | weapon, effect | Hits everything in a shape (clouds, slams, pulses) | |
| | `strike` | weapon | Close-range hit around or in front of the player (saws, prods, sledges) | |
| | `summon` | weapon, mutation, character | Creates allied entities that act on their own (drones). Capped (§5.6) | |
| | `deployable` | weapon | Placed objects that stay put (turrets, mines). TBD: per-weapon cap (combat-designer, `weapons.md`) | |
| `element:` | `thermal`, `cryo`, `shock`, `toxic` | weapon, status, mutation | Element (`weapons.md`). Native or filled (`progression.md` §3.3) | 0–1; 2 only on Evolved whose recipe keeps both |
| `trigger:` | `on-hit` | effect | When a hit lands | any |
| | `on-kill` | effect | When the owner gets kill credit (§5.7) | |
| | `on-death` | effect | When an enemy dies (spreads, explosions), regardless of who killed it | |
| | `on-wave-start`, `on-wave-end` | effect | At wave boundaries (order: `core-loop.md`) | |
| | `on-dash` | effect | When the owner dashes (replaces the old `dash` tag) | |
| | `on-reaction` | effect | When the owner triggers a reaction | |
| `effect:` | `status` | effect | Applies a timed condition (§4) | any |
| | `aura` | effect | Continuous effect in a radius around its source | |
| | `support` | effect | Heals, shields or buffs **allies**; scales with Support power (replaces the old `ally` tag) | |
| | `proximity` | effect | Depends on distance to allies (pack bonus, link beam, lone wolf) | |
| | `reaction` | effect | One of the six reactions (§4.2) | |
| | `economy` | item, effect | Changes currency, prices or rerolls | |
| | `bridge` | mutation | Links aimed and auto weapons. Rare (Q-045) | |
| | `pierce` | weapon, effect | Hits pass through enemies (count per weapon) | |
| `mutation:` | `serum`, `implant` | mutation | Serum = unlimited; implant = takes a body slot | exactly 1 |
| `slot:` | `head`, `arms`, `torso`, `legs` | implant | Implant body slot; one implant per slot | exactly 1 on implants |
| `strain:` | `cryo`, `pyro`, `neural`, `myo`, `hive`, `cardio`, `toxin`, `volt` | mutation | Mutation **strain** (was "family"); set bonuses at 2 and 3 | exactly 1 |
| `tier:` | `1`, `2`, `3`, `4`, `evolved` | weapon | Weapon tier; `evolved` = fusion result, never fuses again (no `fused` alias) | exactly 1 |
| `enemy:` | `elite`, `boss` | enemy | `boss` covers mini-bosses and biome bosses; carries resist flags (§5.8) | 0–1 |

Removed: `fused` (use `tier:evolved`), the duplicate `melee` (now `family:melee` vs `delivery:strike`), `elemental:<x>` (now `element:`), `implant:<slot>` (now `slot:`), `family:<x>` for mutations (now `strain:`), `ally` (now `effect:support`), `dash` (now `trigger:on-dash`). `blade` is **not** a tag: recipe hints use real tags (e.g. "fuses with a `family:melee` `mode:aimed` weapon").

## 2. Damage formula order
Every damage instance resolves in this order, with no exceptions:

1. **Base damage** (weapon and tier; for reactions see §4.2; for DoT, the snapshot at application)
2. \+ **flat added damage** (sum of all flat sources)
3. × (1 + **sum of all "increased" %**): one additive pool. Includes Damage %, **one** family stat (an Evolved weapon with two families uses the **higher**, never both), mode bonuses (half for `mode:hybrid`), element bonuses
4. × each **"more" multiplier**, applied separately (rare; each needs a balance-analyst review)
5. × **crit** (if it crits). DoT ticks and reactions don't crit (proposal)
6. × **target modifiers**: (1 − enemy armor reduction, after shred and floor) × (1 + vulnerability pool, capped) × boss resist factor where flagged (§5.8)
7. **Clamp**: min 1; TBD: per-hit cap for bosses if balance finds one-shots

No weak-point or precision-zone bonus exists (Q-027, Q-035). Most upgrades go to the step-3 pool, so stacking grows linearly.

## 3. Cascade safety: triggers, chains and recursion
Applies to **every follow-up effect**: procs, reactions, chain jumps, on-death spreads and explosions, set-bonus spreads, on-kill spawns.

| Rule | Value |
|---|---|
| **Root events** | A weapon hit, a summon's or deployable's own attack, an aura tick, a DoT tick, a dash. Depth 0 |
| **Deferred event queue** | Follow-ups are never resolved inside the event that caused them. They are queued and processed in FIFO order (by enqueue order; deterministic) |
| **Depth limit** | Each follow-up has depth = parent + 1. **Max depth 3**: a depth-3 event resolves but queues nothing (its triggers are dropped). An enemy dying from a depth-*d* event fires its `on-death` effects at depth *d*+1 |
| **Per-tick budget** | At most **2,000** follow-up events processed per sim tick (proposal); the rest carry over to the next tick in order |
| **Queue cap** | 20,000 pending events (proposal, tech to confirm); past it, new depth-3 events are dropped first, then depth-2, with a debug log |
| **Proc coefficient** | Every hit carries one (0–1, per weapon). Proc chance = base chance × coefficient. Follow-up hits carry parent × 0.5 (proposal) |
| **DoT ticks** | Proc coefficient 0: they can kill (on-kill and on-death fire) but never trigger `on-hit` |
| **No self-trigger** | An effect ID can appear at most once per chain (it can't trigger itself, directly or through others) |
| **Summons** | A summon's attack is a root event, credited to the owner, with the summon's own proc coefficient |

Debug: a reaction and proc-chain log (qa) shows each chain with depth and budget carry-over.

## 4. Status rules
### 4.1 Slots, stacks, consume
- **One status slot per element per enemy** (4 slots: burn, chill/freeze, jolt, corrode).
- **Reapplying** refreshes the duration and adds a stack, up to a per-element cap (proposal: 5; freeze triggers at a chill-stack threshold set in `weapons.md`).
- **Per-stack owner:** each stack stores its applier and a damage snapshot; all stacks share one duration. Teammates add to the same slot and never overwrite each other's damage.
- **Reactions consume both statuses** (all stacks of both elements).
- **Reaction cooldown:** per target, **per reaction type**, **0.5 s** (proposal), **shared across all players**. While the type is on cooldown, the second element just adds its status. Different reaction types don't block each other, so cross-player combos still work.
- **Dual-element weapons** (Evolved) **alternate** their two elements per hit (odd hits A, even hits B) unless the recipe says otherwise. A self-reaction needs two hits and still obeys the cooldown.
- Element shapes and status icons for 100+ enemies: art-director + ui-ux.

### 4.2 The six reactions (`effect:reaction`; effects drafted in `weapons.md`)
| Pair | Reaction | Follow-up kind | Boss flag |
|---|---|---|---|
| Cryo + Shock | **Shatter** | burst damage | `Shatter` |
| Thermal + Toxic | **Combust** | explosion, spreads burn | — |
| Shock + Toxic | **Conduct** | corrosion jumps along shock chains | — |
| Thermal + Cryo | **Thermal shock** | armor break (subject to armor floor, §5.5) | — |
| Thermal + Shock | **Overload** | EMP: brief stun, strips shields | `Overload`, `stun` |
| Cryo + Toxic | **Frostbite** | lingering acid-ice patch (slow + corrode) | — |

- A reaction is a follow-up at depth +1 of the triggering hit; its spreads/jumps are +2.
- **Reaction damage** (proposal): base = a per-reaction fraction of the triggering hit's damage after step 4, then steps 6–7; scaled by the **triggering** player's stats; no crit.
- **Credit:** the triggering player gets kill credit and `on-reaction`. "Ally applied the first element" bonuses check the consumed stacks' owners.

## 5. Rules by topic
### 5.1 Stat stacking
| Stat kind | Stacking | Clamp |
|---|---|---|
| % damage, % rate, % range | additive pool (step 3) | TBD (balance) |
| Family damage | additive; one family per hit (higher on dual-family) | — |
| Crit chance | additive | 0–100% (excess: TBD) |
| Move speed | additive % | −50% / +100% (assumption) |
| Cooldown reduction | diminishing: 1 − Π(1 − x) | max 75% (assumption) |
| Dodge | additive | max 60% (proposal) |
| Armor (player) | diminishing formula TBD (balance) | — |
| Max HP | flat, then % | min 1; current HP clamps down when max HP drops, never rises with it |
| Pickup range | additive | screen-relative max; pulls only toward the nearest player (§5.9) |
| Support power, Threat | additive | TBD |

### 5.2 Character restriction rule
A character that "can't use `family:X`" can't hold **any** weapon carrying `family:X`, including Evolved weapons with it as a second family. Such shop offers are greyed out, recipes with that result are blocked for that player, and Exchange passes are blocked (no auto-sell). Character rules read tags only, never names.

### 5.3 Hybrid weapons
`mode:hybrid` counts as both `mode:auto` and `mode:aimed`. Numeric mode-filtered effects apply at **50%**. Non-numeric ones apply on every other eligible event (deterministic alternation) unless the mutation spec gives a hybrid value. Balance to confirm. TBD: where the auto half fires while aiming (combat-designer).

### 5.4 Tag budget for Evolved weapons
Max 2 `family:`, 2 `element:`, 2 `delivery:`, 1 `mode:`, plus `effect:pierce` if the recipe grants it (proposal). Anything wider needs a balance-analyst sign-off in the recipe spec.

### 5.5 Shared debuffs (4 players on one enemy)
- **Armor shred** (corrode, Thermal shock) sums in one pool per enemy; enemy armor can't drop **below 0** (floor; proposal).
- **Vulnerability** ("takes +X% damage": Cryo strain 3, marks) sums in one pool per enemy, capped at **+60%** (proposal).
- The **same debuff from several players doesn't stack**: the strongest instance applies.

### 5.6 Summons
- **Cap: 6 summons per player** (proposal), shared by weapon, mutation and character sources.
- Summons from a weapon are kept first; mutation and character summons fill the rest. When full, a new spawn **refreshes the oldest** mutation/character summon instead.
- Owner out: summons act for a **5 s grace period**, then go **dormant** (hidden, inactive, untargetable) and return with the owner. Auras stop at once.
- Summons from a replaced implant despawn (`progression.md`).

### 5.7 Kill credit
The player whose hit (or reaction trigger) dealt the killing damage. DoT and lingering patches credit the player who applied them, even if that player is out (DoT: the owner of the stacks that dealt the most damage in the killing tick; ties go to the newest stack). Summon kills credit the owner. Credit drives `on-kill` only; XP goes to everyone.

### 5.8 Boss resist flags (`enemy:boss`)
| Flag | Effect on a boss (proposal) |
|---|---|
| `freeze` | becomes a heavy slow (−40% move and attack speed), half duration |
| `stun` | duration ×0.25; then 4 s immune to stun and freeze |
| `Shatter` | damage ×0.5 |
| `Overload` | stun part uses the `stun` flag; strips at most 25% of a boss shield |

Elites take full effects. Mini-bosses and biome bosses both use the flags.

### 5.9 Co-op ownership defaults
| Thing | Rule |
|---|---|
| Currency drops | Per player; whoever touches it. Pickup range pulls a drop only toward the **nearest** player. End-of-wave pull-in splits evenly (`coop.md`) |
| XP | Every player gets each kill's XP; XP per kill scales by run player count (Q-052) |
| Player out (0 HP) | Revive by standing on the marker with a team charge; otherwise back at wave end. Summons: 5 s grace then dormant; auras stop; applied DoT keeps ticking and crediting them |
| `effect:support` buffs | Apply to all players in range; the same source type doesn't stack across players (strongest applies) |
| Pack bonus | Counts allies in range (max 3); it's a self-buff, so the no-stack rule doesn't apply. Two pack effects of the same type on one player don't stack |
| Scaling basis | The run's player count, locked at run start (Q-053) |

## 6. Interaction matrix
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| `mode:aimed` idle | auto targeting | Aimed falls back to auto at a penalty | override | ≈ −55% (proposal; balance) | Decided (Q-005), value proposed |
| `mode:aimed` (mouse) | fire button | Fires at cursor only while fire is held | override | — | Decided (Q-056) |
| mutation (tag X) | weapon with tag X | Effect applies to that weapon | additive pool unless "more" | — | Decided (Q-006) |
| `mode:hybrid` | mode-filtered mutations | Counts as both modes | ×0.5 each | §5.3 | Proposed |
| dual-`family:` Evolved | family damage stats | Uses the higher stat | max, not sum | — | Proposed |
| dual-`family:` Evolved | family-filtered mutations | Catches both families' mutations | per formula | tag budget §5.4; recipe review | Risk: watch |
| fusion | parent tags | Result tags per recipe | per recipe | tag budget; balance reviews every recipe | Decided (Q-015) |
| fusion | per-weapon state | Kill counters, stacks, charge lost; Evolved starts fresh | override | — | Proposed |
| fusion | filled element | Counts as the parent's real element | per recipe | dual-element alternation | Proposed |
| element fill | weapon element | Fills only element-less weapons; first fill wins | fill-empty | never a second element | Decided (Q-014), order proposed |
| character rule (`family:X` ban) | weapon tags | Can't hold any weapon with `family:X` | override | §5.2 | Proposed |
| dual-element weapon | reactions | Can self-react | trigger | alternation + 0.5 s per-type cooldown | Proposed |
| reaction | statuses | Consumes both | consume | — | Proposed |
| reaction cooldown | cross-player hits | Shared per target per reaction type | gate | 0.5 s | Proposed |
| `trigger:on-hit` | follow-up hits | Can chain | trigger | coeff ×0.5, depth 3, queue, budget | Proposed |
| `trigger:on-death` spreads (Pyro/Toxin sets, Combust, Conduct) | packed crowd | Spread chains | trigger | depth 3, queue, 2,000/tick | Proposed |
| Volt strain 3 | chain hits | Chain hits can react | trigger | each jump depth +1; reaction cooldown | Proposed |
| DoT ticks | `trigger:on-hit` | Never trigger it | — | coeff 0 | Proposed |
| `trigger:on-kill` | summon kills | Credit to owner | trigger | summon coeff | Proposed |
| summon sources | summon count | Shared cap per player | cap | 6; refresh oldest | Proposed |
| shared debuffs | 2–4 players | Pool per enemy | additive pool | armor floor 0; vulnerability +60%; same debuff strongest only | Proposed |
| `effect:support` | 2–4 players | Same source type doesn't stack | max | — | Proposed |
| pack bonus | ally count | Per ally in range | additive | max 3 allies | Proposed |
| control effects | `enemy:boss` | Resist flags | override | §5.8 | Proposed |
| implant replacement | strain count, fills, summons, max HP | Old implant fully removed | override | confirm shows lost set bonus; HP clamp | Proposed |
| pickup range | other players' currency | Pulls only toward the nearest player | gate | — | Proposed |
| Twin share | another Twin | Base stats only; shares never re-shared | gate | `characters.md` | Proposed |
| Threat | enemy targeting | Biases target choice | weight | TBD: does it redirect shooters (combat) | Proposed |
| `effect:bridge` | `mode:hybrid` | TBD: does a bridge apply to a hybrid alone? Proposal: no (needs two different weapons) | — | — | TBD |

## 7. Effect model (input to ADR-0003)
Three layers, in order of preference: (1) **stat modifiers with tag filters** ("+15% `mode:aimed` damage"); (2) **parameterised trigger → action verbs** ("`trigger:on-kill` → spawn `delivery:summon` X"); (3) **bespoke C# behaviours referenced by ID** for Evolved weapons and big implants. Every layer goes through §3.

## 8. Degenerate builds (to watch)
| Build | Why it's dangerous | Limit |
|---|---|---|
| Dual-element hybrid Evolved + Volt 3 + Pyro 2 in a 4P crowd | reaction → chain → on-death spread every tick | alternation, per-type cooldown, depth 3, budget |
| `delivery:summon` + `trigger:on-kill` + `effect:economy` | currency snowball | summon cap 6; economy effects TBD per-wave cap (balance) |
| `delivery:area` + `effect:status` + high fire rate | proc flooding | coeff, DoT coeff 0, budget |
| 4 players stacking one debuff on a boss | co-op-only spike | pools, floor, strongest-only |
| Wide Evolved tags + matching serums | catches everything | tag budget, recipe review |

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Make the tag registry a closed, namespaced vocabulary (`family:`, `delivery:`, `element:`, `mode:`) with a validator: `melee` is defined twice; `pierce` and `blade` are unregistered; `fused`/`evolved` is a duplicate.
- Recursion guard covers hits only: on-death spreads and reactions need a deferred event queue, a per-tick budget, and to count toward the depth limit.
- Status semantics: refresh vs stack, per source vs per element, does a reaction consume statuses. Scope of the per-target reaction cooldown (per pair, per reaction, per source); it may block cross-player combos.
- §2 step 6 still lists a weak-point bonus (contradicts Q-027/Q-035). The `reaction` tag lists 4 of the 6 reactions.
- Effect model for ADR-0003: stat modifiers with tag filters + parameterised trigger→action verbs + C# behaviours by ID for bespoke ones.

**Revision 2026-11-03:** resolved closed namespaced registry (no `fused`, `blade`, duplicate `melee`; `effect:pierce`), weak-point bonus removed, cascade queue + depth 3 + 2,000/tick budget, status/reaction rules with all 6 reactions, hybrid half strength, dual-family higher stat, summon cap, debuff floor/cap, kill credit, boss resist flags, character restriction rule, effect model; still open: hybrid auto-half aim direction (combat), deployable cap, Threat vs shooters, bridge on hybrids, boss per-hit cap, all numbers (balance).
