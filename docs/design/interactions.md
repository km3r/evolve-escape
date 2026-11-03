# Interactions: tag registry, formula order, interaction matrix

Status: Draft · Owner: systems-designer · Last updated: 2026-11-02

This is the control center for system interactions. Every mechanic, weapon, item, stat, status and enemy trait must be registered here before it counts as designed (CLAUDE.md, rule 4).

## 1. Tag registry
Effects refer to **tags**, never to specific item names. Reuse tags before adding new ones.

| Tag | Applies to | Definition |
|---|---|---|
| `auto` | weapon | Picks its own targets and fires without input |
| `aimed` | weapon | Fires toward the right-stick direction; falls back to auto at reduced rate when idle (Q-005) |
| `hybrid` | weapon | Fused from an `auto` and an `aimed` parent: fires automatically, with an aimed bonus when you aim |
| `fused` | weapon | Alias of `evolved`. Tags and elements are set per recipe (usually both parents') |
| `mutation` | effect | Gained at even level-ups; changes the character and/or all weapons with a given tag |
| `serum` | mutation | Unlimited kind of mutation: stats, tag modifiers, element fills |
| `implant:<slot>` | mutation | Big mutation in a body slot: `head`, `arms`, `torso`, `legs`; one per slot |
| `evolved` | weapon | Result of a fusion recipe; top tier; never fuses again |
| `family:<x>` | mutation | Mutation family (e.g. `family:cryo-line`); set bonuses at 2 and 3 (decided) |
| `melee` | weapon | Hits within a short range of the player, no projectile |
| `projectile` | weapon, enemy attack | Spawns objects that travel |
| `beam` | weapon, enemy attack | Instant line or continuous ray |
| `area` | weapon, effect | Hits everything in a shape |
| `summon` | weapon, item | Creates allied entities that act on their own |
| `on-hit` | effect | Triggers when a hit lands |
| `on-kill` | effect | Triggers when the owner gets a kill |
| `on-wave-start` / `on-wave-end` | effect | Triggers at wave boundaries |
| `aura` | effect | Continuous effect in a radius |
| `status` | effect | Applies a timed condition (burn, poison, slow, …) |
| `ally` | effect | Affects other players |
| `economy` | item, effect | Changes currency, prices or rerolls |
| `elemental:<x>` | any | Element: `thermal`, `cryo`, `shock`, `toxic`; see `weapons.md`. Max one per weapon, except fused weapons |
| `reaction` | effect | Triggered when a second element hits an affected enemy (Shatter, Combust, Conduct, Thermal shock) |
| `firearm` / `melee` / `bio` / `tech` | weapon | Weapon family; maps to the family damage stats (`characters.md`) |
| `support` | effect | Heals, shields or buffs allies; scales with Support power |
| `proximity` | effect | Depends on distance to allies (pack bonus, link beam, lone wolf) |
| `dash` | effect | Triggers on or modifies the universal dash |
| `bridge` | mutation | Links aimed and auto weapons (e.g. aimed hits speed up autos). Rare (Q-045) |
| `elite` | enemy | Has an elite modifier |
| `boss` | enemy | Boss entity; many effects are reduced or disabled against it |

## 2. Damage formula order (proposed)
Every damage instance resolves in this order, with no exceptions:

1. **Base damage** (from weapon and tier)
2. \+ **flat added damage** (sum of all flat sources)
3. × (1 + **sum of all "increased" %**): one additive pool
4. × each **"more" multiplier**, applied separately (these are rare and should feel special)
5. × **crit** (if it crits: × crit multiplier)
6. × **target modifiers** (armor or resistances, weak-point bonus)
7. **Clamp** (min 1; cap TBD for bosses if needed)

Rule: most upgrades add to the step-3 pool, so stacking grows linearly. Step 4 multipliers are the explosive ones, so each needs a `balance-analyst` review.

## 3. Trigger and recursion rules (proposed)
- Every hit carries a **proc coefficient** (0–1, per weapon). Proc chance = base chance × coefficient.
- Hits created by procs carry coefficient × 0.5 (assumption), so chains die out geometrically.
- An effect cannot trigger itself directly.
- Hard depth limit: 3 nested triggers per original hit.
- Summons' hits count as the owner's for `on-kill`, but with the summon's own proc coefficient.

## 4. Stat stacking defaults
| Stat kind | Stacking | Clamp |
|---|---|---|
| % damage, % rate, % range | additive pool | TBD |
| Crit chance | additive | 0–100% (excess converts? TBD) |
| Move speed | additive % | −50% / +100% (assumption) |
| Cooldown reduction | diminishing: 1 − Π(1 − x) | max 75% (assumption) |
| Armor | diminishing formula TBD | — |
| Pickup range | additive | screen-relative max |

## 5. Co-op ownership defaults
| Thing | Default |
|---|---|
| Currency drops | Per player; some pickups are shared with the team (Q-008) |
| Player out (0 HP) | Revivable mid-wave with a team revive charge; otherwise back at wave end. Their summons and auras stop (draft) |
| XP | Every kill gives full XP to every player |
| Reaction kill credit | The player whose hit triggered the reaction (TBD) |
| Buffs with the `ally` tag | Apply to all players in range; do not stack from the same source type |
| Kill credit | Final hit |

## 6. Interaction matrix
One row per pair of things that affect each other. Add rows when content is specced.

| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| `aimed` weapon idle | `auto` targeting | Aimed falls back to auto at a penalty | override | penalty value TBD (start −40% rate) | Decided (Q-005) |
| `mutation` (tag X) | weapon with tag X | Mutation effect applies to that weapon | additive pool unless the mutation says "more" | — | Decided (Q-006) |
| fusion | parent tags | `evolved` weapon gets the tags its recipe defines (usually both parents') | per recipe | every recipe reviewed by balance-analyst | Decided (Q-015) |
| element mutation | weapon element | Fills an element only on weapons that have none | fill-empty | never a second element | Decided (Q-014) |
| dual-element weapon | reactions | An Evolved weapon with two elements can trigger reactions alone | trigger | reaction cooldown per target (proposal) | Risk: watch |
| `fused` weapon with many tags | many `mutation`s | Catches every matching mutation | stacks per formula order | possible tag cap or tag weighting | Risk: watch |
| `on-kill` effects | `summon` kills | Summon kills count for the owner | trigger | summon proc coeff | Proposed |
| `on-hit` effects | proc-spawned hits | Can chain | trigger | coeff × 0.5, depth 3 | Proposed |

## 7. Known risky combos (to watch)
- `summon` + `on-kill` + `economy`: currency snowballing.
- `area` + `status` + `on-hit` with high fire rate: proc flooding (performance *and* balance).
- Any `ally` buff stacking across 4 players: co-op-only power spikes.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Make the tag registry a closed, namespaced vocabulary (`family:`, `delivery:`, `element:`, `mode:`) with a validator: `melee` is defined twice; `pierce` and `blade` are unregistered; `fused`/`evolved` is a duplicate.
- Recursion guard covers hits only: on-death spreads and reactions need a deferred event queue, a per-tick budget, and to count toward the depth limit.
- Status semantics: refresh vs stack, per source vs per element, does a reaction consume statuses. Scope of the per-target reaction cooldown (per pair, per reaction, per source); it may block cross-player combos.
- §2 step 6 still lists a weak-point bonus (contradicts Q-027/Q-035). The `reaction` tag lists 4 of the 6 reactions.
- Effect model for ADR-0003: stat modifiers with tag filters + parameterised trigger→action verbs + C# behaviours by ID for bespoke ones.
