# M2 Build-craft: issues

Parent PRD: `docs/plan/first-playable-prd.md` · Milestone outline: `docs/plan/milestones.md` · Created: 2026-11-04 (breakdown approved by the user 2026-11-04)

Order = dependency order. M2 is solo, but every system works for 1–4 slots (per-player wallets, offers and panels; bots fill the rest). Issues 1, 2 and 3 can start right away; 4–16 use **placeholder content** (a few test mutations, items and one recipe in data) until Issue 1's specs land, then swap in the real data without code changes.

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`). Mutations, items, strains, recipes and Evolved weapons are data files.
- Every between-wave action (pick, reroll, buy, sell, lock, combine, fuse, implant confirm) is a **command** with a validated result and a failure reason (can't afford, can't equip, no slot), recorded in replays (PRD Module 6).
- Each system ships its debug-console commands (story 56) and keeps the add-on fixture, the registry lint, the golden hash (updated on purpose), the bot runner and the engine self-test green.
- Numbers are proposals from the design docs and live in data (`progression.md`, `core-loop.md`, `docs/balance/`).

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | M2 content specs + M2 QA plan | HITL | — | **Specs approved** 2026-11-05 (user: strains Cryo/Myo/Volt/Neural kept; Baseline gets Adaptive Cortex; only weapons can be sold; Napalm Lance guard per slot vs T4 parents; economy kept, plus an economy simulator, Issue 18). QA plan written 2026-11-06 (`docs/qa/test-plans/m2-build-craft.md`, Proposed; G01 nudge and G02 twin buy wait on the user) |
| 2 | Between-wave loop and commands | AFK | — | **Done** 2026-11-04 (`runs/` kind (`run/test-3`, `run/golden`); `RunPhase` wave → break → … → won/lost; break freezes the arena; wave-end return at 50% / heal 25% / dash reset / player shots cleared; `IBreakAction` plug-ins (`action/ready`) via `RunSession.Act`, recorded and replayed in order with console lines; 2P+ nudge (Q-051); bots ready up; golden now a 2-wave run; runner `--run`; client `--run` + greybox break panels with up/down menus; console `wave win|lose`) |
| 3 | XP, currency, levels | AFK | 2 | **Done** 2026-11-04 (`registries/progression.json` (values from `economy-m2.md`): kill XP to every player and currency drops, both × player-count factors, elites ×3, optional per-enemy `xp`/`currency`; level curve base 86 + 22/level; odd = stat pick, even = mutation pick, queued in order; floor pickups with nearest-player magnet and `stat/pickup-range` (new role), capped at 150 by merging; wave-end pull-in split evenly; HUD level/XP/picks/currency; gold pickups; console `give xp|currency`, `level`) |
| 4 | Stat picks + reroll | AFK | 3 | **Done** 2026-11-04 (`registries/stat-picks.json` (economy-m2.md §8: 20 cards, tiers I–III, odds by level, lean ×2); offers rolled on the player's RNG stream at break start / after a pick or reroll, oldest pick first; `action/pick`, `action/reroll-pick` with the §5 cost curve (separate per-break counters, rerolls block in `progression.json`); picks carry over; bots take card 0; break panel section with cards + reroll price) |
| 5 | Mutation offers + serums | AFK | 4 | **Done** 2026-11-04 (`mutations/` kind (serum/implant, strain, slot, modifiers, effects, fill, exclusive, weight); 7 serums from the Issue 1 specs as data (Adrenal, Hypertrophy, Hypothermic, Ionized, Reflex, Coolant, Galvanic); even-level offers 2 serums + 1 implant (fills from the other kind), character `strainLean` ×2, exclusives ×1.5 (others' never roll), dead-offer filter; ranked fill sources (character first, then pick order; first fill wins); console `give mutation`. Not yet: Focus, Overclock and Adaptive Cortex need conditional / per-count modifiers (Issue 1 spec §10.5); spec ops `increased` on attack/move speed are `flat` in data (percent stats sum)) |
| 6 | Implants: 4 body slots + replace confirm | AFK | 5 | **Done** 2026-11-04 (one implant per `slot:` tag; picking one for a full slot fails with "needs confirm" until `action/pick` with `Target = "replace"`; the confirm lists the implant, strain count, set bonuses (Issue 7), max-HP and fill losses; replace removes the old one's modifiers, effects, fill (fills re-rank) and buffs, HP clamps down; new engine triggers `on-dash`, `on-hurt` and verbs `verb/area-damage`, `verb/buff` (contract-checked); 2 implants as data: Reactive Plating (torso), Spring Tendons (legs; fires at dash start, no knockback yet). Not yet: the other 8 specced implants need more verbs/behaviours (`interactions.md` §10.5)) |
| 7 | Strains + set bonuses | AFK | 5, 6 | **Done** 2026-11-04 (`strains/` kind (Cryo, Myo, Neural, Volt from the Issue 1 specs), set bonuses as modifiers + effects at counts 2 and 3, turned on/off as mutations come and go (implant replace drops them; the confirm lists them); live: Cryo 2 (+30% freeze duration), Myo 2 (+4 armor); `pending` (described, inactive): Cryo 3 Brittle, Myo 3 hurt shockwave (needs an effect cooldown), Neural 2/3 (need `when: aimed`), Volt 2/3 (need chain stats) — `interactions.md` §10.5; break panel strain line) |
| 8 | Shop: buy, sell, reroll, lock | AFK | 2, 3 | **Done** 2026-11-04 (`registries/shop.json` (economy-m2.md §2–3): 4 cards per player per break on the player's RNG stream, ~1 in 3 an item, weapon tier odds by wave, 7%/wave inflation, no duplicate cards; `WeaponSlot.Tier`; `action/buy` (no slot / can't hold / can't afford reasons), `action/sell` (40%, never the last weapon), `action/reroll-shop` (rising, per-break counter), `action/lock` (keeps card and price across rerolls and breaks); banned families not stocked; weapons `inShop`; client shop section with X / L to lock and a scrolling panel) |
| 9 | Shop items | AFK | 1, 8 | **Done** 2026-11-05 (the 10 approved items as data: 6 stat items + Lockbox (on-wave-end → `verb/grant-currency`, 10% max 15), Minimalist Kit (count modifier `count/empty-weapon-slots`), Recipe Scanner (`stat/fusion-fee` −40%, floor 25%; reveals exact hints this run), Ricochet Rounds (on-hit with `if.source` projectile filter → `verb/bounce-hit`, 4 u, 40%, follow-up, never re-bounces); `unique` items offered once; items can't be sold (Q-079); count modifiers (registry `World.CountSources`) also give Adaptive Cortex Serum (Baseline exclusive, Q-078); M0 Targeting Chip kept for tests, not stocked) |
| 10 | Combine: same weapon → tier up | AFK | 8 | **Done** 2026-11-04 (shared tier damage curve ×1.0/1.5/2.2/3.0 in `registries/combat.json` (`tierDamage`), per-weapon `tierDamage` override for count scalers; shots carry their loadout slot so a T1 and T2 copy hit differently (projectiles, lobs, mines, zones, instant hits); `action/combine` (free, two copies at the same tier → one tier higher, slot freed; tier 4 and no-twin fail with reasons); sell value follows the tier; client combine entries. Not yet: per-tier count scalers (pierce, arcs, saws) — per-weapon data when balance sets them) |
| 11 | Fusion: recipes, fee, tier-2 gate, one Evolved weapon | AFK | 10 | **Done** 2026-11-04 (`recipes/` kind + graph lint (known parents, Evolved result, no Evolved parent, no pair twice, `fusesWith` agreement warning); `action/fuse` (Index + Target = the two loadout slots): both T2+, fee `price(40, w)`, family ban, refund 50% of extra tiers' sell value above T2, frees a slot, fresh state; Evolved never fuse/combine, not stocked, sell as T3; Coilgun as data (aimed Shock beam, pierce 6; the auto arc part waits for two-part hybrids, §10.5); console `give weapon <id> <slot> <tier>`; client fuse entries) |
| 12 | The other five Evolved weapons | AFK | 1, 11 | **Done** 2026-11-05 (recipes + data for Rot Grinder (Toxic saws), Napalm Lance (narrow burning jet with a corrode chance, ~1.3× the pair per slot, Q-080), Gunship Drone (drone at SMG rate), Shatter Baton (Shock strike that chills), Cryoflare Beacon (Cryo mines); test: every recipe fuses and its Evolved weapon hits. Pending engine pieces (`interactions.md` §10.5): two-part hybrids (Coilgun arc, Baton slam, Beacon flares), alternating dual elements (Lance), hit-spawned zones (Grinder spores); balance-analyst to check the power targets) |
| 13 | Recipe hints + discovery | AFK | 11 | **Done** 2026-11-04 (`RecipeHints`: until discovered a weapon names each partner by element-or-mode + family ("fuses with a Shock tech weapon"), then exactly with the result; the client marks a recipe discovered on the `Fused` event and saves it in the profile (`discoveredRecipes`, IDs only; removed recipes skipped with a notice); hint lines in the shop section) |
| 14 | Stat preview + detail toggle | AFK | 4, 8 | **Done** 2026-11-04 (`World.PreviewStats` runs the real stat evaluator on a copy of the player's modifiers; `OfferModifiers` covers stat cards, mutations, set bonuses that turn on or off and implant replaces; the break panel shows changed stats for the entry under the cursor, Y / Tab toggles every stat; items preview their modifiers; test: preview = real stats after taking the card, across seeds. Not yet: weapon, combine and fusion previews (they change weapons, not stats; ui-ux to design a weapon-DPS line)) |
| 15 | Character restrictions in shop and offers | AFK | 5, 8 | **Done** 2026-11-04 (banned families are never stocked (absent beats greyed-out, economy-m2.md §2); buy and fusion results check `WhyCannotHold` with the reason; mutation offers carry no weapons, so nothing to block there; tested with a firearm-banned test character) |
| 16 | Build-craft bots + batch reports | AFK | 4, 5, 8 | **Done** 2026-11-04 (`BotBreak` policies through the session: fuse known recipes, combine twins, buy (twins first, else cheapest), stat cards by `botPreference` in `stat-picks.json`, mutations toward held strains with implants into free slots (confirming replaces), ready; `run --run <id>` reports waves, level, currency left, mutations and P1 loadout per seed plus a choice-rate table (picks, buys, combines, fuses). Finding: in `run/test-3` solo bots rarely clear wave 1, so few picks show; a balance item for the M2 pass) |
| 17 | M2 playtest | HITL | 1–16, 18, 19 | **Folded into the M3 playtest** (user 2026-11-06: no time for a proper playtest now). The checklist in `docs/qa/test-plans/m2-build-craft.md` runs with M3's; the build at c76a718 is exported |
| 19 | Pending engine pieces (`interactions.md` §10.5) | AFK | 5–7, 11, 12 | **Done** 2026-11-06 (user: "build them first", before Issue 17. A: conditional modifiers `when` + chain stats → Focus Serum, Overclock Serum, Synapse Relay, Neural 2, Volt 2/3. B: effect cooldowns, `on-dash-end`, `on-self-disable`, `verb/spawn-zone`, knockback with resist rules → Myo 3, Spring Tendons (dash end + push), Discharge Coil, Frost Treads. C: `on-freeze`, `status/brittle`, `if.crit`/`if.targetState`, `stat/reaction-damage` → Cryo 3, Neural 3, Cryo-Lattice, Shard Spine. D: mutation auras + `stat/damage-reduction`, `stat/focus-target`, `on-fire` + `verb/extra-shots` → Taunt Gland, Targeting Eye, Hydra Gland. E: `autoPart` two-part hybrids, `hitElement`, `elementCycle`, `verb/detonate-deployables`, spore clouds → Coilgun arc, Shatter Baton slam, Cryoflare flares, Napalm Lance alternation, Rot Grinder clouds. 434 sim tests; small gaps listed in `interactions.md` Review notes 2026-11-06) |
| 18 | Economy simulator (expanded balance sim) | AFK | 9, 12, 16 | **Done** 2026-11-06 (`evolve-runner economy`: whole runs with the build-craft bots (god mode by default, `--no-god` to include deaths), per player per wave after each break: earned (pickups, wave-end split, sales, refunds, grants), spent, left, level, best tier, Evolved owned, items, mutations; per-setting × player-count tables plus first-T2 / first-T3 / first-fusion waves; `--set progression.<field>=a,b,c` or `shop.<field>` sweeps a value in memory (content reloaded per value, data files untouched); `--csv` for balance-analyst's tools. First finding: per-player income at 4P is ~20% above 1P (49 vs 40 per wave in run/test-3), so the Q-052 flat-income scaling is off — for the M2 `/balance-pass`. Limit: run/test-3 has only 3 waves; full curves need the 18-wave run from M3) |

---

## Issue 1: M2 content specs + M2 QA plan

**Type**: HITL
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The design content M2 ships, specced from the templates and registered in `docs/design/interactions.md`, plus the milestone QA plan:
- **~20 mutations** (serums and implants across 4 strains; some trade-offs; a few character-exclusive), `progression.md` §3.
- **4 strains** for the slice with 2- and 3-set bonuses (§3.5 picks 4 of the 8 drafts).
- **~10 shop items**: plain stat items and rule-changing items (Q-016).
- **6 recipes and their Evolved weapons** (§4 recipe table; the 12 slice weapons are their parents, Q-069).
- **Prices and curves**: shop prices by tier, reroll cost growth, fusion fee, sell value, XP curve (balance-analyst).
- **`/qa-plan` for M2**: functional checks, the command/failure-reason matrix, build-interaction charters.

### How to verify

- **Manual**: each spec exists under `docs/design/content/<type>/`, is `Proposed`, and the user approves it.
- **Automated**: none (docs). The registry lint passes once the specs' data lands in Issues 5–12.

### Acceptance criteria

- [ ] Given the specs, then every mutation, strain, item and Evolved weapon declares its tags and interactions in `interactions.md`.
- [ ] Given the M2 QA plan, then every between-wave command has its failure cases listed.
- [ ] Given the user's review, then the specs are Approved (or revised).

### User stories addressed

- User story 15: serums and implants
- User story 17: strain set bonuses
- User story 20: fusion payoff
- User story 23: shop items

---

## Issue 2: Between-wave loop and commands

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A run of several waves with a break between them: a wave ends (`core-loop.md` wave-end order), the **break** opens with one panel per player, players mark **ready**, and the next wave starts. A small run definition in data lists the waves (M3 replaces it with biomes). Break actions are **commands** (a between-wave command channel next to `PlayerCommand`), validated in the sim, recorded in replays and replayed bit for bit. The client shows a greybox break panel per player with controller navigation; bots ready up.

### How to verify

- **Manual**: `--demo --run run/test-3` plays wave → break → wave → break → wave; pressing ready starts the next wave.
- **Automated**: a replay with break commands verifies; the golden scenario includes a break; an invalid command returns a failure reason and changes nothing.

### Acceptance criteria

- [ ] Given a run with 3 waves, when each wave ends, then the break opens and the next wave starts only after every active player is ready.
- [ ] Given a break command, then it's recorded and the replay reproduces the same state hash.
- [ ] Given an invalid command (wrong phase, unknown target), then it's rejected with a reason and the state is unchanged.

### User stories addressed

- User story 18: a shop after every wave (the break it lives in)

---

## Issue 3: XP, currency, levels

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Kills give **XP to every player** and drop **currency** pickups; both scale per kill by player count (`difficulty.md` co-op table, Q-052). Per-player wallets; currency on the floor is pulled in and split at wave end (`core-loop.md`). An XP curve in data gives levels; each level queues a pick (stat on odd, mutation on even) for the break. HUD shows XP bar, level and currency. Console: `give xp`, `level up`, `set currency`.

### How to verify

- **Manual**: kill enemies, see currency drop and the XP bar fill; levels show up as queued picks in the break panel.
- **Automated**: XP per kill × player count matches the formula; floor currency is split evenly at wave end; bots reach about the curve's target level per wave.

### Acceptance criteria

- [ ] Given a kill, then every player gets the kill's scaled XP and the currency drop is scaled by player count.
- [ ] Given the wave ends, then floor currency is pulled in and split evenly among all players.
- [ ] Given enough XP, then the level rises and a pick is queued in level order.

### User stories addressed

- User story 13: level picks (the levels behind them)

---

## Issue 4: Stat picks + reroll

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

On odd levels the break panel offers **3 stat picks** (a stat-offer pool in data, drawn from the player's own RNG stream); picking applies a stat modifier. **Reroll** costs currency at a rising price (data). Unfinished picks carry over; nothing is auto-picked (`progression.md` §2).

### How to verify

- **Manual**: level up, open the break, see 3 stat offers, reroll (price rises), pick one, see the stat change.
- **Automated**: offers are deterministic per seed and player; reroll price follows the curve; can't-afford fails with a reason; picks carry over to the next break.

### Acceptance criteria

- [ ] Given an odd level, then 3 stat offers appear and picking one applies its modifier.
- [ ] Given a reroll, then the offers change and the next reroll costs more; without the currency it fails with a reason.
- [ ] Given an unfinished pick, when the next wave starts, then it's still queued at the next break.

### User stories addressed

- User story 13: odd levels offer stat picks
- User story 14: reroll at a rising price

---

## Issue 5: Mutation offers + serums

**Type**: AFK
**Blocked by**: Issue 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A `mutations/` content kind: serums and implants with `strain:`, effects built from the existing effect verbs, stat modifiers and element fills (`progression.md` §3). Even levels offer 3 mutations from one shared pool weighted toward the character's role, plus character-exclusive ones. **Serums** stack without limit. Element fills follow §3.3 (first fill wins). Console: `give mutation <id>`.

### How to verify

- **Manual**: reach level 2, pick a serum, see its effect in play.
- **Automated**: offers follow the weights per seed; serums stack; a fill colours only element-less matching weapons, first fill wins; mutations are data only (add-on fixture adds one).

### Acceptance criteria

- [ ] Given an even level, then 3 mutation offers appear, weighted toward the character.
- [ ] Given a serum picked twice, then both copies apply.
- [ ] Given an element fill, then only element-less matching weapons gain the element, and the earliest source wins.

### User stories addressed

- User story 13: even levels offer mutation picks
- User story 15: serums stack without limit

---

## Issue 6: Implants: 4 body slots + replace confirm

**Type**: AFK
**Blocked by**: Issue 5

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Implants fill one of 4 body slots (`slot:head/arms/torso/legs`). Picking an implant for a full slot needs a **confirm** that lists what is lost: the old implant, its strain count and any set bonus that drops, max-HP change, summons and fills (`progression.md` §3.4). Current HP clamps down, never up. HUD shows filled slots.

### How to verify

- **Manual**: pick two Arms implants; the second asks to confirm and lists the loss.
- **Automated**: replace removes the old implant's effects, fills and summons; HP clamps; cancel leaves everything unchanged.

### Acceptance criteria

- [ ] Given a free slot, then an implant goes in without a confirm.
- [ ] Given a full slot, then the confirm lists the implant, strain count, set bonus and stat changes that will be lost.
- [ ] Given a confirmed replace, then the old implant's effects, fills and summons are gone and HP never rises.

### User stories addressed

- User story 15: implants fill one of 4 body slots
- User story 16: confirm before replacing

---

## Issue 7: Strains + set bonuses

**Type**: AFK
**Blocked by**: Issues 5, 6

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A `strains/` registry in data; each mutation has exactly one strain. Holding 2 and 3 mutations of a strain grants its set bonuses (effects from data); losing one through an implant replace removes the bonus. Set-bonus spreads and chains run under the cascade rules. HUD shows strain counts.

### How to verify

- **Manual**: pick two mutations of one strain and see the 2-set bonus turn on.
- **Automated**: bonuses toggle at 2 and 3 and drop when a replace lowers the count; a new strain is data only.

### Acceptance criteria

- [ ] Given 2 mutations of a strain, then its 2-set bonus is active; at 3, the 3-set bonus too.
- [ ] Given an implant replace that drops the count below a threshold, then that bonus is removed.

### User stories addressed

- User story 17: strain set bonuses at 2 and 3

---

## Issue 8: Shop: buy, sell, reroll, lock

**Type**: AFK
**Blocked by**: Issues 2, 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A shop in each player's break panel: offers of weapons (by tier, prices from data), **buy** into a free slot, **sell** for a share of the price, **reroll** at a rising price, **lock** an offer so it survives the reroll and the next break. Per-player stock on the player's own RNG stream. Failures: can't afford, no slot.

### How to verify

- **Manual**: in the break, buy a weapon, sell another, reroll, lock one offer and see it kept.
- **Automated**: prices and sell value follow data; locked offers persist; failure reasons for no currency and no free slot.

### Acceptance criteria

- [ ] Given enough currency and a free slot, when buying, then the weapon goes in the slot and the price is paid.
- [ ] Given a sold weapon, then the slot frees and the sell value is paid.
- [ ] Given a locked offer, when rerolling, then it stays; it's still there next break.

### User stories addressed

- User story 18: buy, sell, reroll, lock

---

## Issue 9: Shop items

**Type**: AFK
**Blocked by**: Issues 1, 8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An `items/` content kind in the shop: plain stat items and rule-changing items (effects from verbs and plug-ins), ~10 from Issue 1's specs. Items stack or not per data. Console: `give item <id>` (exists; extend).

### How to verify

- **Manual**: buy a stat item and a rule item; see both work.
- **Automated**: every item from the specs loads, validates, and applies; a new item is data only.

### Acceptance criteria

- [ ] Given a bought item, then its effect applies for the rest of the run.
- [ ] Given an item marked unique, then the shop doesn't offer a second copy.

### User stories addressed

- User story 23: shop items

---

## Issue 10: Combine: same weapon → tier up

**Type**: AFK
**Blocked by**: Issue 8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Weapon tiers 1–4 as data (stat scaling per tier). Two copies of the same weapon at the same tier **combine** into one a tier higher with the shop's fuse action, freeing a slot. Buying a duplicate when a combine is possible offers it.

### How to verify

- **Manual**: own two tier-1 SMGs, combine, get one tier-2 SMG.
- **Automated**: tier stats follow data; combine frees a slot; tier 4 can't combine further.

### Acceptance criteria

- [ ] Given two copies of a weapon at tier n < 4, when combining, then one weapon at tier n+1 remains.
- [ ] Given a tier-4 weapon, then combining fails with a reason.

### User stories addressed

- User story 21: duplicates combine

---

## Issue 11: Fusion: recipes, fee, tier-2 gate, one Evolved weapon

**Type**: AFK
**Blocked by**: Issue 10

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A `recipes/` content kind: two parents → an Evolved weapon (`tier:evolved`). Fusing needs both parents at tier 2+, a fee, and a character that can hold the result's family; it frees a slot, consumes per-weapon state, bakes in elements per recipe, and refunds extra tiers (`progression.md` §4). Evolved weapons never re-fuse. One Evolved weapon end to end (proposal: Coilgun, Railgun + Tesla Coil), with greybox visuals.

### How to verify

- **Manual**: give Railgun and Tesla Coil at tier 2, fuse in the shop, fire the Coilgun.
- **Automated**: gate, fee and family-ban failures with reasons; elements carry per recipe; re-fusion fails; recipe graph lint (unknown parents, cycles) fails content load.

### Acceptance criteria

- [ ] Given both parents at tier 2+ and the fee, when fusing, then the Evolved weapon replaces them and one slot frees.
- [ ] Given a parent at tier 1, or too little currency, or a banned family, then fusion fails with that reason.
- [ ] Given an Evolved weapon, then it can't be fused again.

### User stories addressed

- User story 20: fusing tier-2+ weapons gives an Evolved weapon

---

## Issue 12: The other five Evolved weapons

**Type**: AFK
**Blocked by**: Issues 1, 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The remaining 5 recipes from Issue 1's specs as data (plus plug-ins only where a verb can't express the effect): Rot Grinder, Napalm Lance (two elements, alternation), Gunship Drone, Shatter Baton, Cryoflare Beacon (names per the approved specs).

### How to verify

- **Manual**: fuse each recipe via the console and play it.
- **Automated**: each Evolved weapon loads, fires, and stays inside the tag budget; dual-element weapons obey alternation; Napalm Lance meets its ≥ 1.3× guard in the balance sim.

### Acceptance criteria

- [ ] Given each recipe, then its Evolved weapon works in play and passes the tag-budget lint.
- [ ] Given a dual-element Evolved weapon, then each hit carries one element per the alternation rule.

### User stories addressed

- User story 20: Evolved weapons as a payoff

---

## Issue 13: Recipe hints + discovery

**Type**: AFK
**Blocked by**: Issue 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Each weapon shows its fusion partners as **hints** ("fuses with: a `family:tech` `mode:aimed` weapon") until the recipe is discovered, then exactly. Discovery is saved in the profile (presentation-only meta, no power) and survives removed content (story 67).

### How to verify

- **Manual**: see a hint, fuse, and see the exact recipe in the next run.
- **Automated**: hints derive from the partner's tags; discovery persists across profile save/load; unknown recipe IDs in an old profile are skipped with a notice.

### Acceptance criteria

- [ ] Given an undiscovered recipe, then the weapon shows a tag hint for each partner.
- [ ] Given a discovered recipe, then the exact partner and result show, in later runs too.

### User stories addressed

- User story 19: hints until discovered

---

## Issue 14: Stat preview + detail toggle

**Type**: AFK
**Blocked by**: Issues 4, 8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Every offer (stat pick, mutation, item, weapon, combine, fusion) shows a compact **before → after** of the stats it changes; a toggle shows every stat. Values come from the stat evaluator on a copy of the player (no rule duplicated in the UI). TV-readable sizes (`ui-ux.md`).

### How to verify

- **Manual**: highlight an offer and read before → after; toggle the detail view.
- **Automated**: the preview equals the real stats after applying the offer, for every offer type.

### Acceptance criteria

- [ ] Given any offer, then the compact preview lists only the stats it changes, before → after.
- [ ] Given the toggle, then all stats show.
- [ ] Given the offer is taken, then the real stats match the preview.

### User stories addressed

- User story 22: before → after preview with a detail toggle

---

## Issue 15: Character restrictions in shop and offers

**Type**: AFK
**Blocked by**: Issues 5, 8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A character's `cannotUse` rules (M1 `WhyCannotHold`) apply to the shop, mutation offers and fusion results: blocked offers are either not rolled or shown clearly marked and can't be bought.

### How to verify

- **Manual**: as a character with a family ban, see banned weapons marked or absent.
- **Automated**: buying or fusing into a banned family fails with the reason; offer rolls respect the rule.

### Acceptance criteria

- [ ] Given a banned weapon family, then shop offers of it are absent or marked and can't be bought.
- [ ] Given a fusion whose result is banned, then it fails with the reason.

### User stories addressed

- User story 24: blocked offers for restricted characters

---

## Issue 16: Build-craft bots + batch reports

**Type**: AFK
**Blocked by**: Issues 4, 5, 8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Bots make between-wave choices with simple policies (greedy by stat weight, buy upgrades, combine when possible, fuse known recipes), so headless runs play whole multi-wave runs. Batch reports per character and build: XP, currency, levels per wave, eDPS, pick and buy rates (story 59), for `/balance-pass`.

### How to verify

- **Manual**: `evolve-runner run --run run/test-3 --seeds 20` prints the report.
- **Automated**: 50-seed runs finish with 0 crashes; reports are deterministic per seed.

### Acceptance criteria

- [ ] Given a multi-wave run, then bots pick, shop, combine and fuse without a human.
- [ ] Given a batch, then the report lists XP, currency, levels, eDPS and pick rates per character.

### User stories addressed

- User story 59: headless batch runs report pick rates and economy

---

## Issue 17: M2 playtest

**Type**: HITL
**Blocked by**: Issues 1–16

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An exported build of a multi-wave solo run with levels, mutations, implants, strains, shop, combine and fusion. The user plays; then `/playtest-debrief` and `/balance-pass`.

### How to verify

- **Manual**: the user plays a full test run and records notes.
- **Automated**: exported self-test, 50-seed bot runs with 0 crashes, iGPU bench.

### Acceptance criteria

- [ ] Given the build, then the user can play a full run through every break system.
- [ ] Given the notes, then `/playtest-debrief` sorts them into owned findings.

### User stories addressed

- User story 50: a playtest build at the end of every milestone

---

## Issue 18: Economy simulator (expanded balance sim)

**Type**: AFK
**Blocked by**: Issues 9, 12, 16

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An economy simulator inside the headless runner, as part of an expanded balance simulator (user request 2026-11-05): whole simulated runs with the build-craft bots, recording per wave and per player the **drop rate** side (XP and currency per kill, pickups collected and missed, the wave-end split) against the **growth rate** side (shop prices and inflation, reroll and fusion costs, the XP curve), plus what each player could afford and bought. Output a CSV per run and a summary report (income vs prices per wave, level per wave, time to the first T2/T3 weapon and the first fusion, currency left unspent) so balance-analyst can tune `progression.json`, `shop.json` and `economy-m2.md` from data. Parameters can be swept from the command line (e.g. `--set currencyPerThreat=0.4..0.6`) without editing data files.

### How to verify

- **Manual**: `evolve-runner economy --run <id> --seeds 50 --players 1..4` writes the CSV and report; balance-analyst reads them in a `/balance-pass`.
- **Automated**: the report is deterministic per seed; income and spend columns add up (currency earned − spent = currency left); a sweep over one parameter changes only that parameter's outputs.

### Acceptance criteria

- [ ] Given a run, then the report shows income, prices, levels and purchases per wave and per player.
- [ ] Given a parameter sweep, then each value's summary is in one table, side by side.
- [ ] Given 1–4 players, then per-player income stays comparable (the Q-052 scaling check).

### User stories addressed

- User story 59: headless batch runs report XP, currency, levels and pick rates

---
