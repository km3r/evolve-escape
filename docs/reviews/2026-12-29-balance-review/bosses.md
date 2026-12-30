# Bosses, waves and arenas: review

Status: Draft · Owner: level-boss-designer · Last updated: 2026-12-29

**How I know things.** *Measured* = the baseline in `game/build/balance/review/` (200 runs per cell; Normal solo and 2P, Easy 1/2/4P; Normal 4P was only in for novices, Hard not at all). *Data* = read in `game/content/base` or `game/sim`. *Judgment* = mine. I had no shell, so **I ran no sweeps: every new number below is untested** and needs one bot run before it ships.

## Verdict
1. **Each boss has its own idea, and all six are worth keeping.** Their supporting moves repeat too much.
2. **The order is wrong.** Danger climbs from the Warden to Specimen Zero, then falls below the Warden's level in Biome 3. For average players the Brood, a mini-boss, is harder than the biome boss after it.
3. **Every boss dies in a quarter to two thirds of its target time to skilled bots**, so late moves are often never seen. More health would only punish weak teams. The better fix: **no phase ends before it has shown its main move**.
4. **Lockdown at choice 1 is a solo problem.** With two average players it is safe; alone it wins less than half the time, while its neighbours win almost always.
5. **The "safe" branch isn't safe.** In Biome 2 the no-prize Survive costs more health than the Hunt that pays an item.
6. **Hazards hardly matter in Biome 2, and Biome 1's wave rooms have none** outside the Escape.

## 1. The six bosses today
Normal, measured. Cells: median seconds · health bars lost · wins.

| Boss | Target | Average 1P | Average 2P | Skilled 1P | Skilled 2P |
|---|---|---|---|---|---|
| Warden Unit | 55–80 s | 32 · 0.97 · 127/162 | 38 · 0.78 · 160/198 | 22 · 0.43 · 190/194 | 22 · 0.27 · 200/200 |
| Lockdown AI | 100–150 s | 74 · 1.26 · 14/29 | 55 · 1.08 · 77/122 | 37 · 0.71 · 130/150 | 34 · 0.55 · 196/200 |
| **The Brood** | 70–90 s | 41 · **1.80** · 3/12 | 36 · **1.38 · 24/62** | 38 · **1.11 · 98/128** | 25 · 0.59 · 179/195 |
| Specimen Zero | 110–140 s | (1 run) | 60 · 1.86 · 9/15 | 38 · 1.37 · 58/81 | 37 · 1.05 · 119/154 |
| The Foreman | 70–90 s | (1 run) | 81 · 0.76 · 8/9 | 35 · **0.20** · 56/57 | 45 · 0.25 · 119/119 |
| The Retriever | 120–150 s | – | 116 · 1.05 · 8/8 | 59 · **0.22** · 57/57 | 68 · 0.25 · 119/119 |

Medians include lost fights, so the Brood's are shortened by quick defeats. Only strong builds reach Biome 3, which hides some of its difficulty.

| Boss | What it teaches or tests | What can be ignored today, and why (data unless noted) |
|---|---|---|
| Warden | dash across, sideways and through | Beyond 12 u it charges instead of sweeping, so ranged builds rarely meet the sweeps |
| Lockdown AI | take positions, use short openings | Alone, one terminal opens the core, so the sync idea disappears. Pods come only every 16–20 s |
| Brood | which one first | The answer is fixed: bots nearly always kill Claw first (its spec notes), and the survivor only gets faster |
| Specimen Zero | choose your floor | **Acid bands start on a 14 s clock, but a skilled solo's phase 1 lasts about 10 s** (calculated), so the lesson is skipped. Adds have ×1 health where Biome 2's waves have ×2 |
| Foreman | hold your burst for the sit | Overload only follows an unbroken sit, and 76–81% of skilled players' sits are broken. **Its phase 3 charge overheats it wherever it ends**, so "lead it into a bollard" does nothing |
| Retriever | hit what matters, free each other | The hook lands 0–0.1 times a fight on skilled bots, 1.4 on average pairs. **In phase 2 a claw only hooks, once per 12 s turn**, and idles in between |

- **Repeats:** five of six bosses sweep a beam (not the Foreman), all three mini-bosses charge in a lane, and Maw, Specimen Zero and the Retriever fire the same fan (7 bullets, 70°, 7 u/s).
- **Boss hits don't grow.** The biggest is 28 on the Warden, 30 on Claw, 24 on Specimen Zero and 28 on both Biome 3 bosses, while player health grows all run.

### How the fights should change (every difficulty)
| Boss | Change | Built from | Size |
|---|---|---|---|
| **All but the Lockdown AI** | **"Shows its move first".** A phase lists one main move. If health reaches the threshold before that move has been played, health holds there and the boss plays it next, at once. Weak teams never notice; strong teams lose a few seconds | new phase field, checked in `BossHoldsThreshold`; the staged fight needs the same check | M |
| **Foreman** | 1. Phase 2 opens with a sit. 2. Each broken sit in a row makes the next need 25% more damage (cap ×1.75), so strong teams meet the Overload ring; a missed sit resets it. 3. Charges matter: into a bollard = bollard breaks, overheated 120 f; into a wall = 45 f, no bonus damage | 1 and 3: data (`onEnter`, bollard `hp`, `breaksCover`, `on`). 2: a mirror of `easeAfter` in `piece/dock` | S |
| **Retriever** | 1. In phase 2 the claw also scrapes and slams between hooks. 2. The last part alone attacks faster (pauses × 0.7), so the finale speeds up | data: phase 2 `attacks`; `alonePauseScale` on the last stage | S |
| **Specimen Zero** | Acid bands open the fight about 2 s in | data: `onEnter` | S |
| **Brood** | Solo pauses back to the spec's 1.3, and fewer adds | data | S |
| **Foreman, Retriever** | Hits about 20–25% harder | data; sweep after the changes above | S |

## 2. New moves for higher difficulties
**One shared switch first (S–M).** Nothing in the sim can turn a boss move on by difficulty today (`fromDifficulty` only filters wave enemies), and ascension exists only as a greyed-out menu row. Proposal: difficulties and ascension levels list **rule IDs**, and a pattern condition `rule` / `withoutRule` reads them on attack entries, steps and director entries. It fits the "registries, not enums" rule, and Normal stays bit-identical. The ladder's owner decides which level turns on which move; I suggest **mini-bosses first, biome bosses a few levels later**.

All wind-ups below are at least 30 f, so a 15% faster-warnings level still stays above the 24 f floor. "Data" means apart from the shared switch.

### Hard: one changed move each
| Boss | Move | Warning | Answer | 1 / 2 / 3 / 4 players | Troubles | Built from | Size |
|---|---|---|---|---|---|---|---|
| Warden | **Longer chains:** two charges in phase 2, three in phase 3 | 45 f, then 30 f each | walk the first lanes, save the dash for the last | all on you / alternating / one each / 3 of 4 | dash-on-cooldown builds, turrets | data: `ram-charge` `links` | S |
| Lockdown AI | **Twin laser** in phases 2–3: two opposite beams, half a turn each | 45 f, all sectors shown | dash across the one beam that reaches you | the same at every count | players parked at a terminal | data: `sweep-beam` `beams` 2 | S |
| Brood | **Eggs hatch:** a charge into an egg frees Hatchlings | 45 f markers | lead Claw into walls, not eggs | 3 / 4 / 5 / 6 Hatchlings | single-target builds; area builds like it | data: `on.cover` + `verb/spawn-enemy` | S |
| Specimen Zero | **Aftershock:** a second ring 40 f after the first | 45 f, second 85 f | stand close once the foot has landed, or leave 10 u | the same at every count | mid-range players who only dash | data: second `async` ring | S |
| Foreman | **Comes off swinging:** knocked off, it swings once, then is dazed | 36 f, r 4.5 | hit, step back, return | the same at every count | melee that never lets go | data: `on.knocked` | S |
| Retriever | **Drag:** instead of a slam, the arm comes down beside you and drags 50° across. It lies still as usual after | 45 f, area and direction shown | dash through the arm, or go behind where it starts | one arm at 1–2P, two at 3–4P (existing limit) | slow builds, turrets | data: `sweep-beam`, 1.6 u wide | S |

### Ascension: one bigger change each
| Boss | Change | Warning | Answer | 1 / 2 / 3 / 4 players | Troubles | Built from | Size |
|---|---|---|---|---|---|---|---|
| Warden | **Live fence:** from phase 2 the outer 2.5 u of the yard is electric. To jam it on a wall you must step in and out in time | 120 f, in the breather | hold the middle, bait from inside the line | same fence; 31 × 19 u stays safe | ranged kiters, corner campers | data: `piece/phase-features`, a new floor that spares its adds | S |
| Lockdown AI | **Diagonal purge:** in phase 2 and Meltdown, two opposite quarters go live for 5 s | 90 f stripes | move to the dry quarter. Each side of the doors always keeps one, with its terminal: the floor tells you which terminals to use | same quarters; each holds a whole team | turrets, players who own one corner | data: `piece/sink-areas` + a quarters layout. **Not in phase 3**, where closed doors would trap people | S |
| Brood | **It takes the other's move:** if Claw dies first, Maw charges; if Maw dies first, Claw spits | 45 f / 36 f, already learned | choose which final fight you want | targets rotate at 2P+ | everyone: it ends the fixed kill order | data: the `alone` condition already works here; two poses | S |
| Specimen Zero | **Undertow:** from phase 2 it dives and comes up under an island, about every 18 s | 90 f gone, then 75 f, r 4 | leave the bubbling island, be ready when it surfaces | one island at any count; at 2P+ not the same player twice | turrets, damage over time, slow builds | `piece/withdraw` + a small "near a player" option; dive animation | M |
| Foreman | **Swinging load:** from phase 2 a girder crosses one or two strips of the bay between sits. It hits its adds hard, too | 90 f stripes | lead the crowd in, step off | strips avoid the engines in all three layouts | players parked by an engine, turrets | data: `piece/sink-areas` with `feature/girder` and a strips layout | S |
| Retriever | **Both hands:** in phase 2 both claws stay in, and with 2+ players the Lamp turns to whoever is hooked | hook 45 f, Lamp 60 f after the catch | dash free, or friends break the claw first | solo: one hook, never a Lamp on a hooked player / one hook / one hook / two | low-burst teams, slow dashes | rule switch on the stage's turns, a new target selector `target/leashed`, `sweep-beam` aimed by selector | M |

- **Reading four players' effects:** no move adds a second danger layer to an existing worst case. The floor changes run alone (the boss starts nothing during their warning).
- **Smallest test:** Warden chains, Brood move-swap and Foreman changes in the existing boss playtests, one human each. Ask what hit them; pass is 8 correct answers in 10.
- **Bots** need to know about the live fence, Undertow and the dry quarters before their win rates mean anything.

## 3. Waves, arenas and choices
**The climb** (measured, Normal, skilled solo, health bars lost):

| | W1 | W2 | Choice 1 (Hunt / Lockdown / default) | Mini-boss | W4 Hold | Choice 2 (Escape / second branch) | Boss |
|---|---|---|---|---|---|---|---|
| Biome 1 | 0.13 | 0.14 | 0.09 / **0.46** / 0.19 | 0.43 | 0.45 | 0.06 / **0.71** | 0.71 |
| Biome 2 | 0.40 | 0.15 | 0.46 / 0.49 / 0.34 | 1.11 | **1.17** | 0.22 / 0.72 | 1.37 |
| Biome 3 | 0.07 | 0.36 | 0.12 / 0.04 / 0.16 | 0.20 | 0.16 | 0.15 / 0.22 | 0.22 |

- **Biome 1 to 2 is a fair step. Biome 3 is a rest.** W2 dips in Biome 2.
- **Biome 2's Hold mostly runs out of time:** skilled solo win 34 of 103, half of them at the 110 s limit; 79 of 179 at 2P. Biome 1's Hold is won 174 of 190, Biome 3's 57 of 57. It kills 655 enemies against 76 and 167. Its mix (Splitters, Hive Node broods, Menders) fits that, but **the cause is not proven**: bots also leave a zone when crowded.
- **Hold and Purge slots have no prize**, so failing one costs only the fast-clear bonus. Nobody is told that.

### Lockdown at choice 1
| Wins on Normal | Lockdown | Hunt | Survive |
|---|---|---|---|
| Novice solo | **9/62** | 41/64 | 55/62 |
| Average solo | **31/67** | 66/67 | 65/66 |
| Skilled solo | 60/67 | 67/67 | 66/66 |
| Average 2P | 65/67 | 67/67 | 66/66 |

- **Why alone:** solo has as many vents as two players, enemies come until the last one closes, and one player must shoot vents and crowd. A slow start snowballs.
- **Is it worth it?** No. Average teams on Normal (1P and 2P) get past Biome 1 in 21 of 134 runs after Lockdown, 34 of 134 after Hunt and 37 of 132 after Survive. On Easy the whole-run win rate doesn't differ measurably (eight cells: Lockdown 251/536, Hunt 270/536, Survive 264/528).
- **Fix:** two vents alone, the team's total unchanged. The hardened Lockdown at choice 2 has the same problem solo (average 5/20, Escape 24/28).

### Rewards
- **The Hunt beats the no-prize branch** almost everywhere: it costs about the same or less in Biome 1 and **less in 12 of the 13 cells I read in Biome 2** (average 2P: 0.56 against 0.90), and it pays an item. Likely cause: Biome 2's default Survive has 525 threat, its W1 has 252.
- **Alone, Escape is far safer than the hardened Lockdown and pays Extra XP.** It ends in 13–23 s for average and skilled players; the lowest target is 28 s.
- **Extra money pays at most 100**, while bots end long runs with hundreds to thousands unspent. From Biome 2 on it is no reward.

### Arenas and variety
- **Biome 1 plays most of its early waves in one room.** W1, W2, both Hunts and the default W3 use cellblock-a, whose own note calls the layout a placeholder.
- **All three biomes use the same order:** Purge second, Hold fifth, the same two votes. Only Ascend is new.
- **Biome 2's floor stopped mattering** when its enemies went to ×2 health and the acid didn't follow: spores and acid make 0–3% of kills in W1 and W2. The Biome 3 crane, with ×5.5 on enemies, makes 3–5% for most solo and 2P teams, and about none at 4P. How much floors hurt players isn't measured.
- **Read "By the floor" with care:** Lockdown and Escape shares match the number of vents, clamps and panels broken (3 of 12 is 25%), so they are probably targets, not hazards.
- **No layout blocks a player or leaves a safe corner that I could find in the data.** Watch the Warden's far corners (beyond its sweep) and the Foreman's office corner.

## Changes, by value to players
Paths under `game/content/base/`. Overlaps with the difficulty-designer's wave numbers are marked ◆: settle those together.

| # | Change | Why (evidence) | Kind | Size | Risk |
|---|---|---|---|---|---|
| 1 | `waves/checkpoint-lockdown.json` `params.vents` [3,3,4,4] → [2,3,4,4]; add `params.hpMultiplier` [1, 2.4, 3.15, 3.9] (keeps team totals the same) | Solo 31/67 against 66/67 and 65/66 | obvious number; pass: average solo ≥ 85% | S | Low. Solo gets easier for skilled players too |
| 2 | `waves/checkpoint-lockdown-hardened.json` `vents` [4,4,5,5] → [3,4,5,5]; `hpMultiplier` [1, 2.13, 2.8, 3.47] | Solo 5/20; skilled 64/89 | obvious number | S | Low |
| 3 | ◆ `waves/labs-survive-c1.json` `spawns.budget.threat` 525 → 320 | The "safe" branch costs more than the Hunt in 12 of 13 cells | obvious number; pass: below the Hunt | S | Low |
| 4 | ◆ `waves/labs-hold.json` `rate` 12.99 → 9.5; if it still times out, Hive Node weight → 0 | Skilled solo 34/103, median at the limit | obvious number; pass: skilled ≥ 80% | S | Biome 2 may get too easy for teams; keep more for 4P |
| 5 | `waves/brood.json` `link.pauseScale.byUp` [1,1,1,0.9] → [1.3,1.1,1,0.9]; `budget.rate` 11 → 8 | Average pairs win 24/62, against 9/15 on Specimen Zero; 1.3 was the spec | obvious number | S | Shorter fights for strong teams |
| 6 | `features/acid-pool.json` and `spore-vent.json`: `hurts.enemyMultiplier` (none, = 1) → 3 | Floor makes 0–3% of kills; the girder uses 5.5 | obvious number; target 8–15% in W2 | S | Those kills pay nothing: check income |
| 7 | "Shows its move first" rule (section 1) | Skilled fights last a quarter to two thirds of target; whole lessons skipped | new build work | M | Changes every boss baseline; damage at the hold feels wasted if it lasts over ~3 s |
| 8 | Foreman: phase 2 opens with a sit, rising knock-off, bollards that matter | 76–81% of skilled sits broken; charge pays wherever it ends | new build work | S | More like the Warden: keep the sit the main event |
| 9 | Retriever: phase 2 claw scrapes and slams; last stage `alonePauseScale` 0.7. Specimen Zero: bands in `onEnter` | Claw idles about 11 of 12 s; bands never seen in fast fights | new build work (data) | S | Two threats at once in the Retriever's phase 2 |
| 10 | ◆ Foreman and Retriever damage about +20–25% (sit 24 → 30, charge and slam 28 → 34, Lamp 20 → 25) | 0.20–0.25 bars lost, half the Warden's | needs the user's choice; sweep after 7–9 | S | Weak builds that reach Biome 3 |
| 11 | The `rule` switch, then the six Hard moves | User wants new boss moves on Hard | new build work | M | Test matrix ×2 per boss |
| 12 | The six ascension changes | Same | needs the user's choice (which, and at which level) | L in total | Bots must learn three of them |
| 13 | Extra money from Biome 2 on → a serum pick (or another prize money can't buy) | At most 100 against piles of unspent money | needs the user's choice; systems-designer owns it | S–M | A free serum may become the automatic pick |
| 14 | cellblock-a: a real layout, with two security doors that open and close between waves | Placeholder room used for most of Biome 1's first waves | new build work | M | Doors and pathing: needs a stuck-enemy test |
| 15 | Vary the order once: swap Purge and Hold in Biome 2 | Same order three times | needs the user's choice | S | Hold early is hard; only after 4 |
