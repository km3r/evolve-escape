# Progression: mutations + weapon fusion

Status: Draft (structure decided by the user 2026-11-03; numbers and content are proposals). **§2.1, §3.1a and §4 revised 2026-11-13: Proposed** (Q-109, Q-110); **§5 elements pass 1 bullets: Approved (user, 2026-12-10)** · Owner: systems-designer · Last updated: 2026-11-24

Tags below use the closed registry in `interactions.md` §1.

## 1. The big picture
Two halves feed each other:

```
RUN START (prep break, before W1): implant pick, then serum pick (§2.1)

LEVEL-UPS (shared XP)                         SHOP (per-player currency)
  odd levels  -> stat pick                      buy weapons (tiers 1-4)
  even levels -> MUTATION pick                  combine 2 copies -> tier up
     |-- serums  (unlimited; stats, tags)       fuse a recipe pair -> EVOLVED weapon E1
     '-- implants (4 body slots; big effects)        (tier 2+ and a fee; also straight from a shop card)
               |                                feed parent copies -> E2 -> E3 (§4.1)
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
  - **Even levels: mutation pick, from Ascension 1** (serums; implants from A2). Easy to Hard have no mutations: 1 of 3 **free items** instead, and one before wave 1 (Q-230, Q-231).
    Choose 1 of 3 mutations, so **~10 mutations per run**, each a real turning point.
- **Reroll:** each pick can be rerolled for currency, with the cost rising per reroll, so it competes with shopping. Rerolls apply to both stat and mutation picks (proposal). A shared reroll pickup gives every player one free reroll token (proposal).
- Picks are **queued inside each player's shop panel** during the break, in level order (Q-051; `core-loop.md`). Unfinished picks carry over to the next break; nothing is auto-picked.

### 2.1 Starting picks (Proposed 2026-11-13; decided direction Q-110)
Before wave 1 every player picks **one implant, then one serum**. They are mutation picks like any other, outside the level track.

| Rule | Proposal |
|---|---|
| **Where** | A **prep break** before slot 0 (the "W0 break"): the normal break screen with only the picks panel (and the vote, if slot 0 were a choice point). No shop, no sell, no fuse: nobody has currency yet and the start stays fast (pillar 5). Arena = slot 0's arena, players at their spawns, no enemies |
| **Order** | Queued as two pending picks at level 0: first **implant only**, then **serum only**. Same queue as level-up picks; the implant card set shows first |
| **Cards** | 3 cards, **one kind only** (all implants, then all serums). Fewer than 3 valid: show what there is; none valid: the pick becomes a normal mixed offer |
| **Weighting** | The same as level-up offers (`progression.json` `mutationOffers`): mutation `weight` × strain lean ×2 × own exclusive ×1.5; other characters' exclusives never roll; dead-offer filter; no duplicates in a roll |
| **Rerolls** | Every player starts the run with **1 free reroll token** (range 0–2). A token is spent before currency on any pick or shop reroll, doesn't advance the cost counter, and is the same token the shared reroll pickup will grant (hold max 3, `economy-m2.md` §5). After it, rerolls cost the normal W1 price (unaffordable at 0 currency) |
| **Ready** | As in every break: picks don't block ready; an untaken starting pick carries over to the W1 break. 2P+ nudge and the optional hard cap apply. Target: prep break ≤ 15 s |
| **Level track** | Unchanged: levels still alternate stat / mutation, level-up mutation picks keep the **mixed offer (2 serums + 1 implant)**. A run now gives ~12 mutations (~10 + 2) |
| **Co-op** | Per player, simultaneous, each on their own RNG stream; identical rules at 1–4P. No scaling (it's one pick each) |
| **Not in runs** | Single-wave scenes and fixed scenes have no prep break. Debug `run goto` skips the prep break; the two picks stay pending for the next break |

Watch (balance): with lean ×2 a character often starts with **two mutations of its lean strain**, i.e. a 2-set bonus in W1. Intended as character identity, but it's early power; difficulty-designer's human-strength pass (debrief C1) must include it.

## 3. Mutations (decided structure)
### 3.1 Two kinds
| | **Serums** (`mutation:serum`) | **Implants** (`mutation:implant`) |
|---|---|---|
| Limit | unlimited | **one per body slot** (`slot:head/arms/torso/legs`, max 4) |
| Size | medium: stats, tag modifiers, element fills | **big**: behavior changes that define the build. **Always passive** (Q-055) |
| Power (Q-110) | 1 unit (§3.1a) | **≈ 2 units**: clearly stronger than any serum on a build that meets its condition |
| Replacing | — | see §3.4 |
| Visible | no | **yes**: one kit piece per strain per slot (Q-057, ~32 pieces) |
| Example | *Adrenal Serum*: +15% attack speed, +5% move speed | *Hydra Gland* (Arms): `mode:aimed` weapons fire 2 extra weaker shots in a cone |

Level-up mutation offers mix the kinds: **2 serums + 1 implant** (decided, Q-110: "keep the mixed"). The starting picks are single-kind (§2.1). Offers use the player's own RNG stream. Cards show the kind clearly (debrief C3, ui-ux).

### 3.1a Implant vs serum power (Proposed 2026-11-13; decided direction Q-110)
**Rule:** an implant is worth **about 2× a serum** (range 1.75–2.5×), because it costs a body slot and can be replaced away.

| Term | Definition (balance-analyst measures) |
|---|---|
| **Value** | The gain on a reference build **that meets the mutation's condition** (filter, trigger, character): % per-wave eDPS for offense; % effective HP (damage taken) for defense; for control or utility, the % TTK change on the slice pack test. Trade-offs count **net** of their cost |
| **Serum band** | ≈ +10–18% (one "unit"). Today's anchors: Adrenal (+15% rate, +5% move), Ionized (+15% dmg, +10% rate on Shock), the fill serums (Coolant, Galvanic) at the **top** of the band |
| **Implant band** | ≈ +25–40% (two units), and above the best serum of its own strain |
| **When** | At the level it's typically picked. **Level-scaled implants (`perLevel`) must clear the bar at level 0**, because any implant can now be the starting pick |
| **Fixing a gap** | Raise the implant first (the early game is already too hard for humans, debrief C1); trim a serum only if it beats the band on its own |
| **Exempt** | None. The rare bridge (Targeting Eye) is rare by weight, not by being weak |

Current slice implants that **look below the bar** (my reading of the data; balance-analyst confirms with numbers):
| Implant | Why it looks weak | Lever (data) |
|---|---|---|
| Cryo-Lattice (Arms) | needs hand-aimed **crits**: at 5% base crit a Railgun procs about every 20 s | proc on any hand-aimed hit with a cooldown, or a bigger burst |
| Spring Tendons (Legs) | 8 + 2/level per dash: about nothing at level 0–4 | higher `damage`, lower `perLevel` |
| Frost Treads (Legs) | 2 + 0.5/level; mostly a small chill patch | higher `damage`, `statusStacks` 2, bigger `radius` |
| Discharge Coil (Torso, Overclocked) | 10 + 2/level once per vent (≥ 300 f apart) | higher `damage`, `statusStacks` |
| Taunt Gland (Head, Bulwark) | solo: only 5% self DR + Threat | bigger `self` DR in solo (support solo rule, `coop.md`) |
| Targeting Eye (Head, rare) | pure targeting help; no number | add a small bonus vs the focus target |
| Reactive Plating (Torso) | only while being hit, 3 s | borderline: check |
| Synapse Relay (Head) | Shock chains only; nothing on single targets | borderline vs Ionized Serum: check |

Look at or above it: Hydra Gland (+70% on aimed projectile weapons), Shard Spine (Cryo Failure packs). Files: `game/content/base/mutations/*.json` (implant `effects`/`modifiers` values and `description`) and the matching `docs/design/content/mutations/*.md`.

### 3.2 Rules
- **Some mutations have trade-offs** (decided): most are pure upgrades, some are strong with a clear cost, e.g. *Thermal Core* (Torso): your element-less weapons get Thermal; −10% max HP.
- **Strains with set bonuses at 2 and 3** (decided; "strain" = mutation family, renamed so it doesn't clash with weapon families). Every mutation has exactly one `strain:` tag. With ~10 mutations, a player completes about 2–3 sets.
- **Repeated serums count toward sets** (decided Q-142 (c), 2026-11-17): every copy counts, so one serum taken 3× gives a 3-set as well as its stacked effect. The lean-strain set is character identity. Off-lean sets are made easier through data, not a new rule: the held-strain weight and the pity count in `progression.json` `mutationOffers` (balance-analyst sets the values). Fallback, used only if balance-analyst's "repeats counted once" check shows that repeats add ≥ 10 pp to on-lean 3-set odds: a 3-set needs ≥ 2 distinct mutations (Q-142 (b)).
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
| `strain:pyro` | plasma, incineration | damage, Thermal | +20% damage to burning enemies | burning enemies you kill explode and set others on fire (**built 2026-12-29**, `content/strains/pyro.md`) |
| `strain:neural` | targeting, reflexes | aimed weapons | +15% aimed burst | reactions triggered by aimed hits deal +30% damage |
| `strain:myo` | muscle, armor | tank, `family:melee` | +4 armor | taking a hit releases a shockwave (cooldown) |
| `strain:hive` | drones, swarms | tech, summons | +1 small drone (within the cap of 6) | +1 more, and small drones take the element of your first weapon that has one (**built 2026-12-29**, `content/strains/hive.md`) |
| `strain:cardio` | blood, regeneration | support, sustain | +0.3 HP per second | hit below 30% HP: you and allies near you heal fast for 4 s (**built 2026-12-29**, `content/strains/cardio.md`; the overheal shield was dropped) |
| `strain:toxin` | acids, pathogens | Toxic, DoT | Toxic hits add 1 more Corrode | corroded enemies you kill leave an acid pool (**built 2026-12-29**, `content/strains/toxin.md`) |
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

## 4. Fusion (decided structure; Q-109 rework Proposed 2026-11-13)
Q-109 (user, 2026-11-13) adds **fuse from the shop** and **Evolved levels**, and supersedes Q-015's "Evolved is the top tier, never re-fused" for tiering. Recipe-to-recipe re-fusion stays banned.

| Rule | Decision |
|---|---|
| **Which pairs** | **Specific recipes only.** At launch, each base weapon has **2 fusion partners** (decided Q-141 (a), 2026-11-17). The Biome 1 slice keeps its 6 recipes (at most 1 partner per weapon, PRD). Q-141 is a launch-content decision. |
| **Hybrid tag-catch guard** | With ~1 recipe per base weapon there are many more `mode:hybrid` and dual-family results, so more weapons catch both modes' and both families' mutations. Guards: the §5.4 tag budget (`interactions.md`) with no exceptions unless balance-analyst signs off; hybrid mode at half strength; every recipe review names its worst tag-catch build and compares the mutations it catches with those its stronger parent catches; hybrids are spread across families and strains so that no strain's mutations land on many of them. Proposal: hybrids make up about ⅓ of recipes or fewer (assumption; balance-analyst confirms). |
| **Result** | A hand-made **Evolved** weapon (`tier:evolved`) with its own effect, **unique model** (Q-057), VFX and sound. It starts at an **Evolved level** E1–E3 (§4.1). |
| **Requirements** | Both weapons **tier 2 or higher** (`shop.json` `fusionMinTier`), plus a **currency fee** (`fusionFee`, cheaper at special shops). |
| **Power** (revised) | Set by the **Evolved level**, which comes from what went in (§4.1). At equal investment an Evolved weapon is worth **≈ 1.25–1.4× its stronger parent per slot**. Replaces "independent of parent tier" and the high-tier refund: extra parent tiers now carry over as feed points, so fusing high tiers is never a trap. |
| **Per-weapon state** | **Consumed**: kill counters, stacking buffs and charge on the parents are lost; the Evolved weapon starts fresh. Elements (native or filled) carry per recipe (§3.3). |
| **Same weapon twice** | Combines into **one tier higher** (the "combine" action). |
| **Feeding** (new) | A **copy of either parent** fed into its Evolved weapon adds feed points; enough points raise it one Evolved level (§4.1). From the loadout (combine action) or straight from a shop card (§4.2). Free, like combining. |
| **Re-fusion** | **Never** into another recipe: an Evolved weapon is never a recipe parent. Feeding is not re-fusion. |
| **Tags** | **Each recipe decides**, within the tag budget (`interactions.md` §5.4). Two families → the **higher** family stat applies, never both. The Evolved level is **not a tag**: no mutation filters on it. |
| **Auto + aimed parents** | `mode:hybrid`: counts as both modes for mutations at **half strength** each. Weaker than two full weapons; it frees a slot. |
| **Character bans** | A player can't fuse into a result whose `family:` their character can't hold (`interactions.md` §5.2). |
| **Hints** | A weapon shows "fuses with: a `family:tech` `mode:aimed` weapon" until discovered; discovery is remembered across runs (presentation-only meta). A shop card that completes a recipe with a held weapon names the held partner; the result shows as "Evolved ???" until discovered (§4.2). |
| **Where** | In the shop: the loadout fuse action, or **buying a recipe partner card** (§4.2). Irreversible, so a fusion always confirms. |

### Tiers
`tier:1 → 2 → 3 → 4 (legendary)` for base weapons; `tier:evolved` (fusion only) with **Evolved levels E1 → E2 → E3** (a data field on the held weapon, §4.1).

### 4.1 Evolved levels (Proposed 2026-11-13)
**Rule: an Evolved level matches a parent tier. E1 ≈ both parents at T2, E2 ≈ T3, E3 ≈ T4.** Investment is counted in **feed points = T1 copies**: a weapon at tier *t* is worth 2^(t−1) points (T1 1, T2 2, T3 4, T4 8), the same count combining already uses.

| Topic | Rule (data: a new `evolved` block in `registries/combat.json`; proposals and ranges for balance-analyst) |
|---|---|
| **Levels** | E1, E2, E3 (`tierDamage` has 3 entries; a 4th level is one more entry) |
| **Cumulative points** | E1 = **4** (two T2 parents, the fusion gate), E2 = **8**, E3 = **16** (`levelPoints: [4, 8, 16]`) |
| **Fusing** | The two parents' points add up; the result starts at the highest level reached, and the rest is kept as progress. T2+T2 = 4 → E1 0/4 · T3+T2 = 6 → E1 2/4 · T3+T3 = 8 → E2 0/8 · T4+T2 = 10 → E2 2/8 · T4+T4 = 16 → E3. **No refund** any more (`fusionRefundShare` retired) |
| **Feeding** | A copy of **either** parent, **any tier**, adds its points. Reaching the next threshold raises the level at once. Progress shows on the weapon ("Coilgun E1 · 2/4") |
| **At E3** | Can't be fed. Points past E3 are **lost**, and the feed confirm says how many ("2 points wasted") |
| **Power** | Damage × `tierDamage[E−1]` relative to the authored weapon data, proposal **[0.5, 0.73, 1.0]** (E1 0.45–0.6, E2 0.65–0.8). This mirrors the base curve (T2/T4 = 0.5, T3/T4 = 0.73), so the authored stats stay the **E3** reference (today's ≈ 1.3–1.5× the stronger T4 parent, `interactions.md` §5.4). Applies to every damage source of the weapon: its hybrid auto part, its summons and deployables, DoT snapshots (they follow the hit). Damage only, like base tiers: rate, range, counts, caps and proc coefficients don't change |
| **What that means** | With today's authored stats (≈ 1.3–1.5× the T4 parent), E1 lands at ≈ 1.3–1.5× the stronger parent **at T2**, per slot (was ≈ 2.6–3× a T2 parent). Against the two T2 parents in two slots it's ≈ 0.7× their total: the gain is the freed slot, the effect and the wider tags, not a raw spike (fixes F12). **Target 1.25–1.4×**: if balance wants it lower, it trims `tierDamage`, not the weapon files |
| **Sell value** | As a base weapon of tier E + 1 (E1 → T2 price, E2 → T3, E3 → T4) × `sellFraction` (`evolvedSellTierOffset: 1`, replaces `evolvedSellTier: 3`). Progress points don't count |
| **Exchange pass** (M5) | The weapon keeps its level and progress; the pass fee uses its sell value |
| **No new art or per-weapon data** | One generic table for every Evolved weapon. Level shown by a badge (ui-ux); TBD (art-director): optional glow per level |

Why points and not one copy per level: every parent copy bought is progress (fixes F13: no copy is wasted), and fusing high-tier parents or feeding low-tier copies costs exactly the same for the same level, so no path is a trap.

### 4.2 Fuse and feed from the shop (Proposed 2026-11-13)
| Topic | Rule |
|---|---|
| **Fuse from a card** | A weapon card that is a **recipe partner of a weapon you hold** can be bought **and fused** in one step: pay the card price + the fusion fee; the held partner and the bought copy become the Evolved weapon in the held partner's slot. **No free slot needed** |
| **Gate** | Both the card's tier and the held partner's tier ≥ `fusionMinTier` (2). Otherwise the card shows the pairing as a hint ("partner of your Railgun · both need T2+") and can only be bought normally |
| **Several outcomes** | A card can fuse with more than one held weapon, or also combine or feed. Buying opens a short chooser listing each legal outcome; **"Buy only"** is in the list when a slot is free. Fusion is irreversible, so it always goes through this confirm, even when it's the only outcome |
| **Feed from a card** | A card that is a parent copy of a held Evolved weapon below E3 can be bought **and fed** (no fee, no slot). With a full loadout and exactly one free outcome (feed, or combine into a twin), the buy does it at once, as combines do today (QA plan G02); otherwise the chooser |
| **What the card shows** | Its normal price, plus one outcome line per legal outcome: "Fuses with your Railgun T2 → Coilgun E1 · fee 40" (undiscovered: "→ Evolved ???"); "Feeds your Coilgun → 4/4 · E2!"; "Combines with your SMG → T3". The total price (card + fee) is shown on the fuse line. Greyed when unaffordable or when the character can't hold the result (`interactions.md` §5.2) |
| **Loadout actions stay** | The loadout fuse action (two held weapons) and combine (now also feeds a held parent copy into a held Evolved) still work |
| **Special shop** | Its recipe card (`branch-rewards.md` §1.5) may also be a **feed card** for a held Evolved weapon below E3, at the same tier odds |
| **Discovery** | A buy-fuse discovers the recipe like a loadout fuse |
| **Co-op** | Per player: own wallet, loadout, chooser; no shared effect. 1–4P identical |

### Recipe examples (draft; balance-analyst reviews each)
| Parent A | Parent B | Evolved result | Mode | Tags kept |
|---|---|---|---|---|
| Railgun (aimed, firearm) | Tesla Coil (auto, tech, Shock) | **Coilgun**: beam chains Shock along its path; charge shot when aimed | hybrid | `family:firearm`+`tech` (higher stat), `delivery:beam`, `element:shock`, `effect:pierce` |
| Bone Saw (auto, melee) | Spore Pod (auto, bio, Toxic) | **Rot Grinder**: spinning saws leave toxic spores, and it lobs more at range | auto | `family:melee`+`bio`, `delivery:strike`+`area`, `element:toxic` |
| Acid Sprayer (aimed, bio, Toxic) | Incinerator (aimed, bio, Thermal) | **Napalm Lance**: a stream that can Combust on its own (alternating elements). **Guard: ≥ 1.3× the pair per slot** (notes below) | aimed | `family:bio`, `delivery:beam`, `element:toxic`+`thermal` |
| Attack Drone (auto, tech) | Security SMG (auto, firearm) | **Gunship Drone**: a drone with an SMG that inherits firearm mutations | auto | `family:tech`+`firearm`, `delivery:summon` (Swarm Host can't hold it) |
| Cattle Prod (auto, melee, Shock) | Cryo Grenade (aimed, firearm, Cryo) | **Shatter Baton**: aimed slam triggers Shatter in an area | hybrid | `family:melee`, `delivery:strike`+`area`, `element:shock`+`cryo` |
| Flare Pistol (aimed, firearm, Thermal, mark) | Cryo Mine Layer (auto, tech, deployable, Cryo) | **Cryoflare Beacon** (working name; M2 draft): the auto part seeds Cryo mines in enemy paths; aimed flares mark a target, and mines near a marked target detonate at once, so burn meets chill as Thermal shock | hybrid | `family:firearm`+`tech` (higher stat), `delivery:projectile`+`deployable`, `element:thermal`+`cryo` |
| Sledge (aimed, melee) | Incinerator (aimed, bio, Thermal) | **Slag Hammer** (Q-186): the swing leaves burning ground the pushed pack must cross | aimed | `family:melee`, `delivery:strike`+`area`, `element:thermal` |
| Riot Shield (auto, melee) | Auto-Shotgun (auto, firearm) | **Breacher** (Q-186): each bash also blasts whoever stands behind | auto | `family:melee`+`firearm` (higher stat), `delivery:strike`+`area` |
| Sledge (aimed, melee) | Riot Shield (auto, melee) | **Siege Ram** (Q-186): bashes on its own; aimed swings send a shockwave that grows with armor | hybrid | `family:melee`, `delivery:strike`+`area` |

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
Each recipe uses 2 parents and each weapon has 2 partners, so **recipes ≈ base weapons** (Q-141 (a)). Each Evolved weapon has a **unique model** (Q-057), which makes this the biggest content cost in the game. Q-049 decided **about 30 base weapons**, which gives ≈30 recipes and Evolved weapons. Q-141 says ~40 because the balance model assumed a 40-weapon pool. **Plan for up to ~40.** TBD: launch base-weapon count, 30 (Q-049) or 40 (shop-odds model); the Evolved count follows 1:1.

## 5. Elements and reactions
- One element per base weapon; two only via fusion (Q-040). Fills follow §3.3.
- Six reactions (Shatter, Combust, Conduct, Thermal shock, Overload, Frostbite) and the status rules live in `interactions.md` §4.
- **Elements pass 1 (Approved (user, 2026-12-10); `interactions.md` §16):** each element has one verb on cards (Burn, Freeze, Chain, Weaken); chill, jolt, corrode and Thermal shock numbers raised; root-triggered reactions get a tier-based damage floor.
- **Solo access to reactions:** a reaction needs two element sources. While a player holds exactly one element, shop affinity treats weapons of another element as a match (`shop.json` `affinity.match` `affinity/element-complement`, bounded by `targetShare` and `maxMultiplier`). Fill serums stay the other route (§3.3). No new offer rule for mutations.

## 6. Aimed vs. auto in progression
- Mutations deepen what aimed weapons are good at: burst and unique effects (more pierce, bigger charge, ricochet).
- Others reward going wide with autos (count, coverage, procs).
- **A few rare bridge mutations** link the two (Q-045), e.g. *Targeting Eye*.

## 7. Other systems this touches
- **UI:** picks queued in the shop panel; implant body-slot display; replace confirm with lost set bonus; `hybrid` badge; recipe hints and highlight on recipe-completing offers.
- **Art (Q-057):** implants = one kit piece per strain per slot (~32); Evolved weapons = unique models (~30–40, 1 per base weapon, Q-141).
- **Interactions:** `mutation:`, `slot:`, `strain:`, `tier:evolved`, `mode:hybrid` (`interactions.md`).

## 7a. M2 slice content and numbers (Proposed, 2026-11-04)
| What | Where | Summary |
|---|---|---|
| **4 strains** | `content/strains/` | **Cryo-line, Myo, Volt-line, Neural**: one per slice character lean (Cryo Failure → Cryo, Bulwark → Myo, Overclocked → Volt + Neural) and Neural for aimed play (5 aimed + 3 hybrid slice weapons). Pyro, Toxin, Hive and Cardio wait for later content (Thermal and Toxic have native weapons; Hive has one summon weapon; Cardio has no support weapon in the slice) |
| **20 mutations** | `content/mutations/` | 10 serums + 10 implants (Head 3, Arms 2, Torso 3, Legs 2); 4 trade-offs (Hypothermic, Hypertrophy, Overclock, Reflex); 2 fill serums (Coolant: Cryo on autos; Galvanic: Shock on melee/tech); 1 bridge (Targeting Eye); exclusives: Shard Spine (Cryo Failure), Taunt Gland (Bulwark), Discharge Coil (Overclocked), Adaptive Cortex Serum (Baseline) |
| **10 items** | `content/items/` | 6 plain (4 family chips, Riot Vest, Magnet Glove) + 4 rule items (Minimalist Kit, Recipe Scanner, Lockbox, Ricochet Rounds) |
| **6 recipes** | `content/evolved/` | Coilgun, Rot Grinder, Napalm Lance, Gunship Drone, Shatter Baton, Cryoflare Beacon; power target ≈ 1.3–1.5× the stronger T4 parent per slot, **now the E3 target** (E1/E2 scale down, §4.1) |
| **Numbers** | `content/economy-m2.md` | prices by tier + 7%/wave inflation, sell 40%, free combine and lock, fusion fee ≈ a T2 price, reroll curves (shop / stat pick / mutation pick), offer weights, XP curve `k × (L + 4)` to ~L20, stat-pick pool |

§3.5's strain table and §3.6's examples stay as the full-game drafts; the slice versions above replace them for M2 (Thermal Core and Neurotoxin Serum belong to Pyro/Toxin, not in the slice).

## 8. Risks
| Risk | Watch for | Guard |
|---|---|---|
| Evolved weapons catching every mutation | 4+ matchable tags plus matching serums; more hybrids at ~1 recipe per weapon (Q-141) | tag budget; recipe review; hybrid tag-catch guard (§4) |
| Self-reacting Evolved weapons | reactions every hit | element alternation; 0.5 s per-type cooldown |
| Drone floods | Hive Spine (~18 by the end), Hive 2, Swarm Host | cap 6 per player; extras refresh the oldest |
| Choice overload between waves | stat + mutation picks + shop + fusion × 4 | one pick per level; picks queued in the shop panel; carry-over |
| Content cost | ~30–40 unique Evolved models + ~32 implant pieces | ~30 base weapons (Q-049), 2 partners each (Q-141); AI-assisted pipeline (Q-058) |
| Losing a good implant by accident | replacing a full slot | confirm with what's lost |
| Accidental fusion from a shop card | buy-fuse is irreversible | the chooser/confirm always shows for a fuse (§4.2) |
| Feed rush to E3 | special-shop feed cards + cheap T1 copies | 16 points to E3 (= two T4 parents); one recipe/feed card per special shop |
| Implants dwarf the level track | ~2× serums + a starting implant | implant band 25–40% (§3.1a); balance-analyst checks W1–W6 power vs the human baseline (debrief C1) |
| Early set bonus | starting implant + serum of the lean strain → 2-set in W1 | lean weight ×2 only; balance check (§2.1) |

## Review notes
- **2026-11-16 (build-legibility session, Q-140 decided (a)):** shop affinity / explore / pity and mutation-offer weighting toward held strains are in data (see `economy-m2.md` review notes). Two balance-analyst findings for systems-designer (`docs/balance/2026-11-16-shop-odds.md`): (1) 18 recipes over ~40 launch weapons is ~0.9 partners per weapon, not the 2–3 in §4; (2) repeated serums make an on-lean 3-set near-certain (92–100% by W12) while off-lean is ~2× harder: decide whether stacked serums should count fully toward sets.
- **2026-11-16 systems-designer:** both findings are now user questions in `docs/open-questions.md`: **Q-141** (partners per weapon; recommend every base weapon ≥ 1 partner plus ~6 hubs with 2–3, ~24–28 recipes) and **Q-142** (serum repeats and sets; recommend keeping repeats, lifting off-lean odds in data, and adopting "3-set needs ≥ 2 distinct" only if a re-run shows repeats drive the on-lean odds). §4 "2–3 partners" and Content math stay as written until Q-141 is decided.
- **2026-11-17 systems-designer (user decided Q-141 (a), Q-142 (c)):** §4 now reads 2 partners per base weapon at launch and adds the hybrid tag-catch guard. Content math now reads recipes ≈ base weapons (TBD: 30 per Q-049 or 40). The slice keeps its 6 recipes. §3.2 states that repeated serums count toward sets; off-lean odds are lifted in `mutationOffers` data, with fallback (b) only if the balance check passes the 10 pp bar. §7 and §8 counts updated.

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

**Revision 2026-11-13 (M3 playtest, Q-109, Q-110):** new §2.1 starting picks (prep break before W1: implant-only, then serum-only, 1 free reroll token); new §3.1a implant ≈ 2× serum rule with the list of implants that look below it; §4 reworked: fuse from a shop card (§4.2), Evolved levels E1–E3 by feed points (§4.1, E1 = 0.5× the authored E3 stats), the high-tier refund retired. All Proposed; numbers to balance-analyst.

**Revision 2026-11-04:** Napalm Lance gets its registration guard (≥ 1.3× the Acid Sprayer + Incinerator pair per slot, since the pair already self-Combusts; `interactions.md` §8) plus its upper-bound guards; TBD on "per slot" vs "pair total" wording for balance-analyst.

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- **G02 (user decision):** M2 Issue 10 says buying a duplicate when a combine is possible offers the combine; the build rejects the buy with "no free weapon slot (sell one first)" when the loadout is full. Options: (a) buy auto-combines into the held twin (Brotato-like), (b) a prompt "buy and combine?", (c) keep sell-first. Proposal: (a).
- **G04:** max-HP gains and current HP. Riot Vest's spec raises current HP on purchase; the build doesn't (BUG-0004), and stat-card / mutation gains are unspecified. Proposal: every gain from a pick or purchase raises current HP by the gain; only the §3.4 implant-replace path clamps.
- **G07:** the fusion fee is paid before the refund, so a player short of the fee can't fuse even if the refund would cover it. Proposal: keep it; the fuse entry shows fee and refund.
