# Interactions: tag registry, formula order, interaction matrix

Status: Draft. **Old §12 (now §5.3, §6.2, §9.2, §11.2) and the rows marked 2026-11-13: Proposed** (Q-108 to Q-110, debrief C3); **old §13 (M4 characters: rows in §5.6, §6.3, §6.4, §9.5, hand notes in §12.5, §12.7) Proposed 2026-11-14** (Q-114 characters); **old §14 pause (now §11.1, §11.3, §11.4) registered 2026-11-17** (spec Approved); **old §15 (now §3.2, §9.4–§9.6 and the M5 rows in §10) and the §9.1 out row: Proposed 2026-11-17 (M5 Issue 1)**; **§4.10 Elements pass 1 (old §16) and the rows it changes in §4.2, §4.9, §2.2: Approved (user, 2026-12-10) (N1 Issue 1 / Issue 24, M3 C13)** · Owner: systems-designer · Last updated: 2026-12-19

**Revision 2026-12-19 (N1 Issue 12):** regrouped by system instead of by milestone. A pure regroup: no rule changed. Additions: `trigger:on-dash-end` and `enemy:heavy` in §1 (both already in data). Per-content rows are now §12 (hand notes + the spec for the generated `interactions-rows.md`). **Old section numbers → new: §14 Rule index.**

This is the control center for system interactions. Every mechanic, weapon, item, stat, status and enemy trait must be registered here before it counts as designed (CLAUDE.md, rule 4).

**How this doc is laid out.** §1 is the closed tag list (`evolve-runner validate` reads its first table). §2–§11 are one system each, in the same shape: rules, then **Matrix rows** (pairs of systems, how they combine, guard), then **Degenerate builds**. A matrix row sits in the section of the system its rule lives in. §12 is the per-content layer (one row per weapon, mutation, item, character, enemy). §13 keeps the per-milestone build checklists. §14 maps old numbers to new.

| § | System |
|---|---|
| 1 | Tag registry and data registries |
| 2 | Damage pipeline: formula order, stat stacking, shared debuffs, damage taken by players |
| 3 | Triggers and cascade safety: queue, depth, coefficients, kill credit, payloads, effect model |
| 4 | Statuses, elements and reactions (incl. §4.10 Elements pass 1, Approved) |
| 5 | Weapons, aiming, fusion and summons: hybrids, Evolved weapons, summons and deployables, heat |
| 6 | Characters, mutations, items and picks |
| 7 | Enemies, bosses and objective targets |
| 8 | Waves, objectives and limits |
| 9 | Co-op and player states: ownership, heal pickups, second wind, revives, leaving |
| 10 | Economy and shop |
| 11 | Pause and UI-facing rules |
| 12 | Per-content rows: generator spec, tag → rules table, hand notes |
| 13 | Build checklists by milestone (history) |
| 14 | Rule index: old → new section numbers |

## 1. Tag registry (closed list)
Effects refer to **tags**, never to specific item names. The list below is **closed**: any tag not in it is invalid, and the content lint fails the data build (validator: tech-architect, ADR-0003; `evolve-runner validate` checks every `registries/tags.json` tag against this table). Adding a value means editing this table first (systems-designer).

| Namespace | Values | Applies to | Definition | Count per thing |
|---|---|---|---|---|
| `mode:` | `auto` | weapon | Picks its own targets and fires without input | exactly 1 mode per weapon |
| | `aimed` | weapon | Fires toward the right stick (or the cursor while fire is held, Q-056); falls back to auto at a penalty when idle (Q-005) | |
| | `hybrid` | weapon (Evolved only) | From an auto + aimed recipe. Counts as **both** `mode:auto` and `mode:aimed` for mutations, at **half strength** for each (§5.1) | |
| `family:` | `firearm`, `melee`, `bio`, `tech` | weapon | Weapon family; sets which family damage stat applies (`characters.md`). `melee` = the "melee & tools" family, **not** a range rule (the range word on cards comes from `delivery:`, §11.2) | 1; 2 only on Evolved (higher stat only, §2) |
| `delivery:` | `projectile` | weapon, effect | Spawns objects that travel (incl. harpoons, lobs) | 1; **2 on a base weapon only if both are real** (it travels *and* its damaging hit is a second shape, e.g. Cryo Grenade `projectile`+`area`), with a balance note in the spec. Evolved: §5.2 |
| | `beam` | weapon, effect | Instant line or continuous ray | |
| | `area` | weapon, effect | Hits everything in a shape (clouds, slams, pulses, bursts) | |
| | `strike` | weapon | Close-range hit around or in front of the player (saws, prods, sledges) | |
| | `summon` | weapon, mutation, character | Creates allied entities that act on their own (drones). Capped (§5.4) | |
| | `deployable` | weapon | Placed objects that stay put (turrets, mines). Capped per weapon and per player (§5.4) | |
| `element:` | `thermal`, `cryo`, `shock`, `toxic` | weapon, status, mutation | Element (`weapons.md`). Native or filled (`progression.md` §3.3) | 0–1; 2 only on Evolved whose recipe keeps both |
| `trigger:` | `on-hit` | effect; **descriptive on mutations and items** that carry such an effect (UI, offer filters; M2) | When a hit lands | any |
| | `on-kill` | effect | When the owner gets kill credit (§3.1) | |
| | `on-death` | effect | When an enemy dies (spreads, explosions), regardless of who killed it | |
| | `on-wave-start`, `on-wave-end` | effect | At wave boundaries (order: `core-loop.md`) | |
| | `on-dash` | effect | When the owner dashes (replaces the old `dash` tag) | |
| | `on-dash-end` | effect | When the owner's dash **ends**, at the end position. A root event like `on-dash` (§3). New M2, as built 2026-11-06 (Spring Tendons; registered here 2026-12-19) | |
| | `on-reaction` | effect | When the owner triggers a reaction | |
| | `on-hurt` | effect | When the owner takes a **non-dodged `hit`** from an enemy that deals ≥ 1 damage after §2.3 (zone ticks, hazards, i-framed and dodged hits never fire it). One firing per damage instance. New M2 (Myo 3, Reactive Plating) | |
| | `on-freeze` | effect | When a freeze the owner **causes** starts (owner = applier of the stack that reached `freezeAt`), incl. a boss becoming Frosted (§4.4, §7.1). New M2 (Cryo-line 3) | |
| | `on-pickup` | effect | The owner picks up currency from the floor, at the pickup; not the wave-end collection. New 2026-12-29 (Medic Specimen, Stim Drip) | |
| | `on-heal` | effect | One of the owner's heals gives a player HP, the owner included: a `verb/heal`, or a heal pickup the owner collects (once per player healed). Not regeneration, weapon healing (lifesteal) or the heal between waves. A heal from an effect is that effect's follow-up (§3), so heals that answer heals end. New 2026-12-30 (Crash Cart) | |
| | `on-pulse` | effect | Every half second of a running wave while the owner is up, at their position; `cooldownFrames` makes it slower. New 2026-12-25 (Frost Halo, Static Soles) | |
| | `on-fire` | effect | When one of the owner's weapons fires a shot (a fired cycle, §5.5; not continuous cycles). New M2 (Hydra Gland; ADR-0003 example) | |
| | `on-self-disable` | effect | When a self-disable of the owner **starts** (today: the Overclocked vent, after its warning). New M2 (Discharge Coil) | |
| `effect:` | `status` | weapon, effect | Applies an **explicit, extra** status: a non-element status (mark, §4.5) or an extra status from a mutation/item. **Element statuses are implied by `element:` (§4.3) and never need it.** Lint: `effect:status` requires an explicit `verb/apply-status` on the same thing | any |
| | `aura` | effect | Continuous effect in a radius around its source | |
| | `support` | effect | Heals, shields or buffs **allies**; scales with Support power (replaces the old `ally` tag). **Player-side sources only**: enemy abilities (Shield projector) never carry it | |
| | `proximity` | effect | Depends on distance to allies (pack bonus, link beam, lone wolf) | |
| | `reaction` | effect | One of the six reactions (§4.2) | |
| | `economy` | item, effect | Changes currency, prices or rerolls | |
| | `bridge` | mutation | Links aimed and auto weapons. Rare (Q-045) | |
| | `pierce` | weapon, effect | Hits pass through enemies (count per weapon) | |
| `mutation:` | `serum`, `implant` | mutation | Serum = unlimited; implant = takes a body slot | exactly 1 |
| `slot:` | `head`, `arms`, `torso`, `legs` | implant | Implant body slot; one implant per slot | exactly 1 on implants |
| `strain:` | `cryo`, `pyro`, `neural`, `myo`, `hive`, `cardio`, `toxin`, `volt` | mutation | Mutation **strain** (was "family"); set bonuses at 2 and 3 | exactly 1 |
| `tier:` | `1`, `2`, `3`, `4`, `evolved` | weapon | Weapon tier; `evolved` = fusion result (no `fused` alias). It is never a recipe parent; it rises E1 → E3 by feeding parent copies (2026-11-13, §5.3). The **Evolved level is a data field, not a tag** | exactly 1 |
| `enemy:` | `elite`, `boss`, `heavy` | enemy | `boss` covers mini-bosses and biome bosses; carries resist flags (§7.1). `heavy` = heavy-class body (today the Brute): data lookups key on it, e.g. an explosive elite's death-burst `radiusByTag` (3.0 u instead of 2.5 u). No mutation or item filters on `heavy` yet (registered 2026-12-19; it was in data since M1) | 0–1 of `elite` / `boss`; `heavy` independent (a heavy enemy can be elite) |

Removed: `fused` (use `tier:evolved`), the duplicate `melee` (now `family:melee` vs `delivery:strike`), `elemental:<x>` (now `element:`), `implant:<slot>` (now `slot:`), `family:<x>` for mutations (now `strain:`), `ally` (now `effect:support`), `dash` (now `trigger:on-dash`). `blade` is **not** a tag: recipe hints use real tags (e.g. "fuses with a `family:melee` `mode:aimed` weapon").

**Not tags: data fields and registries** (Proposed, M1 registration; rule 9, all registries in data)
| Thing | Identified by | Notes |
|---|---|---|
| Elite traits | `elite-traits` registry; IDs `elite-trait/armored`, `/hasted`, `/explosive`; on the enemy as `eliteTraits[]` | `enemy:elite` stays the tag. Effect filters may read traits through a separate `eliteTrait` filter field (not the tag list). **Slice mutations filter on `enemy:elite` only.** UI reads the IDs for icons |
| Enemy attacks | attack data fields: `form` (attack-form registry: `contact`, `bullet`, `beam`, `area`, `strike`), `damageKind` (`hit` \| `zone`: decides dash i-frames), `targeted` (bool: aimed at the enemy's current target; Bulwark's Threat DR reads it) | Enemy attacks carry **no `delivery:` tags**: those describe player sources that mutations filter on |
| Statuses | `statuses` registry (`statuses.json`): 4 element statuses (one slot each, §4.1) + non-element statuses (§4.5) | `status/mark`, `status/shield` registered in M1 |
| Enemy resist flags | data fields `resist.*` (§7.1) | New: `resist.displace: immune` (knockback, pull, throw) for anchored enemies (Sentry) |
| Enemy roles (support, tank…) | not registered | Add an `enemy-role` registry only when a mutation needs to filter on it |
| **Conditional modifiers** (M2) | modifier field `when`: `aimed` (hit aimed by hand: aiming, grace, focus; read from the hit's origin flag set at fire time, `true` or `false`, §5.6 G16), `triggerAimed` (the reaction's triggering hit was aimed by hand), `ownerHpAbove` (fraction), `targetState` (`frozen` = frozen or Frosted) | Evaluated at hit time by the stat evaluator. Users: Neural 2/3, Focus Serum, Overclock Serum. Needs tech-architect (ADR-0003 §3 has `filter` only) |
| **Effect conditions** (M2) | effect `if` field `crit` (the hit crit) and `targetState` | Users: Cryo-Lattice, Shard Spine |
| **Count sources** (M2) | modifier/damage field `perCount: { source, amount }`; `count-source` plug-in registry: `count/strains-held`, `count/empty-weapon-slots`, `count/player-level` | Users: Adaptive Cortex, Minimalist Kit, level-scaled mutation damage (Spring Tendons, Frost Treads, Discharge Coil). Damage params also take `perStat` (Myo 3: armor) |
| **While held** (2026-12-22) | weapon `whileHeld`: stat changes for the holder; every copy counts, gone when sold, combined or fused. Melee weapons: +2 armor and 1% lifesteal on `family:melee` | `docs/balance/2026-12-22-melee-and-items.md` |
| **Lifesteal** (2026-12-22) | `stat/lifesteal`: weapon hits and weapon clouds heal the owner by that share of the damage that reached HP. Not status, reactions, chain hits, shields or objective targets. Fires no heal triggers | capped at `combat.json` `lifestealCap` (1.5% of max HP per second) |
| **Combo themes** (2026-12-23) | registry `links` (`link/crit`, `link/blast`, `link/kill`, `link/dash`, `link/implant`, `link/armor`, `link/health`, `link/aim`, `link/tech`, `link/status`, `link/heal`); items name theirs in `links`, a theme names its weapon tags and mutations. Only offers and card marks read them | `shop.json` `nudge`: +80% weight per piece owned, up to 3; weapon cards 30% and mutations 50% of that |
| **Blast size** (2026-12-23) | `stat/blast-size`: radius of the player's effect blasts, lob bursts, mines and clouds × (1 + it). Not sprays, beams or enemy blasts | 0 to +150% |
| **Weapon healing limit** (2026-12-23) | `stat/lifesteal-rate`: the lifesteal limit × (1 + it). It adds no healing by itself | 0 to +300% |
| **Weapon knockback** (2026-12-23) | delivery params: `delivery/strike` `knockback` + `knockbackEveryTicks` (away from the player), `delivery/cone` `knockback` / `fallbackKnockback` (along the aim). Same push as `verb/area-damage` | elites ×0.5; bosses and `resist.displace: immune` don't move |
| **Pull and placed guns** (2026-12-29, Q-210 batch 2) | delivery params: `delivery/beam` `pull` + `pullTo` (toward the player, by hand only); `verb/bounce-hit` `drag` (every enemy it skips to, toward the first); `delivery/turret` + `deploy/turret` (a gun with its own position) | a pull is a push from the far side, so every §7.1 rule for knockback holds: elites ×0.5, bosses and `resist.displace: immune` stay put, ≥ 0.5 u interrupts, walls and doors stop it. An armed mine on the way stops the enemy on top of it, so it goes off. A pull never throws anyone over an open edge (§9.5): it reels in |
| **Leeches, gathering lobs, trails** (2026-12-29, Q-210 batch 3) | `delivery/leech` + `deploy/leech` + `verb/hatch-leeches`; `delivery/lob` `gatherRadius` + `gather` (by hand only); `delivery/trail` (clouds, or with `burstAfterTicks` charges on `deploy/fuse`) | bites, blasts and trail ticks are root events with the weapon's own coefficient. A gather is a pull (row above) that leaves room for each body. Leeches, charges and turrets leave at wave end |
| **Luck** (2026-12-23) | `stat/luck`: stat card tiers, shop weapon tiers, item rarity (shop and bonus items) and heal drops from your kills. Only your own rolls. Not mutations, currency or crits | never adds a tier the wave can't roll |
| **Buff filter** (2026-12-23) | `verb/buff` `filter`: the boost only counts for weapons with those tags (Relay Sight: auto weapons) | — |
| **Target conditions** (Q-220, 2026-12-29) | effect `if.targetStatus`: only while the target has that status (on a kill: what it still had when it died); effect `if.oncePerTarget`: once per enemy, player and wave | Pyro 3, Toxin 3, Cauterizer, Contagion Grips, Carrier; Plague Eye |
| **Heal, spread** (Q-220) | `verb/heal` (flat HP, never past max); `verb/spread-status` (a status from the target to its nearest neighbours; the copies never react) | Cauterizer; Contagion Grips, Carrier |
| **Enemies nearby** (Q-220) | count source `count/enemies-near` with an optional `status`: enemies within 6 u, rechecked every tick | Antivenom Sac, Incubator |
| **Character effects** (Q-220) | character field `effects`: the same shape as a mutation's, from the start of the run | Meltdown, Carrier |
| **Heal whoever is hurt most** (Q-236, 2026-12-30) | `verb/heal` with `mostHurt` and `radius`: one target, the largest share of max HP lost within reach, the owner included; nobody hurt = nothing. `restFrames`: whoever another player just healed this way is passed over. Cue `cue/mended` | Triage |
| **Pointing drones** (Q-236) | character field `dronePoint` (reach, half angle): while the player aims, all their drones circle and shoot the enemy nearest the aim line; none there = they wait out along it. Weapons that place drones follow too | Swarm Host |
| **Link break** (Q-236) | `link.breakBuff` + `breakFrames` (both players), `link.dronesAlone` (a solo run: small drones hold the link; they count in the drone cap), `link.saveAlone` (HP left after a save alone) | Twin |
| **Hands off** (2026-12-30) | modifier `when: { handsOff: true }`: only while the player isn't aiming at all (no aim, grace or focus). Reads the player; `when: { aimed }` reads the hit | Autopilot |
| **Heals that help** (2026-12-30) | `trigger:on-heal`; `verb/buff` `toHealed`: the boost goes to whoever was healed, not to the healer | Crash Cart |
| **Pass on every element** (2026-12-30) | `verb/spread-status` with no `status`: each element status the target has, damage over time as strong as its strongest stack there; copies never react | Patient Zero |
| **Choice of start** (2026-12-30) | character fields `startingChoices` (weapons to start with instead) and `startingAny` (any unlocked base weapon). Only at character select; the pick is the run's `PlayerWeapons`, so replays and retry keep it. Bots keep the default | every character; Baseline any |
| **Revive speed** (Q-236) | `stat/revive-speed` (role `reviveSpeed`): × (1 + stat) on the channel, together with `revive.groupSpeed`; with several revivers the fastest counts | Triage |
| **Effect cooldown** (M2) | effect field `cooldownFrames`, per owner per effect ID (per weapon where the spec says so) | Recursion/proc guard next to coefficient and depth (§3) |
| **Offer fields** (M2) | mutation `exclusiveTo: character/<id>`; mutation `offerWeight`; item `unique`, item `rarity` (1–3; not a `tier:` tag, which is weapons only) | `economy-m2.md` §2, §6 |
| **Character roles** (2026-11-13) | `roles` registry (`registries/roles.json`): `role/balanced`, `/tank`, `/support`, `/damage`, `/control`; character field `role` | Display word, blurb and accent colour live on the row. No filter reads roles (§11.2) |
| **Shared pickups** (2026-11-13) | `progression.json` `healPickups` block, ID `pickup/heal` | Not a tag; no `trigger:` fires on pickup. Heals are not `effect:support` (§9.2) |
| **Evolved level** (2026-11-13) | held-weapon fields *level* (E1–E3) and *feedPoints*; generic table `combat.json` `evolved` | Not a tag; mutations never filter on it (§5.3) |
| **Card words** (2026-11-13) | tag value fields *display*, *blurb* (`family:` values), *reach* (`delivery:` values) in `tags.json` | Presentation text in the registry, not code (§11.2) |
| **Pick restrictions** (2026-11-13) | pending-pick field *only* (`serum` \| `implant`); `progression.json` `startingPicks` | Starting picks (§6.2) |

## 2. Damage pipeline
Every damage instance resolves in this order, with no exceptions (the formula order; was §2, number unchanged):

1. **Base damage** (weapon and tier; for reactions see §4.2; for DoT, the snapshot at application)
2. \+ **flat added damage** (sum of all flat sources)
3. × (1 + **sum of all "increased" %**): one additive pool. Includes Damage %, **one** family stat (an Evolved weapon with two families uses the **higher**, never both), mode bonuses (half for `mode:hybrid`), element bonuses
4. × each **"more" multiplier**, applied separately (rare; each needs a balance-analyst review)
5. × **crit** (if it crits). DoT ticks and reactions don't crit (proposal)
6. × **target modifiers**: (1 − enemy armor reduction, after shred and floor) × (1 + vulnerability pool, capped) × boss resist factor where flagged (§7.1)
7. **Clamp**: min 1; TBD: per-hit cap for bosses if balance finds one-shots. **DoT ticks are exempt** (Proposed, G03): a tick deals its exact fractional amount and the enemy's HP is a float, so 10 ticks/s never round up to 10 damage/s
8. **Enemy shield absorb** (`status/shield`, §4.5; Proposed M1): the clamped amount drains the shield first; overflow goes to HP. Applies to **every** damage instance (hits, DoT ticks, zone and aura ticks, reaction damage). Armor and vulnerability are already applied, so a mark helps break shields and armor protects them. (Combat proposed "6.5, before the clamp"; it sits after the clamp so the min-1 clamp never pushes 1 damage through a full bubble.)

No weak-point or precision-zone bonus exists (Q-027, Q-035). Most upgrades go to the step-3 pool, so stacking grows linearly.

### 2.1 Stat stacking (old §5.1)
| Stat kind | Stacking | Clamp |
|---|---|---|
| % damage, % rate, % range | additive pool (step 3) | TBD (balance) |
| Family damage | additive; one family per hit (higher on dual-family) | — |
| Crit chance | additive | 0–100% (excess: TBD) |
| Move speed (player) | additive % | −50% / +100% (assumption) |
| **Enemy move speed** (Proposed, M1) | **one additive pool**: chill (`slowPerStack` × stacks), elite haste, difficulty/ascension speed mods, future slows/hastes. Final = base × (1 + Σ). Freeze and stun override to 0 (outside the pool). Movement only: never wind-ups, attack timers, bullet speed, dash/lunge speed | ≥ 0.5 × base; ≤ **0.9 × player base move speed** (5.4 u/s at 6; TBD 0.85, balance), read from the player stat registry. Character speed maluses stay above the cap (Bulwark −5 to −8%). Bosses: chill part ≥ −30% (§7.1) |
| Cooldown reduction | diminishing: 1 − Π(1 − x) | max 75% (assumption) |
| Dodge | additive | max 60% (proposal) |
| Armor (player) | diminishing: reduction = a / (a + 15) (same `k` as enemies, stat registry; proposal) | combined player DR ≤ `playerDrCap` 0.65 (range 0.65–0.70), dodge separate (§2.3) |
| Max HP | flat, then % | min 1; current HP clamps down when max HP drops, never rises with it |
| Pickup range | additive | screen-relative max; pulls only toward the nearest player (§9.1) |
| Support power, Threat | additive | TBD |
| Chain jumps, chain radius, chain damage (M2: `stat/chain-jumps`, `stat/chain-radius`, `stat/chain-damage`) | flat adds to the jolt row's values, per chain owner | jumps: **3 total** (the depth limit: root d0 → jumps d1–d3), extra is wasted; share: jolt `damageShare` + adds clamped at **1.0** (2026-12-10: Synapse Relay is radius + share only, Q-177 (b)) |
| Reaction damage (M2: `stat/reaction-damage`) | additive pool, applied to reaction damage only (§4.2) | TBD (balance) |
| Fusion fee (M2: `stat/fusion-fee`) | additive (items + special shop) | final fee ≥ 25% of base |
| Chain reacts (M2: `stat/chain-can-react`) | flag (0/1), `set` | Volt-line 3 only |
| Heal drop chance (2026-11-13: `stat/heal-drop-chance`) | additive %; read from the **kill-credit owner**; chance = base × (1 + stat) × player-count × difficulty | stat −100% / +300%; final chance ≤ 50% per death; per-wave and floor caps (§9.2) |
| Heal pickup power (2026-11-13: `stat/heal-pickup-power`) | additive %; read from **each healed player** | stat −50% / +200%; one pickup heals ≤ 40% of max HP |

### 2.2 Shared debuffs: 4 players on one enemy (old §5.5)
- **Armor shred** (corrode, Thermal shock) sums in one pool per enemy; enemy armor (base + trait) can't drop **below 0** (floor; proposal).
- **Vulnerability** ("takes +X% damage": Cryo strain 3, marks, Brittle, a boss's own punish window, corrode Weaken) sums in one pool per enemy, capped at **+60%** (proposal).
- **Which rule applies** (clarified, M1 registration):
  - **Slot statuses** (corrode, burn, chill, jolt): stacks from all players fill the **one slot** up to `maxStacks` (§4.1). Corrode shred = shred per stack × stacks in the slot; corrode **Weaken** = `vulnerabilityPerStack` × stacks into the vulnerability pool (≤ +15% at 5 stacks, whoever applied them; §4.10.5, Proposed 2026-11-24). The stack cap is the guard; "strongest only" does **not** apply.
  - **Instance debuffs** (mark, Thermal shock armor break, Cryo strain 3 "frozen take +X%", future ones): one instance per type per enemy, **strongest only** (§4.5).
  - **Different types** sum in their pool. Example: 5 corrode stacks (from 3 players) + one Thermal shock break → both in the shred pool, floor 0. Two Flare marks → the stronger only; mark + Cryo 3 → summed, cap +60%.

### 2.3 Damage taken by players (old §5.10; Proposed; balance report "Recommended changes")
Every damage instance on a player resolves in this order:
1. **I-frames** (dash, revive): a `hit` is ignored; a `zone` tick never is (`combat-and-controls.md`). God mode: 0.
2. **Dodge** roll: a dodged instance deals 0. Dodge is **separate** from the clamp below (it removes whole hits, max 60%, §2.1).
3. **Armor** reduction `rA` = a / (a + 15).
4. **Threat DR** `rT` (Bulwark): only on attacks with `targeted: true`, clamp 30% (`characters.md`).
5. **Combined clamp:** total reduction = 1 − (1 − rA)(1 − rT), clamped to **`playerDrCap` 0.65** (range 0.65–0.70, combat registry data). Any future player DR source joins this product and this clamp.
6. **Min 1** for a non-dodged hit that the clamp left above 0.

Why: late Bulwark reaches 69% before dodge; with dodge on top, damage taken can round to nothing. The clamp keeps every non-dodged hit meaningful. Check: late-wave Bulwark damage taken > 0 in the sim (balance).

### 2.4 Matrix rows: damage
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| shared debuffs | 2–4 players | Pool per enemy | additive pool | armor floor 0; vulnerability +60%; same debuff strongest only | Proposed |
| `status/mark` | vulnerability pool | Instance debuff, strongest only | additive pool | +60% cap; 1 mark per Flare Pistol | Proposed |
| corrode stacks (several players) | shred pool | One slot, stacks up to `maxStacks` | additive | slot cap 5; armor floor 0 | Proposed |
| chill, haste, difficulty speed mods | enemy move speed | One pool | additive | ≥ 0.5 × base, ≤ 0.9 × player base speed; movement only | Proposed |
| player armor | Threat DR | Multiplicative | multiplicative | combined ≤ `playerDrCap` 0.65 (0.65–0.70), dodge separate, min 1 (§2.3) | Proposed |
| Bulwark Threat DR | enemy attack `targeted` field | Only targeted attacks are reduced | gate | 30% clamp | Proposed |

### 2.5 Degenerate builds: damage
| Build | Why it's dangerous | Limit |
|---|---|---|
| 4 players stacking one debuff on a boss | co-op-only spike | pools, floor, strongest-only |

## 3. Triggers and cascade safety
Applies to **every follow-up effect**: procs, reactions, chain jumps, on-death spreads and explosions, set-bonus spreads, on-kill spawns. (Was §3, number unchanged.)

| Rule | Value |
|---|---|
| **Root events** | A weapon hit, a summon's or deployable's own attack (incl. a mine burst, also when forced by the cap **or by a Cryoflare Beacon mark**), an aura tick, a **zone tick** (friendly clouds, pools, lingering patches), a DoT tick, a dash. **M2:** effects fired by `on-dash`, `on-dash-end`, `on-hurt` and `on-self-disable` (Spring Tendons, Myo 3, Discharge Coil: player effects with no hit as parent), Hydra Gland's extra shots (part of the weapon's fire). Depth 0 |
| **Zone-tick loops** | Each zone tick is a new root, so depth resets every tick. A loop *across* ticks (Spore cloud corrode + burn → Combust → burn spread → next tick re-corrodes) is limited by the **per-target reaction cooldown**, **status consumption**, **non-reacting spreads** and the **per-victim blast cap** (§4.3), not by depth: ≤ 2 Combusts per target per second. Accepted as intended synergy (Proposed); sim test S-1 (§4.12) must pass |
| **Enemy actions** | Enemy attacks, death bursts (Bloater, explosive elite) and enemy abilities are **outside** this queue: no depth, no budget. They never hurt enemies, so they can't chain |
| **Deferred event queue** | Follow-ups are never resolved inside the event that caused them. They are queued and processed in FIFO order (by enqueue order; deterministic) |
| **Depth limit** | Each follow-up has depth = parent + 1. **Max depth 3**: a depth-3 event resolves but queues nothing (its triggers are dropped). An enemy dying from a depth-*d* event fires its `on-death` effects at depth *d*+1 |
| **Per-tick budget** | At most **2,000** follow-up events processed per sim tick (proposal); the rest carry over to the next tick in order |
| **Queue cap** | 20,000 pending events (proposal, tech to confirm); past it, new depth-3 events are dropped first, then depth-2, with a debug log |
| **Proc coefficient** | Every hit carries one (0–1, per weapon). Proc chance = base chance × coefficient. Follow-up hits carry parent × 0.5 (proposal) |
| **DoT ticks** | Proc coefficient 0: they can kill (on-kill and on-death fire) but never trigger `on-hit` |
| **No self-trigger** | An effect ID can appear at most once per chain (it can't trigger itself, directly or through others) |
| **Summons** | A summon's attack is a root event, credited to the owner, with the summon's own proc coefficient |

Debug: a reaction and proc-chain log (qa) shows each chain with depth and budget carry-over.

### 3.1 Kill credit (old §5.7)
The player whose hit (or reaction trigger) dealt the killing damage. DoT and lingering patches credit the player who applied them, even if that player is out (DoT: the owner of the stacks that dealt the most damage in the killing tick; ties go to the newest stack). Summon kills credit the owner. Credit drives `on-kill` only; XP goes to everyone.

### 3.2 Trigger payloads and the proc-chain log (old §15.2; M5 Issue 4; Proposed 2026-11-17)
| Trigger | Payload (what the effect can read) |
|---|---|
| `on-kill` | credited player; victim (entity, tags, position, `enemy:` flags); killing source (weapon ID, summon/deployable/zone ID with its source weapon, `reaction/<id>`, `status/<id>` for a DoT); the killing instance's proc coefficient (DoT 0) and depth |
| `on-reaction` | triggering player; reaction ID; target and position; the triggering hit's source (as above), coefficient and depth; the consumed stacks' owners per element; flag *allyFirst* (`coop.md` "Credit details") |
| Proc-chain log line | tick; chain root ID; depth; event kind (hit, status applied, reaction, kill, dropped by depth, carried by budget); source player + source ID; **appliers** of consumed stacks; **trigger** player; **credit** player; budget carry-over. Debug overlay only; never in the state hash |

### 3.3 Effect model (old §7; input to ADR-0003)
Three layers, in order of preference: (1) **stat modifiers with tag filters** ("+15% `mode:aimed` damage"); (2) **parameterised trigger → action verbs** ("`trigger:on-kill` → spawn `delivery:summon` X"); (3) **bespoke C# behaviours referenced by ID** for Evolved weapons and big implants. Every layer goes through §3.

### 3.4 Matrix rows: triggers and cascade
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| `trigger:on-hit` | follow-up hits | Can chain | trigger | coeff ×0.5, depth 3, queue, budget | Proposed |
| `trigger:on-death` spreads (Pyro/Toxin sets, Combust, Conduct) | packed crowd | Spread chains | trigger | depth 3, queue, 2,000/tick | Proposed |
| DoT ticks | `trigger:on-hit` | Never trigger it | — | coeff 0 | Proposed |
| `trigger:on-kill` | summon kills | Credit to owner | trigger | summon coeff | Proposed |
| zone tick | cascade | New root event per tick | — | coefficient (0.1–0.2), per-type reaction cooldown | Proposed |

### 3.5 Degenerate builds: triggers and cascade
| Build | Why it's dangerous | Limit |
|---|---|---|
| `delivery:area` + `effect:status` + high fire rate | proc flooding | coeff, DoT coeff 0, budget |
| Overclocked + Incinerator + Acid Sprayer (cones) | +60% rate × 10 pulses/s × 3–5 targets → proc flood | coefficients 0.08–0.1, heat per cycle (not per target), vent, follow-ups ×0.5, depth 3, budget, burn cap 5. **S-3:** coefficient-weighted hits/s ≤ 2× the SMG reference at max heat |

## 4. Statuses, elements and reactions
§4.1–§4.9 keep their old numbers. §4.10 is Elements pass 1 (old §16, Approved).

### 4.1 Slots, stacks, consume
- **One status slot per element per enemy** (4 slots: burn, chill/freeze, jolt, corrode).
- **Reapplying** refreshes the duration and adds a stack, up to a per-element cap (proposal: 5). At the cap: §4.7. Freeze threshold, duration and re-freeze lockout: §4.4.
- **Per-stack owner:** each stack stores its applier and a damage snapshot (§4.6); all stacks share one duration. Teammates add to the same slot and never overwrite each other's damage below the cap.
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
| Thermal + Cryo | **Thermal shock** | armor break (subject to armor floor, §2.2) | — |
| Thermal + Shock | **Overload** | EMP: brief stun, strips shields | `Overload`, `stun` |
| Cryo + Toxic | **Frostbite** | lingering acid-ice patch (slow + corrode) | — |

- A reaction is a follow-up at depth +1 of the triggering hit; its spreads/jumps are +2.
- **Reaction damage** (proposal): base = a per-reaction fraction of the triggering hit's damage after step 4 (**floored** for root triggers: max(that, `reactionBaseFloor` × tier factor), §4.10.5; Proposed 2026-11-24), × (1 + the triggering player's **`stat/reaction-damage` pool**, additive; M2: Neural 3 when the trigger was hand-aimed), then steps 6–7; scaled by the **triggering** player's stats; no crit.
- **Credit:** the triggering player gets kill credit and `on-reaction`. "Ally applied the first element" bonuses check the consumed stacks' owners.

### 4.3 Element status on hit (Proposed, M1 Issue 1; unblocks Issue 11)
**Rule: an element carries its status.** Every qualifying hit that carries an element applies that element's status, looked up in the element registry (`elements.json` → `status`). Weapon data does **not** list it; explicit `verb/apply-status` effects are only for *extra* statuses.

| Topic | Rule |
|---|---|
| **Qualifying hit** | A hit with an element **and** proc coefficient > 0, from a player source. Covers weapon hits, aura ticks, zone ticks (clouds, pools), summon and deployable attacks, and follow-up hits that carry an element (chain jumps). Applies even if an enemy shield absorbs all the damage (otherwise Overload could never strip a shield) |
| **Never qualifies** | DoT ticks (coeff 0: a burn tick never re-applies burn or triggers a reaction); reaction damage (reactions carry no `element:`); enemy attacks on players (enemies apply no element statuses to players; any future enemy-on-player status uses explicit effects and its own spec). Friendly fire is off, so player hits never status players |
| **Which element** | Native or filled, same thing (`progression.md` §3.3). Dual-element weapons apply only the element **this hit** carries (alternation, or the recipe's split by part); never both on one hit |
| **Stacks per hit (data)** | `stacks = weapon.statusStacks` (default: the status registry's `stacksPerHit`, normally 1) **+ flat bonuses** (e.g. Cryo Failure +1 chill), then clamp to the status `maxStacks`. Integer, deterministic |
| **Throttle (data)** | `weapon.statusEvery` (default 1): apply on every Nth qualifying hit per weapon. The lever for very fast weapons and many-tick zones, instead of chance |
| **Proc coefficient** | **Gates, doesn't scale**: > 0 applies the full stacks; 0 applies nothing. The coefficient still scales every *chance-based* proc (§3). Reason: zones and auras need low coefficients against proc floods (§3.5) but must still apply their element reliably, and deterministic stacks read better (pillar 1) |
| **Aimed fallback** | Element statuses are not a "unique effect": fallback shots still apply them (mark, charge etc. don't) |
| **Summons / deployables** | Carry their source weapon's element (incl. a fill on the weapon) or a summon fill (Hive 3), with their own coefficient; credit to the owner |
| **Reactions** | Checked when a status is applied (§4.1): applying element B to an enemy holding A triggers A+B unless that type is on cooldown, in which case B just adds its status |
| **Follow-up status applications** | Jolt chain jumps, reaction spreads (Combust's burn spread, Conduct's corrode jumps) and on-death spreads **apply their status but don't trigger reactions** by default (`canReact: false`). Volt strain 3 sets it true for chain hits; any other exception needs its strain/item spec and a balance review. The reaction can still fire on the enemy's next qualifying (root) application. Keeps chains from Shattering every frozen neighbour and spreads from Combusting a whole pack (Proposed, M1 registration) |
| **Reaction damage per victim** | An enemy takes damage from **at most one explosion of each reaction type per 0.5 s** (shared across players), whoever triggered it. Stops dense packs from taking 8–15 overlapping Combust blasts (balance, Spore loop) |
| **Explicit `verb/apply-status`** | For extra statuses from mutations/items (usually chance-based, scaled by coefficient). **Lint:** an explicit on-hit apply-status of the hit's own element status is an error (it double-dips). Applying a *different* element's status explicitly needs a spec and balance review (it's a second element in disguise) |
| **Expandability (rule 9)** | A 5th element = one `elements` row + one `statuses` row; every weapon with that element applies it with no weapon edits |

**Lingering reaction patches** (Frostbite; Proposed, G22): they apply their slow and corrode through explicit verbs in the reaction data. Patch ticks are **root events** (zone ticks, §3) with coefficient 0 (no `on-hit` procs), and their status applications **don't trigger reactions** (`canReact: false`, like other follow-up applications). A reaction's product never seeds the next reaction, so Frostbite can't become a second Combust engine next to a Thermal source. Replaces the earlier proposal (patch ticks gated only by the cooldown).

### 4.4 Chill and freeze (Proposed, M1 registration; unblocks Issue 11)
One `IStatusLogic` plug-in; every value is a field on the chill row in `statuses.json`.

| Topic | Rule |
|---|---|
| **Threshold** | `freezeAt` = **5** chill stacks (= `maxStacks` 5; range 4–5). Balance recommends 5 so Cryo Failure's +1 is a bonus, not the whole plan (drafters assumed 4). The application that reaches it starts a freeze. "Who caused it" = the applier of the crossing stack (Cryo Failure's duration bonus reads this) |
| **Duration** | `freezeFrames` base **60–120 f** (proposal 60, balance) × (1 + the causing player's freeze-duration pool: Cryo Failure +30%, Cryo strain 2 +30%; additive, clamp **+100%**). Elites ×0.5 after the pool (§7.1) |
| **While frozen** | No movement, no attacks, no contact damage; a wind-up in progress is cancelled (interrupt row, §7.5). Stacks stay; more chill refreshes the chill duration (up to the cap) but **never extends the freeze** |
| **Freeze ends** | At duration end (thaw) **or** when a reaction consumes chill (Shatter, Thermal shock, Frostbite). Either way the chill slot empties to 0 |
| **Re-freeze lockout** | **Global rule** (all enemies, all sources, shared across players). After any freeze ends, that enemy can't freeze again for `max(refreezeMinFrames, length of the freeze that just ended)`; `refreezeMinFrames` **90–120 f** (proposal 90; ≈ 40% uptime at base). During lockout chill still stacks and slows but is held at `freezeAt − 1`; the first application after the lockout freezes. **Bounds freeze uptime on any non-boss enemy to ≤ 50%**, whatever the duration bonuses, fill count or player count |
| **Shatter condition** | Shatter = Shock + a **frozen** enemy: a Shock application on a frozen enemy, or a freeze starting on an enemy that holds jolt. Chill below the threshold and jolt coexist without reacting. The other Cryo reactions (Thermal shock, Frostbite) use chill at any stack count. No freeze during lockout → no Shatter during lockout |
| **Bosses** | Never freeze; at `freezeAt` they become **Frosted** (§7.1) |
| **Slow** | `slowPerStack` (proposal **8–12%**, 10%; §4.10.5, 2026-11-24) goes into the enemy move-speed pool (§2.1). Chill slows movement only, never attack timers or a shown wind-up |

### 4.5 Non-element statuses (Proposed, M1 registration)
Rows in `statuses.json` with `element: null`. Registered: `status/mark`, `status/shield`, `status/brittle` (M2).

| Topic | Rule |
|---|---|
| **No element slot** | Each non-element status ID has **one instance per enemy** (outside the 4 element slots) |
| **Applied by** | Only an explicit `verb/apply-status`; never by §4.3. The source carries `effect:status` |
| **Reactions** | Never react, never consumed by reactions (shield: stripped by Overload's `verb/strip-shield`) |
| **Stacking: `strongest`** | A new application replaces the instance if its strength ≥ the current one (takes ownership, resets duration). A weaker one is ignored while the stronger lasts. Duration never stacks. This **is** §2.2's "same debuff from several players: strongest applies" |
| **Per-source limits** | Source data, e.g. Flare Pistol `maxActiveTargets: 1` (applying to a new target removes this source's instance from the old one, only if it still owns it) |
| **Pool** | Field `pool`: `vulnerability` \| `shred` \| `none`; feeds §2.2 |

| Status | Values (ranges → balance) | Rules |
|---|---|---|
| `status/mark` | +20–25% vulnerability (pool), 240 f, refreshed by each aimed hit | Aimed hits only (not fallback). Full on elites and bosses (no resist flag); pool cap applies. Stays until expiry if the owner goes out. Gives no kill credit |
| `status/shield` (kind `absorb`) | HP = 30–50% (40%) of the target's co-op-scaled max HP, min 10, max 80; forms over 30 f (absorbs from frame 0) | Absorbs at step 8 (§2). **Hits still land**: `on-hit`, pierce, crit and statuses all happen on absorbed hits (§4.3). One per enemy, never stacks across projectors; projectors never shield `enemy:boss`, other projectors or themselves. No regen; after break or strip, 240–360 f (300) before re-shielding. Projector dies or > 8 u for 60 f → its bubbles vanish. **Overload** strips fully on every enemy it hits (lockout starts); Overload on a projector collapses all its bubbles; bosses' own shields: §7.1. TBD: HP% checks (low-HP, execute) ignore the shield (proposal) |
| `status/brittle` (M2, Cryo-line 3) | +15–25% (20%) vulnerability (pool); lasts while the enemy is frozen or Frosted **+ 60 f tail** (30–90) | Applied on `trigger:on-freeze` by a player with Cryo-line 3; `strongest` stacking (one instance, §2.2); full on elites and bosses (Frosted); pool cap +60%. The tail lets the consuming reaction's queued damage get it. Gives no kill credit |

### 4.6 DoT model: snapshot from the applying hit (Proposed, G03; balance report #3/#4)
Replaces the flat burn (`statuses.json` burn `damagePerSecond: 4`). One model for every damaging slot status, as a field on the status row.

| Topic | Rule |
|---|---|
| **Per-stack DPS** | `dotFraction` × the applying hit's damage **after step 4** (base, flat, increased pool, "more"; no crit), stored on the stack at application (snapshot). Burn `dotFraction` **0.10** (range 0.08–0.12) |
| **Ticks** | Ticks sum the stacks' snapshots, then take steps 6 (armor, vulnerability **at tick time**) and 8 (shield). No crit, no min-1 clamp (§2 step 7). Coefficient 0 (§3) |
| **Why** | A flat value is the same on every weapon, so it saturates on fast or many-target weapons (20 DPS per enemy at ≥ 1.7 hits/s: Flare fallback 1.45×, Thermal-filled SMG 1.83×). A snapshot follows the tier curve and damage stats with no extra rule |
| **Which hit** | The hit that applied the stack: a weapon hit, a zone or aura tick, a summon or deployable attack, a chain jump. Reaction spreads (Combust's burn, Conduct's corrode jumps) **and reaction patches (Frostbite's corrode)** snapshot from the **triggering** hit and belong to the triggering player |
| **No hit damage** | A source that applies a damaging status with no hit damage of its own must set `statusDamage` in its data (lint). Reaction products are covered by the triggering-hit rule above, so they need none. **Frostbite patch** (Proposed): the triggering hit's after-step-4 damage is stored on the patch at creation; every corrode stack a patch tick applies uses it as its snapshot, owned by the triggering player. No other source in the slice |
| **Corrode** | Same model: `dotFraction` 0.04 (0.03–0.05) (assumption; replaces flat 1.5/s; balance confirms). Corrode's main job is shred (§4.9) |
| **Credit** | Unchanged (§3.1): the owner of the stacks that dealt the most damage in the killing tick; ties go to the newest stack |

### 4.7 Stacks at the cap (Proposed, G04)
| Status kind | A new application on a full slot (`maxStacks`) |
|---|---|
| **Damaging** (has `dotFraction`: burn, corrode) | Refreshes the shared duration. Each new stack **replaces the weakest stack** if its snapshot is **strictly** stronger (equal weakest: the oldest goes); the replaced stack's owner becomes the new applier. Otherwise it only refreshes |
| **Non-damaging** (chill, jolt) | Refresh only; stack owners don't change (the freeze "causer" and "ally applied" checks read them) |

So 4 players on one target can never exceed 5 stacks, and a stronger hit (higher tier, a teammate's bigger weapon) upgrades the DoT instead of being wasted. Shred is per stack count, not strength, so a full corrode slot shreds the same whoever owns it.

### 4.8 Which reaction fires (Proposed, G01)
Statuses can coexist without reacting (chill below `freezeAt` + jolt; any pair whose type was on cooldown), so one application can match more than one reaction. **One application triggers at most one reaction.**

1. **Candidates:** every reaction between the applied element and a status the enemy holds. Shatter is a candidate only if the enemy is frozen (or Frosted), or if this application starts a freeze while jolt is held (§4.4).
2. **Pick** the candidate with the lowest `priority` (a data field on each `reactions` row; ties by registry order) whose type isn't on cooldown for this target.
3. **Fire it:** it consumes both statuses (§4.1); the applied element adds no stacks. The third status stays.
4. **None available** (all on cooldown, or no candidate): the application just adds its stacks (which may start a freeze).
5. Reactions are only checked **on application**. Two statuses that already coexist never react on their own when a cooldown or lockout ends.

| Priority | Reaction | Why this order |
|---|---|---|
| 1 | Shatter | only possible in the short frozen window, and the freeze is lost if another reaction consumes chill first |
| 2 | Overload | the answer to shields and dangerous casters; utility first |
| 3 | Combust | the pack clear |
| 4 | Thermal shock | debuff (armor break) |
| 5 | Conduct | debuff spread |
| 6 | Frostbite | lingering zone |

Examples: chill 3 + jolt, then a Thermal hit → **Overload** (chill 3 stays). Burn + corrode with Combust on cooldown, then a Cryo hit → **Thermal shock** (corrode stays). A 5th element (rule 9) adds its reaction rows with a `priority`; no code change.

### 4.9 Reaction and status numbers (Proposed, G22; ranges for balance-analyst)
Data holds the values (`reactions` and `statuses` rows). Reaction damage = `damageFraction` × the triggering hit after step 4, then steps 6–8; triggering player's stats; no crit (§4.2). Every follow-up below is depth +1 from the reaction, coefficient ×0.5, `canReact: false`.

| Row | Data (proposal; range) | Intent |
|---|---|---|
| **Shatter** | `damageFraction` 2.0 (1.5–2.5), single target; ends the freeze, starts the lockout; bosses ×0.5 and 2 s cooldown (§7.1) | the big payoff for setting up a freeze |
| **Combust** | `damageFraction` 0.8 (0.6–1.0) to every enemy within `radius` 2.5 u (2–3), target included; `spreadStacks` 1 burn on each enemy hit; per-victim blast cap (§4.3) | pack clear |
| **Thermal shock** | `damageFraction` **1.0 (0.8–1.2)** (was 0.5; §4.10.5, 2026-11-24); armor break: an instance debuff of −5 flat armor (4–6) for 240 f (180–300), shred pool, strongest only, floor 0 (§2.2) | anti-armor |
| **Conduct** | `damageFraction` 0.4 (0.3–0.6) on the target; corrode jumps to `jumps` 3 (2–4) nearest enemies within 3 u (2.5–3.5), **jolted enemies first, then any** (it works with no jolt chain); `spreadStacks` 2 corrode, no jump damage | spreads shred through a pack |
| **Overload** | `damageFraction` 0.7 (0.5–1.0) to enemies within `radius` 2 u (1.5–2.5); stun 45 f (30–60; elites ×0.5, bosses none); full shield strip on every enemy hit (boss's own shield 50%, §7.1) | answer to shields |
| **Frostbite** | `damageFraction` 0.3 (0.2–0.4) on the target; friendly patch at the target, `radius` 2 u (1.5–2.5), 240 f (180–300). Enemies inside: −25% move (−20 to −30%, into the speed pool, §2.1) and 1 corrode per patch tick (entry + every 30 f; ticks per §4.3), snapshot = the triggering hit stored on the patch (§4.6). Cap **2 patches per player** (the oldest ends). Never affects players | area denial |
| **Jolt chain** (`status-logic/chain`) | `jumps` **2** (1–2), `radius` 2.5 u (2.5–3), `damageShare` **0.3** (0.3–0.4) of the hit after step 4 (was 1 × 0.4; §4.10.5, 2026-11-24); applies 1 jolt; nearest first, ties by entity ID | Shock's reach; never Shatters (`canReact: false`) |
| **Corrode** | `armorShredPerStack` 2 (2–3) into the shred pool, floor 0; DoT per §4.6; **`vulnerabilityPerStack` 0.03 (0.02–0.04)** into the vulnerability pool (new, §4.10.5, 2026-11-24) | Toxic's verb **Weaken**: works on every enemy and boss, and the whole team cashes in; shred stays for armor |
| **Chill** | `slowPerStack` **0.10 (0.08–0.12)** (was 0.07; §4.10.5, 2026-11-24) into the speed pool; `freezeAt` 5, `freezeFrames` 60, `refreezeMinFrames` 90 (§4.4) | 4 stacks during lockout = −40%: visible, still above the 0.5× floor |
| **Burn** | `dotFraction` 0.10 (§4.6), `maxStacks` 5, 180 f, 10 ticks/s | follows the hit, not a flat add |

Balance check: low-damage triggers (Tesla arc, Cattle Prod, fallback shots) made small reactions (M3 C13: 2–12 damage). **Superseded 2026-11-24:** root triggers now get a base floor (§4.10.5); `/balance-pass` confirms the floor against the Spore + Incinerator loop (S-1, §4.12) and the dual-element Evolved weapons (§4.10.9).

### 4.10 Elements pass 1 (old §16; N1 Issue 24; M3 C13 / F24)
Status: **Approved (user, 2026-12-10)** · Last updated: **2026-12-10** · Owner: systems-designer (combat-designer co-owns the weapon side in `weapons.md` "Element identity"). Old §16.*n* = §4.10.*n*.

2026-12-10: Q-177 decided (b): Synapse Relay drops its jump add for more radius and damage share (§4.10.8, §4.10.9, §4.10.10; `content/mutations/synapse-relay.md`).

Answers the 2026-11-13 combat-designer note (Review notes) and Issue 24 ("per-element impact sparks, a reaction readout and a first-element hint"). Elements, statuses, reactions and hints stay **data registries** (rule 9): a 5th element is still one `elements` row + one `statuses` row + its reaction rows + presentation rows, with no code edit. **No new tags, triggers or stats.**

#### 4.10.1 What M3 found (F24: "Elements need a little more fleshing out to feel more intuitive/useful")
| # | What players couldn't read or use | Cause | State on `n1` (2026-11-24) |
|---|---|---|---|
| P1 | Which elements an enemy holds | crowd shader **averages** status colours (burn + corrode = olive); model enemies show only the **strongest** status (`WorldView.Vfx.cs` `SetStatusLook`) | open |
| P2 | That an element landed at all | every hit flashes the same; per-status cues exist (`feedback.json` `status/*`) but no per-element impact visual | open |
| P3 | Which reaction happened | one generic ring and cue | **fixed since M3**: per-reaction shapes (M6 B5 r2, `presentation/reactions/*`), cues (`reaction/*`), name popup and reaction numbers |
| P4 | Why reactions matter | payoff = fraction × triggering hit, so fast or zone triggers make 2–12 damage | open → §4.10.5 floor |
| P5 | What Cryo and Toxic do | chill −7%/stack is invisible; corrode and Thermal shock only touch armor, which is rare in Biome 1 (Brute, Sentry, armored elites) | open → §4.10.5 |
| P6 | What an element *is* on a card | glyph only, no verb; Help says cross-player reactions "come in a later build" (wrong: the sim reacts on any owner's stacks, §4.1) | open → F1, F8 |
| P7 | How to react in solo | a reaction needs two element sources; nothing points there | open → §4.10.6 |
| P8 | That two players made a combo | the readout doesn't say who contributed | open → §4.10.4 |

#### 4.10.2 Fix list (pass 1)
| Fix | What | Owner of the look / data (build: Issue 24 unless noted) | Solves |
|---|---|---|---|
| F1 **Verbs** | One verb per element: Thermal **Burn**, Cryo **Freeze**, Shock **Chain**, Toxic **Weaken**. `elements.json` gains `verb` and `blurb` (string keys, Q-167); cards and Help show glyph + verb ("Thermal · Burn") | systems (data), ui-ux (cards) | P5, P6 |
| F2 **Impact sparks** | A per-element spark on every hit that adds stacks (§4.10.3) | art-director, audio-designer | P2 |
| F3 **Layered statuses** | Every held status visible at once, by shape and region, never averaged (§4.10.3) | art-director | P1 |
| F4 **Reaction readout** | Shape + cue (built) + name popup in the trigger's colour + ally-combo pips (§4.10.4) | combat (popup budget), ui-ux, art, audio | P3, P8 |
| F5 **Numbers** | Chill, jolt, corrode Weaken, Thermal shock, reaction base floor (§4.10.5) | systems + balance-analyst | P4, P5 |
| F6 **Solo access** | Shop affinity counts a second element as a match (§4.10.6) | systems + balance-analyst | P7 |
| F7 **Hints** | "First element" in Issue 24; the rest with the N2 hint system (§4.10.7) | ui-ux (`hints.json`) | P6, P7 |
| F8 **Help fix** | `presentation/help.json` Reactions line: "Two different elements on one enemy react, using up both statuses, **whoever applied them**: teammates' elements react with yours." | main session / ui-ux | P6 |

#### 4.10.3 Element readability (asks, by element)
**Rules**
- **One shape and one motion per element**, the same on its projectile core (built, B5 r1), its impact spark (new) and its status look. Hue is the fourth cue, so it holds in greyscale and in the CVD modes (Issue 24 acceptance: identifiable by shape alone in a greyscale 4P screenshot).
- **Impact spark:** on every hit that **adds stacks** (so `statusEvery` throttles sparks too; aimed fallback shots spark, §4.3). Size steps with the target's stacks after the hit: 1–2 / 3–4 / 5 (R2). Throttle per enemy per element ≥ **6 f** apart (4–10); screen cap ~**32** at 4P (assumption; art budget), oldest dropped. Must pass the flash lint; 60% under flash reduction.
- **Layered statuses (R1):** each held status sits on its **own body region or motion**, so 2–3 at once stay separate. The crowd shader gets 4 channels (stacks ÷ max per element; chill 1.0 = frozen) instead of one averaged tint; model enemies show all held looks, not the strongest.
- **"Primed" = two looks visible.** No extra "will react" marker (assumption: keeps 4P quiet).
- **No owner colour on statuses.** One look per element at 1–4P; who contributed shows only in the reaction readout (§4.10.4).

| Element | Verb | Shape (core = spark) | On the enemy (steps at 1 / 3 / 5 stacks) | Spark | Sound asks (audio-designer) |
|---|---|---|---|---|---|
| Thermal | Burn | flickering teardrop | flames climb from the feet; taller per step | 2–3 upward tongues | `status/burn` crackle (exists); check it survives 4P voice caps |
| Cryo | Freeze | hex shard, glint | frost on the top faces; ice shell when frozen; bosses: full frost + rim (Frosted) | 6-point shard pop | glassy tick (exists); `frozen` crunch (exists) must be the loudest Cryo sound |
| Shock | Chain | zigzag bolt, 8 Hz strobe (steady under flash reduction) | yellow strobe + jitter; the chain arcs themselves | forked zigzag | dry snap; chain jumps share one voice |
| Toxic | Weaken | wobbling droplet cluster | darkened body, green drips; darker per step | 3-drop splat falling | wet hiss (exists) |

Status cues stay below reaction cues in priority (`feedback.json` groups).

#### 4.10.4 Reaction clarity
**What triggers (unchanged rules, stated for players and Help):**
- A **root** hit applies element B to an enemy already holding A → the A+B reaction (§4.3, §4.8). One reaction per application; both statuses are used up.
- **No reaction** when: that type fired on this enemy in the last 0.5 s (B just stacks); the source is a DoT tick, chain jump, spread or patch tick (Volt 3 lets chain hits react); Shatter without a freeze (chill below 5, or the re-freeze lockout); a boss's 2 s Shatter cooldown.
- No "fizzle" feedback for a blocked reaction (assumption: noise at 4P).

| Reaction | Needs | Player line (`help.json` `reactionText`) | You see (built) | You hear (built) | `damageFraction` |
|---|---|---|---|---|---|
| Shatter | a **frozen** enemy + Shock | big single hit; ends the freeze | angular shards | glass | 2.0 |
| Overload | Thermal + Shock | blast that stuns and strips shields | double hex EMP ring | electric boom | 0.7 area |
| Combust | Thermal + Toxic | explosion that spreads Burn | round fire blast + ring | whump | 0.8 area |
| Thermal shock | Thermal + Cryo | burst that cracks armor | floor crack, falling plates | hiss + crack | **1.0** (was 0.5) |
| Conduct | Shock + Toxic | Corrode jumps to 3 nearby | jagged chain lines | hopping zaps | 0.4 |
| Frostbite | Cryo + Toxic | slowing acid-ice patch | soft bloom + friendly patch | icy crunch | 0.3 + patch |

**Readout of one reaction** (in this order of importance):
1. Shape and cue (built, one per reaction ID).
2. Name popup (`combat-and-controls.md` feel budget: 36 f, repeats merge into "×N", ≤ 4 on screen), **outlined in the triggering player's colour**.
3. Reaction damage number at 1.3× in the pair's colours (R4).
4. **Ally combo** (2P+, new): if any consumed stack belongs to another player (the existing "ally applied the first element" check, `coop.md`), the popup adds the contributors' colour pips ("SHATTER ●●") and the cue adds a short `reaction/combo` layer, ≤ 1 per 20 f (assumption). Sim: the Reaction event gains a bitmask of the consumed stacks' owners (presentation only; no rule reads it).
5. Credit unchanged: the triggering player (§4.2, §3.1).

#### 4.10.5 Number changes (data; ranges and intent for balance-analyst)
| Row | File / key | Was | Proposal (range) | Intent |
|---|---|---|---|---|
| Chill slow | `statuses.json` `status/chill` `slowPerStack` | 0.07 | **0.10** (0.08–0.12) | see the slow: 4 stacks in lockout = −40%; floor 0.5× and boss −30% unchanged |
| Jolt chain | `status/jolt` `logic.jumps` / `logic.damageShare` | 1 / 0.4 | **2 / 0.3** (1–2 / 0.3–0.4) | two arcs read as "chain"; pack total 0.4 → 0.6 of the hit, lone target unchanged |
| Corrode Weaken | `status/corrode` **`vulnerabilityPerStack`** (new field) | — | **0.03** (0.02–0.04) | a Toxic verb on every enemy and boss; a team element |
| Thermal shock | `reactions.json` `reaction/thermal-shock` `damageFraction` | 0.5 | **1.0** (0.8–1.2) | the armor break is invisible on 0-armor enemies, so the burst is the payoff; still half of Shatter |
| Reaction base floor | `reactions.json` top-level **`reactionBaseFloor`** (new) | — | **10** (6–12) | a reaction from any root trigger is worth noticing (T1 Shatter ≥ 20, Combust ≥ 8 per victim) |

Unchanged: Shatter, Combust, Overload, Conduct, Frostbite, burn, `freezeAt`, lockout, the 0.5 s cooldown, the per-victim blast cap.

**`vulnerabilityPerStack` rules** (any slot-status row may use it):
- Adds stacks × value to the enemy's vulnerability pool (§2.2, cap +60%), read at step 6 at hit and tick time (DoT ticks, reaction damage and follow-ups included).
- Slot stacking: 5 stacks max across all players, so 1–4 Toxic players give at most +15%.
- Full on elites and bosses (no resist flag, like mark and Brittle). It is a multiplier, so it never takes kill credit.
- Build note: the pool reads a flat per-status `vulnerability` today (`World.Vulnerability`); per-stack is one code change, then data.

**Reaction base floor rules:**
- **Base** = max(the triggering hit after step 4, `reactionBaseFloor` × tier factor).
- **Tier factor** = `combat.json` `tierDamage[tier − 1]` of the triggering weapon (1.0 / 1.5 / 2.2 / 3.0). Evolved E*n* uses `tierDamage[n]` (E1 1.5, E2 2.2, E3 3.0), matching "E*n* ≈ T*n*+1" (`progression.md` §4.1). A trigger with no weapon (a mutation zone, e.g. Frost Treads) uses T1 (assumption).
- **Not scaled by steps 2–4:** it's a readability floor, not a new scaling source. `stat/reaction-damage`, Neural 3, boss ×0.5 and steps 6–8 apply after it, as now.
- **One base for the whole reaction:** damage, the snapshots it seeds (Combust burn spread, Conduct corrode, Frostbite patch; §4.6) and the `on-reaction` payload amount (§3.2). Nothing reads that amount yet.
- **Root triggers only.** A follow-up application that may react (Volt 3 chain hits) uses its raw hit, with no floor (guard, §4.10.9).

#### 4.10.6 Co-op and solo (1–4P)
| Topic | 1P | 2P | 3–4P |
|---|---|---|---|
| Route to a reaction | two of your own sources: two element weapons, a fill (Coolant, Galvanic, Cryo Failure) on element-less weapons, or a dual-element Evolved | + a partner's element (the main route) | same; most enemies in a fight hold 1–3 statuses |
| Readability load | low | statuses from two players share one look per element | highest: impact-spark throttle and screen cap, popup merge (×N, ≤ 4), combo cue throttle (§4.10.3, §4.10.4) |
| Reaction rate | bounded by your own two sources | per type per target 0.5 s, shared | same cap, so more players means more types, not more of one |
| Ally combo mark | never | yes | yes; pips show up to 3 allies |
| Weaken | +15% max | +15% max (slot cap), shared by the team | same; the +60% pool cap is reached more often with mark and Brittle (intended ceiling) |
| Credit | you | the triggering player | same |
| Hints | per player, once per profile | per player, own panel, never pauses | same |

**Solo access (F6):** `shop.json` `affinity.match` gains **`affinity/element-complement`** (a match plug-in by ID, like `affinity/held-copy`): a weapon card whose element differs from the player's held element counts as an affinity match **while the player holds exactly one distinct element** (0 or 2+ elements: no effect). Bounded by the existing `targetShare` 0.4 and `maxMultiplier` 4. Per player, so it applies at every player count. Balance-analyst checks it doesn't push element weapons above ~50% of early offers (assumption).

#### 4.10.7 What the "first element" hint (Q-168) covers
Q-168 (b) decided contextual hints per player, once per profile, never pausing the team, in N2 (`hints.json`, ui-ux). Issue 24 adds **H1 only**: its `hints.json` row and trigger, with a minimal display in the player's own panel; the N2 hint system takes over the same row. Text uses string keys (Q-167); `{…}` fields come from the registries, so a new element needs no hint edit.

| Hint | Trigger (per player, once per profile) | Draft text | When |
|---|---|---|---|
| H1 first element | first time a weapon you hold applies an element status (native or filled) | "{glyph} {Element} · {Verb}. Two elements on one enemy react." (shortened 2026-12-22: the longer line was cut off in the panel) | **Issue 24** |
| H2 first reaction | first reaction you trigger | "{Reaction}! {reactionText}" | N2 |
| H3 first combo (2P+) | first reaction you trigger that consumes an ally's stacks | "Combo! Your element reacted with {Pn}'s." | N2 |
| H4 one element | a break from W2 on, you hold exactly 1 element and triggered 0 reactions this run | "Reactions need a second element: look for a card with another element, or an element serum." | N2 |
| H5 first freeze | first freeze you cause | "Frozen: it can't attack. Hit it with Shock to Shatter." | N2 |

The hints don't replace F2–F4: the greyscale test is judged with hints off. The Training Cell (N5) can later stage one of each reaction.

#### 4.10.8 Matrix rows (Elements pass 1)
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| corrode `vulnerabilityPerStack` | vulnerability pool (mark, Brittle, Cryo 3, boss windows) | Weaken adds stacks × 0.03 | additive in the pool | +60% pool cap; 5-stack slot across players | Proposed 2026-11-24 |
| corrode Weaken | hits, DoT ticks, reaction damage, follow-ups | applies at step 6 to every damage instance, its own DoT included | multiplicative (step 6) | pool cap | Proposed |
| corrode Weaken | `enemy:elite`, `enemy:boss` | full | — | pool cap | Proposed |
| reaction base floor | triggering root hit | base = max(hit after step 4, floor × tier factor) | max | root only | Proposed |
| reaction base floor | `stat/reaction-damage`, Neural 3, boss Shatter ×0.5, steps 6–8 | applied after the floor | multiplicative | per-victim cap, 0.5 s per type | Proposed |
| reaction base floor | Combust burn spread, Conduct corrode, Frostbite patch, `on-reaction` payload | use the floored base | override | §4.6 snapshot rules | Proposed |
| reaction base floor | Volt 3 chain-hit reactions | no floor (raw hit) | — | — | Proposed |
| reaction base floor | Evolved level; weaponless trigger | E*n* → `tierDamage[n]`; no weapon → T1 | lookup | — | Proposed (assumption: weaponless) |
| jolt `jumps` 2 | `stat/chain-jumps` (Volt 2 only, since Q-177 (b)) | flat add: 2 + 1 = 3 | additive | 3 total (depth); nothing wasted today | Proposed |
| jolt `damageShare` 0.3, `radius` 2.5 | Synapse Relay `chain-damage` +0.7, `chain-radius` +1.5 (Q-177 (b), 2026-12-10) | flat adds → share 1.0, radius 4.0 u | additive | share clamp 1.0 (the add moves with jolt's share); radius stat max 5 | Proposed (numbers: balance) |
| jolt `jumps` 2 | Conduct (jolted first) | more jolted targets for Conduct's corrode jumps | — | Conduct `jumps` 3 | Proposed |
| chill 0.10 | enemy speed pool (Frostbite −25%, haste, difficulty) | additive | additive | ≥ 0.5× base; boss chill part ≥ −30% | Proposed |
| impact spark | `statusEvery`, `statusStacks`, fallback shots | a spark only on hits that add stacks; fallback shots spark | presentation | ≥ 6 f per enemy per element; screen cap | Proposed |
| reaction readout | consumed-stack owners | combo pips + `reaction/combo` layer when an ally's stack was used | presentation | popup merge; ≤ 1 combo cue per 20 f | Proposed |
| `affinity/element-complement` | shop affinity | a different-element weapon counts as a match while you hold exactly 1 element | affinity rules | `targetShare`, `maxMultiplier` | Proposed |
| `steer/no-room` · `steer/helps-nothing` | shop steering (Q-183) | a weapon with no place (slots full; no combine, feed or fuse) or an item that helps none of your weapons is less likely, never gone | multiplies affinity; also steers tiers, the explore card, pity and the item share | `steer.rules[].weight` | Built 2026-12-22 |
| element hints (H1–H5) | co-op | per player, once per profile, own panel | — | ≤ 1 hint per panel at a time | Proposed |

#### 4.10.9 Degenerate builds (Elements pass 1)
| Build | Why it's dangerous | Limit |
|---|---|---|
| Floor × fast zone triggers (Spore Pod cloud + Incinerator, S-1) | every 4.5-damage tick now Combusts at the floor: T4 0.8 × 30 = 24 per victim, ≤ 2/s, plus burn spreads snapshotting 30 | per-victim blast cap, 0.5 s per type, non-reacting spreads, floor not scaled by steps 2–4. Balance re-runs S-1; if over band: floor 6–8, or floor on weapon hits only (not zone ticks) |
| Floor × Volt 3 chains on frozen packs | each 0.3-share chain hit would Shatter at a T4 floor (60) | root triggers only: chain-hit reactions use the raw hit |
| Dual-element Evolved self-react (Napalm Lance, Cryoflare Beacon, Shatter Baton) | the floor lifts every self-reaction | alternation / split by part, 0.5 s per type; balance checks each stays inside the Evolved band (§5.2) |
| Team Weaken + mark + Brittle on a boss at 4P | +60% all fight | the cap was already reachable (mark + Brittle + Overheat); Weaken only makes it easier. Difficulty checks 4P boss time-to-kill |
| Shock 2 jumps on Tesla Coil (3–5 arcs) | up to 10 chain hits per pulse | 0.3 share, chain hits don't react, 3-jump cap; balance re-checks Tesla's T4 pack ≤ 3.6× T1 (`weapons.md`) |
| Chill 0.10 + Frostbite + Cryo Failure | packs held at the 0.5× floor | speed floor, ≤ 50% freeze uptime, boss −30%. Accepted as Cryo's identity |
| *Dead stack (the opposite risk):* base 2 jumps + Volt 2 + Synapse Relay = 4 | the 3-jump cap wastes one: Relay or Volt 2 loses its jump | **Resolved 2026-12-10, Q-177 (b):** Relay drops its jump add for a bigger radius (+1.5 u) and share (+0.7), so base 2 + Volt 2 = 3 exactly. Rule kept: a new `chain-jumps` source needs a cap check first |
| Tesla Coil T4 + Volt 2 + Synapse Relay (Q-177 (b)) | 3 jumps, 15 chain hits per pulse, and at share 1.0 every jump hits as hard as its arc: ≈ 2.8× the pack output without Relay | depth 3, proc coeff ×0.5/jump, jolt only without Volt 3, share clamp 1.0. **Balance check:** Tesla T4 pack band, S-4 re-run at share 1.0; if over, share add 0.6 (share 0.9) |

#### 4.10.10 New things data needs (summary for the build)
| Kind | IDs |
|---|---|
| Registry fields | `elements.json` `verb`, `blurb`; `statuses.json` `vulnerabilityPerStack`; `reactions.json` `reactionBaseFloor` |
| Changed values | `status/chill` `slowPerStack`; `status/jolt` `logic.jumps`, `logic.damageShare`; `reaction/thermal-shock` `damageFraction` (§4.10.5) |
| Plug-ins | `affinity/element-complement` in `shop.json` `affinity.match` |
| Presentation | `presentation/elements/*.json` impact spark fields (art names them); `feedback.json` `reaction/combo`; `help.json` Reactions line (F8); `hints.json` H1 (Issue 24), H2–H5 (N2) |
| Sim events | Reaction event: consumed-stack owner bitmask |
| Lints | `vulnerabilityPerStack ≥ 0`; `reactionBaseFloor ≥ 0`; every element row has `verb` and `blurb` |
| Tags, triggers, stats | none |

**Synapse Relay data (2026-12-10, Q-177 (b)).** File `game/content/base/mutations/synapse-relay.json`. Land it in the **same change** as `status/jolt` `logic.jumps` 2 / `logic.damageShare` 0.3, never before (Relay would lose its jumps while jolt still has 1).
| Key | Now | Issue 24 | Range (balance) |
|---|---|---|---|
| `modifiers[]` entry `stat/chain-jumps` (`flat`, 2) | present | **remove the entry** (not value 0) | — |
| `modifiers[]` entry `stat/chain-radius` `value` | 1.0 | **1.5** | 1.25–2.0 |
| `modifiers[]` entry `stat/chain-damage` `value` | 0.6 | **0.7** | 0.6–0.7; jolt `damageShare` + this ≤ 1.0 |
| `description` | "Your jolt chains jump to 2 more enemies, reach further and hit much harder." | "Your jolt chains reach much further and barely weaken as they jump." | — |
| `notes` | "...(Approved 2026-11-05)." | add "; revised 2026-12-10 per Q-177 (b)" | — |
- Unchanged: `registries/stats.json` `stat/chain-jumps` stays (Volt 2 reads it), `strains/volt.json`.
- Tests: `PendingPieceTests.SynapseRelay_AndVoltSets_RaiseChainStats` expects Relay jumps 2 → Relay gives 0 jumps, radius 1.5, damage 0.7; Volt 2 gives 1. `MoreChainJumps_MeansMoreChainHits` uses Relay as the jump source → use the Volt 2 set instead, and add a Relay test on chain reach and damage. `game/fixtures/m6/` copies are frozen M6 fixtures (assumption: leave them).

### 4.11 Matrix rows: statuses and reactions
Elements pass 1 rows: §4.10.8.

| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| dual-element weapon | reactions | Can self-react | trigger | alternation + 0.5 s per-type cooldown | Proposed |
| reaction | statuses | Consumes both | consume | — | Proposed |
| reaction cooldown | cross-player hits | Shared per target per reaction type | gate | 0.5 s | Proposed |
| Volt strain 3 | chain hits | Chain hits can react | trigger | each jump depth +1; reaction cooldown | Proposed |
| `element:` hit (native or filled) | enemy status slot | Applies the element's registry status (§4.3) | trigger (deterministic) | coeff > 0 gates, never scales; `statusStacks` + flat bonuses clamped to `maxStacks`; `statusEvery` throttle; no DoT ticks, reactions or enemy-on-player hits | Proposed |
| explicit `verb/apply-status` | the hit's own element status | Duplicate of §4.3 | — | lint error | Proposed |
| chill stacks | freeze | Freeze at `freezeAt` | trigger | §4.4; elites ×0.5 duration | Proposed |
| freeze end (thaw or consumed) | re-freeze | Lockout `max(90–120 f, last freeze length)` | gate | freeze uptime ≤ 50% per enemy | Proposed |
| Shock | frozen enemy | Shatter needs frozen (or Frosted on bosses) | trigger | lockout; 0.5 s per-type cooldown (2 s on bosses) | Proposed |
| freeze-duration sources | each other | One additive pool per causing player | additive | +100% | Proposed |
| frozen enemy | player movement | Doesn't block players | override | stops Cryo walling the team at the camera edge | Proposed (combat, `crawler.md`) |
| Toxic zone tick + Thermal | Combust loop across ticks | Re-corrode → Combust each tick | trigger | 0.5 s per target, consumes both, spread burn doesn't react, ≤ 1 Combust blast per victim per 0.5 s, zone caps (3 per copy); sim test S-1 | Accepted, watch |
| follow-up status applications (chains, reaction and on-death spreads) | reactions | Apply status, don't react | gate | Volt strain 3 lifts it for chains | Proposed |
| reaction explosions | each victim | ≤ 1 blast per reaction type per 0.5 s | cap | shared across players | Proposed |
| Volt strain 2 "+1 chain jump" | `effect:aura` Shock (Tesla Coil) | +1 jump on jolt chains its arcs start, **not** +1 arc | additive | depth 3 | Proposed (M2 spec confirms) |
| `status/shield` | damage formula | Absorbs after the clamp (step 8), all damage kinds | override | max 80, no regen, 300 f re-shield lockout | Proposed |
| `status/shield` | statuses, `on-hit`, pierce | Pass through: hits still land | — | — | Proposed |
| Overload | `status/shield` | Full strip on hit enemies; on a projector: collapses all its bubbles | override | bosses' own shields 25–50% | Proposed |
| 2 Shield projectors | one enemy | One bubble per enemy | max 1 | second projector skips shielded | Proposed |
| one status application | 2+ held statuses | At most one reaction: lowest `priority` not on cooldown (§4.8) | override | reactions checked on application only | Proposed (G01) |
| damaging slot status (burn, corrode) | applying hit | Per-stack DPS = `dotFraction` × hit after step 4, snapshot (§4.6) | per formula | no crit, no min-1, cap 5 | Proposed (G03) |
| new application | full slot | Damaging: replaces the weakest stack if strictly stronger; others refresh only (§4.7) | override | `maxStacks` | Proposed (G04) |
| Frostbite patch tick | reactions | Root zone tick, coeff 0, `canReact: false` (§4.3) | gate | 2 patches per player | Proposed (G22) |
| Frostbite patch corrode | triggering hit | Snapshot = triggering hit after step 4, stored on the patch; triggering player owns the stacks (§4.6) | per formula | corrode cap 5, §4.7 | Proposed |
| `verb/apply-status` *maxActiveTargets* (M4) | Spotter Lens, Flare Pistol, Cryoflare Beacon | A landed application moves the key's instance to the new target. Stronger existing mark: doesn't land, old stays. Equal: refresh, becomes yours. Same tick, several: last in hit order. Non-enemy targets and `state/immune`: never. Source gone or owner out: runs to expiry (G18) | override | per owner + source key | Proposed (pending build) |

### 4.12 Degenerate builds: statuses and reactions
Elements pass 1 builds: §4.10.9. Sim tests S-1, S-2 and S-4 are defined here (S-3: §3.5).

| Build | Why it's dangerous | Limit |
|---|---|---|
| Dual-element hybrid Evolved + Volt 3 + Pyro 2 in a 4P crowd | reaction → chain → on-death spread every tick | alternation, per-type cooldown, depth 3, budget |
| **Slice (M1):** Cryo Failure fill (SMG, Saw, Drones, Railgun) + any Shock weapon (Tesla Coil, Cattle Prod) | 12+ chill stacks/s → permanent freeze, Shatter on every target | **re-freeze lockout** (uptime ≤ 50%, no Shatter during lockout), Shatter consumes, 0.5 s cooldown, chain hits don't react, −damage, bosses Frosted ×0.5 + 2 s cooldown. Sim test S-2 |
| 2–4 Cryo Failures (or + Cryo Mine Layers) in co-op | team-wide freeze lock | lockout is global and shared across players; freeze-duration pool +100% clamp. S-2 |
| Spore Pod (or Acid pools) + Thermal (Incinerator, Flare) in a 4P, 300-enemy pack | every zone tick is a new root → Combust loop that never hits the depth limit | per-target Combust cooldown (≤ 2/s per target), consumes both, **spread burn doesn't react**, **≤ 1 Combust blast per victim per 0.5 s**, 3 zones per copy, 2,000/tick budget. **S-1:** 4 bots, 300 packed Crawlers, 2 Spore + Incinerator + Flare each, 60 s → pass if no carry-over > 1 tick, ≤ 2 Combusts/s/target, sim tick in budget |
| **M2:** Galvanic Bone Saw (or Coilgun / Shatter Baton) + Volt-line 3 + Synapse Relay + a Cryo ally, packed 4P wave | every Shock hit starts a 3-jump chain that can Shatter | chain coeff ×0.5 per jump, depth 3 (max 3 jumps), Shatter cd 0.5 s, lockout, blast cap, 2,000/tick. **S-4:** 4 bots, 300 Crawlers, 1 Cryo Failure + 3 Galvanic Saw/Volt 3/Relay players, 60 s → pass if no carry-over > 1 tick, ≤ 2 Shatters/s/target |

## 5. Weapons, aiming, fusion and summons

### 5.1 Hybrid weapons (old §5.3)
`mode:hybrid` counts as both `mode:auto` and `mode:aimed`. Numeric mode-filtered effects apply at **50%**. Non-numeric ones apply on every other eligible event (deterministic alternation) unless the mutation spec gives a hybrid value. Balance to confirm. TBD: where the auto half fires while aiming (combat-designer).

### 5.2 Evolved weapons: tag budget, power target, dual-element parts (old §5.4)
Max 2 `family:`, 2 `element:`, 2 `delivery:`, 1 `mode:`, plus `effect:pierce` if the recipe grants it (proposal). Anything wider needs a balance-analyst sign-off in the recipe spec. `effect:status` (the lint marker for an explicit extra status, e.g. Cryoflare Beacon's mark) sits outside the budget (M2 clarification); no slice mutation filters on it. Slice budgets: `docs/design/content/evolved/` (Cryoflare Beacon is exactly at the limit).

**Evolved power target** (M2, all recipes; **revised 2026-11-13, Q-109**): the authored weapon data is the **E3** reference, per-wave eDPS ≈ **1.3–1.5× the stronger parent at T4**, in one slot. Lower levels scale by the generic `combat.json` `evolved.tierDamage` (proposal E1 0.5, E2 0.73), so **E*n* ≈ 1.25–1.4× the stronger parent at T(*n*+1)** (`progression.md` §4.1). "Independent of parent tier" is retired. Napalm Lance's own lower bound is stricter (≥ 1.3× the pair per slot, `napalm-lance.md`); it holds at every level because the E curve mirrors the base tier curve (balance confirms at E1 as well as E3).

**Dual-element parts** (M2): an Evolved weapon may split its two elements **by part** instead of alternating per hit (Shatter Baton: jabs Shock, slams Cryo; Cryoflare Beacon: flares Thermal, mines Cryo). Each hit still carries one element. A recipe may also restrict the fallback to one element (Napalm Lance: fallback Toxic only), so a self-reaction needs hand aim.

### 5.3 Evolved levels and fusing from the shop (old §12.3; Q-109; Proposed 2026-11-13)
Specs: `progression.md` §2.1, §3.1a, §4.1–4.2. No new §1 tags, no new `trigger:` (old §12 covered Q-108 to Q-110 and debrief C3: §9.2, §6.2, §5.3, §11.2).
| Topic | Rule |
|---|---|
| **Data** | `combat.json` *evolved*: *tierDamage* [0.5, 0.73, 1.0], *levelPoints* [4, 8, 16], *pointsByTier* [1, 2, 4, 8]; `shop.json` *evolvedSellTierOffset* 1 (replaces *evolvedSellTier*), *fusionRefundShare* retired |
| **Formula** | The Evolved multiplier **replaces** the tier multiplier at §2 step 1 (base damage) for every damage source of the weapon: hybrid auto part, summons, deployables; DoT snapshots follow (§4.6). No new formula step |
| **Not a tag** | The level never changes the weapon's tags, so it can't widen what mutations it catches (tag budget §5.2 unchanged) |
| **Recursion** | None: feeding and fusing are break actions, not events |

### 5.4 Summons, deployables and dropping a weapon (old §5.6)
- **Cap: 6 summons per player** (proposal), shared by weapon, mutation and character sources.
- Summons from a weapon are kept first; mutation and character summons fill the rest. When full, a new spawn **refreshes the oldest** mutation/character summon instead.
- Owner out: summons act for a **5 s grace period**, then go **dormant** (hidden, inactive, untargetable) and return with the owner. Auras stop at once.
- Summons from a replaced implant despawn (`progression.md`).

**Stat inheritance (summons and deployables; Proposed, M1 registration)**
- Their attacks resolve through the owner's **live** stats, read at hit time (no snapshot): Damage %, flat damage, the family stat of the **source weapon's** family, crit, attack speed (summon fire rate, incl. Overclocked's heat bonus), element fills.
- Tag filters match the **source's own tags** (Attack Drone: `mode:auto`, `family:tech`, `delivery:summon`), never the owner's other weapons. Mutation/character summons use the tags in their data.
- The owner's `on-hit` / `on-kill` effects fire with the summon's or deployable's coefficient (§3).
- Owner-body stats never apply: move speed, max HP, armor, dodge, pickup range, Threat.
- **Overclocked heat:** a drone shot, an aura pulse, a pod lob and a mine **placed** are attack cycles: they build heat and stop during a vent. Zone ticks, mine bursts, chain jumps and reactions add none (`overclocked.md`, consistent). Rejects the Attack Drone proposal "drones don't heat": that would make drones the free Overclocked weapon. Which cycles count when nothing is hit: §5.5.

**Dropping a weapon** (Proposed, G24; console `drop weapon` now, selling in M2, Exchange pass in M5)
| Thing from that weapon | On drop |
|---|---|
| Summons (Attack Drone) | despawn at once (no grace; like a replaced implant's summons) |
| Auras (Tesla Coil) | stop at once |
| Placed deployables, zones (mines, clouds, pools) and applied DoT | **persist** until their lifetime or wave end, still credit the owner |
| Projectiles in flight | finish their flight |
| Fills and per-weapon state (stacks, charge, mark source) | gone with the weapon; marks it applied stay until expiry |

Persisting things are attributed by **owner + weapon ID**, never by slot index, so a new weapon in the freed slot never inherits credit, caps or throttle counters. The per-weapon deployable cap counts per weapon instance; the per-player cap of 8 still counts the orphans. In normal play weapons only leave between waves (shop, Exchange), when wave end has already cleared everything, so this only matters for debug and future mid-wave effects.

**Deployables (Proposed, M1 registration)**
- **Per-weapon cap:** data `deployableCap`, default **2** (`weapons.md`); Cryo Mine Layer **4** (its spec). **Per-player cap: 8** across all sources (proposal).
- **At either cap:** the player's oldest deployable runs its data `atCap` behaviour (`detonate` \| `fizzle`; Mine Layer: detonate in place, a root event).
- **Owner out:** placed deployables stay armed and keep working and crediting until their lifetime or wave end, like zones and DoT; no new ones. (Summons go dormant because they move and act; deployables are fixed and time-limited.)
- **Wave end:** despawn with no effect. Mines don't mark flow-field cells.

### 5.5 Self-disables and heat cycles (old §5.11; Proposed; G05, G06, G07)
| Topic | Rule |
|---|---|
| **Vent latch (G05)** | The vent is **latched** on the first tick heat reaches 100%. Nothing after that cancels it: a dash's heat shed, decay or a heat drop below 100% while it waits (for the 30 f warning to finish, or for a dash to end) doesn't undo it. It starts on the first tick both waits are over. So dashing at 100% delays a vent by at most one dash (10 f), never dodges it |
| **Which cycles heat (G06)** | A cycle that **fires** builds heat whatever it hits: shots (aimed shots at nothing included: that's the player's choice), lobs, swings at a target, drone shots, mine placements. A **continuous** cycle (a Bone Saw revolution, an aura pulse) builds heat **only if it hits ≥ 1 enemy**. An idle saw ring or a coil with no one in range is not a cycle, so the 60 f cool-down starts when the fight moves away |
| **Dash during a vent (G07)** | Full distance. The dash ignores the move-speed pool (`combat-and-controls.md` Dash), so the vent's −50% move never shortens it |
| **Self-disable lockout** | Unchanged: ≥ 30 f warning, ≤ 45 f, never starts during a dash, 300 f before the next (`combat-and-controls.md`) |

### 5.6 Matrix rows: weapons, aiming, fusion and summons
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| `mode:aimed` idle | auto targeting | Aimed falls back to auto at a penalty | override | ≈ −55% (proposal; balance) | Decided (Q-005), value proposed |
| `mode:aimed` (mouse) | fire button | Fires at cursor only while fire is held | override | — | Decided (Q-056) |
| **hand-aimed condition** (`when: aimed`, `if: aimed`, `triggerAimed`) (M4, G16) | every hit | Reads the hit's **origin flag**, set when the shot fires (stick past deadzone, 12 f grace, RT focus; mouse while fire held). Projectiles in flight, lobs, and the zones, pools and deployables they leave carry it; zone ticks inherit it. Never the owner's live aim state (G16) | gate | one flag per hit, so modifiers and effects agree; affects Neural 2/3, Focus Serum, Flare mark too | Proposed (build reads live state today) |
| `mode:hybrid` | mode-filtered mutations | Counts as both modes | ×0.5 each | §5.1 | Proposed |
| `effect:bridge` | `mode:hybrid` | A hybrid's hand-aimed hits **set** the bridge's focus for your other auto weapons; the hybrid's **own** auto part doesn't follow it (a bridge needs two different weapons) | — | — | Proposed (M2, `targeting-eye.md`) |
| dual-`family:` Evolved | family damage stats | Uses the higher stat | max, not sum | — | Proposed |
| dual-`family:` Evolved | family-filtered mutations | Catches both families' mutations | per formula | tag budget §5.2; recipe review | Risk: watch |
| Hypothermic / Ionized Serum | dual-element Evolved | Count fully (filter reads weapon tags) | additive | tag budget; recipe review | Proposed |
| fusion | parent tags | Result tags per recipe | per recipe | tag budget; balance reviews every recipe | Decided (Q-015) |
| fusion | per-weapon state | Kill counters, stacks, charge lost; Evolved starts fresh | override | — | Proposed |
| fusion | filled element | Counts as the parent's real element | per recipe | dual-element alternation | Proposed |
| fusion | a parent's **filled** element | Kept only where the recipe says "inherits parent X's element"; an explicit element list is authoritative (Coilgun lists `element:shock` → a Cryo-filled Railgun's Cryo is dropped) | per recipe | no self-Shattering Coilgun | Proposed |
| fusion (2026-11-13) | parent tiers | Points sum → start level, rest is progress; no refund | additive (points) | E3 | Proposed |
| parent copy | its Evolved weapon | Feed: adds points (any tier) | additive (points) | E3; overflow lost, shown | Proposed |
| Evolved level | damage | × *tierDamage*[E−1] at step 1, all parts | replaces tier ×  | — | Proposed |
| Evolved level | tags, mutation filters | None | — | not a tag | Proposed |
| shop weapon card | held recipe partner | Buy-fuse: price + fee, no slot; always confirms | — | both ≥ `fusionMinTier`; §6.1 ban on the result | Proposed |
| shop weapon card | held Evolved below E3 | Buy-feed: free, no slot | — | full loadout + one free outcome = automatic, else chooser | Proposed |
| Evolved weapon | another recipe | Never a parent | gate | — | Decided (Q-109) |
| Evolved weapon | sell, Exchange pass | Sells as tier E+1; pass keeps level and points | — | pass fee from sell value | Proposed |
| `stat/fusion-fee` (Recipe Scanner, special shop) | feeding | Fee only on the fuse; feeds are free | — | floor 25% | Proposed |
| special-shop recipe card | held Evolved below E3 | May be a feed card | — | one recipe card per shop | Proposed |
| Napalm Lance | its two elements | Alternate per pulse; fallback Toxic only | override | Combust cd 0.5 s; blast cap; ≥ 1.3× pair guard | Proposed |
| Shatter Baton, Cryoflare Beacon | their two elements | Split by part | override | per-type cd; lockout | Proposed |
| Cryoflare Beacon mark | its own mines | Mark detonates armed mines within 3 u (root) | trigger | deployable caps; 30 f arm | Proposed |
| Gunship Drone | parents' fills | Earliest-ranked fill baked as native | per recipe | 1 summon | Proposed |
| summon sources | summon count | Shared cap per player | cap | 6; refresh oldest | Proposed |
| summon / deployable | owner stats, mutations | Live owner stats; filters on the source's tags | per formula | §5.4 | Proposed |
| deployable count | caps | `deployableCap` per weapon (default 2, Mine Layer 4) + 8 per player | cap | `atCap` detonate/fizzle | Proposed |
| deployables, zones | owner out | Persist, work and credit until lifetime/wave end | — | no new placements | Proposed |
| dropped weapon | its summons / auras / deployables, zones, DoT | Despawn / stop / persist and credit by owner + weapon ID (§5.4) | override | per-player deployable cap still counts | Proposed (G24) |
| Overclocked heat | summons, auras, lobs, mine placement | One cycle = heat; vent stops them | trigger | ticks, bursts, chains add none | Proposed |
| Overclocked vent | dash, heat shed | Latched at 100%; waits for the dash, never cancelled (§5.5) | override | ≤ 1 dash of delay | Proposed (G05) |
| continuous cycles (saw revolution, aura pulse) | Overclocked heat | Heat only if ≥ 1 enemy hit (§5.5) | gate | — | Proposed (G06) |
| move-speed pool (vent −50%, Bulwark, slows) | dash | Never changes dash distance or length | override | — | Proposed (G07) |

### 5.7 Degenerate builds: weapons, fusion and summons
| Build | Why it's dangerous | Limit |
|---|---|---|
| Wide Evolved tags + matching serums | catches everything | tag budget, recipe review |
| Acid Sprayer + Incinerator on one player | self-Combust without fusing; undercuts **Napalm Lance** | two slots and full aim; Combust cooldown. **Recipe review (balance):** Napalm Lance must beat the pair per slot (proposal ≥ 1.3× the pair's per-slot eDPS) |
| 6 Cryo-filled Attack Drones (4 weapons + Hive) | six independent chill sources around the owner | summon cap 6, lockout, coefficient 0.5, −damage. S-2 variant |
| Cryo Mine Layer carpets (4 players × 4 copies) | floor full of mines; readability | 4 per weapon, 8 per player, arm 30 f, single trigger |
| **M2:** Napalm Lance + Overclocked + Neural 2/3 in a 4P pack | dual-element stream at +60% rate self-Combusting | alternation per pulse, fallback Toxic only, Combust ≤ 2/s/target, blast cap. S-1 Lance variant |
| **M2:** Shatter Baton catching Volt and Cryo-line sets + Ionized + Hypothermic | one weapon fed by two element strains | split by part, lockout, cd; recipe review with every Shock/Cryo serum stacked |
| **M2:** 4 Cryoflare Beacons + Cryo-line 3 on a boss | marks + Brittle + on-demand mine bursts | strongest-only marks/Brittle, +60% pool, deployable caps, Thermal shock cd, armor floor |
| **2026-11-13:** Buy-feed rush to E3 off cheap T1 copies | top tier early | 16 points (= two T4 parents); copies cost the same as tiering a base weapon |
| **2026-11-13:** Fuse two T4s for an instant E3 | old "1.3–1.5× T4" spike | same cost as any path; E3 is the old M2 target, not above it |
| **2026-11-13:** E3 Cryoflare Beacon (tag budget at the limit) | catches 2 families + 2 elements at full power | unchanged guards (§5.2, §12.4); level never adds tags |

## 6. Characters, mutations, items and picks
Per-character, per-mutation, per-strain and per-item rows (tags, worst combo, limit): §12.

### 6.1 Character restriction rule (old §5.2)
A character that "can't use `family:X`" can't hold **any** weapon carrying `family:X`, including Evolved weapons with it as a second family. Such shop offers are greyed out, recipes with that result are blocked for that player, and Exchange passes are blocked (no auto-sell). Character rules read tags only, never names.

### 6.2 Starting picks (old §12.2; Q-110; Proposed 2026-11-13)
| Topic | Rule |
|---|---|
| **Data** | `progression.json` *startingPicks*: `[{ "kind": "mutation", "only": "implant" }, { "kind": "mutation", "only": "serum" }]`, *startingFreeRerolls* 1, *freeRerollMax* 3 |
| **Offer** | Pending pick at level 0 with *only*; the offer draws `serums + implants` (3) cards of that kind with the normal weights (lean, exclusive, weight, dead-offer filter) |
| **Power rule** | Implant ≈ 2× a serum (`progression.md` §3.1a); level-scaled implant effects (*perLevel*) must reach the band at level 0 |

### 6.3 Matrix rows: characters, mutations, items and picks
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| mutation (tag X) | weapon with tag X | Effect applies to that weapon | additive pool unless "more" | — | Decided (Q-006) |
| element fill | weapon element | Fills only element-less weapons; first fill wins | fill-empty | never a second element | Decided (Q-014), order proposed |
| character rule (`family:X` ban) | weapon tags | Can't hold any weapon with `family:X` | override | §6.1 | Proposed |
| implant replacement | strain count, fills, summons, max HP | Old implant fully removed | override | confirm shows lost set bonus; HP clamp | Proposed |
| Twin share | another Twin | Base stats only; shares never re-shared | gate | `characters.md` | Proposed |
| strain count | set bonus | Bonus active at 2 and 3 held mutations of the strain; drops when a replace lowers the count | threshold | confirm lists it (§3.4) | Proposed |
| two fill serums (Coolant, Galvanic) | one weapon matching both | Earliest pick fills it | fill-empty | first fill wins (§3.3) | Proposed |
| fill mutation | character with a covering rank-1 fill (Cryo Failure) | Not rolled (dead-offer filter) | gate | `economy-m2.md` §6 | Proposed |
| `exclusiveTo` mutation | other characters | Never rolled | gate | — | Proposed |
| Cryo-line 2 | freeze-duration pool | +30% | additive | +100% clamp | Proposed |
| Cryo-line 3 (`on-freeze` → `status/brittle`) | vulnerability pool, bosses (Frosted) | Instance debuff on freeze + 60 f tail | additive pool | strongest only; +60% cap; lockout bounds uptime | Proposed |
| Myo 3, Reactive Plating (`on-hurt`) | Threat, hits taken | Fire per non-dodged enemy hit | trigger | Myo 3 cooldown 90 f; plating 3 stacks; DR clamp | Proposed |
| Myo 3 shockwave damage | armor | `10 + 2 × armor`, read live | per formula | cooldown; armor diminishing | Proposed |
| Volt-line 2 | jolt chain jumps | +1 (Synapse Relay no longer adds a jump: 2026-12-10, Q-177 (b), from Issue 24) | additive | max 3 jumps (depth) | Proposed |
| Synapse Relay | jolt chain radius, damage share | +radius, +share (no jump; 2026-12-10, Q-177 (b), from Issue 24) | additive | share ≤ 1.0 (clamp); radius stat max 5 | Proposed |
| Volt-line 3 | chain jumps | `canReact: true` for your jumps only | gate lifted | reaction cd, one reaction per application, depth, blast cap; S-4 | Proposed |
| Neural 2 | `mode:aimed` hits by hand | +15% | additive pool | fallback excluded; hybrid half | Proposed |
| Neural 3 | reaction damage | +30% when the trigger was hand-aimed | additive pool (reaction) | hybrid half | Proposed |
| Overclock Serum | owner HP | ± attack speed by HP > 50% | additive pool | — | Proposed |
| Cryo-Lattice burst | crit + hand aim | Follow-up area, 30%, chill | trigger | 20 f cd per weapon; ×0.5 coeff; `canReact: false` | Proposed |
| Shard Spine | frozen kills | 3 seeking shards, 40% of the killing (or triggering) hit | trigger | no self-trigger; ×0.5 coeff; `canReact: false` | Proposed |
| Frost Treads, Spring Tendons | dash | Root zone / shockwave | trigger | dash cooldown; 2 patches per player; same slot | Proposed |
| Discharge Coil | vent start (`on-self-disable`) | Root shock pulse, 2 jolt, can react | trigger | 300 f self-disable lockout | Proposed |
| Taunt Gland | allies within 6 u | DR into each ally's §2.3 product | multiplicative (DR) | `playerDrCap` 0.65; support no-stack | Proposed |
| Hydra Gland (`on-fire`) | aimed projectile weapons | +2 shots at 35%, root hits, coeff ×0.5, no unique effects | trigger | beams/cones excluded; no heat | Proposed |
| Targeting Eye | auto target choice | Prefer your hand-aimed focus target 120 f | override (preference) | range, screen, LOS | Proposed |
| Adaptive Cortex, Minimalist Kit | count sources | +X% per strain held / per empty slot | additive pool | slots − 1 max; strains in registry | Proposed |
| Ricochet Rounds | `delivery:projectile` hits (not `area`, not summons) | 1 bounce, 40%, follow-up | trigger | no self-trigger; ×0.5 coeff; no mark | Proposed |
| starting pick (2026-11-13) | mutation offer rules | Same weights and filters, one kind only | gate | ≥ 1 card or a mixed offer | Proposed |
| starting pick | strain sets | Counts toward sets | threshold | watch W1 2-sets (balance) | Proposed |
| free reroll token | reroll cost counter | Spent before currency on any pick or shop reroll; doesn't advance the counter | override | hold max 3 | Proposed |
| `perLevel` implant effects | starting pick at level 0 | Must reach the implant band at level 0 | — | §3.1a | Proposed |
| Triage aura (`stat/hp-regen`) (M4) | player's own regen | Adds to it | additive | *max* 0.9 HP/s; no regen past max HP | Proposed |
| HP regen (any source) | sim time | Ticks on every live wave tick for up players (incl. exited Escape players and boss breathers), before the objective check; never in prep, breaks or after the wave's end tick; float HP, bar floors (G19) | — | — | Proposed |
| HP regen (any source) | `on-hurt`, lifesteal, heal pickups, heal-triggered effects | Regen fires nothing | — | TBD: Cardio "on heal" effects (proposal: regen doesn't count) | Proposed |
| Stim Injectors | attack-speed pool | +10% ally, +25% self | additive | *max* 0.25; largest candidate per player | Proposed |
| Stim Injectors | Overclocked heat | More cycles/s → more heat/s | — | vent, 300 f lockout | Proposed |
| Sightline hand-aimed bonus | aimed fallback (stick idle) | No bonus | gate (`when: aimed`) | — | Proposed |
| Sightline auto malus | `mode:auto` weapons, their summons and deployables | −25% on hits that aren't hand-aimed | additive pool (negative) | `stat/damage` min −0.9 | Proposed |
| Sightline modifiers | `mode:hybrid` | Half strength (§5.1): hand-aimed hit +12.5% (no malus); fallback or auto-part hit −12.5% (no bonus) (G17) | ×0.5 | — | Proposed |
| Sightline modifiers | Hydra Gland extra shots | Inherit the parent shot's origin flag | additive | extra shots ×0.6 base (data); Railgun is a beam, so none | Proposed |
| Spotter Lens | hand-aimed crit (weapon's own hit; every hybrid crit) | Applies `status/mark` | trigger | one Lens mark per player (*maxActiveTargets*); follow-ups, extra shots, bounces never mark | Proposed |
| Spotter Lens mark | Flare mark, Brittle | Same type: strongest; other types sum | additive pool | +60% | Proposed |

### 6.4 Degenerate builds: characters, mutations, items and picks
| Build | Why it's dangerous | Limit |
|---|---|---|
| **M2:** Bulwark + Myo 3 + Reactive Plating | `on-hurt` farm off Threat | fixed 90 f cooldown, plating cap 3, DR clamp |
| **2026-11-13:** Starting implant + serum of the lean strain + an exclusive | 2-set + exclusive implant in W1 | lean ×2, exclusive ×1.5 only; one free reroll; balance checks W1 power vs the human baseline |
| **2026-11-13:** Implant buff overshoot | implants dwarf stat picks | implant band ≤ +40%; balance-analyst measures every implant |
| **M4:** 4P: Triage (+ Stim Injectors) + Bulwark (Taunt Gland), team stacked, Myo armor | sustain + DR make the team unkillable | regen *max* 0.9, flat HP/s; `playerDrCap` 0.65; Hard enemy damage ×1.2; sustain target (`triage.md`): team regen ≤ 40% of damage taken typical, ≤ 70% turtle, HP-lost gap ≤ 15 points (Normal 4P) |
| **M4:** 2+ Triages | double regen | largest candidate per player, never a sum |
| **M4:** Sightline: Railgun + Focus ×3 + Neural 2/3 + Spotter Lens on a boss with ally marks + Brittle | burst spike | additive pool; crit ≤ 100%; strongest-only mark; +60% pool |
| **M4:** 4 Sightlines | 4 marks on one boss | strongest only per enemy |

## 7. Enemies, bosses and objective targets
Per-enemy and per-elite-trait rows: §12.8. §7.2–§7.4 come from the M3 registry (old §11; Proposed 2026-11-06, revised for Q-091 to Q-099 and the M3 digest `docs/reviews/2026-11-06-m3-specs-digest.md`; specs `content/bosses/warden-unit.md`, `lockdown-ai.md`). **No new §1 tags** came with them: everything is a registry, a data field or a plug-in ID (rule 9).

### 7.1 Resist flags: elites and bosses (old §5.8; aligned rule, Proposed, M1 registration)
One table for `enemies.md`, `levels-and-bosses.md` and the sim (`resist.*` data fields). Mini-bosses and biome bosses use the same rule; per-boss data may tune values but not the "never freeze / never stun" lines without a review.

| Effect | Normal enemy | `enemy:elite` | `enemy:boss` (mini and biome) |
|---|---|---|---|
| Freeze | full (§4.4) | duration ×0.5; lockout as normal | **never freezes**. At `freezeAt` it becomes **Frosted**: chill slow held at max (move only, chill part ≥ −30%), 60–120 f (90), counts as frozen for Shatter; then the re-freeze lockout |
| Stun | full | duration ×0.5 | **none**: ≤ 6 f flinch visual, never shifts attack timers |
| Shatter | needs frozen | needs frozen | needs Frosted; damage **×0.5**; per-boss Shatter cooldown **2 s** (instead of the shared 0.5 s) |
| Overload | stun + full shield strip | stun ×0.5 + full strip | no stun; burst damage; strips **25–50%** (50) of the boss's own shield; adds' bubbles full |
| Knockback, pull, throw | full (Sentry: `resist.displace: immune`) | distance ×0.5 | immune |
| Wind-up interrupt (§7.5) | yes | yes | never |
| Armor shred | full | full | full, floor 0 |

Replaces the pre-M1 resist rule (heavy slow −40% incl. attack speed, half duration; stun ×0.25; elites full). Why: matches Issue 11 ("`enemy:boss` never freezes", capped at max chill) and Issue 13 (stun ×0.5 elites, none on bosses); Frosted keeps the Cryo + Shock route open on bosses (pillar: build checks, not walls); slowing a boss's attacks would shift learnable timers. Owners of `enemies.md` and `levels-and-bosses.md` asked to align (Review notes).

### 7.2 Objective targets: vents and terminals (old §11.2)
New data registry **`target-kinds`**: `target-kind/enemy` (default) and **`target-kind/objective`**. Objective targets are things a wave or boss needs broken that aren't enemies: Lockdown vents, Lockdown AI terminals. They carry no `enemy:` tag and never count for the alive cap, Threat, attack tokens or a Purge quota.

| Topic | Rule (recommendation) | Why |
|---|---|---|
| **What damages them** | Every player damage instance whose shape overlaps one: weapon hits, beams, areas, strikes, pierce (a vent costs one pierce), zone ticks, aura arcs, summon and deployable attacks, reaction and follow-up damage that overlaps | builds of every shape can close vents |
| **Formula** | §2 steps 1–5 and 7; step 6 uses *armor* (default 0); no vulnerability (no statuses), no shield. Crits count | — |
| **Statuses** | None: no status slots. Element hits apply nothing; no reactions | readable; no reaction farm on a sponge |
| **`on-hit`** | **Doesn't fire.** A hit on an objective target is damage only: no `on-hit` effects, no chance procs, no jolt chain, no Ricochet bounce, no Cryo-Lattice burst, **no lifesteal** or other on-damage-dealt stat | a vent is a stationary, high-HP, long-lived hit sponge: the ideal proc and heal farm |
| **`on-kill` / `on-death`** | Shutting one is **not a kill**: no credit, no `on-kill`, no `on-death`, no XP, no currency. Shuts are counted per player for the results screen only | same |
| **Auto targeting** | **Strict fallback:** auto weapons, aimed fallback, summons and aura arcs pick an objective target only when **no enemy is in that weapon's range**. Shut vents and unlit terminals are never targets | autos never ignore a Lunger to plink a vent (Issue 7 "low priority") |
| **Hand aim** | Hits them freely from anywhere in the frame | Lockdown's aimed angle |
| **Targeting Eye** | A hand-aimed hit on one **sets the focus**: your autos join in until it shuts or 120 f pass | the bridge doing its job; balance: vent HP vs Eye builds |
| **Overclocked heat** | Shots at a vent heat (§5.5: a fired cycle heats whatever it hits). Continuous cycles (saw, aura) heat only if ≥ 1 **enemy** is hit | no idle heat from a saw grinding a vent |
| **Mines** | Don't trigger on them (proximity reads enemies); a burst that overlaps one damages it | — |
| **Projectiles** | Solid: a projectile stops on one (or spends a pierce) | — |
| **Co-op** | HP × the vent co-op row (`difficulty.md`); everyone's damage pools | — |
| **Wave end / hard limit** | Remaining ones close with no effect | — |

### 7.3 Lockdown AI: doors, terminals, core (old §11.7)
| Thing | Rule |
|---|---|
| **Doors block** | Movement of players and enemies (flow-field obstacle, rebuilt on change), **incl. dash, knockback, pull and throws** (a displaced body stops at the door) |
| **Doors don't block** | Shots both ways (projectiles, beams, lobs, areas, enemy bullets), aura reach, jolt chain jumps, reaction radii, **proximity distances** (pack bonus, Lone wolf, Taunt Gland, support ranges: straight line), currency pickup pull (pickups fly over doors). Rule of thumb: doors block bodies, nothing else |
| **Summons** | Recommendation: ignore doors (leashed to the owner; a stranded drone reads as a bug). TBD: combat-designer settles (digest C8; `lockdown-ai.md` says doors block them) |
| **A segment rising on a body** | Pushes it to the side its centre is on. TBD: level-boss spec |
| **Terminals** | `target-kind/objective` (§7.2); targetable only **while lit**. Sync needs hits on min(A, sectors) terminals in different **sectors** (the door regions; glossary), one fewer after 3 failed syncs in a row, min 1 (anti-stall, Q-095). Zone and area ticks hit them; no DoT (no statuses, §7.2; digest C9) |
| **Core** | The boss body (`enemy:boss`, §7.1). Outside its damage window it is **immune** (§7.4); autos skip it |
| **Revive across doors** | `levels-and-bosses.md` (segment opens). Built in **M5** with co-op revives, not Issue 15 (digest) |

### 7.4 Immune state: boss phase breather, closed core (old §11.8)
New data state **`state/immune`**. Not a status, not `status/shield`: it never touches the vulnerability, shield or absorb rules. The ~2 s phase breather ("shielded", no new adds) and the closed Lockdown AI core use it.
| Topic | Rule |
|---|---|
| **Damage** | Every instance deals 0: hits, DoT ticks, zone and aura ticks, reactions, follow-ups |
| **Hits on it** | Trigger nothing: no `on-hit`, no statuses applied (so no reactions), no lifesteal. Projectiles stop on it with a "blocked" spark (pillar 1) |
| **Statuses already on it** | Timers keep running (they can expire) but deal 0 |
| **Targeting** | Autos, fallback and summons skip immune targets; hand-aimed shots still hit and spark |
| **Phase gate** | One burst can't skip a phase: HP never drops below the next threshold in one go; damage past it is discarded, then the breather starts. Matters most for 4P burst on a mark + Brittle pool |
| **Breather** | ~2 s; adds already up keep fighting; no new adds (`levels-and-bosses.md`) |

### 7.5 Matrix rows: enemies, bosses and objective targets
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| control effects | `enemy:boss` | Resist flags | override | §7.1 | Proposed |
| Threat | enemy targeting | Biases target choice, **melee and shooters alike** (shooters only among on-screen, in-LOS players) | weight | crowding penalty | Decided (`combat-and-controls.md`) |
| freeze, stun, forced move ≥ 0.5 u | enemy wind-up | Cancels the shown telegraph (6 f fizzle), no recovery, **30 f re-arm** before a new wind-up from frame 0; forced move < 0.5 u, chill and haste never alter it; during active frames freeze/stun stop it in place | override | telegraph never shortens; committed fuses (Bloater, explosive husk) exempt; bosses never interrupted | Proposed (combat, `lunger.md`) |
| `elite-trait/armored` | armor | +6–12 flat on base armor | additive | total armor cap 15–20 (balance proposes 15 = 50% at k 15) | Proposed |
| `elite-trait/hasted` | enemy move-speed pool | +30–50% | additive | 5.4 u/s cap (TBD: 5.1, balance); never attack timing | Proposed |
| `elite-trait/explosive`, Bloater burst | players | 30 f committed fuse; players only | — | burst grace 12–30 f (balance proposes 30, staggered DoT deaths); off-screen fizzle; outside the cascade queue | Proposed |
| elite trait | mutation / UI filters | By registry ID, not tag | — | slice filters `enemy:elite` only | Proposed |
| `resist.displace: immune` | knockback, pull, throw | No effect | override | Sentry | Proposed |
| `target-kind/objective` (M3) | `on-hit`, chance procs, chains, lifesteal | Never fire | gate | — | Proposed |
| `target-kind/objective` | `on-kill`, `on-death`, XP, currency | None (a shut isn't a kill) | gate | — | Proposed |
| `target-kind/objective` | auto targeting (autos, fallback, summons, arcs) | Only when no enemy is in range | priority | shut/unlit never targeted | Proposed |
| `target-kind/objective` | element statuses, reactions, vulnerability | None | gate | — | Proposed |
| Targeting Eye | hand-aimed hit on an objective target | Sets focus; autos join | override (preference) | 120 f; ends on shut | Proposed |
| continuous cycles | objective target hits | No Overclocked heat (needs an enemy hit) | gate | §5.5 | Proposed |
| Lockdown AI door | movement, dash, displacement | Blocks | override | flow-field rebuild budget | Proposed |
| Lockdown AI door | shots, auras, chains, radii, proximity, pickups | Doesn't block | — | — | Proposed |
| `state/immune` | damage, `on-hit`, statuses, lifesteal | All 0 / none | override | — | Proposed |
| boss phase threshold | overkill damage | Discarded at the threshold | cap | one phase per burst | Proposed |

### 7.6 Degenerate builds: enemies, bosses and objective targets
| Build | Why it's dangerous | Limit |
|---|---|---|
| 2 Shield projectors + armored elite Brute vs low-damage or Cryo-only builds | not a damage exploit: a **TTK wall** (≈ 50–57% armor + 80 shield, ×1.3 HP at 4P) | armor cap 15–20, shield max 80, no regen, one bubble per enemy, fragile projector, statuses and marks still work. Balance: elite TTK check per slice build |
| **M3:** Proc or lifesteal farm on a vent (chance procs, Ricochet, Cryo-Lattice, lifesteal on a long-lived sponge) | infinite hits on a target that never fights back | objective targets fire no `on-hit` and no lifesteal (§7.2) |
| **M3:** 4P mark + Brittle burst skipping a boss phase | breaks phase design | phase gate (§7.4) |
| **M3:** Door turtling (shoot across a door, enemies can't path) | safe zone | shots pass both ways, unreachable enemies recycle, no safe corners (`levels-and-bosses.md`) |

## 8. Waves, objectives and limits
From the M3 registry (old §11; Proposed 2026-11-06). Specs: `content/waves/m3-wave-types.md` (difficulty); `content/biomes/containment.md` (level-boss). **No new §1 tags:** no mutation or item filters on anything M3 adds. Everything below is a registry, a data field or a plug-in ID (rule 9). *Italics* = data fields.

### 8.1 Wave objectives as plug-ins (old §11.1)
| Topic | Rule |
|---|---|
| **Registry** | `wave-types.json`: each type names an `objective/<id>` plug-in. M3: `survive`, `purge`, `hunt`, `hold`, `lockdown`, `escape`, `boss` (mini-boss and biome-boss slots: ends when every *bossTarget* is dead). A new wave type = a new row + plug-in, no core-loop edit |
| **Contract** | `Evaluate(tick)` runs at the end of the tick (after damage, deaths and the queue budget) and returns `running` \| `succeeded` \| `failed`; `HudText()` feeds the objective line. Reads its params from wave data, **players up** for requirements and the **run count** for numbers (Q-060). Contract test per plug-in |
| **Same-tick order** | Objective → wipe → hard limit (`core-loop.md`); ties go to the players |
| **Limits** | Soft/hard limit seconds are wave data (`difficulty.md`); the limit logic is **shared** (§8.5), not per plug-in. Survive (timed) has none; Escape's hard limit = its seal timer. **Boss waves have a hard limit too (Q-094):** the Warden ~150 s (it withdraws, wave failed, run continues); the Lockdown AI's value and what a failed biome boss means: TBD (level-boss-designer). A boss soft limit is the shared one (add ramp only), **no enrage** (digest C7) |
| **Time bonus** | A fast clear of an untimed wave pays a small bonus at wave end (Q-099). Shared logic, wave data *timeBonus* (§8.5) |
| **Triggers** | `on-wave-start` / `on-wave-end` fire for every type, on **success and on fail** (boundaries, not rewards: Lockbox still pays on a failed wave). No `on-objective` trigger yet: add it to §1 when a mutation needs it |
| **Purge counting** | Every enemy death in the wave counts, credited or not (DoT, reaction, hazard, summon kills). Despawns and vent recycles (`levels-and-bosses.md` unreachable rule) don't. Enemy field *countsForQuota* (default true) for future splitters/spawners |

### 8.2 Hunt targets (old §11.3)
| Topic | Rule |
|---|---|
| **What they are** | Normal enemies with `enemy:elite` (+ elite traits from wave data) and the field *huntTarget* (marker + HUD). The marker is **not** `status/mark`: no vulnerability |
| **Effects** | Everything works as on any elite: `on-hit`, statuses, reactions, `on-kill`, `on-death`, the §7.1 elite flags (freeze/stun/displace ×0.5). A Shield projector can bubble one. Slice mutations filtering `enemy:elite` apply |
| **HP and rewards** | Hunt HP row (`difficulty.md`): +1 target at 3P+, the same total HP split across them (Q-097). Elite reward ×3 (`progression.json`), never shrunk (Q-091) |
| **Auto targeting** | No extra priority (Hunt rewards burst and aimed builds; the marker guides players). Targeting Eye as usual |
| **Last target dies** | The wave succeeds at the end of that tick; `on-kill` effects resolved in that tick stand; queued follow-ups are cleared at wave end (`core-loop.md`) |
| **Hard limit** | Targets **escape**: despawn with no `on-death`, no credit, no drops, so their reward is lost (Q-092). Targets already killed keep theirs |

### 8.3 Hold zones (old §11.4)
| Topic | Rule |
|---|---|
| **Charges** | While ≥ 1 player who is **up** stands in it (body centre inside). Rate `base × (0.5 + 0.5 × min(k, A) / A)`, k = players up inside, A = active players (Q-060, Q-098; both docs agree, digest C3) |
| **Counts** | A dashing or i-framed player (position only); a teammate channelling a revive inside the zone |
| **Doesn't count** | Out bodies and revive markers; a solo player during the second-wind down; summons, deployables; enemies (no contesting in M3, assumption) |
| **Effects** | Zones aren't targets and carry no tags. Proximity effects work as usual: stacking (pack bonus) vs splitting (Lone wolf) is the intended choice. Nothing reads "in zone" in M3 |
| **Multi-zone** | **One meter per Hold zone; all must fill** (Q-098). Each zone uses the formula above with its own k; a player counts for the zone their centre is in (zones never overlap: lint). Charge needed per zone: wave data (difficulty) |

### 8.4 Escape: gas, the pad, exited players (old §11.5)
**Gas (sealed cells)**
| Topic | Rule |
|---|---|
| **Kind** | Environment hazard: *damageKind* `zone` + new field *damageSource* `environment` (not an enemy attack). Dash and revive i-frames don't stop it; it **never fires `on-hurt`** (no Myo 3 / Reactive Plating farm in gas). Recommendation: % max HP per second that **skips dodge and DR**, so a tank can't camp it (TBD: difficulty/level own the number, combat the §2.3 order) |
| **Pursuers** | Gas damages them. An **environment kill**: no kill credit, no `on-kill`, **drops nothing** (no XP, no currency; digest C6), so luring pursuers into gas isn't free income. `on-death` effects still fire (they don't need credit). The Lockdown AI's live floor follows the same rule. Currency dropped earlier in a cell that seals still comes in with the wave-end pull-in |
| **Player things in gas** | Deployables, zones and summons unaffected (assumption: they have no HP in the slice) |
| **Markers** | A revive marker on a sealing cell slides to the nearest open cell (M5); a second wind stands up on the nearest open cell |

**Exited players (on the pad)**
| Topic | Rule (recommendation) |
|---|---|
| **State** | Locked on the pad: no movement, no dash (so no `on-dash`). **Invulnerable to everything** (hits and zone ticks, gas included) and **untargetable**: enemies re-pick at once; Threat and Taunt pull nothing |
| **Can they trigger effects?** | **Yes, everything offensive and supportive:** weapons fire (hand aim and auto), `on-fire`, `on-hit`, `on-kill`, `on-reaction`, auras, summons, deployables, kill credit, currency pickups in pickup range, heals and buffs on allies (Taunt Gland's DR aura included). Covering stragglers is the point |
| **Can't** | `on-hurt`, `on-dash`. Overclocked heat and vent run as normal (`on-self-disable` fires: a pulse around the pad) |
| **Wave end** | When every player who's up has exited; a straggler going out re-checks at the end of that tick |

### 8.5 Soft and hard limits; fast-clear time bonus (old §11.9)
**Soft and hard limits**
| Topic | Rule |
|---|---|
| **Soft limit = spawn ramp only** | Spawns +10% per full 10 s past the soft limit, cap +30% (`m3-wave-types.md` §3, built). Escape: no ramp (the gas is the ramp), so with no shrink its 48 s soft limit now does nothing: TBD (difficulty), drop it or give it a job. Boss waves: the same add ramp, no enrage (digest C7) |
| **Rewards never shrink** (Q-091) | XP and currency per kill, elite and Hunt rewards, floor currency, branch rewards, the time bonus, Lockbox and other `on-wave-end` grants, boss rewards. There is **no m(t) factor**; Issue 4's currency shrink and `shrinkXp` flag go (data: remove, or factor 1.0) |
| **Future per-kill `effect:economy` grants** | Not shrunk either (nothing is) |
| **`on-kill` effects** | Fire normally |
| **Stalling guard** | Past the soft limit, kills per second rise by up to +30%, so stalling there pays a little more per second. What limits it: the hard limit (a fail costs the branch reward, Q-092), the time bonus already lost, the alive cap, and the farming metric (`m3-wave-types.md` §3): if it trips, the objective escalates (Q-099 option (c), not decided). TBD (balance): income per second in the soft-to-hard window vs the branch reward at stake |
| **Hard limit** | The wave fails (Q-063). **Lost (Q-092):** the branch reward (`branch-rewards.md` §5) and a Hunt target's reward (it escapes). **Kept:** XP and currency earned, the pull-in, Lockbox and other `on-wave-end` effects, partial heal, out players returning; **the Exchange still opens** (Q-093). Vents close, Hold charge is lost. "Only survival is needed to move on, but reward based on success of wave type" (user). Escape at its seal timer: TBD (level-boss / difficulty) |
| **Boss hard limits** (Q-094) | Warden ~150 s: withdraws, wave failed, no mini-boss reward, run continues. Lockdown AI: TBD (level-boss-designer proposes the limit and what a failed biome boss means) |

**Fast-clear time bonus (Q-099; numbers: `difficulty-designer` in `m3-wave-types.md`)**
| Topic | Rule (proposal) |
|---|---|
| **What** | A small grant to each player for clearing an **untimed** wave before its bonus time. Currency (assumption; difficulty may choose XP or a curve). Intent: a nudge against farming spawns before the soft limit, not a second income stream |
| **Which waves** | Wave data *timeBonus* (bonus time + amount); absent = none. Purge, Hunt, Hold, Lockdown. Not Survive (timed). TBD (difficulty): Escape (the pad timing is mostly fixed) and boss waves (they have their own rewards) |
| **Clock** | The wave clock the limits use; pauses (unplug, menu) freeze it. Measured at the success tick |
| **When paid** | **Wave-end step 2b, first**, then the branch reward. Success only (a failed wave is never fast) |
| **Co-op** | Per player, full amount at every N (fixed rewards ×1.0, like branch rewards). Out players at wave end get it; "continue without Pn" doesn't |
| **Lockbox** | Pays at step 5, so its 10% of wallet **sees** the bonus, the same as Extra money; the max 15 per wave caps it. Additive |
| **Extra money / Extra XP** | Independent and additive. If the bonus is XP, it is added before the level queue (step 6), like Extra XP |
| **Wave modifiers** | "Double currency": TBD (difficulty). Recommendation: doesn't double fixed grants (bonus, branch rewards) |
| **Triggers** | Fires no `on-X` trigger and reads no stats; no recursion guard needed. Future "+% currency" stats don't scale it (fixed grant) |
| **HUD** | Wave-end banner line; TBD (ui-ux): whether the bonus time shows during the wave |

### 8.6 Matrix rows: waves, objectives and limits
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| objective plug-in | same-tick order | Evaluated after damage/deaths; objective → wipe → hard limit | override | one order, replay-safe | Proposed |
| failed wave | `on-wave-end` | Still fires | trigger | — | Proposed |
| Purge quota | uncredited deaths (DoT, hazard, reaction) | Count | additive | despawns/recycles don't | Proposed |
| Hunt target | elite rules, procs, Shield projector | All as a normal elite | — | §7.1 elite flags | Proposed |
| Hunt hard limit | its death effects, its reward | Escapes: no `on-death`, credit, drops; reward lost | override | — | Decided (Q-092) |
| Hold charge | out bodies, markers, down solo player, summons | Don't count | gate | — | Proposed |
| Hold charge rate | players up vs run count | `0.5 + 0.5 × min(k, A)/A` | per formula | — | Decided (Q-098) |
| Hold, two zones | each other | One meter per zone, all must fill | gate | zones don't overlap (lint) | Decided (Q-098) |
| gas (`environment` zone) | `on-hurt`, i-frames | Never fires `on-hurt`; i-frames don't stop it | gate | — | Proposed |
| gas | §2.3 dodge/DR | Recommend % max HP, skips dodge and DR | override | TBD combat/difficulty | TBD |
| gas, live floor (environment) | pursuers | Damages them; no credit or `on-kill`; **drops nothing** | gate | `on-death` still fires | Proposed (digest C6) |
| exited player | enemy damage, targeting | Invulnerable, untargetable | override | — | Proposed |
| exited player | offensive and support effects | All work | — | wave ends when all up players exit | Proposed |
| soft limit | XP, currency and every other reward | Never shrink | — | — | Decided (Q-091) |
| soft limit | spawn rate | +10% per full 10 s | multiplicative | cap +30%; Escape none; bosses: add ramp, no enrage | Proposed |
| boss wave | hard limit | Warden withdraws, wave failed; Lockdown AI TBD | override | ~150 s (Warden) | Decided (Q-094); TBD level-boss |
| failed wave | branch reward | Lost, all or nothing | override | — | Decided (Q-092) |
| failed wave | Exchange | Still opens (trading, tax and fees as usual) | override | *paysOnFail* | Decided (Q-093) |
| failed wave | earned XP and currency, pull-in, Lockbox, heal, returns | Kept | — | — | Decided (Q-092) |
| time bonus | wave result | Success only, before the bonus time | gate | untimed waves with *timeBonus* | Decided (Q-099); numbers TBD difficulty |
| time bonus | Lockbox | Lockbox (step 5) sees it | additive | Lockbox max 15 | Proposed |
| time bonus | branch reward | Both paid at step 2b, bonus first | additive | — | Proposed |
| time bonus | player count, "+% currency" stats | Full per player; not scaled | — | fixed grant | Proposed |
| time bonus | "double currency" modifier | Recommend not doubled | — | — | TBD difficulty |

### 8.7 Degenerate builds: waves, objectives and limits
| Build | Why it's dangerous | Limit |
|---|---|---|
| **M3:** Stall past the soft limit to farm kills | the spawn ramp raises kills per second, and rewards never shrink (Q-091) | ramp cap +30% and the alive cap; the hard limit costs the branch reward; the time bonus is already lost; farming metric → objective escalates if it trips (Q-099 (c), not decided). TBD balance |
| **M3:** Farm before the soft limit (leave the last vent or target alive) | free kills at the normal rate | time bonus (Q-099) pays for finishing early; farming metric |
| **M3:** Speed-clear snowball (strong build takes the time bonus every wave) | rich get richer | bonus small and flat, not player-scaled; Lockbox max 15 |
| **M3:** Lure pursuers into gas or the live floor | free kills | environment kills drop nothing (digest C6) |
| **M3:** Exit-camping (exited player farms pursuers while a teammate dawdles) | invulnerable damage dealer | seal steps, soft and hard limits; the dawdler isn't safe |
| **M3:** Bulwark camping gas or a hazard on armor + DR | tank ignores the arena | gas as % max HP skipping dodge and DR (TBD), no `on-hurt` |

## 9. Co-op and player states
§9.4–§9.6 carry the M5 co-op registry (old §15; Proposed 2026-11-17, M5 Issue 1). Specs: `coop.md` "Revives at 2P+", "Buying revive charges", "Credit details", "Sharing and trading", "Continue without Pn". **No new §1 tags, no new `trigger:`, no new stats.** Everything is a data block, a state or a sim/break command (rule 9). *Italics* = data fields.

### 9.1 Co-op ownership defaults (old §5.9)
| Thing | Rule |
|---|---|
| Currency drops | Per player; whoever touches it. Pickup range pulls a drop only toward the **nearest** player. End-of-wave pull-in splits evenly (`coop.md`) |
| XP | Every player gets each kill's XP; XP per kill scales by run player count (Q-052) |
| Heal pickups (2026-11-13) | Shared: whoever touches it, every up player within 5 u heals by their own max HP and power stat; drop chance from the killer's stat (§9.2) |
| Starting picks, Evolved levels (2026-11-13) | Per player (§6.2, §5.3) |
| Player out (0 HP) | Revive by standing on the marker with a team charge; otherwise back at wave end. Summons: 5 s grace then dormant; auras stop; applied DoT keeps ticking and crediting them. Their `on-X` effects fire outward only; self-effects do nothing while out (*Proposed 2026-11-17, §9.4–§9.6*) |
| Player left ("continue without", Q-064) | Out for good, wallet frozen, never counted for requirements, votes or the wipe; persisting things deal damage but fire no `on-X` (*Proposed 2026-11-17, §9.4–§9.6*) |
| `effect:support` buffs | Apply to all players in range; the same source type doesn't stack across players (strongest applies) |
| Pack bonus | Counts allies in range (max 3); it's a self-buff, so the no-stack rule doesn't apply. Two pack effects of the same type on one player don't stack |
| Scaling basis | The run's player count, locked at run start (Q-053) |

### 9.2 Heal pickups (old §12.1; Q-108; Proposed 2026-11-13)
Specs: `coop.md` "Heal pickups". No new §1 tags, no new `trigger:`.
| Topic | Rule |
|---|---|
| **Data** | `progression.json` *healPickups*: *id* `pickup/heal`, *chance* 0.012, *eliteChance* 0.2, *chanceMultiplier* [1.0, 0.81, 0.76, 0.73], *maxChance* 0.5, *maxPerWave* [2, 3, 3, 4], *maxOnFloor* 3, *healFraction* 0.15, *maxHealFraction* 0.4, *radius* 5, *collectRadius* 0.9 (proposals; ranges in `coop.md`) |
| **Stats** | `stat/heal-drop-chance` (role *healDropChance*, percent, default 0, min −1, max 3), `stat/heal-pickup-power` (role *healPickupPower*, percent, default 0, min −0.5, max 2). No source in M3 |
| **Roll** | Once per enemy death that drops currency (same path); `chance` or `eliteChance` × (1 + killer's drop stat) × *chanceMultiplier*[n] × difficulty, clamp *maxChance*; a dedicated drop RNG stream so spawn rolls don't shift |
| **Recursion** | None possible: collecting fires no trigger, deals no damage and starts no cascade event. If an `on-pickup` trigger is ever added, its effects may never cause a drop in the same chain (no self-trigger, §3) |

### 9.3 Solo second wind (old §11.10)
A **down** state, solo only, while a charge is left (Q-054, Q-061). **Numbers settled (digest C1):** back at 50% after ~2 s, ~2 s invulnerability (as built in Issue 12). **No stand-up pulse in M3**; its row stays on file in case the M3 playtest trips difficulty's check (≥ 25% of second winds die within 10 s).
| Topic | Rule (recommendation) |
|---|---|
| **Trigger** | The end-of-tick wipe check: solo, HP 0, charge left → spend it, enter down. If the objective is met the same tick, the wave succeeds and **no charge is spent** (back at step 3) |
| **During the down** | Not "out": no input, weapons don't fire (no `on-fire`, no heat), invulnerable to everything, untargetable; doesn't charge Hold; Escape waits |
| **Timed self-buffs** (Reactive Plating stacks, future on-kill buffs) | **Keep running**: no pause, no clear |
| **Effect cooldowns** (Myo 3, Cryo-Lattice), dash cooldown, self-disable lockout | Keep running |
| **Auras** (Tesla Coil, Taunt Gland) | Stop during the down; resume at stand-up |
| **Summons** | Keep acting (the down is shorter than the 5 s out grace, so this matches it) |
| **Deployables, zones, applied DoT** | Keep working and crediting; their `on-kill` effects fire |
| **Focus target** (Targeting Eye) | Cleared at the down |
| **Overclocked heat** | **Reset to 0**; a latched or running vent is cancelled (no `on-self-disable`); the 300 f lockout timer keeps running. Same as wave end |
| **Stand-up pulse** (on file; not in M3) | A system effect: no damage, no `on-hit`, not a cascade root. Knockback obeys resist flags (bosses immune, elites ×0.5); a forced move ≥ 0.5 u interrupts wind-ups as usual; clears enemy bullets in radius |
| **After** | Stand-up i-frames are hit-only (§2.3 step 1; zone ticks still land); stand on the nearest open cell if the spot is a hazard or sealed |
| **Never** | `on-hurt` during the down; a second wind at 2P+ |

### 9.4 Revives, leaving and the Exchange: registry (old §15.1)
| Thing | Kind | Notes |
|---|---|---|
| Revive marker + channel | sim state per out player (progress, grace, hit pause) | Not an entity, not a target, no tags. Data `combat.json` *revive* |
| `state/left` | player state | Set by the `leave` command; never cleared |
| Held money / held weapon / held card | per-player break state | Set by a pending Exchange request or charge purchase; released on any end |
| Commands | `leave(player)` (sim, any time); break commands `exchange-send`, `exchange-answer`, `exchange-cancel`, `charge-buy`, `charge-answer` | Logged and replayed; rejected (no change) when invalid, e.g. from a left player |
| Branch-reward field *sellsReviveCharge* | `branch-rewards.json` row field | Special-shop rows only (Q-150) |

Trigger payloads and the proc-chain log (old §15.2): §3.2. Exchange tax, fees and bought charges: §10.2.

### 9.5 Matrix rows: co-op and player states
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| `effect:support` | 2–4 players | Same source type doesn't stack | max | — | Proposed |
| pack bonus | ally count | Per ally in range | additive | max 3 allies | Proposed |
| pickup range | other players' currency | Pulls only toward the nearest player | gate | — | Proposed |
| auras on one player (character or mutation) (M4) | each other | Per player per stat: the **largest** candidate (own *self*, each other holder's *ally* value in range), never a sum (G15, as built) | max | each aura's *max* | Proposed |
| character `aura` (Triage) | allies within radius | Same aura tick as mutation auras | additive into the player's stat | stops when the holder is out or down | Proposed |
| Support power | Triage's heal (an aura until 2026-12-30), Stim Injectors, Taunt Gland | Scales the **ally** value; *self* × (1 + SP × *selfScaleShare*) (Triage 0.5; others 0) | multiplicative | each aura's *max* | Proposed |
| second wind (down) (M3) | buffs, cooldowns | Keep running | — | — | Proposed |
| second wind (down) | auras / summons / deployables | Stop / act / persist | — | — | Proposed |
| second wind (down) | Overclocked heat, focus target | Reset to 0 / cleared | override | lockout timer runs | Proposed |
| second wind | objective met the same tick | No charge spent | override | ties go to the players | Proposed |
| heal pickup drop (2026-11-13) | kill credit | Killer's `stat/heal-drop-chance` scales the roll; no credit = 0 | multiplicative on base | ≤ 50% per death; per-wave and floor caps | Proposed |
| heal pickup drop | run player count | *chanceMultiplier*; *maxPerWave* by n | multiplicative | [2, 3, 3, 4] per wave | Proposed |
| heal pickup drop | difficulty | × chance and × *maxPerWave* (round, min 1) | multiplicative | — | TBD: difficulty registry (difficulty-designer) |
| heal pickup drop | environment kills, objective targets, wave-end despawns, Hunt escapes | No roll | gate | — | Proposed |
| heal pickup drop | soft-limit spawn ramp | More deaths, more rolls | — | *maxPerWave* | Proposed |
| heal pickup | out, down (second wind), exited players | Can't collect; not healed | gate | — | Proposed |
| heal pickup | everyone in radius at full HP | Not collected; stays | gate | floor cap 3 | Proposed |
| heal pickup | `stat/pickup-range` | Scales the collect radius; no magnet drift | additive | screen-relative max | Proposed |
| heal pickup | heal amount | Each recipient's own max HP × (1 + own `stat/heal-pickup-power`) | per formula | ≤ 40% max HP; no overheal | Proposed |
| heal pickup | Support power, `effect:support` no-stack | Neither applies (not a player source) | — | — | Proposed |
| heal pickup | `on-hurt`, lifesteal, Medic Specimen's currency pulse | None fire | — | — | Proposed |
| heal pickup | overheal effects (Cardio 3 "heals overheal into shields", dropped 2026-12-29) | TBD: counts as a heal for heal-triggered effects (proposal: yes) | — | 25% max HP shield cap | TBD (Cardio is post-slice) |
| heal pickup | wave end | Vanishes, no effect | override | — | Proposed |
| revive channel (M5) | reviver count | ×`groupSpeed` at 2+ | override (no further gain) | one charge per completion | Proposed |
| revive channel | damage on a reviver | Progress frozen `hitPauseSeconds` | override (restart, no stack) | dodged / i-framed hits don't count | Q-151 (c) |
| revive channel | nobody in the ring | Holds `leaveGraceSeconds`, then resets | gate | — | Q-151 (c) |
| revive channel | objective met same tick | Aborts, no charge | override | ties to the players | Proposed |
| revive channel | wipe same tick | Completes first, then the wipe check | override | ties to the players | Proposed |
| revive channel | wave end, pause | Aborts, no charge / freezes | override | — | Proposed |
| revive marker | hazard floors, gas, sealing cells, closed doors | Slides to nearest safe cell, progress kept | override | a safe cell always exists (level rule) | Proposed |
| `feature/spore-vent` (timed) | players, enemies, acid pools | `zone`, environment; one damage timer per player shared with pools | highest applies, never adds up | damage only, no slow; 60 f warning; a third of the vents at a time | Proposed |
| `feature/collapsing-floor` (timed, stays) | bodies, shots, markers, pickups | Blocks walking and the flow field, never shots or lobs; pushes everyone out, players take one hit | override | nothing rests over a hole: markers, pickups, heals and spawns move to the edge; 90 f warning | Proposed |
| **Open edge** (arena `openEdges`; Biome 3) | knockback on enemies | An enemy pushed against or past an open side's rail, or a gap's, falls and is gone: a normal kill for whoever pushed it (XP, drops 1 u inside the rail, `on-kill`, Purge quota). Its own death effects (split, burst, elite blast) don't happen. Walking, crowding and leaps never send one over; players are always stopped | override | elites: half the push; bosses, `resist.displace: immune` and objective targets never; a Hunt's target is pushed but never over. The lift engine's restart blast counts too, credited to nobody | Proposed |
| `feature/girder` (timed strip, 20 f) | players and enemies on the strip | One `zone` hit after a 90 f striped warning: 15 on players (dash i-frames don't dodge it), × 5.5 on enemies (`hurts.enemyMultiplier`) | additive | on for less than one zone interval, so nobody is hit twice; a kill pays nothing, like every hazard; bosses are immune | Proposed |
| `feature/acid-front` (Escape) | as `feature/gas` | % max HP, skips dodge and DR | override | as gas | Proposed |
| `feature/smoke-front` (Escape, Biome 3) | as `feature/gas` | % max HP, skips dodge and DR | override | as gas; only the look differs | Proposed |
| revive marker | enemies, targeting, Hold charge | Ignored; never charges a zone | gate | — | Proposed |
| revive (stand-up) | invulnerability | Full for `invulnSeconds`, as the built second wind. TBD: §9.3 says stand-up i-frames are hit-only; the build is full for both. Recommendation: full (the marker is always on a safe cell) | override | — | TBD qa/combat |
| revive | push-out pulse | None in M5 (combat lists 2.5 u) | — | §9.3 pulse on file | TBD combat |
| out owner | own `on-X` effects | Fire outward; self-effects do nothing | gate | — | Proposed |
| left owner | persisting deployables, zones, DoTs | Keep dealing damage; credit counts for drops and quotas; `on-X` never fires | gate | until lifetime or wave end | Proposed |
| left owner | summons, auras, support buffs, pack counts | Stop at once (no grace) | override | — | Proposed |
| left player | pull-in, splits, Exchange, votes, A, wipe | Excluded | gate | scaling keeps run count | Proposed (Q-064) |

### 9.6 Degenerate builds: co-op and player states
| Build | Why it's dangerous | Limit |
|---|---|---|
| **2026-11-13:** Stall past the soft limit to farm heals | more deaths, more rolls | *maxPerWave* per wave; heals vanish at wave end |
| **2026-11-13:** Max `stat/heal-drop-chance` + 6 drones on a packed wave | heal on most kills | final chance ≤ 50%; *maxPerWave*; *maxOnFloor* 3 |
| **2026-11-13:** 4P stacking on every heal | one pickup heals 4 players | intended (proximity choice); 15% each, caps scale under linear |
| **2026-11-13:** Full-HP player body-blocks heals | griefing or accident | not collected while everyone in radius is full |
| **M5:** Stack-revive with 4 players on one marker | instant revives | `groupSpeed` caps at 2 revivers |
| **M5:** Revive tanking: a Bulwark channels through damage | free revives under fire | hit pause per landed damage (Q-151) |
| **M5:** Leave to farm: a 4P team "continues without" a player to share their kills | more currency per head | spawns and currency per kill keep the run count, so each remaining player gains at most a share of one player's pickups; pool unchanged but full-n pressure stays |
| **M5:** Out-player procs (on-kill heal while out) | sustain from the floor | self-effects do nothing while out |

## 10. Economy and shop
Currency ownership: §9.1. Fusion fees and shop fusion cards: §5.3, §5.6. Reroll tokens: §6.3. Fast-clear time bonus: §8.5.

### 10.1 Branch rewards (old §11.6)
Full rules: `content/branch-rewards.md`. Registry **`branch-rewards`** (rows: `branch-reward/normal`, `extra-money`, `extra-xp`, `bonus-item`, `special-shop`, `exchange`), each naming a **`reward/…` plug-in** and optional **`branch-condition/…` plug-ins** (`min-active-players`: Exchange needs 2). Voting is the break command `vote(player, slot, branch | null)`. Paid at wave-end step 2b, after the time bonus (§8.5). **A failed wave loses the branch reward** (Q-092), **except the Exchange, which still opens** (Q-093; row field *paysOnFail*).

### 10.2 Matrix rows: economy and shop
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| Lockbox (`on-wave-end`) | wallet | +10% of wallet | trigger | max 15 per wave; not player-scaled | Proposed |
| Recipe Scanner, special shop | fusion fee | −40% each | additive | floor 25% | Proposed |
| Recipe Scanner | recipe hints / discovery | Reveals for this run in your panel | override (UI) | discovery only on fuse | Proposed |
| Extra money (M3) | Lockbox | Lockbox interest sees it | additive | Lockbox max 15 | Proposed |
| Extra XP | level queue | May add a stat or mutation pick | additive | 0.5–1.0 level; §4 dominance check | Proposed |
| Special shop discount | Recipe Scanner | `stat/fusion-fee` −40% each | additive | floor 25% | Proposed |
| Special shop | locks | Card and price carry over; discount doesn't | gate | one break | Proposed |
| bought charge (M5) | price | base × team mult by paying players × (1 + rise × bought) | multiplicative | 1 per break; Costly Lives ×2 | Proposed |
| bought charge | short wallets | Pay what you have; gap re-split, remainder in slot order | — | blocked if team total < price | Decided (Q-065) |
| gift | tax | Receiver gets X − ceil(rate × X) | subtractive | `minAmount` | Proposed |
| pool share | tax | Contributor pays share + ceil(rate × share) | additive | initiator's part untaxed | Proposed |
| weapon pass | fee vs tax | fee = max(rate × price, taxRate × sellValue) | max | lint `passFeeRate ≥ taxRate × sellFraction` | Proposed |
| weapon pass | filled element | Dropped; re-checks the receiver's fills | override | native and baked kept | Proposed |
| Exchange request | ready, break end, leave | Ready doesn't touch it; break end or a leave cancels it | gate | 900-tick expiry; 1 out / 3 in | Proposed |

### 10.3 Degenerate builds: economy and shop
| Build | Why it's dangerous | Limit |
|---|---|---|
| `delivery:summon` + `trigger:on-kill` + `effect:economy` | currency snowball | summon cap 6; economy effects TBD per-wave cap (balance) |
| **M3:** Always Extra XP | +2–3 mutations per run | `branch-rewards.md` §4 checks; pair with harder waves |
| **M3:** Special shop + Recipe Scanner | near-free fusions | `stat/fusion-fee` floor 25% |
| **M5:** Buy → pass → sell to dodge the gift tax | free money transfer | fee ≥ taxRate × sellValue (lint); buying costs full price |
| **M5:** Funnel the whole team's money into one carry | one player at 2–4× income | 20% tax on every move; Exchange only at a branch; pools cost the same tax |
| **M5:** Hold-money griefing (start a charge purchase to freeze teammates' money) | blocks shopping | anyone declines at once; 15 s expiry; 1 per break |

## 11. Pause and UI-facing rules

### 11.1 Pause: menu, disconnect, auto (old §14.1; registered 2026-11-17; spec Approved)
Spec: `docs/design/ui/pause-menu.md` §4–§8; Q-130 to Q-135 decided; built. **No new tags, triggers, stats, statuses or sim commands.** Covers the menu pause, the disconnect pause and auto-pause (focus loss, a frame > 0.5 s).

| Topic | Rule |
|---|---|
| **Where** | Client only: the client stops stepping the sim. No sim command, no tick, nothing in the replay; the state hash equals the same inputs unpaused |
| **Sim clocks** | All freeze, because no tick runs: wave clock and soft/hard limits, quick-clear bonus, revive channels, effect and dash cooldowns, DoTs, timed self-buffs, summons, boss timers, solo second-wind down, break nudge, vote grace and last call |
| **Resume** (Q-135) | No top-up: every timer resumes with the time it had (the disconnect overlay's planned +3 s is dropped). Waves: 1 s READY with the sim still held; breaks: none |
| **Held input** | Fire and dash held through a pause are ignored until released. The filter runs in the client input layer **before** the replay recorder, so the replay holds the filtered input |
| **Presentation** | Particles, hit-stop, shake and gait freeze with the sim; game sounds hold |
| **Abandon** (pause › ABANDON / RESTART, or a window close mid-run) (Q-134) | `RunResult.Abandoned`: no outcome bonus, no lost-run floor. A run that ended no slot (cleared or failed) earns 0 research; `research.base` is 0. Discoveries and cumulative challenge progress kept; outcome challenges can't complete. Replay saved with an `ended: abandoned` note. Scenario/debug runs earn 0 as before |
| **Co-op** (Q-133) | Anyone can pause, incl. out and down players. One player's abandon starts a 2 s countdown that any player's B cancels. A disconnect, focus loss or long frame cancels holds and that countdown |

### 11.2 Card words: roles, families, reach (old §12.4; debrief C3; Proposed 2026-11-13)
Specs: `characters.md` "Team roles". No new §1 tags.
| Thing | Rule |
|---|---|
| **Role** | Registry row; Baseline = `role/balanced`, display "Balanced". "Any" retired. Roles are not tags: nothing filters on them |
| **Family words** | `tags.json` `family:` values gain *display* and *blurb* for cards and Help: **Firearm**: "Guns: bullets, beams and grenades" · **Melee**: "Saws, prods and batons: hits up close" · **Bio**: "Sprays, flames and spores" · **Tech**: "Drones and devices: coils, mines and turrets". TBD (combat-designer, owns the family names): final wording |
| **Reach word** | From `delivery:` tags, never from the family: a weapon with `delivery:strike` reads **Melee** (its main hit needs you close); every other delivery (`projectile`, `beam`, `area`, `summon`, `deployable`) reads **Ranged**. Data: `delivery:` values gain *reach* (`melee` \| `ranged`), so a new delivery is one field. Optional sub-word "short" when base *range* < 4.5 u (Tesla Coil, Incinerator 3.8; ui-ux decides). Evolved and hybrids: same rule over all their deliveries (Shatter Baton, Rot Grinder: Melee) |
| **Same word twice** | Bone Saw is family Melee and reach Melee: the card shows it once (ui-ux layout) |

### 11.3 Matrix rows: pause and UI-facing
| A | B | Interaction | Combine rule | Guard / cap | Status |
|---|---|---|---|---|---|
| pause (any kind) | every sim timer and `on-X` trigger | No tick → nothing advances or fires | override (freeze) | no top-up on resume | Approved (built) |
| pause | fast-clear time bonus (§8.5), hard limit | Wave clock frozen, so pausing can't save or lose the bonus or cause a fail | — | — | Approved (built) |
| pause | replay / determinism | Not recorded; input filtered before the recorder | — | by construction: a paused frame never steps the sim (no hash test yet) | Approved (built) |
| held fire / dash | resume, READY | Ignored until released, so no free volley or dash on resume | gate | — | Approved (built) |
| abandon | research, challenges | Research for finished fights only (no outcome bonus, no floor; 0 if no slot ended); cumulative progress kept, outcome challenges blocked | override | — | Approved (built) |
| abandon countdown | disconnect, focus loss, long frame, any player's B | Cancels the countdown (and holds) | override | 2 s countdown | Approved (built) |
| role, family blurb, reach word (2026-11-13) | rules, filters | Display only | — | — | Proposed |

### 11.4 Degenerate use: pause
Pause-scumming timers (pause to plan dodges, wait out a cooldown) gains nothing, since all sim time freezes together; the READY beat removes a resume-frame advantage. Abandon to dodge a loss earns less than losing (0 vs the lost-run floor).

## 12. Per-content rows
One row per weapon, Evolved weapon, mutation, strain, item, character, enemy and elite trait. **Two layers:** the tag columns are **generated** from data into `docs/design/interactions-rows.md`; the judgement columns (key interactions, worst combo, limit) are **hand notes** that stay in this section, keyed by content ID. The rules in §1–§11 never live here.

### 12.1 Generator spec (for the code builder; N1 Issue 12)
| Topic | Spec |
|---|---|
| **Output** | `docs/design/interactions-rows.md`, fully overwritten on each run. First lines: title, `Status: Generated`, "Do not edit: generated from `game/content/*/` and `docs/design/interactions.md` §12 by `<command>`; edit the data or the hand notes instead", the generator version and the content hash. Command name: TBD (tech-architect; proposal `evolve-runner rows`) |
| **Inputs** | Every content pack under `game/content/*/` (base first, then add-ons in load order); `registries/tags.json` (closed list); this doc's §12.2 (tag → rules) and §12.3–§12.8 (hand notes) |
| **Kinds and order** | One table per kind, in this order: weapons, Evolved weapons, strains, mutations, items, characters, enemies, elite traits. Rows sorted by ID. A new content kind is a new table (the kind list is data-driven: any content file with an `id`), never a generator code edit for one item (rule 9) |
| **Part weapons** | A weapon that another weapon references as a part (`autoPart` today; the builder confirms how `cryoflare-mines` and `shatter-baton-jab` are referenced) folds into its parent's row, not its own |
| **Tags read (own tags)** | weapons, items, enemies: `tags[]`; mutations: `mutation:<kind>`, `strain`, `slot` (fields, not a `tags[]` list); strains: `tag`; elite traits: implied `enemy:elite`; characters: none (their rules read tags; their own entities have none). Every tag must be in §1 (the existing validate lint) |
| **Tags read (reads / fires on)** | `effects[].on` (trigger tags it fires on); `effects[].if` (conditions: `aimed`, `crit`, `targetState`, `source` filters); `effects[].do[].verb` and `do[].tags` (tags its follow-up carries); `modifiers[].stat`, `.op`, `.filter` (tags it reads) and `.when`; `aura` (stat, radius, ally/self/max); character `role`, `startingWeapons`; strain `sets[].count` with the same fields per set |
| **Data fields shown** (a short "Key data" cell) | `stats.procCoefficient`, `stats.statusStacks`, `statusEvery`, delivery `cap` / `deployableCap`, `atCap`, `maxActiveTargets`, `cooldownFrames` (+ per weapon), `canReact` / `react`, `inShop`, `autoPart`, `hitElement` / `elementCycle`, `fusesWith[]`; recipes: `parents[]` → `result`; enemies: `resist.*`, `stats.armor`, behaviour attack `kind` (`hit` \| `zone`), `targeted`; elite traits: their numeric fields (e.g. `armor`, `armorCap`, `deathBurst.radiusByTag`); mutations/items: `exclusiveTo`, `offerWeight`, `unique`, `rarity`. Exact JSON paths: ADR-0003 schemas; the builder confirms each |
| **Columns** | `ID` · `Name` (`display`) · `Own tags` · `Fires on / reads` · `Key data` · `Rules that apply` (§12.2 lookup over own and fires-on tags, deduplicated, in section order) · `Hand notes` (every hand-note cell for this ID except `Spec tags`, each prefixed by its column header) · `Spec` (path after "Spec:" in `notes`, else `—`) |
| **Evolved extras** | Parents (from the `recipe/*` whose `result` is this weapon) and the **tag budget** `family·delivery·element·mode` (§5.2). Over budget, or `effect:status` without a `verb/apply-status`: a **warning** line in the output's Checks list |
| **Hand notes** | Live in §12.3–§12.8 of this doc. Each hand-note table's **first column is `ID`** and holds one or more backticked content IDs (several IDs = one shared note). Other columns are free; the generator copies them by header. Column `Spec tags (+ data)` is the spec-time record: the generator does **not** copy it, but **compares** it with the data's own tags and lists differences under Checks |
| **Checks** (end of the output, also printed by `validate` as warnings) | content ID with no hand note → `TBD: no hand note` in its row; hand note whose ID isn't in data; spec-tag vs data-tag difference; Evolved budget over §5.2; a tag in §12.2 with no rule row; the output file older than the content (stale) |
| **Staleness** | `evolve-runner validate` regenerates in memory and diffs against the committed file. TBD (tech-architect): warning or error when stale (proposal: warning until Issue 13's `new` command writes rows, then error) |
| **Determinism** | Stable order, no timestamps in the body (only the content hash), LF line endings, UTF-8 |

### 12.2 Tag → rules table (read by the generator)
Which rule sections a tag pulls into a row's `Rules that apply`. Add a row when a tag gains a rule; a §1 tag with no row here is a Checks warning.

| Tag or field | Rules |
|---|---|
| `mode:auto` | §5.6 (auto targeting), §7.2 (strict fallback on objective targets) |
| `mode:aimed` | §5.6 (fallback penalty, hand-aimed origin flag), §4.5 (mark: aimed hits only) |
| `mode:hybrid` | §5.1, §5.2, §5.6 |
| `family:*` | §2 step 3 (one family stat), §6.1 (character bans), §11.2 (card word) |
| `delivery:projectile` | §6.3 (Hydra Gland, Ricochet Rounds), §7.2 (projectiles solid) |
| `delivery:beam`, `delivery:strike` | §11.2 (reach word) |
| `delivery:area` | §3 (zone ticks are roots), §3.5 (proc flooding) |
| `delivery:summon` | §3 (summon attacks are roots), §5.4 (cap, inheritance, owner out, drop) |
| `delivery:deployable` | §5.4 (caps, `atCap`, owner out, wave end) |
| `element:*` | §4.1, §4.3, §4.8, §4.10; two on one weapon: §4.1 (alternation), §5.2 (parts) |
| `trigger:*` | §3 (queue, depth 3, coefficient, no self-trigger) |
| `trigger:on-kill` | §3.1, §3.2 |
| `trigger:on-reaction` | §3.2, §4.2 |
| `trigger:on-hurt` | §2.3, §8.4 (never in gas), §9.3 |
| `trigger:on-freeze` | §4.4, §7.1 (Frosted) |
| `trigger:on-fire`, `trigger:on-self-disable` | §5.5 |
| `trigger:on-dash`, `trigger:on-dash-end` | §3 (root events), §5.5 (G07) |
| `trigger:on-wave-start`, `trigger:on-wave-end` | §8.1 (fire on fail too), §8.5 |
| `effect:status` | §1 (lint), §4.5 |
| `effect:aura` | §5.4 (stops when owner out), §9.5 (largest candidate) |
| `effect:support` | §9.1 (no-stack), §9.5 |
| `effect:proximity` | §9.1 (pack bonus), §7.3 (doors don't block) |
| `effect:economy` | §10 |
| `effect:bridge` | §5.6 |
| `effect:pierce` | §5.2 (budget), §7.2 (a vent costs a pierce) |
| `effect:reaction` | §4.2, §4.9 |
| `mutation:implant`, `slot:*` | §6.2, §6.3 (implant replacement) |
| `mutation:serum` | §6.3 |
| `strain:*` | §6.3 (strain count, set bonus) |
| `tier:evolved` | §5.2, §5.3 |
| `tier:1`–`tier:4` | §5.3 (points by tier) |
| `enemy:elite` | §7.1, §7.5, §8.2 |
| `enemy:boss` | §7.1, §7.4 |
| `enemy:heavy` | §1 (`radiusByTag` lookups) |
| field `procCoefficient` | §3, §4.3 |
| fields `statusStacks`, `statusEvery` | §4.3 |
| fields `deployableCap`, `cap`, `atCap` | §5.4 |
| field `maxActiveTargets` | §4.11 |
| field `cooldownFrames` | §1 (Not tags: effect cooldown), §3 |
| field `resist.*` | §7.1 |

### 12.3 Hand notes: weapons (old §9, slice)
All slice items (specs in `docs/design/content/`). Tags are the closed §1 list; *italics* = data fields, not tags. Element statuses are implicit (§4.3). Coeff = proc coefficient.

| ID | Item | Spec tags (+ data) | Key interactions | Worst combo | Limit |
|---|---|---|---|---|---|
| `weapon/security-smg` | Security SMG | `mode:auto` `family:firearm` `delivery:projectile`; fillable; *coeff 0.6* | fills; flat damage (big on 4-dmg hits); Overclocked rate; Gunship Drone | Cryo Failure fill: 12 chill/s on one target → freeze lock + ally Shatter | lockout ≤ 50% uptime, single target, 0.5 s cd, −damage |
| `weapon/railgun` | Railgun | `mode:aimed` `family:firearm` `delivery:beam` `effect:pierce`; fillable; *coeff 0.8–1.0 per enemy* | each pierced enemy = own root hit; crit; Coilgun | Cryo-filled line of 5 for a Shock partner; Cryo-filled Coilgun self-Shatter | lockout; Coilgun keeps only `element:shock` (§5.6 fusion row) |
| `weapon/flare-pistol` | Flare Pistol | `mode:aimed` `family:firearm` `delivery:projectile` `element:thermal` `effect:status`; *`status/mark`, 1 per weapon* | burn; mark (vulnerability, aimed only); Combust / Thermal shock / Overload partner; Cryoflare Beacon | 4 marks + Cryo 3 on one boss; Flare + Spore Combust | strongest only, +60% cap; Combust cd |
| `weapon/cryo-grenade` | Cryo Grenade | `mode:aimed` `family:firearm` `delivery:projectile` `delivery:area` `element:cryo`; *coeff 0.5; core +1 stack* | chill; core bonus is a conditional `statusStacks` +1 (not an apply-status verb, which would fail the lint); Shatter Baton (gives it `area`) | Cryo Failure + core = 3 stacks/throw on a clump + Shock partner | lockout, ~0.9 throws/s, cd |
| `weapon/cattle-prod` | Cattle Prod | `mode:auto` `family:melee` `delivery:strike` `element:shock`; *coeff 0.8–1.0* | jolt + jolt chain (status follow-up, depth +1, ×0.5, doesn't react); Shatter / Overload / Conduct trigger | Cryo-filled Bone Saw + Prod on one player (melee Shatter blender) | lockout, chains don't react, cd |
| `weapon/bone-saw` | Bone Saw | `mode:auto` `family:melee` `delivery:strike`; fillable; *coeff 0.3–0.4* | once per saw per revolution; spin cap 2.5 rev/s; filled status on every saw hit (coeff gates, doesn't scale) | Cryo-filled ring around a Bulwark freezes everything | lockout; `statusEvery` throttle if balance needs it |
| `weapon/sledge` | Sledge | `mode:aimed` `family:melee` `delivery:strike`; fillable; *coeff 0.9* | by hand: up to 4 hits per swing (each a root) + push 2.2 u along the aim; fallback: 1 hit, 0.8 u. Pushes ≥ 0.5 u interrupt wind-ups (§5.8) | two Sledges + Riot Shield with the melee loop | slow swings; elites ×0.5; bosses and anchored immune |
| `weapon/riot-shield` | Riot Shield | `mode:auto` `family:melee` `delivery:strike`; fillable; *coeff 0.9* | 2 hits per bash; shove 1.2 u away, interrupts wind-ups | four shields at different tiers shove a normal enemy every 0.5 s | once per 2 s per enemy per shield; 2 nearest only; elites ×0.5; bosses and anchored immune |
| `weapon/spore-pod` | Spore Pod | `mode:auto` `family:bio` `delivery:area` `element:toxic`; *coeff 0.2/tick, 3 clouds/copy* | zone ticks = roots; corrode shred; Combust / Conduct / Frostbite; Rot Grinder | Combust loop across ticks | per-target cd, consumes both, S-1 |
| `weapon/acid-sprayer` | Acid Sprayer | `mode:aimed` `family:bio` `delivery:area` `element:toxic` `effect:pierce`; *coeff 0.1, 3 pools/copy* | pools = zones; fallback keeps the status; Napalm Lance | self-Combust with Incinerator undercuts Napalm Lance | two slots; recipe review |
| `weapon/incinerator` | Incinerator | `mode:aimed` `family:bio` `delivery:area` `element:thermal` `effect:pierce`; *coeff 0.08–0.1* | burn (cap 5); Combust / Thermal shock | Overclocked + 2 cones proc flood | coeff, heat per cycle, vent, budget (S-3) |
| `weapon/attack-drone` | Attack Drone | `mode:auto` `family:tech` `delivery:summon`; fillable; *coeff 0.5* | summon cap 6; live owner stats; Overclocked heat; Hive; Gunship Drone | 6 Cryo-filled drones | cap 6, lockout |
| `weapon/tesla-coil` | Tesla Coil | `mode:auto` `family:tech` `delivery:area` `element:shock` `effect:aura`; *coeff 0.35/arc* | aura tick = root; N nearest arcs; jolt; Volt 2 = +1 chain jump; stops when owner out | Cryo team + coil = Shatter ring each pulse | lockout, N arcs, cd |
| `weapon/cryo-mine-layer` | Cryo Mine Layer | `mode:auto` `family:tech` `delivery:deployable` `element:cryo`; *coeff 0.8; statusStacks 2; deployableCap 4* | burst = root; caps 4 / 8; at cap the oldest detonates; persists when owner out; Cryoflare Beacon | Cryo Failure: 3 stacks/burst + coil | lockout, 30 f arm, caps |
| `weapon/revolver` | Revolver | `mode:aimed` `family:firearm` `delivery:projectile`; fillable; *coeff 0.9* | big single hits (crit); by hand one bounce at 60% (`verb/bounce-hit`: follow-up, carries the element, never reacts); Ricochet Rounds adds its own; Stormshot | four with crit damage on Sightline | one bounce, aimed only |
| `weapon/eel-lash` | Eel Lash | `mode:aimed` `family:bio` `delivery:strike` `element:shock`; *coeff 0.5* | by hand up to 5 hits per sweep (each a root) + jolt chains; fallback 1; first aimed Shock: Shatter / Overload / Conduct trigger; Stormshot | a sweep of Shatters with a Cryo ally | lockout, chains don't react, 5 targets |
| `weapon/plasma-cutter` | Plasma Cutter | `mode:auto` `family:melee` `delivery:strike` `element:thermal`; *coeff 0.4* | 5 hits/s on one target: full burn in 1 s; flat damage; feeds on-hit melee effects (Scar Tissue); Dragon's Breath | flat-damage items on four Cutters | one target, 3 u |
| `weapon/frost-harpoon` | Frost Harpoon | `mode:aimed` `family:melee` `delivery:strike` `element:cryo` `effect:pierce`; *coeff 0.8; statusStacks 2* | by hand up to 3 hits (each a root) + pull 4 u toward the player, stops at 1.9 u; fallback: 1 hit, no pull. Same push as knockback, reversed: ≥ 0.5 u interrupts wind-ups (§5.8); Whaler, Trapline | four on one enemy: no wind-up ever finishes | by hand only; elites ×0.5; bosses and anchored immune; lockout |
| `weapon/auto-turret` | Auto-Turret | `mode:auto` `family:tech` `delivery:deployable`; fillable; *coeff 0.5* | one per copy (`deployable/turret`), planted beside the owner, again past 8 u (30 f set-up); range and line of sight from the turret; stops when owner out; gone at wave end; not a summon (no drone cap, no Hive); Tesla Tower | four on one spot | can't be hurt or block; set-up time |
| `weapon/needle-gun` | Needle Gun | `mode:auto` `family:firearm` `delivery:projectile` `element:toxic` `effect:pierce`; *coeff 0.35, statusEvery 2* | 8 hits/s through 3 enemies; corrode shred; Combust / Conduct / Frostbite; flat damage; Viper | flat-damage items on four | coeff, `statusEvery` |
| `weapon/leech-swarm` | Leech Swarm | `mode:auto` `family:bio` `delivery:summon`; fillable; *coeff 0.35* | one leech a second (`deployable/leech`), 2 bites/s for 4 s, moves on when its host dies; bites are ordinary weapon hits (roots); lifesteal 2% on `family:bio` + `delivery:summon`; not a drone (no drone cap); Parasite, Leech Nest | four filled jars: 32 leeches spread a status | 8 per copy; healing limit |
| `weapon/gravity-gun` | Gravity Gun | `mode:aimed` `family:tech` `delivery:area`; fillable; *coeff 0.5* | by hand: drags everyone in 4 u up to 4 u to the middle, then bursts; fallback: burst only; explosion size grows the pull too; Storm Well, Vacuum | two in turns: a pack that never leaves the pile | by hand only; elites ×0.5; bosses and anchored immune |
| `weapon/fumigator` | Fumigator | `mode:auto` `family:tech` `delivery:area` `element:toxic`; *coeff 0.2/tick, 10 clouds/copy* | clouds where the owner walks while an enemy is within 9 u; ticks are roots; one tick timer per copy; Vacuum, Backdraft | Combust along the whole trail with a Thermal ally | shared timer, per-target cd |

### 12.4 Hand notes: Evolved weapons (old §10.4; M2, Proposed 2026-11-04)
Specs: `docs/design/content/evolved/`. All tagged `tier:evolved`; budget = family·delivery·element·mode. Every recipe needs a `balance-analyst` review before it counts as designed. The generator joins each row to the `recipe/*` whose `result` is this ID.

| ID | Evolved | Parents | Spec tags (+ data) | Elements | Budget | Key guard |
|---|---|---|---|---|---|---|
| `weapon/coilgun` | Coilgun | Railgun + Tesla Coil | `mode:hybrid` `family:firearm` `family:tech` `delivery:beam` `element:shock` `effect:pierce` | Shock (explicit; fills dropped) | 2·1·1·1 | chains; S-4 |
| `weapon/rot-grinder` | Rot Grinder | Bone Saw + Spore Pod | `mode:auto` `family:melee` `family:bio` `delivery:strike` `delivery:area` `element:toxic` | Toxic (explicit) | 2·2·1·1 | 2 shed + 2 lobbed clouds; S-1 |
| `weapon/napalm-lance` | Napalm Lance | Acid Sprayer + Incinerator | `mode:aimed` `family:bio` `delivery:beam` `element:toxic` `element:thermal` `effect:pierce` | alternate per pulse; fallback Toxic | 1·1·2·1 | ≥ 1.3× pair per slot; Combust cd |
| `weapon/gunship-drone` | Gunship Drone | Attack Drone + Security SMG | `mode:auto` `family:tech` `family:firearm` `delivery:summon` | inherits earliest fill | 2·1·0–1·1 | 1 summon; Swarm Host ban |
| `weapon/shatter-baton` | Shatter Baton | Cattle Prod + Cryo Grenade | `mode:hybrid` `family:melee` `delivery:strike` `delivery:area` `element:shock` `element:cryo` | split: jabs Shock, slams Cryo | 1·2·2·1 | lockout; two element strains |
| `weapon/cryoflare-beacon` | Cryoflare Beacon | Flare Pistol + Cryo Mine Layer | `mode:hybrid` `family:firearm` `family:tech` `delivery:projectile` `delivery:deployable` `element:thermal` `element:cryo` `effect:status` | split: flares Thermal, mines Cryo | **2·2·2·1 (limit)** | **`verb/detonate-deployables`**; caps |
| `weapon/slag-hammer` | Slag Hammer | Sledge + Incinerator | `mode:aimed` `family:melee` `delivery:strike` `delivery:area` `element:thermal` | Thermal (explicit) | 1·2·1·1 | 3 fire patches, by hand only; fire ticks are root events and can react; Combust cd |
| `weapon/breacher` | Breacher | Riot Shield + Auto-Shotgun | `mode:auto` `family:melee` `family:firearm` `delivery:strike` `delivery:area` | inherits earliest fill | 2·2·0–1·1 | one follow-up blast per bash, never chains; shove once per 2 s per enemy |
| `weapon/siege-ram` | Siege Ram | Sledge + Riot Shield | `mode:hybrid` `family:melee` `delivery:strike` `delivery:area` | inherits earliest fill | 1·2·0–1·1 | one follow-up wave per swing; armor → area damage on a weapon (`perStat`, as Myo 3) |
| `weapon/sunlance` | Sunlance | Railgun + Flare Pistol | `mode:aimed` `family:firearm` `delivery:beam` `element:thermal` `effect:pierce` `effect:status` | Thermal (explicit) | 1·1·1·1 | marks a whole line (6), by hand only; strongest only, +60% pool |
| `weapon/permafrost-mortar` | Permafrost Mortar | Acid Sprayer + Cryo Grenade | `mode:aimed` `family:firearm` `family:bio` `delivery:area` `element:toxic` `element:cryo` | split: burst Cryo, pool Toxic | 2·1·2·1 | self-Frostbite; one pool per throw, 3 per owner; lockout, 0.5 s cd |
| `weapon/arc-saw` | Arc Saw | Bone Saw + Cattle Prod | `mode:auto` `family:melee` `delivery:strike` `delivery:area` `element:shock` | Shock (explicit) | 1·2·1·1 | chains don't react; the thrown bolt (`weapon/arc-saw-bolt`) hits 2 |
| `weapon/crop-duster` | Crop Duster | Attack Drone + Spore Pod | `mode:auto` `family:tech` `family:bio` `delivery:summon` `delivery:area` `element:toxic` | Toxic (explicit) | 2·2·1·1 | 1 summon; one cloud a second, 3 per owner; Combust cd |
| `weapon/dragons-breath` | Dragon's Breath | Auto-Shotgun + Plasma Cutter | `mode:auto` `family:firearm` `delivery:area` `element:thermal` `effect:pierce` | Thermal (explicit) | 1·1·1·1 | 5 targets, 6 u; Combust cd |
| `weapon/stormshot` | Stormshot | Revolver + Eel Lash | `mode:aimed` `family:firearm` `delivery:projectile` `element:shock` | Shock (explicit) | 1·1·1·1 | 3 jumps at 60%, by hand only; jumps never react or bounce again |
| `weapon/whaler` | Whaler | Revolver + Frost Harpoon | `mode:aimed` `family:firearm` `family:melee` `delivery:projectile` `element:cryo` | Cryo (explicit) | 2·1·1·1 | 3 skips at 60% + drag 5 u onto the first (`verb/bounce-hit` `drag`), by hand only; skips never react; elites ×0.5, bosses immune |
| `weapon/trapline` | Trapline | Frost Harpoon + Cryo Mine Layer | `mode:hybrid` `family:melee` `family:tech` `delivery:strike` `delivery:deployable` `element:cryo` `effect:pierce` | Cryo | 2·2·1·1 | pull 6 u on up to 5, by hand only; mines (`weapon/trapline-mines`) cap 4; lockout |
| `weapon/tesla-tower` | Tesla Tower | Tesla Coil + Auto-Turret | `mode:auto` `family:tech` `delivery:deployable` `delivery:area` `element:shock` | Shock (explicit) | 1·2·1·1 | 5 targets around the tower; chains don't react; lockout |
| `weapon/viper` | Viper | Security SMG + Needle Gun | `mode:auto` `family:firearm` `delivery:projectile` `element:toxic` `effect:pierce` | Toxic (explicit) | 1·1·1·1 | *coeff 0.3, statusEvery 3*; flat damage on 15 needles/s |
| `weapon/storm-well` | Storm Well | Eel Lash + Gravity Gun | `mode:aimed` `family:tech` `family:bio` `delivery:area` `element:shock` | Shock (explicit) | 2·1·1·1 | pull 5 u in 5.5 u, by hand only; storm zone 2 per owner; chains don't react; lockout |
| `weapon/vacuum` | Vacuum | Gravity Gun + Fumigator | `mode:hybrid` `family:tech` `delivery:area` `element:toxic` | Toxic (explicit) | 1·1·1·1 | as Storm Well; trail (`weapon/vacuum-trail`) 10 clouds, landing cloud 2 per owner; Combust cd |
| `weapon/backdraft` | Backdraft | Plasma Cutter + Fumigator | `mode:auto` `family:melee` `family:tech` `delivery:area` `element:toxic` `element:thermal` | split: gas Toxic, blasts Thermal | 2·1·2·1 | self-Combust: 0.5 s cd per target, both statuses used up; one ember per cloud (`weapon/backdraft-fire`) |
| `weapon/parasite` | Parasite | Leech Swarm + Needle Gun | `mode:auto` `family:firearm` `family:bio` `delivery:projectile` `delivery:summon` `element:toxic` `effect:pierce` | Toxic (explicit) | 2·2·1·1 | on-kill → `verb/hatch-leeches` (2, cap 5); leech kills hatch too: the cap ends the loop |
| `weapon/leech-nest` | Leech Nest | Leech Swarm + Auto-Turret | `mode:auto` `family:bio` `family:tech` `delivery:deployable` `delivery:summon` | inherits earliest fill | 2·2·0–1·1 | 7 leeches per copy; healing limit; planted (set-up time) |

### 12.5 Hand notes: strains and mutations (old §10.1, §10.2, §13.1)
Specs: `docs/design/content/strains/`, `mutations/`; numbers `content/economy-m2.md`. *Italics* = data fields. **New** = needs a registry entry or plug-in before data lands (M2).

**Strains** (M2, Proposed 2026-11-04)
| ID | Strain | 2-set | 3-set | Members | Guard |
|---|---|---|---|---|---|
| `strain/cryo` | `strain:cryo` | `stat/freeze-duration` +30% | **`on-freeze`** → **`status/brittle`** +20% vuln. | Coolant, Hypothermic, Cryo-Lattice, Frost Treads, Shard Spine (CF) | +100% freeze clamp; strongest-only; +60% pool; lockout |
| `strain/myo` | `strain:myo` | +4 armor | **`on-hurt`** shockwave `10 + 2 × armor`, 2.5 u, *cooldownFrames 90* | Adrenal, Hypertrophy, Spring Tendons, Reactive Plating, Taunt Gland (Bulwark) | cooldown; DR clamp |
| `strain/volt` | `strain:volt` | **`stat/chain-jumps`** +1 | **`stat/chain-can-react`** | Overclock, Galvanic, Ionized, Synapse Relay, Discharge Coil (OC) | max 3 jumps (depth); cd; S-4 |
| `strain/neural` | `strain:neural` | +15% `mode:aimed` *when aimed* | **`stat/reaction-damage`** +30% *when triggerAimed* | Focus, Reflex, Adaptive Cortex (Baseline), Targeting Eye, Hydra Gland | fallback excluded; hybrid half |
| `strain/pyro` | `strain:pyro` | `stat/damage` +20% to burning targets (at the hit) | **`on-kill`** of a burning enemy → area + Burn | Flashpoint, Magma Grips, Cauterizer, Hot Soles, Core Breach (Meltdown), Kindling, Volatile, Accelerant | no self-trigger in a chain; depth 3; Burn cap 5 |
| `strain/toxin` | `strain:toxin` | `stat/element-stacks` +1 on Toxic hits | **`on-kill`** of a corroded enemy → acid pool | Plague Eye, Contagion Grips, Antivenom Sac, Acid Jets, Incubator (Carrier), Neurotoxin, Caustic, Mutagen | 4 pools; Corrode cap 5; +60% pool |
| `strain/hive` | `strain:hive` | `stat/drones` +1 at 2 and at 3 | small drones take the first weapon element (3) | Hive Mind, Hatchery Grips, Hive Spine, Drop Pods, Carapace Nest (Swarm Host), Royal, Pheromone, Brood | one cap of 6 drones, weapons included; proc 0.25; asleep 5 s after the owner goes out |
| `strain/cardio` | `strain:cardio` | `stat/hp-regen` +0.3 | **`on-hurt`** at 30% HP or less → regeneration for you and allies within 6 u | Vital Scanner, Transfusion Grips, Second Heart, Pulse Boots, Stim Drip (Medic Specimen), Plasma, Vigor, Donor | 20 s cooldown; the boost is keyed, no stacking |

**Mutations** (M2, Proposed 2026-11-04)
| ID | Mutation | Spec tags (+ data) | Effect (verbs) | Worst combo | Limit |
|---|---|---|---|---|---|
| `mutation/coolant-serum` | Coolant Serum | `mutation:serum` `strain:cryo` | `verb/fill-element` cryo, filter `mode:auto` | Baseline Cryo autos + Prod | lockout; dead-offer filter for CF |
| `mutation/hypothermic-serum` | Hypothermic Serum | `mutation:serum` `strain:cryo` | +15% dmg `element:cryo`; −4% move | stacked on CF | move cost per copy |
| `mutation/cryo-lattice-implant` | Cryo-Lattice Implant | `mutation:implant` `strain:cryo` `slot:arms` `trigger:on-hit` `element:cryo` | on-hit *if crit, aimed* → `verb/spawn-area` 30% + chill | crit Railgun lanes | 20 f cd/weapon; follow-up |
| `mutation/frost-treads` | Frost Treads | `mutation:implant` `strain:cryo` `slot:legs` `trigger:on-dash` `element:cryo` | on-dash → `verb/spawn-area` zone, chill, *perCount level* | CF kiting + coil | 2 patches; dash cd |
| `mutation/shard-spine` | Shard Spine (CF only) | `mutation:implant` `strain:cryo` `slot:torso` `trigger:on-kill` `element:cryo` | on-kill *if targetState frozen* → `verb/spawn-projectile` ×3, 40% | frozen lane kills → 15 shards | no self-trigger; ×0.5 |
| `mutation/killer-instinct` | Killer Instinct | `mutation:implant` `strain:myo` `slot:head` | First hit per enemy per player, weapon hits only (no zones, statuses or pulses) | Area weapons on a fresh crowd: every first hit doubled | once per enemy; elites and bosses only once |
| `mutation/frost-halo` | Frost Halo | `mutation:implant` `strain:cryo` `slot:head` `trigger:on-pulse` `element:cryo` | `trigger:on-pulse` with a cooldown; the nearest enemies within 6 u; the bonus is `when.targetStatus`, read when a weapon hit lands | With the Cryo 3-set and Frost Treads: a crowd that is always chilled | chill cap 5; +60% vulnerability cap is separate |
| `mutation/piston-grips` | Piston Grips | `mutation:implant` `strain:myo` `slot:arms` | Counts landed hits per weapon type (two of the same weapon share a count) | Fast area weapons that land many hits at once | the average is fixed: +33%, Mk II +40% |
| `mutation/arc-gauntlets` | Arc Gauntlets | `mutation:implant` `strain:volt` `slot:arms` `trigger:on-hit` `element:shock` | Up to 3 enemies within 5 u of the one you hit; the arc is not a hit of your weapon | With Volt 2 and 3: each arc jolts, jolts chain and react | once a second per player |
| `mutation/backup-cortex` | Backup Cortex | `mutation:implant` `strain:neural` `slot:torso` | Holds while you aim by hand (grace and focus too), never on fallback fire | With Bulwark or Taunt Gland | the damage reduction cap |
| `mutation/dynamo-heart` | Dynamo Heart | `mutation:implant` `strain:volt` `slot:torso` `trigger:on-kill` `element:shock` | The pulse is where the enemy died; its own kills cannot set it off again before the cooldown ends | With Volt 3: every pulse can trigger reactions | cooldown 4 s, Mk II 2.5 s |
| `mutation/cold-core` | Cold Core | `mutation:implant` `strain:cryo` `slot:torso` `trigger:on-hurt` `element:cryo` | Any hit taken, gas and acid ticks excluded (they never fire on-hurt) | With the Cryo 3-set: everything near you Brittle | cooldown 5 s, Mk II 3 s |
| `mutation/ghost-step` | Ghost Step | `mutation:implant` `strain:neural` `slot:legs` `trigger:on-dash` | Aimed and hybrid weapons, also on fallback fire | With Slipstream Coil and dash cooldown items: crits all the time | crit chance caps at 100% |
| `mutation/static-soles` | Static Soles | `mutation:implant` `strain:volt` `slot:legs` `trigger:on-pulse` `element:shock` | Only while you really move (not while pushed against a wall) | Kiting with Volt 2 and 3 | one target a second, Mk II two |
| `mutation/flashpoint` | Flashpoint | `mutation:implant` `strain:pyro` `slot:head` `trigger:on-hit` `element:thermal` | Works with every weapon. Only crits ignite; the extra crit chance is part of it, so it does something on any build. The burn is a flat one, not a share of the crit. | Crit builds (Nerve Stapler, Spotter Lens): everything burns, which feeds Pyro 2 and 3. | burn caps at 5 stacks an enemy |
| `mutation/magma-grips` | Magma Grips | `mutation:implant` `strain:pyro` `slot:arms` `trigger:on-hit` `delivery:area` `element:thermal` | The burning ground appears where the hit lands and stays 2.5 s. Its ticks are root events, so they can trigger reactions. At most 2 patches per player. | Wide Charge (bigger patches) with a Toxic teammate: Combust on every tick. | 2 patches; 0.5 s cooldown per reaction type |
| `mutation/cauterizer` | Cauterizer | `mutation:implant` `strain:pyro` `slot:torso` `trigger:on-kill` | The enemy must be burning when it dies, whoever lit it. Never heals past max HP. An implant your weapons cannot use is rare (`needs` a Thermal weapon), though Meltdown, Flashpoint and Hot Soles also light enemies. | Pyro 3 in a dense wave: one explosion, many burning kills. | cooldown 0.5 s, Mk II 0.75 s: at most about 2 to 2.7 HP a second |
| `mutation/hot-soles` | Hot Soles | `mutation:implant` `strain:pyro` `slot:legs` `trigger:on-pulse` `delivery:area` `element:thermal` | Only while you really move. A patch every half second, 2 s each, at most 5. | Kiting in circles through your own trail with Pyro 3. | 5 patches, Mk II 6; one tick timer shared by the trail |
| `mutation/core-breach` | Core Breach | `mutation:implant` `strain:pyro` `slot:torso` `trigger:on-hurt` `delivery:area` `element:thermal` | Any hit taken; gas and acid ticks never fire on-hurt. Reaches 6 u, twice the heat ring. | Meltdown standing in a crowd with Reactive Plating off the table (same slot): it trades armor for fire. | cooldown 4 s, Mk II 2.5 s |
| `mutation/plague-eye` | Plague Eye | `mutation:implant` `strain:toxin` `slot:head` `trigger:on-hit` `element:toxic` | Once per enemy, player and wave. Weapons that hit many times a second (sprays, saws) roll their proc chance first, so it can take them a few ticks. | 4 players each with one: 12 Corrode on a boss at once. | corrode caps at 5 stacks an enemy across all players |
| `mutation/contagion-grips` | Contagion Grips | `mutation:implant` `strain:toxin` `slot:arms` `trigger:on-hit` `effect:status` | Damage, and a copy of the target's Corrode (as many stacks as it has), on the nearest enemies within 5 u (Mk II 6 u). The copies never react. Needs a Toxic weapon to be common. | Carrier with Toxin 3: a whole pack at full Corrode. | cooldown 1 s; stack cap 5 |
| `mutation/antivenom-sac` | Antivenom Sac | `mutation:implant` `strain:toxin` `slot:torso` `element:toxic` | Counts enemies within 6 u with at least 1 Corrode, whoever put it there. Rechecked every tick. | Carrier in a crowd with armor and Taunt Gland nearby. | 10 enemies; `playerDrCap` 0.65 with armor and Threat |
| `mutation/acid-jets` | Acid Jets | `mutation:implant` `strain:toxin` `slot:legs` `trigger:on-dash` `delivery:area` `element:toxic` | Hits where the dash starts, so it covers a retreat. Can trigger reactions (a dash is a root event). | Dash items (Slipstream Coil, Quick-Release Heels). | the dash cooldown |
| `mutation/incubator` | Incubator | `mutation:implant` `strain:toxin` `slot:head` `element:toxic` | Same count as Antivenom Sac. The bonus is in the additive damage pool. | Carrier surrounded, with the rest of its damage bonuses. | 10 enemies |
| `mutation/kindling-serum` | Kindling Serum | `mutation:serum` `strain:pyro` | **Fill**: firearms with no element become Thermal (`progression.md` §3.3; first fill wins). Security SMG, Auto-Shotgun, Railgun. | With a Toxic or Shock teammate: Combust or Overload from a fast gun. | 0.5 s cooldown per reaction type |
| `mutation/volatile-serum` | Volatile Serum | `mutation:serum` `strain:pyro` | Adds to the reaction-damage pool, like Neural 3. Stacks with copies of itself. | Three copies, Neural 3 and a two-element Evolved weapon. | reaction damage is capped at +200% by the stat |
| `mutation/accelerant-serum` | Accelerant Serum | `mutation:serum` `strain:pyro` | **Trade-off**. Opens with all serums on Ascension 1. The armor can go below 0, which raises damage taken. | Meltdown stacking it: a tank with no armor left. | the armor cost is the limit |
| `mutation/neurotoxin-serum` | Neurotoxin Serum | `mutation:serum` `strain:toxin` | **Fill**: aimed weapons with no element become Toxic. Railgun, Sledge. | Railgun with a Thermal teammate: Combust along a line. | 0.5 s cooldown per reaction type |
| `mutation/caustic-serum` | Caustic Serum | `mutation:serum` `strain:toxin` | The wider blasts apply to everything you do, not only Toxic weapons. | Wide Charge and three copies. | blast size is capped at +150% by the stat |
| `mutation/mutagen-serum` | Mutagen Serum | `mutation:serum` `strain:toxin` | **Trade-off**. Opens with all serums on Ascension 1. Mirrors Hypertrophy Serum for bio weapons. | Carrier with four bio weapons. | the tech cost |
| `mutation/jackpot-gland` | Jackpot Gland | `mutation:implant` `strain:neural` `slot:head` `trigger:on-kill` `effect:economy` | Your own kills only, drones, burns and reactions of yours included. Paid at once, on top of the normal drop, to you alone. The amount rises from the enemy. | Swarm waves with a chain weapon. | 4% a kill; about 8 currency a wave on top of about 59 |
| `mutation/synced-cortex` | Synced Cortex | `mutation:implant` `strain:neural` `slot:head` `effect:support` | Added to both sides of the link. Several Twins never add up: each player keeps the largest share of each stat. | Four Twins with it, side by side. | 15% (18% at Mk II) of base stats, whatever the count |
| `mutation/wrecking-knuckles` | Wrecking Knuckles | `mutation:implant` `strain:myo` `slot:arms` `trigger:on-hit` `delivery:area` `family:melee` | Counts real hits by melee weapons. The slam grows with your level and with melee damage, and does not count as a hit itself. | Cattle Prod and Bone Saw in a crowd. | one slam per 5 hits; it can't trigger itself |
| `mutation/hive-mind` | Hive Mind | `mutation:implant` `strain:hive` `slot:head` `delivery:summon` | The bonus helps every drone and turret, drone weapons too. Only small drones follow your aim: for 2 s after a hand-aimed hit they shoot that enemy when it is in reach and in sight, else the nearest. Offered less until something you hold makes drones. | Six drones on one boss with Royal Serum. | one cap of 6 drones, their own small base damage |
| `mutation/hatchery-grips` | Hatchery Grips | `mutation:implant` `strain:hive` `slot:arms` `trigger:on-hit` `delivery:summon` | Counts real weapon hits (not drones, implants or burns), whatever the weapon's proc coefficient. Past 6 drones, the one that would leave first stays longer instead. | A fast area weapon that hits a whole crowd: always 6 drones. | 6 drones, counting drone weapons |
| `mutation/hive-spine` | Hive Spine | `mutation:implant` `strain:hive` `slot:torso` `trigger:on-hurt` `delivery:summon` | Any hit taken; gas and acid ticks never fire on-hurt. | A tank standing in a crowd. | 5 s cooldown; 6 drones |
| `mutation/drop-pods` | Drop Pods | `mutation:implant` `strain:hive` `slot:legs` `trigger:on-dash` `delivery:summon` | The turret stands where the dash started and shoots what is near it. A turret is not a drone: it does not count for the cap of 6 or for "per drone out". The 4th moves the oldest. | Dash items and Royal Serum. | 3 turrets; the dash cooldown |
| `mutation/carapace-nest` | Carapace Nest | `mutation:implant` `strain:hive` `slot:torso` `delivery:summon` | Counts every drone out, drone weapons too, live. Joins the same damage-reduction product as Antivenom Sac and Taunt Gland. | Swarm Host at level 12 with armor. | 7 drones counted; `playerDrCap` 0.65 |
| `mutation/royal-serum` | Royal Serum | `mutation:serum` `strain:hive` `delivery:summon` | Drones, drone weapons and turrets. A serum with `needs`: offered less until something you hold makes drones. | Three copies with Hive Mind. | drones' small base damage |
| `mutation/pheromone-serum` | Pheromone Serum | `mutation:serum` `strain:hive` `delivery:summon` | Counts every drone out, live. Offered less until something you hold makes drones. | Swarm Host with three copies. | 7 drones counted |
| `mutation/brood-serum` | Brood Serum | `mutation:serum` `strain:hive` `delivery:summon` | **Trade-off**. Opens with all serums on Ascension 1. A lasting drone; everything that is not a drone or turret loses damage. | Six copies on Swarm Host: six drones at level 0 and a weak everything else. | one cap of 6; the damage cost has no cap |
| `mutation/vital-scanner` | Vital Scanner | `mutation:implant` `strain:cardio` `slot:head` `effect:support` | More heal pickups from your own kills, and more HP from any you or a teammate collects near you (your share only). The caps per wave and on the floor stay. | Luck builds in a dense wave. | 2 to 4 drops a wave, 3 on the floor, 40% max HP a pickup |
| `mutation/transfusion-grips` | Transfusion Grips | `mutation:implant` `strain:cardio` `slot:arms` `trigger:on-hit` `effect:support` | Counts real weapon hits, like Hatchery Grips. The ally is the nearest one within 8 u who is hurt. Support power raises both. | A fast area weapon in a crowd. | at most twice a second |
| `mutation/second-heart` | Second Heart | `mutation:implant` `strain:cardio` `slot:torso` `trigger:on-pulse` | Any hit that costs HP restarts the wait. Damage from gas and acid does not. | Kiting builds that are never hit. | needs a quiet 4 s |
| `mutation/pulse-boots` | Pulse Boots | `mutation:implant` `strain:cardio` `slot:legs` `trigger:on-dash` `effect:support` | Everyone up within 6 u when the dash starts. Support power raises it. | Four players with it, dashing in turn. | 3 s cooldown each |
| `mutation/stim-drip` | Stim Drip | `mutation:implant` `strain:cardio` `slot:arms` `effect:support` | Fires on currency you pick up from the floor, not at wave end. A new pickup restarts the 3 s; it never stacks, and two Medics do not add up. | A magnet build that never stops picking up. | one stack for everyone, by key |
| `mutation/plasma-serum` | Plasma Serum | `mutation:serum` `strain:cardio` | Plain stats. Stacks with copies of itself. | Five copies on a tank. | regeneration stays far below a wave's damage |
| `mutation/vigor-serum` | Vigor Serum | `mutation:serum` `strain:cardio` | Checked every tick, like Overflow Valve, which it adds to. | With Overflow Valve and Cardio healing: rarely below 70%. | damage pool is additive |
| `mutation/donor-serum` | Donor Serum | `mutation:serum` `strain:cardio` `effect:support` | **Trade-off**. Opens with all serums on Ascension 1. Support power raises Cardio heals, the Medic's heals and Triage's mist. | Four supports. | each heal has its own cooldown or cap |
| `mutation/adrenal-serum` | Adrenal Serum | `mutation:serum` `strain:myo` | +15% attack speed, +5% move | Overclocked stacking | vent |
| `mutation/hypertrophy-serum` | Hypertrophy Serum | `mutation:serum` `strain:myo` | +20% melee, −8% firearm | all-melee Bulwark | higher-family rule |
| `mutation/spring-tendons` | Spring Tendons | `mutation:implant` `strain:myo` `slot:legs` `trigger:on-dash-end` (as built 2026-11-06; specced as `on-dash`) | on-dash-end → `verb/spawn-area` + `verb/knockback` | max CDR interrupt-lock | CDR cap; 30 f re-arm; bosses immune |
| `mutation/reactive-plating` | Reactive Plating | `mutation:implant` `strain:myo` `slot:torso` `trigger:on-hurt` | on-hurt → `verb/buff` +3 armor ×3 | + Myo 3 | DR clamp |
| `mutation/taunt-gland` | Taunt Gland (Bulwark only) | `mutation:implant` `strain:myo` `slot:head` `effect:support` `effect:proximity` | +Threat; `verb/buff` allies in 6 u: −10% dmg; self −5% | 3 allies stacked on tank | DR clamp; no-stack |
| `mutation/overclock-serum` | Overclock Serum | `mutation:serum` `strain:volt` | ± attack speed *when ownerHpAbove 0.5* | Bulwark ×3 | — |
| `mutation/galvanic-serum` | Galvanic Serum | `mutation:serum` `strain:volt` | `verb/fill-element` shock, `family:melee`/`tech` | S-4 | depth; cd |
| `mutation/ionized-serum` | Ionized Serum | `mutation:serum` `strain:volt` | +15% dmg, +10% rate `element:shock` | Shock-only Overclocked | vent |
| `mutation/synapse-relay` | Synapse Relay | `mutation:implant` `strain:volt` `slot:head` | **`chain-radius`**, **`chain-damage`** (2026-12-10, Q-177 (b): the `chain-jumps` add is removed in Issue 24) | T4 coil + Volt 2: 15 chain hits/pulse at share ~1.0 | coeff ×0.5/jump; share clamp 1.0 |
| `mutation/discharge-coil` | Discharge Coil (OC only) | `mutation:implant` `strain:volt` `slot:torso` `trigger:on-self-disable` `element:shock` | on-self-disable → `verb/spawn-area` 4 u, 2 jolt | Overload ring each vent | 300 f lockout |
| `mutation/focus-serum` | Focus Serum | `mutation:serum` `strain:neural` | +8% crit `mode:aimed` *when aimed* | crit Railgun | crit clamp |
| `mutation/reflex-serum` | Reflex Serum | `mutation:serum` `strain:neural` | +12% rate `mode:aimed`; −8% dmg `mode:auto` | all-aimed builds | eDPS check at h 0.5 |
| `mutation/adaptive-cortex-serum` | Adaptive Cortex Serum (Baseline only) | `mutation:serum` `strain:neural` | +3% dmg *perCount strains-held* | 4 copies = +48% | costs picks |
| `mutation/targeting-eye` | Targeting Eye (rare) | `mutation:implant` `strain:neural` `slot:head` `effect:bridge` | **`behaviour/targeting-eye`** | mark + autos on a boss | pool cap; 120 f |
| `mutation/hydra-gland` | Hydra Gland | `mutation:implant` `strain:neural` `slot:arms` `trigger:on-fire` | **`behaviour/hydra-gland`** (or `verb/spawn-projectile` *copySource*) | Grenade + CF | ×0.5; no unique effects |

**M4 exclusives** (old §13.1; Proposed 2026-11-14; specs `content/mutations/stim-injectors.md`, `spotter-lens.md`)
| ID | Item | Spec tags (+ data) | Key interactions | Worst combo | Limit |
|---|---|---|---|---|---|
| `mutation/stim-injectors` | Stim Injectors (Triage only) | `mutation:implant` `strain:myo` `slot:arms` `effect:support` `effect:proximity`; *aura `stat/attack-speed` ally 0.1, self 0.25, max 0.25* | attack-speed pool; Overclocked heat | 4P stacked on Triage + Overclocked + Adrenal | aura `max`; vent |
| `mutation/spotter-lens` | Spotter Lens (Sightline only) | `mutation:implant` `strain:neural` `slot:head` `trigger:on-hit` `effect:status`; *crit +15%, crit multiplier +0.35, when aimed*; on-hit *if aimed, crit* → `verb/apply-status` `status/mark`, *maxActiveTargets 1* | mark pool; Flare mark; Brittle | boss marks + Brittle | strongest only; one Lens mark per player; +60% |

### 12.6 Hand notes: items (old §10.3; M2, Proposed 2026-11-04)
| ID | Item | Spec tags (+ data) | Effect | Limit |
|---|---|---|---|---|
| `item/ballistics-chip`, `item/surgical-steel` | Ballistics Chip, Surgical Steel | none; *rarity 1* | +10% family damage (Steel +1 armor) | higher-family rule |
| `item/culture-medium` | Culture Medium | none; *rarity 1, unique, link/kill* | Each kill makes your bio weapons deal +8% damage for 6 s (up to 10 times) | 10 stacks; needs kills, so weak on bosses |
| `item/power-cell` | Power Cell | none; *rarity 1, unique, link/tech* | Tech weapons charge up: +4% damage each second of a wave, up to +80% | 40 stacks; starts from zero every wave |
| `item/riot-vest` | Riot Vest | none; *rarity 1* | +2 armor, +8 max HP | DR clamp |
| `item/magnet-glove` | Magnet Glove | none; *rarity 1* | +40% pickup, +3% move | nearest-player pull |
| `item/minimalist-kit` | Minimalist Kit | none; *rarity 2, unique, perCount empty-weapon-slots* | +10% dmg per empty slot | slots − 1 |
| `item/recipe-scanner` | Recipe Scanner | `effect:economy`; *rarity 2, unique* | **`stat/fusion-fee`** −40%; run-only exact hints | fee floor 25%; no discovery |
| `item/lockbox` | Lockbox | `effect:economy` `trigger:on-wave-end`; *rarity 2, unique* | `verb/grant-currency` 10% of wallet | max 15 per wave |
| `item/ricochet-rounds` | Ricochet Rounds | `trigger:on-hit`; *rarity 3, unique* | `verb/spawn-projectile` bounce 40% | no self-trigger; ×0.5 |
| `item/adrenaline-patch` | Adrenaline Patch | none; *rarity 1* | +6% attack speed. | one additive pool |
| `item/autopilot` | Autopilot | none; *rarity 1, max 3* | Auto weapons deal +25% damage while you don't aim. | off while aiming; 3 copies; one additive pool |
| `item/auto-loader` | Auto-Loader | none; *rarity 2* | Auto weapons attack 18% faster. Aimed weapons attack 10% slower. | one additive pool |
| `item/black-budget` | Black Budget | none; *rarity 3* | +12% damage, +15 max HP. Each copy costs 50% more than the last. | each copy costs 50% more |
| `item/blast-casing` | Blast Casing | none; *rarity 1, link/blast* | Explosions, sprays and other area attacks deal +70% damage. | one additive damage pool |
| `item/blood-pump` | Blood Pump | none; *rarity 3, unique, link/armor, perCount armor* | Each armor lets your weapons heal you 2% faster (up to 40 armor). | 40 armor; needs lifesteal |
| `item/courier-boots` | Courier Boots | none; *rarity 1, link/dash* | +8% move speed. Dash recharges 15% faster. | dash recharge caps at −75% |
| `item/crash-cart` | Crash Cart | `trigger:on-kill` `trigger:on-heal`; *rarity 2, unique, link/kill, link/heal* | Every 10th kill heals whoever is hurt most within 8 m (you 1, a teammate 3). Anyone you heal deals +20% damage for 5 s. | one stack per player whoever heals; a heal must restore HP |
| `item/docking-bay` | Docking Bay | none; *rarity 2, max 3, link/tech* | +1 small drone. Drones, turrets and mines deal +35% damage. | 6 drones out; 3 copies |
| `item/cracked-ampoule` | Cracked Ampoule | none; *rarity 2* | +20% damage. -10 max HP. | max HP never drops below 1 |
| `item/donor-bag` | Donor Bag | none; *rarity 2, unique, link/health* | Your weapons heal you for 0.25% of their damage. -6 max HP. | lifesteal caps at 1.5% of max HP per second |
| `item/element-mixer` | Element Mixer | none; *rarity 2, unique, link/status* | +9% damage for each different element on your weapons. | the number of elements |
| `item/feedback-loop` | Feedback Loop | `trigger:on-kill`; *rarity 2, unique, link/kill* | Each kill gives +1% attack speed for 3 s (up to 20 times). | 20 stacks, 3 s |
| `item/field-drip` | Field Drip | none; *rarity 1, unique, link/health, link/heal* | +0.2 HP per second. Heal pickups heal you 25% more. | sold once |
| `item/firing-solution` | Firing Solution | `trigger:on-hit`; *rarity 3, unique, link/aim* | Each hand-aimed hit gives +2% attack speed for 3 s (up to 10 times). | 10 stacks, 3 s |
| `item/hollow-needles` | Hollow Needles | none; *rarity 1, link/crit* | +80% crit damage. | crit chance caps at 100% |
| `item/hot-mic` | Hot Mic | none; *rarity 2, unique, link/crit* | Each of your crits makes you and allies within 6 m attack 5% faster for 4 s (up to 4 times) | 4 stacks, shared by every owner's Hot Mic |
| `item/lead-apron` | Lead Apron | none; *rarity 1, link/armor* | +4 armor. -6% move speed. | total damage reduction caps at 65% |
| `item/loose-change` | Loose Change | none; *rarity 2, unique* | +1% damage for every 15 currency you hold (up to 12%). | +12% |
| `item/matched-set` | Matched Set | none; *rarity 2, unique* | +6% damage for each weapon you hold of your most common family. | at most 4 weapons |
| `item/nerve-stapler` | Nerve Stapler | `trigger:on-hit`; *rarity 3, unique, link/crit* | Each crit gives +4% crit chance for 4 s (up to 8 times). | 8 stacks, 4 s |
| `item/overflow-valve` | Overflow Valve | none; *rarity 2, unique, link/health* | +45% damage while above 90% HP. | off below 90% HP |
| `item/pain-loop` | Pain Loop | `trigger:on-hurt`; *rarity 2, unique, link/armor* | Each hit you take gives +12% damage for 5 s (up to 4 times). | 4 stacks, 5 s |
| `item/patient-zero` | Patient Zero | `trigger:on-kill`; *rarity 3, unique, link/kill, link/status* | Enemies you kill pass their burn, chill, jolt and corrode at full stacks to the 5 nearest within 5 m. | copies never react; 5 enemies a kill |
| `item/panic-button` | Panic Button | `trigger:on-hurt`; *rarity 1, unique, link/blast* | When you're hit, blast nearby enemies away (once per 5 s). | once per 5 s |
| `item/phase-lining` | Phase Lining | `trigger:on-dash`; *rarity 2, unique, link/dash* | After a dash, take 35% less damage for 2.5 s. | total damage reduction caps at 65% |
| `item/quick-release-heels` | Quick-Release Heels | `trigger:on-kill`; *rarity 1, unique, link/dash, link/kill* | Each kill makes your dash recharge 4% faster for 5 s (up to 10 times). | 10 stacks; dash recharge caps at −75% |
| `item/rejection-meds` | Rejection Meds | none; *rarity 2, unique, link/implant* | +5 max HP and +1 armor for each implant you have. | at most 4 implants |
| `item/relay-sight` | Relay Sight | `trigger:on-hit`; *rarity 2, unique, link/aim* | Each hand-aimed hit gives your auto weapons +6% damage for 4 s (up to 10 times). | 10 stacks, 4 s |
| `item/scope-shard` | Scope Shard | none; *rarity 1, link/crit* | +4% crit chance, +5% range. | crit chance caps at 100% |
| `item/shared-battery` | Shared Battery | none; *rarity 2, unique* | You and allies within 6 m attack 8% faster. | the strongest aura of a kind wins; they never add up |
| `item/scar-tissue` | Scar Tissue | `trigger:on-hit` (melee); *rarity 2, unique, link/armor* | Melee hits give +1 armor for 3 s (up to 12 times). | 12 stacks, 3 s; DR clamp |
| `item/slipstream-coil` | Slipstream Coil | `trigger:on-dash`; *rarity 2, unique, link/dash* | Each dash gives +20% damage for 7 s (up to 4 times). | 4 stacks, 7 s |
| `item/spiked-harness` | Spiked Harness | none; *rarity 2, unique, link/armor* | Melee weapons deal +3.5% damage for each armor you have (up to 40). | 40 armor; melee only |
| `item/splinter-rounds` | Splinter Rounds | `trigger:on-hit`; *rarity 3, unique, link/crit* | Crits throw a splinter that hits a nearby enemy for the same damage. | a splinter never crits or splits again |
| `item/trigger-grip` | Trigger Grip | none; *rarity 1, link/aim* | Aimed weapons deal +35% damage while you aim them. | only while aiming by hand |
| `item/volatile-samples` | Volatile Samples | `trigger:on-kill`; *rarity 3, unique, link/blast, link/kill* | Enemies you kill explode. | once per 0.1 s; a blast never sets itself off |
| `item/wide-charge` | Wide Charge | none; *rarity 2, unique, link/blast* | Your explosions, bursts, clouds and mines are 40% wider. | sold once |

### 12.7 Hand notes: characters (old §9, §13.1)
Q-114 (M4, Proposed 2026-11-14): two unlockable characters, specs `content/characters/triage.md`, `sightline.md`.

| ID | Item | Spec tags (+ data) | Key interactions | Worst combo | Limit |
|---|---|---|---|---|---|
| `character/baseline` | Baseline | none | the reference | Flare mark + 3 autos | pool cap |
| `character/bulwark` | Bulwark | *stats: armor, Threat, −move*; Threat DR reads attack `targeted`; *`effects`*: `trigger:on-dash-end`, 180 f cooldown → `verb/area-damage` 2.5 u with a 2 u push, `verb/buff` `stat/damage-reduction` +25%, 2 s, 5 u | Threat (shooters too); strike / aura; the push interrupts and shoves over edges; dash cooldown items never shorten the 180 f | Saw + Prod + Coil tank; four Bulwarks taking turns | Threat DR clamp 30%; one buff key, never adds up; `playerDrCap` 0.65 |
| `character/overclocked` | Overclocked | *`mechanic/heat-gauge`* | heat per cycle (incl. summons, auras, placements); vent stops all; attack-speed pool | cone proc flood; dash-hovering | per-cycle heat, vent ≤ 45 f, 300 f lockout |
| `character/cryo-failure` | Cryo Failure | *`verb/fill-element` cryo (rank 1); +1 chill flat; +70% freeze pool* | fills; lockout; Shatter enabler | full Cryo fill + Shock | lockout, freeze pool clamp +100%, 4 slots |
| `character/triage` | Triage (`role/support`) | *stats: damage −9%, Support power +30%, `stat/revive-speed` +100%*; *`effects`*: `trigger:on-pulse`, every 8th (4 s) → `verb/heal` `mostHurt`: ally 5, self 1.5, × (1 + SP), 6 u | one target per beat; not an on-heal trigger; revive speed × group speed, the fastest reviver counts | 4P turtle with Bulwark + Taunt Gland | flat HP; one heal per beat and Triage, never two on one player (`restFrames` 230); `playerDrCap` untouched |
| `character/meltdown` | Meltdown (`role/tank`) | *stats: max HP +25%, armor +2*; *character `effects`* (new field): `trigger:on-pulse` → `verb/area-damage` 3 u, Burn 1, reacts; *`countModifiers`*: +1 armor per burning enemy within 6 u (max 6) | §3 root events; §4.3 | several Meltdowns with Pyro 3 | Burn cap 5 an enemy; small base damage |
| `character/carrier` | Carrier (`role/control`) | *character `effects`*: `trigger:on-kill` if the target is corroded → `verb/spread-status` to all within 3 u, then `verb/area-damage` 3 u, Toxic | copies never react; kill credit §5.7 | Contagion Grips + Toxin 3 | Corrode cap 5; what a burst kills does not burst |
| `character/medic-specimen` | Medic Specimen (`role/support`) | *stats: pickup range +30%, damage −5%*; *character `effects`*: every 8th `trigger:on-pickup` → `verb/heal` (you 4, allies within 6 u 8, × Support power) | floor pickups only | Donor Serum ×3 with Magnet Glove | one heal per 8 pickups; the count restarts each wave |
| `character/swarm-host` | Swarm Host (`role/control`) | *cannot use `family:firearm`*; *`dronePoint`*: while aiming, all drones (weapon drones too) circle and shoot the enemy nearest the aim line, 8 u, 25°; *`countModifiers`*: `stat/drones` 1, +1 per 2 levels (`count/level`) | §5.2 refused weapons; one drone cap; pointing beats Hive Mind's mark | Hive 3 with an element and six drones on one boss | cap 6; proc 0.25; no damage bonus for pointing |
| `character/the-gambler` | The Gambler (`role/balanced`) | *stats: Luck +20*; *`priceSwing` 0.3* and *`waveRolls`* (new on characters): one of five bonuses each wave, a timed buff that the wave end removes | own shop cards only; locked cards keep their price; pools pay the swung price | rerolling for bargains | reroll cost rises; the average is the normal price |
| `character/twin` | Twin (`role/support`) | *`link`*: 8% of max HP, damage, attack speed and move speed both ways within 8 u; nothing extra alone; *`save` 0.3* (0.1 alone): once a wave the link breaks instead of one of the two going out; *`breakBuff`*: both +30% damage for 6 s; *`dronesAlone` 1*: in a solo run a small drone holds the link | character base only, never shared onward; largest share per stat, like auras; `stat/link-share`; the drone counts in the one drone cap | four Twins | no loop, no sum; one buff key |
| `character/breaker` | Breaker (`role/damage`) | *`onlyUse` `family:melee`*; *melee damage +25%, armor +2*; *`effects`*: `trigger:on-kill` → `verb/buff` move speed +4% and armor +0.5, 4 s, 6 stacks | §5.2 refused weapons; dual-family weapons with melee allowed | Wrecking Knuckles + Piston Grips on fast melee | keyed buffs, max +24% and +3 armor |
| `character/sightline` | Sightline (`role/damage`) | *stats:* `stat/damage` +25% filter `mode:aimed` *when aimed*; `stat/crit-chance` +10% same; `stat/damage` −25% filter `mode:auto` *when aimed: false* | hand-aimed only (fallback excluded); hybrid half; auto malus reaches summons/deployables | crit-stacked Railgun on a marked boss | additive pool; crit ≤ 100% (excess wasted); vuln. +60% |

### 12.8 Hand notes: enemies and elite traits (old §9, slice)
| ID | Item | Spec tags (+ data) | Key interactions | Worst combo | Limit |
|---|---|---|---|---|---|
| `enemy/crawler` | Crawler | none (+`enemy:elite`); *contact: `form:contact`, `hit`, targeted* | reaction fodder; frozen doesn't block players | 200+ pin a player at the camera wall | contact cooldown (Issue 3), speed ≤ 60% of player |
| `enemy/stalker` | Stalker | none; *rush: `form:strike`, `hit`, targeted; contact as Crawler* | interrupt rule; token 2 per player; reads the target's facing (hand aim, else last move) | 14 around a 4P team at the wall, Lungers in front | token, 30 f line, `maxAlive`, rushes anyway after 240 f |
| `enemy/spitter` | Spitter | none; *lob `form:area`, `hit`, not targeted; pool `form:area`, `zone`* | interrupt in the wind-up; a glob in the air always lands; every enemy pool shares one damage timer per player | 6 pools on a Hold zone at 4P | one pool each, no lob inside 3 u, token 1, burst grace |
| `enemy/slammer` | Slammer | none; *slam `form:area`, `hit`, targeted, heavy; base armor 2* | interrupt works in the air too (a push ≥ 0.5 u swats it down); blocked on the way = no slam | 5 circles on a tight 4P team | token 1 per player in the shared `pin` group (with the Burrower), 50 f stuck after |
| `enemy/burrower` | Burrower | none; *burst `form:area`, `hit`, targeted, heavy* | underground: no targeting, hits, contact, zones or new statuses, but damage over time already on it keeps ticking; mines ignore it | 8 left at the end of a 4P Purge | 180 f underground at most, 100 f exposed, token group `pin` |
| `enemy/mender` | Mender | none; no attack (no `effect:support`) | freeze, stun or a push ≥ 0.5 u breaks the cord; healing sources never add up (cord vs regenerating: the larger one) | cord on an armored elite Brute vs an auto-only solo build | 20 HP/s cap, half on elites, one cord per target, never bosses |
| `enemy/snare-vine` | Snare Vine | none; *lash `form:strike`, `hit`, targeted, heavy; `resist.displace: immune`* | **the only enemy effect on where a player can go**: a leash (3 u, 90 f). Ends on a dash, its death, freeze, stun, a floor warning underneath, or the camera wall pulling away; 180 f immunity after | leashed with no dash under a Slammer circle | shared `pin` token kept through the leash, so no Slammer or Burrower attack starts on that player |
| `enemy/hive-node` | Hive Node | none; no attack, never moves | births Hatchlings (`behaviour/brood`): 4 alive at most per Node, inside the wave's alive cap; freeze or stun stops the clock; killing it leaves its children; never elite with hasted/regenerating | a Node behind the horde at 4P: a permanent 4 extra bodies | 4 owned, 30 f glow + 30 f marker, children count for no kill quota |
| `enemy/hatchling` | Hatchling | none; the Crawler's contact hit | counts as `on-kill` for weapons and mutations, but pays no XP or currency and counts for no quota: nothing to farm | on-kill builds feeding on a Node left alive | pays 0; 4 per Node |
| `enemy/specimen-zero` | Specimen Zero | `enemy:boss`; *stomp, ring, swipe, lobs `form:area`; bullets; drool beam* | boss status rules as the others; its acid hurts players only (never enemies, so no free kills); spawns, revives and pickups keep to dry islands; bullets and lobs are cleared in the phase breather | flood + ring + bullets with one team on one island at 4P | 3 dry islands at least, gaps ≤ one dash, 36 f telegraph on the heavy hits, 24 f floor on all |
| `enemy/foreman` | The Foreman | `enemy:boss`; *swing, scrap and overload ring `form:area`; dock lane and charges* | boss status rules as the others. **Sits down on an engine** (`piece/dock`): 6.5–7.5% of its max HP in damage from any source (hits, damage over time, reactions, zones) knocks it off: dazed 120 f, +25% damage taken, inside the +60% cap. A freeze or stun is no knock-off. Two sits in a row nobody broke: half the damage is enough. A player within 3 u of an engine sends it to another one (2P+). The bay's engines are places, not objectives: no HP, solid to feet, shots pass. Last phase: it wears one (armor 8, no more sits), and its charges end with it overheated (+35%, 90 f) | a build that saves its burst for the sits: it never gets one off, which is the intended reward | one attack at a time (no scrap during the ring); adds capped; one missed sit costs one ring |
| `enemy/retriever-claw` | Claw (The Retriever) | `enemy:boss`; *slam lane and scrape `form:area`, `hit`; hook* | boss status rules as the others; damage over time still ticks while it is over the side. **Hook** (`piece/hook`): a leash like the Snare Vine's, but it starts at the length it caught you at and draws in 3 u/s, down to 5 u, for 150 f at most. Ends on a dash (always), on time, or when anyone deals 4% of the claw's max HP to it: then it stumbles, 60 f, +25% damage taken. Never thrown at someone reviving, already held, just freed, or in another part's lane; alone, only when your dash is ready. After a slam it lies still 90 f, +25% | 2 players held at 4P with the Lamp coming | 1 / 1 / 1 / 2 held at once; big attacks 1 / 1 / 2 / 2; bonus damage inside the +60% cap |
| `enemy/retriever-head` | Head (The Retriever) | `enemy:boss`; *Lamp beam; rivets `form:bullet`* | boss status rules as the others; not in phase 1. After the Lamp its shutter is open 90 f, +25% damage taken. Alone, no Lamp while you are on a hook or just off it | Lamp + two slams at 4P | one attack at a time per part, the big-attack limit |
| `enemy/brood-claw` | Claw (The Brood) | `enemy:boss`; *charge lane, rake `form:area`* | boss status rules as the others (Frosted, never frozen; no knockback); a charge into a wall or egg: stuck 90 f, +25% damage taken; the kill window's +25% adds to it inside the +60% cap | Claw stuck, Marked and in the window: at the +60% cap for 90 f | one big attack at a time with Maw at 1–2P; 30 f floor on every wind-up |
| `enemy/brood-maw` | Maw (The Brood) | `enemy:boss`; *bullets, beam; lobs `form:area`, pools hurt players only* | boss status rules as the others; lobs skip anyone standing in Claw's lane; its bullets clear in a phase breather | pools at 4P: 3 per lob for 4 s | pools last 4 s; stands still 40–90 f after each attack |
| `enemy/slammer` | Slammer | none; *slam `form:area`, `hit`, targeted, heavy; base armor 2* | interrupt works in the air too (a push ≥ 0.5 u swats it down); blocked on the way = no slam | 5 circles on a tight 4P team | token 1 per player, 50 f stuck after |
| `enemy/splitter` | Splitter | none; *body contact; death → 3 × `enemy/splitling` in a 1.2 u ring* | splits on any death (acid, gas, elites' burst first, then the children); splits where it lies, so a knockback chooses the spot; never into a wall or over a pit; the Splitter counts for Purge, its children never do | 11 killed in one blast at 4P: 33 Splitlings | its own alive cap, 12 f spawn markers, spending pauses while over the cap |
| `enemy/cutter` | Cutter | none; *contact `hit`, targeted* | goes for the lift engine (`behaviour/seek-objective`), 2 damage every 30 f; **any damage from a player** (hits, zones, damage over time) turns it on the nearest player for 3 s; without an engine it chases | many on one engine: it stops, which costs time, never the run. Engines take no statuses, no player damage, no friendly effects |
| `enemy/boarder` | Boarder | none; *leap `form:area`, `hit`, targeted; no contact* | as the Slammer: a push ≥ 0.5 u in the air (or in the wind-up) knocks it down and nothing lands. It leaps over whatever stops feet but not shots (`overLow`: the lift's engine, gaps) and always lands where the player stood. Never touches an engine | 11 at 4P: two circles on each player from two sides | token 2 per player, 60 f stuck after, 300 f between leaps, its own alive cap |
| `enemy/hook-drone` | Hook Drone | none; no attack, no contact | **slows the objective** (`behaviour/lift-drag`): each hooked drone takes 15% off the lift's speed, added up with stopped engines, never below 50% while an engine runs. A push ≥ 0.5 u, a freeze or a stun tears the cable off; it needs 180 f, then 60 f to hook on again. Harmless without a climb | 4 left alone at 4P: the climb takes twice as long | the 50% floor (`slowestShare`), its own alive cap; the wave always ends |
| `enemy/rail-gunner` | Rail Gunner | none; *3 bullets, `hit`, targeted; no contact* | stands 1.2 u from the rail, so almost any push sends it over (where the edge is open). Its shots pass the lift's engines. Aim is fixed when the wind-up starts | 6 at 4P: 18 bullets in the air | token 2 per player, its own alive cap, 180 f between bursts |
| `enemy/ballast` | Ballast | `enemy:heavy`; *sweep `form:area`, `hit`, only while it sits* | **sits on a spot of the objective's** (`behaviour/sit-on-spot`): Ascend: −25% lift speed, adds up with drones and stopped engines, never below 50%; Hold: a body in the ring, no effect on the charge. Pushed 2.5 u off its spot (pushes add up until it is left alone for 180 f) it gets up. Freeze and stun stop its sweep, not its weight. Without a free spot it chases | 2 at 4P and 4 drones: the lift at half speed | the 50% floor (`slowestShare`), one enemy per spot, its own alive cap |
| `enemy/clamp` | Clamp | none; objective target | exactly `enemy/vent`: damage only, no statuses, no credit, never moves | as vents | as vents |
| `enemy/splitling` | Splitling | none; *body contact* | no quota, no XP, currency or heal roll, no threat; never splits, never elite; on-kill effects do fire on it | on-kill builds feed on three extra bodies | 9 HP, comes only from a Splitter |
| `enemy/lunger` | Lunger | none; *lunge: `form:strike`, `hit`, targeted* | interrupt rule; token 2 per player | hasted elites at the cap | token, speed cap, 36 f unchanged |
| `enemy/bloater` | Bloater | none; *burst: `form:area`, `hit`, not targeted* | committed fuse (also frozen / reaction kills); outside the cascade queue | Combust kills 6–8 next to a melee player | burst grace 12–30 f, 30 f fuse |
| `enemy/brute` | Brute | none; *base armor 3–8; sweep `form:strike`, `hit`, targeted* (data: `enemy:heavy`, §1) | shred pool; interrupt; thrown Brute hurts enemies | armored elite + 2 projectors | armor cap 15–20, shield ≤ 80 |
| `enemy/guard` | Guard | none; *burst: `form:bullet`, `hit`, targeted* | interrupt stops remaining rounds; token 3; Threat redirects | 16 Guards + Sentry fans close all lanes | type cap, token, bullet soft cap |
| `enemy/sniper-drone` | Sniper drone | none; *laser = sight only; shot `form:bullet`, `hit`, targeted* | interrupt incl. flash; 1 laser per player | lock on a boxed-in player | 72 f wind-up |
| `enemy/shield-projector` | Shield projector | none (no `effect:support`); *applies `status/shield`* | step 8; Overload strip / collapse; statuses pass through | ×2 + armored Brute vs no Thermal / Toxic | no stacking, no regen, max 80, fragile |
| `enemy/sentry` | Sentry | none; *`resist.displace: immune`; base armor; fan `form:bullet`, targeted* | shred; interrupt; hasted rerolls | 2 armored elite Sentries under a bubble in a corner | turn rate, caps, spawn ≥ 3 u inside frame |
| `elite-trait/armored` | Elite: armored | `enemy:elite` + *`elite-trait/armored`* | shred pool; shield after armor | vs a no-shred Cryo team | armor cap 15–20; freeze still interrupts |
| `elite-trait/hasted` | Elite: hasted | `enemy:elite` + *`elite-trait/hasted`* | speed pool; chill counters it | hasted Lungers, Asc 1, 4P | 5.4 u/s, token |
| `elite-trait/explosive` | Elite: explosive | `enemy:elite` + *`elite-trait/explosive`* | husk, committed fuse; not on Bloaters | mass-death rings | grace, merged outline |
| `enemy/double-lunger` | Double Lunger | none; *two rushes, each as the Lunger's* | takes a Lunger's place (`variant`); one token for both rushes; an interrupt ends the whole chain | Hasted pair elite | shares the Lunger's cap and tokens |
| `enemy/tracker-guard` | Tracker Guard | none; *burst as the Guard's* | reads the target's walking speed (a dash counts as a walk, so move-speed stats lead it further) | with plain Guards: still and straight both hit | 3 tokens shared with Guards; full-length line 30 f |
| `enemy/twin-spitter` | Twin Spitter | none; *lobs `form:area`; pool as the Spitter's* | an interrupt before the second lob cancels it | 6 at 4P | one pool each; pools never add up |
| `enemy/cutoff-stalker` | Cut-off Stalker | none; *rush as the Stalker's* | reads the target's walking speed, not its facing | ahead + plain Stalkers behind | 2 tokens shared |
| `enemy/suppressing-gunner` | Suppressing Gunner | none; *7 rounds, one lane* | as the Rail Gunner; pushed over the rail the same | two lanes crossing at 4P | 1 token; cap 2 / 3 / 4 / 4 |
| `enemy/riot-guard` | Riot Guard | none; *bash `form:area`, heavy* | **shield** (`EnemyShieldDef`): takes 85% off a non-piercing projectile from within 55° of its facing, before armor. Piercing shots, beams, melee, blasts, floors, statuses ignore it; so does everything while it is stunned or frozen | in front of a Mender | cap 2 / 3 / 3 / 4; turns 90° a second |
| `enemy/braced-brute` | Braced Brute | `enemy:heavy`; *arc as the Brute's* | `resist.steadyUnder` 1.5: smaller pushes move it and cancel nothing; stun and freeze do | close-up push builds | shares the Brute's cap |
| `enemy/mortar-sentry` | Mortar Sentry | none; *lob `form:area`, no pool; `resist.displace: immune`* | grows from the floor like the Snare Vine it replaces; a shell in the air always lands | 3 at 4P with vines | 1 token; never inside 5 u |
| `enemy/sapper` | Sapper | none; *bites guarded objects* | hits never turn it (`angerTicks` 0); pushes, pulls and falls work | 5 on one engine | cap 2 / 3 / 4 / 5 beside Cutters |
| `enemy/crowd-slammer` | Crowd Slammer | none; *slam as the Slammer's* | aims between two players within 4 u, else 0.5 s ahead of one | teams on a revive marker | shares the Slammer's tokens and cap |
| `elite-trait/rallying` | Elite: rallying | `enemy:elite` + *`elite-trait/rallying`* | +25% walking speed to others within 5 u, in the one enemy move-speed pool; several never add up; chill counters it | hasted pair + Crawler mass | 5.4 u/s cap |
| elite pairs | Two traits (A4+) | `enemy:elite` | both traits in full: armor under its cap, speed bonuses in the one pool, one death burst | armored + regenerating on a Brute | caps of each trait |

**Bosses in stages** (`link.stages`; The Retriever): parts of one fight share their phases and one HP bar. Each part's HP stops at its own next phase until all the parts that phase needs are there; damage past that is lost for HP but still counts against a hook. A part that is done, sits a phase out or waits its turn is **away**: nothing can target, hit or touch it. No kill window and no rage: any order wins.

**Linked bosses** (a boss wave's `params.link`; The Brood): one dies → the **window**, 12 / 9 / 9 / 9 s by players up (longer if someone goes out, stopped during a phase breather), in which the rest take +25% damage (same pool and +60% cap as Mark and Weaken). Missed → **Enraged**: pauses × 0.7, walking × 1.2; dashes and wind-ups unchanged, slows work as usual, never immune. All dead on one tick = won, no window. Area damage on both at once is the intended fast win.

### 12.9 Content in data with no hand note yet
The generator will mark these `TBD: no hand note` (listed 2026-12-19 from `game/content/base`): `weapon/auto-shotgun`, `item/targeting-chip`, `enemy/vent`, `enemy/terminal` (objective targets, rules §7.2), `enemy/warden-unit`, `enemy/lockdown-core` (bosses, rules §7.1, §7.3, §7.4). Part weapons `weapon/coilgun-arc`, `weapon/cryoflare-mines`, `weapon/shatter-baton-jab` fold into their parents (§12.1). TBD: systems-designer writes their notes through `/new-content`.

## 13. Build checklists by milestone (history)
What each registration pass asked the build for. Kept by milestone on purpose: they are dated checklists, not rules. N1 Elements pass 1: §4.10.10.

### 13.1 M2 (old §10.5; Proposed 2026-11-04; summary for tech-architect)
| Kind | IDs |
|---|---|
| Triggers (tags) | `trigger:on-hurt`, `trigger:on-freeze`, `trigger:on-fire`, `trigger:on-self-disable` |
| Stats | `stat/chain-jumps`, `stat/chain-radius`, `stat/chain-damage`, `stat/chain-can-react`, `stat/reaction-damage`, `stat/fusion-fee` |
| Status | `status/brittle` |
| Verbs / behaviours | `verb/detonate-deployables`, `behaviour/hydra-gland`, `behaviour/targeting-eye`; existing verbs with new params (`spawn-area`/`deal-damage` `perStat`/`perCount`; `grant-currency` `fractionOfWallet`/`max`; `buff` target `allies-in-radius`) |
| Effect-model fields | modifier `when`; effect `if.crit`, `if.targetState`; effect `cooldownFrames`; `perCount` + `count-source` registry (`count/strains-held`, `count/empty-weapon-slots`, `count/player-level`) |
| Content fields | mutation `exclusiveTo`, `offerWeight`; item `unique`, `rarity`; Evolved hybrid `parts` (auto/aimed, each with delivery and element) |

### 13.2 M3 (old §11.13; Proposed 2026-11-06)
| Kind | IDs |
|---|---|
| Registries | `branch-rewards`; `target-kinds` (`target-kind/enemy`, `target-kind/objective`) |
| Plug-ins | `objective/purge`, `/hunt`, `/hold`, `/lockdown`, `/escape`, `/boss`; `reward/none`, `/grant-currency`, `/grant-xp`, `/item-pick`, `/shop-rules`, `/exchange` (M3 stub); `branch-condition/min-active-players` |
| States | `state/immune`, `state/exited`, `state/down` (solo second wind) |
| Fields | enemy *countsForQuota*, *huntTarget*; objective target *hp*, *armor*, *autoTarget* `fallback`; damage *damageSource* `environment`; biome branch *reward*, *default*, slot *fallback*; branch reward *paysOnFail*; wave *timeBonus*; `shop.json` *specialShop* block. Removed: soft-limit currency/XP shrink (`shrinkXp`) |
| Commands | break command `vote` |
| Tags | none |

### 13.3 M3 playtest (old §12.7; Proposed 2026-11-13; summary for the build)
| Kind | IDs |
|---|---|
| Stats | `stat/heal-drop-chance`, `stat/heal-pickup-power` (new stat roles) |
| Registries | `roles` (`role/balanced`, `/tank`, `/support`, `/damage`, `/control`) |
| Data blocks | `progression.json` *healPickups*, *startingPicks*, *startingFreeRerolls*, *freeRerollMax*; `combat.json` *evolved*; `shop.json` *evolvedSellTierOffset*; `tags.json` *display*/*blurb* on `family:` values, *reach* on `delivery:` values |
| State | heal pickups on the floor; per-player free reroll tokens; held weapon *level* + *feedPoints*; pending pick *only*; prep-break phase |
| Commands | `action/buy` *Target* `add` \| `merge`; new `action/buy-fuse`; `action/combine` also feeds |
| Tags | none |

### 13.4 M4 characters (old §13.4; Proposed 2026-11-14)
| Kind | IDs |
|---|---|
| Content fields | character *aura* (same `PlayerAuraDef`) + aura *selfScaleShare*; `verb/apply-status` *maxActiveTargets*; modifier `when: { aimed: false }` |
| Sim | hit origin aim flag carried by projectiles, lobs, zones, deployables (G16) |
| Characters, mutations | `character/triage`, `character/sightline`; `mutation/stim-injectors`, `mutation/spotter-lens` |
| Tags, stats, statuses, triggers | none |

### 13.5 M5 co-op (old §15.5; Proposed 2026-11-17; summary for the build)
| Kind | IDs |
|---|---|
| Data blocks | `combat.json` *revive* {*radius*, *channelSeconds*, *groupSpeed*, *hitPauseSeconds*, *leaveGraceSeconds*, *hpFraction*, *invulnSeconds*}; `shop.json` *reviveCharge* {*t3PriceMult*, *teamPriceMult*, *risePerBuy*, *maxPerBreak*, *confirmSeconds*}; `shop.json` *exchange* {*taxRate*, *minAmount*, *passFeeRate*, *requestSeconds*, *maxOutgoing*, *maxIncoming*}; `branch-rewards.json` row *sellsReviveCharge* |
| States | `state/left`; revive channel per marker; holds |
| Commands | `leave`; break commands above |
| Lints | `passFeeRate ≥ taxRate × sellFraction`; revive numbers > 0; `groupSpeed ≥ 1` |
| Tags, triggers, stats | none |

## 14. Rule index: old → new section numbers
For links written before 2026-12-19 (N1 Issue 12). Unchanged: §1, §2, §3, §4.1–§4.9. Review notes below this section still use the old numbers.

| Old | New | What |
|---|---|---|
| §1 | §1 | Tag registry, Not-tags table |
| §2 | §2 | Damage formula order |
| §3 | §3 | Cascade safety |
| §4, §4.1–§4.9 | §4, §4.1–§4.9 | Status rules (unchanged) |
| §5 (Rules by topic) | split, below | — |
| §5.1 | §2.1 | Stat stacking |
| §5.2 | §6.1 | Character restriction rule |
| §5.3 | §5.1 | Hybrid weapons |
| §5.4 | §5.2 | Evolved tag budget, power target, dual-element parts |
| §5.5 | §2.2 | Shared debuffs |
| §5.6 | §5.4 | Summons, deployables, dropping a weapon |
| §5.7 | §3.1 | Kill credit |
| §5.8 | §7.1 | Resist flags: elites and bosses |
| §5.9 | §9.1 | Co-op ownership defaults |
| §5.10 | §2.3 | Damage taken by players |
| §5.11 | §5.5 | Self-disables and heat cycles |
| §6 (matrix) | §2.4, §3.4, §4.11, §5.6, §6.3, §7.5, §9.5, §10.2 | Each row moved to its system: pools, speed pool, player DR → §2.4; on-hit / on-death / DoT / on-kill / zone-tick cascade → §3.4; statuses, freeze, shields, reactions → §4.11; aiming, hybrid, dual-family, fusion, summons, deployables, heat, Evolved recipes → §5.6; mutations, strains, fills, characters, Ricochet → §6.3; resist, Threat, wind-up interrupt, elite traits → §7.5; support, pack bonus, pickup range → §9.5; Lockbox, Recipe Scanner → §10.2 |
| §7 | §3.3 | Effect model |
| §8 (degenerate builds) | §2.5, §3.5, §4.12, §5.7, §6.4, §7.6, §10.3 | Boss debuff stacking → §2.5; proc flooding, Overclocked cones (S-3) → §3.5; dual-element + Volt 3, Cryo Failure freeze (S-2), Spore Combust (S-1), Galvanic chains (S-4) → §4.12; wide Evolved tags, Acid + Incinerator, Cryo drones, mine carpets, Napalm Lance, Shatter Baton, Cryoflare boss → §5.7; Bulwark on-hurt farm → §6.4; Shield projector TTK wall → §7.6; summon + on-kill economy → §10.3 |
| §9 | §12.3, §12.7, §12.8 | Slice registry (hand notes: weapons, characters, enemies and elite traits) |
| §10, §10.1–§10.4 | §12.5 (strains, mutations), §12.6 (items), §12.4 (Evolved) | M2 registry |
| §10.5 | §13.1 | M2 data needs |
| §11 | §7, §8, §9.3, §10.1 | M3 registry, split |
| §11.1 | §8.1 | Wave objectives as plug-ins |
| §11.2 | §7.2 | Objective targets |
| §11.3 | §8.2 | Hunt targets |
| §11.4 | §8.3 | Hold zones |
| §11.5 | §8.4 | Escape: gas, pad, exited players |
| §11.6 | §10.1 | Branch rewards |
| §11.7 | §7.3 | Lockdown AI doors, terminals, core |
| §11.8 | §7.4 | Immune state |
| §11.9 | §8.5 | Soft and hard limits; time bonus |
| §11.10 | §9.3 | Solo second wind |
| §11.11 | §7.5, §8.6, §9.5, §10.2 | M3 matrix rows by system |
| §11.12 | §7.6, §8.7, §10.3 | M3 degenerate builds by system |
| §11.13 | §13.2 | M3 data needs |
| §12 | §5.3, §6.2, §9.2, §11.2 | M3 playtest registry, split |
| §12.1 | §9.2 | Heal pickups |
| §12.2 | §6.2 | Starting picks |
| §12.3 | §5.3 | Evolved levels and fusing from the shop |
| §12.4 | §11.2 | Card words |
| §12.5 | §5.6, §6.3, §9.5, §11.3 | Matrix rows (2026-11-13) by system |
| §12.6 | §5.7, §6.4, §9.6 | Degenerate builds (2026-11-13) by system |
| §12.7 | §13.3 | Data needs (2026-11-13) |
| §13 | §5.6, §6.3, §6.4, §9.5, §12.5, §12.7 | M4 characters registry, split |
| §13.1 | §12.5 (Stim Injectors, Spotter Lens), §12.7 (Triage, Sightline) | Hand notes |
| §13.2 | §5.6 (hand-aimed origin flag, G16), §9.5 (auras, Support power, G15), §4.11 (*maxActiveTargets*, G18), §6.3 (all other rows, G17, G19) | Matrix rows |
| §13.3 | §6.4 | Degenerate builds |
| §13.4 | §13.4 | Data needs |
| §14, §14.1 | §11.1 | Pause rules |
| §14.2 | §11.3 | Pause matrix rows |
| §14 "Degenerate use" | §11.4 | — |
| §15 | §3.2, §9.4–§9.6, §10.2, §10.3, §13.5 | M5 co-op registry, split |
| §15.1 | §9.4 | Revives, leaving, Exchange registry |
| §15.2 | §3.2 | Trigger payloads, proc-chain log |
| §15.3 | §9.5 (revives, out and left owners), §10.2 (bought charges, gift, pool, weapon pass, Exchange request) | Matrix rows |
| §15.4 | §9.6, §10.3 | Degenerate builds |
| §15.5 | §13.5 | Data needs |
| §16, §16.*n* | §4.10, §4.10.*n* | Elements pass 1 (Approved), same sub-numbers |

## Review notes
Notes below 2026-12-19 use the **old** section numbers; §14 maps them.

**Revision 2026-12-19 (N1 Issue 12, regroup by system), systems-designer:** the doc is grouped by system (§2 damage, §3 triggers, §4 statuses/elements/reactions, §5 weapons/fusion/summons, §6 characters/mutations/items, §7 enemies/bosses, §8 waves, §9 co-op, §10 economy, §11 pause/UI) instead of by milestone; each system section ends with its matrix rows and degenerate builds. §1, §2, §3 and §4.1–§4.9 keep their numbers; old §16 is §4.10 with the same sub-numbers. Per-content tables (old §9, §10.1–§10.4, §13.1) are now hand notes in §12, with IDs, plus the generator spec (§12.1) and tag → rules table (§12.2) for `interactions-rows.md`. Data-needs summaries moved to §13 (history). No rule changed; status markers kept (old §16 stays Approved). Added to §1: `trigger:on-dash-end` (asked for by the 2026-11-06 main-session note; also listed among §3 root events) and `enemy:heavy` (resolves the old "Not tags" TBD by registering it), so `game/tools/lint-allow.json` can drop both entries. Spring Tendons' hand note now shows `on-dash-end`. Links in other docs to the old numbers are listed in the Issue 12 report; their owners update them.

**Revision 2026-11-24 (N1 Issue 1, elements pass 1), systems-designer:** new §16 answers the 2026-11-13 combat-designer note: all five number proposals **accepted** (chill 0.10, jolt 2 × 0.3, corrode `vulnerabilityPerStack` 0.03, Thermal shock 1.0, `reactionBaseFloor` 10), with two guards added to the floor (root triggers only; not scaled by steps 2–4) and one base for everything the reaction seeds. Optional item 6 (`verb`, `blurb`) accepted. Help line fix: §16.2 F8. §4.2, §4.9 and §5.5 rows updated to match. Plus readability asks per element, the ally-combo readout, solo access through shop affinity, and the hint split with Q-168. No new tags. Balance-analyst: S-1 re-run, Tesla pack check, dual-element Evolved band, 4P boss TTK with Weaken. Proposed.

**Revision 2026-11-17 (M5 Issue 1 specs check), systems-designer:** new §15 registers 2P+ revives, bought charges, `on-kill`/`on-reaction` payloads and the proc-chain log fields, Exchange tax/fee/holds, and "continue without Pn" (`state/left`, `leave`), with matrix rows, degenerate builds and data blocks. §5.9 gains the out-owner self-effect rule and a left-player row. §5.7 and §4.2 checked against `coop.md`: consistent, no change. Open: Q-150, Q-151 (drafted for the user); stand-up invulnerability kind (§11.10 text vs build) and the push-out pulse (combat). Proposed.

**Revision 2026-11-17 (pause, qa-lead G11), systems-designer:** new §14 registers pause (menu, disconnect, auto) and abandon from the Approved pause spec and Q-130 to Q-135: client-only, every sim clock freezes, no top-up, held-input filter before the recorder, abandon earns 0 research. §11.9 wave-clock wording unchanged (consistent).

**Revision 2026-11-14 (Q-114, M4 characters), systems-designer:** new §13: Triage (support, regen aura as a character `aura` field), Sightline (aimed specialist, modifiers only), exclusives Stim Injectors and Spotter Lens; 13 matrix rows, 4 degenerate builds. No new tags. Pending build pieces: character *aura*, `apply-status` *maxActive*. **Then (balance + QA notes):** numbers synced to the specs; **G15** (largest candidate per stat, never a sum), **G16** (hit origin aim flag for every aimed condition), **G17** (hybrid net per aim state), **G18** (`maxActiveTargets` edges; one name), **G19** (regen on live wave ticks) answered in §13.2; Hydra extra-shot share 0.35 → 0.6 (data).

**Revision 2026-11-13 (M3 playtest: Q-108 to Q-110, C3), systems-designer:** new §12 (heal pickups, starting picks, Evolved levels and shop fusion, card words), two new stats in §5.1, role/pickup/Evolved-level/card-word/pick-restriction rows in the "Not tags" table, `tier:evolved` definition and §5.4 power target revised, §5.9 co-op rows. No new tags or triggers. The 2026-11-13 combat-designer element note (C13) below is still to be answered.

**Revision 2026-11-06 (Q-091 to Q-099 + M3 digest bookkeeping), systems-designer:** §11.9 rewritten: the soft limit only ramps spawns, nothing shrinks (Q-091; m(t) removed); a fail costs only the branch reward and a Hunt target's reward (Q-092); the Exchange still opens after a fail (Q-093); new fast-clear time bonus at step 2b, before the branch reward, seen by Lockbox (Q-099). Boss hard limits (Q-094), Hold `min(k, A)/A` + one meter per zone (Q-098), Hunt +1 at 3P+ (Q-097), anti-stall (Q-095), environment kills drop nothing (C6), sectors, summons-vs-doors note (C8), second-wind numbers and no pulse (C1). Still TBD: Lockdown AI limit, Escape seal-timer fail, time-bonus numbers and Escape/boss eligibility, gas vs dodge/DR.

### 2026-11-14 qa-lead (new-content QA check; cases TP-m4-55 to 89 in `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G15** §13.2 "strongest same-stat aura per player": state that the holder's *self* value is one candidate in that max (as built in `TickAuras`), so a Triage near another Triage gets max(self, ally), never the sum.
- **G16** §1 `when: aimed` "hit aimed by hand" vs the build reading the owner's current aim state; `if: aimed` reads the hit flag. Needs one rule (proposal: the hit's origin flag; deployables and zones carry the placing shot's flag). Affects Neural 2 and Focus Serum too.
- **G17** Row "Sightline modifiers × `mode:hybrid`": with no `when` on the malus, a hand-aimed hybrid hit nets 0. State the net per aim state.
- **G18** Row "`verb/apply-status` *maxActive*": define lands-vs-blocked, same-target refresh, pierce order, non-enemy and immune targets; one field name with Flare's `maxActiveTargets`.
- **G19** Add a row: regen ticks only on live wave ticks (none on wave end, break, immune breather).

### 2026-11-14 qa-lead (M4 QA plan, `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G07** Difficulty knobs (`difficulty.md` Base modes) have no rows here. Conflict: §5's enemy move-speed row puts "difficulty/ascension speed mods" in the additive pool, while `eliteSpeedMultiplier` is specced as × `moveSpeed`. Missing rows: enemy damage × (source side, before DR and the vulnerability pool; dropped when a projectile changes owner; effect on `on-hurt` amounts like Reactive Plating and Myo 3), telegraph × vs stun/freeze interrupts, budget × vs the soft-limit spawn ramp. Charter C3 in the plan tests these.

### 2026-11-13 combat-designer (M3 playtest C13 / F24, elements; approved by the user for build "with the owners' specs first")
Full reasoning: `weapons.md` "Element identity: one verb each". Presentation (layered status shader, a shape, cue and name per reaction, glyph + verb on cards) needs no change here. These need your call, since they touch §4.2 / §4.4 / §4.9 rows and `statuses.json` / `reactions.json`:
1. **Chill `slowPerStack` 0.07 → 0.10** (§4.4 / §4.9 range 0.06–0.08 → 0.08–0.12). −7% isn't visible; 4 stacks in the lockout = −40%, floor and boss cap unchanged.
2. **Jolt chain `jumps` 1 → 2, `damageShare` 0.4 → 0.3** (both inside the §4.9 ranges, 1–2 and 0.3–0.5). Two arcs read as "chain"; +14% for shock weapons in packs, 0 on lone targets.
3. **Corrode gains `vulnerabilityPerStack` 0.03** (5 stacks = +15%, vulnerability pool, cap +60%), keeping shred and DoT. A **rule change**: an element status joins the vulnerability pool next to mark and Brittle (§4.5, §5.5). Why: armor is rare in the slice (Brute 5, armored elites), so corrode does almost nothing visible; "Weaken" works on every enemy and on bosses, and is a co-op verb.
4. **Thermal shock `damageFraction` 0.5 → 1.0** (§4.9 range 0.3–0.6 → 0.8–1.2). Its armor break is invisible on 0-armor enemies.
5. **Reaction damage floor** (§4.2 formula): base = max(the triggering hit after step 4, `reactionBaseFloor` **10** × the triggering slot's tier damage), then the reaction-damage pool and steps 6–8 as now. Fast or zone triggers (Incinerator 2.7, Acid 2.7, Spore tick 4.5, Tesla 6) make reactions of 2–12 damage today. Suggested home: a top-level `reactionBaseFloor` in `reactions.json`. Balance should check the Spore + Incinerator Combust loop (§8) with the per-victim blast cap.
6. Optional: `elements.json` rows gain `verb` (Burn / Freeze / Chain / Weaken) and `blurb` (one player line) for cards and Help. Presentation fields, like `color` and `glyph`.
Also, `presentation/help.json` says "Reactions across players come in a later build", but the sim already reacts on any owner's status (`World.TryReact` ignores the stack owner, matching §4.1). The Help line should be corrected (main session, with ui-ux).

### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G01 (§11.10 "no charge spent on the objective tick"):** the build spends the charge at damage time (`World.Revive.cs` `OnPlayerOut`), before the objective check. [BUG-0006](../qa/bugs/BUG-0006-second-wind-charge-spent-on-winning-tick.md).
- **G02:** the build marks a solo down as out (only the wipe check counts it as up). Please define one "players up" for requirements (the down counts, but never charges Hold or exits Escape), so Escape doesn't end vacuously, the Lockdown AI need never hits 0 and Hold never divides by 0.
- **G03:** §11.10 says stand-up i-frames are hit-only; the build gives 2 s of full invulnerability (gas and hazards too), as Issue 12 says. Pick one. Proposal: keep the built one.
- **G06:** register `status/overheated` (Warden): does it join the vulnerability pool with mark + Brittle? Proposal: yes.
- **G07:** §11.7 needs a row for deployables already on a segment when it rises (mines, Frost Treads patches). Proposal: deployables despawn with no burst; friendly `zone` patches stay.

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): §11 **Revise** (bookkeeping)
- §11.9: XP shrink → Q-091 (game-director backs your "both", floor 0.5). The spawn ramp is settled at +10%/10 s, cap +30% (difficulty moved to it), so drop the "+5%" recommendation.
- §11.4: Hold uses A (settled, both docs agree); the multi-zone TBD → Q-098 (rec: one meter per Hold zone).
- §11.1: boss waves get limits per Q-094 (rec: mini-boss hard limit, biome boss soft only); no enrage.
- §11.5: gas kills **drop nothing** (`m3-wave-types.md`; digest C6). Same for the live floor.
- §11.7: summons vs doors, recommend ignore; combat-designer settles (C8). §11.10: numbers settled at 50% / 2 s / 2 s, no pulse in M3 (C1). Lockdown AI "zones" → **sectors** (glossary).

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- **G08:** Cryo-Lattice's cooldown is "20 f per weapon"; built per weapon ID, so two copies share it (your 2026-11-06 note). Proposal: per weapon copy (owner + loadout slot), the same key as the BUG-0002 zone fix. Please make §1 "Effect cooldown" say which.
- Targeting Eye: "focus dies with the target". Please add that a despawned or off-screen focus target reverts autos the same tick and a new enemy never inherits it (TP-M2-76).
- Wave-end clearing of effect cooldowns, timed buffs and the focus target is raised as G03 in `core-loop.md` notes.
- The "not built yet" list from your note is in `docs/qa/known-issues.md` for the playtest.

### 2026-11-06 main session → systems-designer: §10.5 as built (pending engine pieces, commits 89c516b…c7e087a)
Every §10.5 item is in the sim with tests. Where the build differs from the spec names, please fold it into §1/§10 when convenient:
- `verb/spawn-area` is `verb/area-damage` (params `perLevel`, `perStat`, `share`, `excludeTarget`, `statusStacks`, `knockback`, `proc`, `react`); friendly patches/clouds are `verb/spawn-zone`.
- **New trigger `trigger:on-dash-end`** (Spring Tendons fires at the dash end, as its spec says, instead of reading `on-dash` with a position flag).
- Shard Spine uses `verb/seek-hits`: instant follow-up hits on the 3 nearest (no flying projectile yet).
- Hydra Gland is `trigger:on-fire` + `verb/extra-shots` (not `behaviour/hydra-gland`); Targeting Eye is a stat role `stat/focus-target` (seconds) read by auto targeting (not `behaviour/targeting-eye`); Taunt Gland's aura is a mutation `aura` field + `stat/damage-reduction` in the §5.10 DR product (not `buff` with `allies-in-radius`).
- Evolved hybrids: `autoPart` (a hidden part weapon) + `hitElement` instead of `parts[]`; Napalm Lance uses `elementCycle`.
- Vulnerability (mark, Brittle) now also multiplies reaction damage and follow-up hits ("+20% damage from everyone").
- Not built yet (left as notes in the data files): hybrid hand hits at half for Neural 3 and Hydra (`mode:hybrid` doesn't qualify for Hydra); Napalm Lance's fallback first-enemy-only jet; Cryoflare's unarmed-mine detonation at arm time and mark `maxActiveTargets`; Rot Grinder clouds are per 60 f cooldown rather than per hitting revolution; effect cooldowns are per owner or per weapon ID (two copies of one weapon share).

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Make the tag registry a closed, namespaced vocabulary (`family:`, `delivery:`, `element:`, `mode:`) with a validator: `melee` is defined twice; `pierce` and `blade` are unregistered; `fused`/`evolved` is a duplicate.
- Recursion guard covers hits only: on-death spreads and reactions need a deferred event queue, a per-tick budget, and to count toward the depth limit.
- Status semantics: refresh vs stack, per source vs per element, does a reaction consume statuses. Scope of the per-target reaction cooldown (per pair, per reaction, per source); it may block cross-player combos.
- §2 step 6 still lists a weak-point bonus (contradicts Q-027/Q-035). The `reaction` tag lists 4 of the 6 reactions.
- Effect model for ADR-0003: stat modifiers with tag filters + parameterised trigger→action verbs + C# behaviours by ID for bespoke ones.

**Revision 2026-11-03:** resolved closed namespaced registry (no `fused`, `blade`, duplicate `melee`; `effect:pierce`), weak-point bonus removed, cascade queue + depth 3 + 2,000/tick budget, status/reaction rules with all 6 reactions, hybrid half strength, dual-family higher stat, summon cap, debuff floor/cap, kill credit, boss resist flags, character restriction rule, effect model; still open: hybrid auto-half aim direction (combat), deployable cap, Threat vs shooters, bridge on hybrids, boss per-hit cap, all numbers (balance).

**Revision 2026-11-03 (M1 Issue 1):** added §4.3 element status on hit (implicit from the element registry; coefficient gates, doesn't scale; stacks and throttle as weapon data) and two matrix rows. A routine systems call inside Q-014/Q-040 and `progression.md` §3.3 ("a filled element applies statuses"), so no open question. Slice items are registered in a later pass.

**Revision 2026-11-03 (M1 Issue 1, registration):** registered all 27 slice specs (§9) and their worst combos (§8, sim tests S-1 to S-3). Registry: second `delivery:` on base weapons only when both are real (Cryo Grenade `projectile`+`area`); `effect:status` only for explicit extra statuses (element statuses implied); `effect:support` player-side only; elite traits, enemy attack `form`/`damageKind`/`targeted`, statuses and `resist.*` are data registries/fields, not tags; `resist.displace` added. Rules: §2 step 8 shield absorb (after the clamp); §3 zone ticks as roots, enemy actions outside the queue; §4.3 follow-up status applications (chains, spreads) don't react by default + ≤ 1 reaction blast per victim per type per 0.5 s; §4.4 freeze at 5 stacks (range 4–5), 60–120 f, global re-freeze lockout `max(90–120 f, last freeze)` (uptime ≤ 50%), Shatter needs frozen; §4.5 non-element statuses (`status/mark`, `status/shield`); §5.1 enemy move-speed pool; §5.5 slot stacks vs instance debuffs; §5.6 summon/deployable inheritance, Overclocked heat, deployable caps (2 default, Mine Layer 4, 8 per player) and owner-out; §5.8 one aligned elite/boss resist table (elites ×0.5, bosses never freeze → Frosted). Folded in balance-analyst's parallel batch notes (threshold 5, 60 f freeze, per-victim blast cap, non-reacting spreads, armor cap 15, burst grace 30 f, armor × Threat DR clamp; recipe filled-element rule matches theirs). Cleared: deployable cap, Threat vs shooters. Routine systems calls inside existing decisions, so no open question. Review notes left in `weapons.md`, `enemies.md`, `levels-and-bosses.md`, `characters.md` and affected specs. Still open: shield vs HP% checks, all numbers (balance), sim tests S-1 to S-3.

**Revision 2026-11-04 (M1 QA gaps):** resolved G01 reaction choice (§4.8, one reaction per application by data `priority`), G03 burn as a hit snapshot (§4.6, `dotFraction` 0.10; DoT ticks skip the min-1 clamp), G04 stacks at the cap (§4.7), G05–G07 vent latch, which cycles heat, dash ignores the speed pool (§5.11), G22 reaction and status numbers (§4.9; Frostbite patch ticks are roots that don't react, replacing the §4.3 TBD), G24 dropping a weapon (§5.6), and the combined player DR clamp (§5.10, `playerDrCap` 0.65, dodge separate). Routine systems calls inside existing decisions (Q-014, Q-040, balance report), so no open question. Data follow-ups for the code session: burn/corrode `dotFraction` instead of `damagePerSecond`; `reactions[].priority`; chill `slowPerStack` 0.1 → 0.07 and `freezeSeconds` 1.5 → 1.0 (60 f) to match §4.4/§4.9; jolt `radius` 3 → 2.5, `damageShare` 0.3 → 0.4; `playerDrCap`. Also: Frostbite patch corrode snapshots the triggering hit, stored on the patch (§4.6, §4.9, matrix row); "none in the slice" corrected.

**Revision 2026-11-06 (M3 Issue 1, registration):** added §11: objectives as plug-ins (contract, same-tick order, `on-wave-end` on fail, Purge counting); `target-kinds` registry with objective targets (vents, terminals: damage only, no `on-hit`/lifesteal/kill, strict-fallback auto targeting, Targeting Eye can focus them); Hunt targets as normal elites that escape at the hard limit; Hold counting (players up only); Escape gas as an `environment` zone (no `on-hurt`) and exited players (invulnerable, untargetable, all offensive/support effects work); Lockdown AI doors block bodies only; `state/immune` for the boss breather and closed core, with a phase gate; soft-limit factor on currency and XP at the kill tick; solo second wind effects on buffs, cooldowns, auras, summons, focus and heat; 33 matrix rows; 8 M3 degenerate builds. No new tags. TBDs handed to difficulty-designer: soft-limit floor/XP and ramp, Hold denominator, second-wind numbers (core-loop vs difficulty disagree). One user question in `content/branch-rewards.md` (OQ-1, Exchange on a failed wave).

**Revision 2026-11-04 (M2 Issue 1, registration):** registered the M2 content specs (§10): 4 strains (Cryo-line, Myo, Volt-line, Neural), 20 mutations, 10 items, 6 recipes/Evolved weapons. New triggers `on-hurt`, `on-freeze`, `on-fire`, `on-self-disable` (§1); `status/brittle` (§4.5); reaction-damage pool (§4.2); chain-jump stats with the depth-3 cap (§5.1); M2 root events (§3); §5.4 clarifications (`effect:status` outside the budget, Evolved power target, elements split by part, single-element fallback); bridge-on-hybrid TBD resolved as proposed (§6); 30 M2 matrix rows; 5 M2 degenerate builds incl. sim test **S-4** (§8); new effect-model fields listed for tech (§10.5). Routine systems calls inside Q-006/Q-014/Q-015/Q-045, so no open question. Noticed: `enemy:heavy` is in data but not in §1 (TBD).

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G01 reaction priority (decision):** chill below `freezeAt` + jolt coexist (§4.4), and any pair on cooldown coexists, so a third element can match two reactions: burn on chill + jolt → Thermal shock or Overload? Cryo on burn + corrode (Combust on cd) → Frostbite or Thermal shock? Needs a deterministic rule (fixed order, or both).
- **G03 burn model (decision):** `statuses.json` burn is flat 4/s; balance proposes a hit snapshot (8–12%). Every DoT expectation in the plan depends on it.
- **G04 stack at cap (decision):** a 5-stack slot and a new player's application: refresh only, or replace the oldest/weakest stack (owner + snapshot)? Decides 4P DoT credit.
- **G18 / G19 wave end:** §5.6 covers deployables and zones; bullets and grenades in flight, queued follow-ups with carry-over and live DoTs at despawn aren't specified. Same-tick order: last player's lethal hit on the frame the Survive timer hits 0 (success or run over?).
- **G22 data:** Shatter fraction, Combust radius/spread stacks, Thermal shock break size/duration, Conduct jumps (and its behaviour with no jolt chain), Frostbite patch radius/duration/cap and whether its ticks are roots (§4.3 TBD), jolt chain numbers, corrode shred per stack, `slowPerStack`. Issues 11–13 tests need them as data.
- **G24:** dropping a weapon (console now, selling in M2) with a live drone, mines or clouds: despawn or persist?

### 2026-11-14 main session (M4 Issue 12 built: §13)
Built as §13.2 says, with these choices: G16 hit-time swap of `when: aimed` modifiers by the origin flag (zones, zone ticks, mines and area damage carry or read it; `SimVersion` 2 because existing aimed content changes in-flight); G15 largest candidate per stat over character and mutation auras; character-aura holders going out drop their auras the same tick; G19 already held (regen only in live wave steps); `maxActiveTargets` per owner + effect, equal marks transfer to the new key. Details in the Review notes of `triage.md`, `sightline.md`, `spotter-lens.md`.

### 2026-11-17 wave-types session (Q-125 B: Escape bulkhead breakout, built)
For systems-designer to register in §11.5 (`content/waves/wave-types-pass.md` §2.1, §5): **bulkheads** are §11.7-style doors (bodies blocked, shots pass) across the gas axis; each has **release panels** (`enemy/terminal`, objective targets: damage only, no `on-hit`/`on-kill`/credit/drops, strict-fallback auto targeting). Only the next closed bulkhead's panels exist. All broken → that door opens; the gas front within `forceOpenMargin` of a closed door → it opens by force and its panels are removed with no effect. The lift opens when the last bulkhead opens. Pursuers also come from the wall vents in the open stretch ahead. Escape now has a soft limit (48 s) and a time bonus (target 32 s). No new tags.
