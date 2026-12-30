# Review: enemies and elite traits

Status: Draft · Owner: combat-designer · Last updated: 2026-12-29

1 u = 1 m, frames (f) at 60 fps. **[data]** = read in `game/content` or `game/sim`. **[bots]** = the shared baseline in `game/build/balance/review/` (solo, 200 runs a cell). **[judgment]** = mine. I had no shell, so I ran no bots; every new number below is a start value to tune.

## Verdict
The roster is good: almost every enemy has its own job and an honest warning. The problem is that **they all ask the same thing: keep running.**
1. **Every attack aims at where you stand now, and no enemy walks as fast as you.** Players run 6 u/s; the fastest enemy walks 4.8 and the cap is 5.4 [data]. So smarter enemies should aim at where you are going. That is a new question at the same health and damage.
2. **Biome 3 has the weakest enemies for its place in the run.** A third to a half of the budget on the lift goes to enemies that don't attack you, and the two new attackers are easy to ignore.
3. **Hard brings no new enemy after Biome 1.** The switch for it exists (`fromDifficulty`), but only Biome 1 waves use it.
4. **Normal's first vote is not a choice of enemies:** all three branches use the same six with the same weights.

## 1. Today's enemies
### How much time a player has to walk out (no dash)
From the data: warning time minus the walk out at 6 u/s. The average bot reacts in 18 f. Crowds and walls make it harder.

| Attack | Warning | Walk needed | Spare | Reads as |
|---|---|---|---|---|
| Sniper shot (after the lock) | 12 f | 7 f | **5 f** | needs a dash, or already moving sideways |
| Slammer | 45 f | 35 f | **10 f** | needs a dash or a quick start |
| Burrower | 42 f | 25 f | 17 f | fair |
| Brute, Spitter, Stalker | 42 / 40 / 30 f | 22 / 20 / 9 f | 20–21 f | fair, a stroll |
| Lunger, Snare Vine | 36 f | 10 f | 26 f | a stroll |
| Boarder | 70 f | 23 f | **47 f** | ignorable |
| Guard at 7 u, Rail Gunner at 15 u | 77 / 148 f with flight | 7 f | **70 / 141 f** | only hits people who stand still |

### Enemy by enemy
| Enemy | Asks for | Verdict |
|---|---|---|
| Crawler, Hatchling | keep space | fine as filler |
| Lunger / Stalker | sidestep a 5 u rush | nearly the same attack; Stalker should cut you off, Lunger should strike twice (menu) |
| Bloater, Splitter, Brute, Slammer, Burrower, Snare Vine | where you kill, where you stand | keep; the best of the roster |
| Spitter | leave the spot | keep; one step is always enough |
| Guard | don't stand still | keep; the natural one to make smarter |
| Sniper Drone, Shield Projector | break sight; kill it first | good, but on Normal they only appear in **voted W5 waves of Biome 1** (Sniper in one, Projector in two) |
| Mender, Hive Node | go and get it | keep. Suspects for the Biome 2 Hold (below) |
| Boarder | as Slammer, smaller and slower | **ignorable**: 70 f warning, then 5 s of rest |
| Rail Gunner | as Guard, further off | **ignorable while moving** |
| Cutter, Hook Drone, Ballast | guard the engine | good idea; one hit turns every Cutter, so it is a light one |
| Elites: armored, hasted, explosive | | fine |
| Elite: regenerating | don't leave it | **never rolls in Biome 3**: `biomes` lists only Biome 2, its note says "Biome 2 on" |

### Does each biome ask for something new?
| Biome | Answer |
|---|---|
| 1 | On Normal, W3 Hunt, Survive and Lockdown and W5 Escape all roll the same mix (Crawler, Lunger, Guard, Bloater, Stalker, Spitter at 6/3/3/2/4/2). The hardened Lockdown then uses **11 types**, with Projector and Sniper seen for the first time [data] |
| 2 | Yes, the best mix. No enemy fires a bullet outside boss fights |
| 3 | Yes in goal, no in danger. Threat per second is about Biome 2's (10–22 against 9–20) with ×3 health, but Cutters, Hook Drones and Ballast take 35% of Ascend, 43% of W3 C and 50% of W5 B [data] |

- **Bots agree:** on Normal, 57 of the 58 skilled solo runs that reached Biome 3 won, losing 0.04–0.36 of a health bar per wave.
- **Enemy damage never grows.** A Crawler deals 5 in wave 1 and in wave 20; only the difficulty setting scales it, and waves have no field for it [data]. Armor and healing do grow. Whether to add a field is the difficulty-designer's call.
- **Biome 2 Hold** is lost by 69 of 103 skilled runs, most at the 110 s limit with 655 kills. Try it with Mender, then Hive Node, at weight 0.

### Which builds get no real threat, or an unfair one?
| Build | Threat today |
|---|---|
| **Guns while running** | the least: nothing outruns or outguesses them. Most of the menu is aimed here |
| **Close melee** | fair in Biomes 1 and 2. Too safe in Biome 3: no Bloater or Splitter in its spawn pools. **Any push of 0.5 u cancels any attack** (Riot Shield pushes 1.2, Sledge 2.2), even on Brutes |
| **Slow aimed** (Railgun, Revolver, Gravity Gun) | fair. Stalkers read your aim as your front, so aiming brings them round behind you. Splitlings eat shots. Nothing unfair found |
| **Drones and turrets** | enemies ignore them; the owner is the target. I would **not** add a drone-killer: it only punishes one build. Punish the owner's running instead |

### Rules in the docs that the game doesn't have [data]
- **Threat doesn't pull walkers.** Crawlers, Bloaters, Splitters and the walk of Brutes and Lungers follow one path field to the *nearest* player (`World.MoveEnemies`). Bulwark and Taunt Gland only move shooters, Stalkers, and who gets attacked.
- **The crowding penalty isn't built** (`World.Retarget`), so in co-op the front player takes most of it.
- **Burrower:** when its 180 f run out it attacks without a free token, so it can burst on a leashed player, which its spec rules out.
- **Guard's aim** locks at the start; its spec says it tracks for 24 f.

## 2 and 3. Menu for Hard and ascension, best fun per effort first
**Needed first (S, code):** `swaps` on a difficulty or ascension row: `"enemy/guard": { "to": "enemy/guard-tracker", "share": 0.5 }`, applied where the spawner buys an enemy. Each variant is then an ordinary enemy file with its own look and codex entry. Whole new types need nothing: `fromDifficulty` works today. If ascension levels are rows with a higher `order`, it works for them too (there is no ascension in the code yet).

**Rules:** at most 3 items per step · at most 8 types per wave · attack tokens never go up · every variant shows a sign on its body *and* in its warning · all warnings ≥ 24 f.

| # | Item | When | What changes | What you see, and the answer | 1–4 players | Build | Size |
|---|---|---|---|---|---|---|---|
| 1 | **Old enemies come back** | Hard | Guard in Biome 3 Purge, Hold, Escape; Bloater in Biome 2 and 3 Purge (8 types at most) | known enemies in new rooms | their own caps | `fromDifficulty`, data only | S |
| 2 | **Tracker Guard** | Hard, half of Guards; later all | aims at where you will be; bullets 9 → 11 u/s | a full-length line across your path for 30 f. **Turn or stop** and all three miss. Next to plain Guards, neither standing nor running straight is safe | line starts at the Guard, which faces its target; still 3 per player | `lead` on `burst-fire`, plus the target's walking speed in the context (dash ignored) | S |
| 3 | **Double Lunger** | Hard | after the first rush, a second line of 30 f, then 60 f of rest | crouches again instead of resting. **Walk the first, keep the dash**; longer time to punish | still 2 per player | `repeats`, `repeatWindupTicks` on `lunge` | S |
| 4 | **Second lob** (Spitter) | Hard | a second lob 30 f later at where you are *then*; only the last leaves a pool | a second circle. **Keep moving**; campers move twice | in Hold the Spitter cap stays 2/3/3/4 | `lobs`, `lobGapTicks` on `lob-pool` | S |
| 5 | **Suppressing Rail Gunner** | Hard | 7 bullets down one fixed lane instead of 3 (5 damage each, not 8) | a line of fire you don't cross for about 1 s. **Go round**, or knock it off the rail | tokens 2 → 1, caps 2/3/4/4 | data only | S |
| 6 | **Riot Guard** *(new 1)* | Hard, Biomes 1 and 3, in the Brute's place | stands between a shooter and its target; bashes in a short arc (36 f) | a big shield facing you; your shots stop on it. **Change your angle**, pierce, lob, or shove it aside | caps 2/3/3/4. With friends one draws it, one flanks | new `behaviour/screen`; bash is `sweep`. Guard model + our Riot Shield model | M |
| 7 | **Mortar Sentry** *(new 2)* | Hard, Biome 2 | planted; lobs a 2 u circle up to 16 u away, can't hit inside 5 u | barrel up; circle for 60 f. **Walk in and kill it**: running away is the wrong answer | caps 1/2/2/3, 1 per player | `lob-pool` + `floorSpawn`, data only; Sentry model, barrel raised | S |
| 8 | **Braced Brute** | ascension early | pushes under 1.5 u no longer cancel its sweep; Sledge, freeze and stun still do | plants its feet, plates light up. **Step back**, or use a big hit | the same at every count | `interruptAt` in `resist` | S |
| 9 | **Cut-off Stalkers** | ascension early | half of them run to a point 1.5 s ahead of you | bodies closing the gap ahead; no hit without the usual 30 f line. **Turn, or kill the front one** | reads each target's own path; still 2 per player | `aheadSeconds` on `flank` | M |
| 10 | **Sapper** *(new 3, Cutter)* | ascension early, Biome 3 | a hit no longer turns it; twice the health | plated, saw stays down. **Kill or shove it** | caps 2/3/4/5 beside normal Cutters | `angerTicks` 0, data only | S |
| 11 | **Rallying elite** *(new 4, trait)* | ascension early | enemies within 5 u walk 25% faster (cap 5.4) | ring on the floor round it. **Kill it first**, or lead the pack away | one more reason to split jobs | a field on elite traits + an overlay | S–M |
| 12 | **Slammer picks pairs** | ascension late | at 2+ players it lands between two who stand within 4 u; solo it lands ahead of you | the usual circle, 45 f. **Split up**; solo, stop or turn | made for co-op | `lead`, `pairRange` on `leap-slam` | S |
| 13 | **Leaking Bloater** *(new 5)* | ascension late | its burst leaves a 2 u pool for 4 s | drips as it walks. **Kill it where you won't need the floor** | own caps; pools never add up | pool fields on `fuse-burst` | S |

**Left out on purpose:** enemies that dodge aimed shots (punishes aiming, pillar 2); enemies that flee to a Mender (longer waves, not harder); drone-jammers (one build only); shorter warnings as "smart"; two pin attacks at once on one player.

**Smallest test:** one flat room and three short waves with items 2, 3 and 6, one at a time, for 1 and then 2 players. After each hit ask "what hit you, and what should you have done?" Pass: 8 of 10 right. Bots can check hit rates, not this.

## 4. Do the new weapons feel different?
From the data and specs only; nobody has reported on feel yet.

| Group | Same feel? | Proposal |
|---|---|---|
| **SMG, Needle Gun, Attack Drone, Auto-Turret** | **Yes.** All pour small shots into the nearest enemy. The drone circles 1.8 u from you, so it is a second SMG; the turret follows you, so it is an SMG that pauses | **Drone shoots the furthest enemy in range** (S): it reaches Guards and Menders behind the pack. **Turret is planted where your dash ends** (S–M): a choice, with no new button. Tesla Tower and Leech Nest get it too |
| **Cattle Prod, Plasma Cutter, Tesla Coil** | **Yes.** Stand close, it zaps the nearest. The Coil is a weaker Prod (36 against 66 damage a second, both Shock, no armor or healing) and measured last of 24 | **Cutter goes for the biggest enemy in reach** (S): the tank-killer. **Coil reach 3.8 → 5 u**: a ring that covers your back |
| Gravity Gun, Storm Well, Vacuum | Same throw, different aftermath | fine for a parent and its fusions; watch Storm Well |
| Revolver and Stormshot; Frost Harpoon and Whaler | "the same, more" | fine as an upgrade |
| Eel Lash, Frost Harpoon, Leech Swarm, Fumigator, Backdraft, Trapline | **No, each is its own way to play** | keep. Fumigator and Backdraft reward running, so items 2 and 9 matter most to them |

## 5. Changes
| # | Change | Why (evidence) | Kind | Size | Risk |
|---|---|---|---|---|---|
| 1 | `swaps` on difficulty rows, then menu 1–4 for Hard | Hard has no new enemy or behaviour after Biome 1 [data] | new build work, user picks | S each | too much at once: 3 per step |
| 2 | `enemies/boarder.json` `windupTicks` 70 → 50, `cooldownTicks` 300 → 210 | 47 f to spare; Biome 3 stops nobody [bots] | needs the user's choice; measure | S | also in the Foreman and Retriever fights |
| 3 | `elite-traits/regenerating.json` `biomes` + `"biome/long-lift"`, `excludeEnemies` + `"enemy/cutter"` | its note says "Biome 2 on"; `cutter.md` says no | obvious number | S | low |
| 4 | `waves/checkpoint-lockdown-hardened.json`: add `fromDifficulty` for `enemy/sniper-drone` and `enemy/brute` → `difficulty/hard` | 11 types at once; average solo wins 5 of 20 on Normal [bots] | obvious number; measure | S | Sniper becomes Hard-only |
| 5 | Give W3's branches their own mix on Normal: Hunt = shooters (Guard 3 → 5, no Bloater, Projector allowed), Lockdown = floor (Spitter 2 → 3, no Guard), Survive = bodies (Brute allowed, no Spitter) | same six enemies in all three [data] | needs the user's choice; measure | S | Lockdown is already a spike: do its rate first |
| 6 | Riot Guard and Mortar Sentry (menu 6, 7) | nothing covers others; nothing makes you walk in | new build work | M + S | two model variants to review |
| 7 | Threat pulls walkers; add the crowding penalty | documented, not built; Bulwark's role | new build work (or correct the docs) | M | changes every co-op number: before the balance pass |
| 8 | `enemies/shield-projector.json` `maxTargets` 6 → 4 | spec cut it to 4 on 2026-11-04; data never followed | obvious number | S | slightly easier Hard |
| 9 | Burrower out of time without a token: comes up without attacking (`BurrowBehaviour`) | breaks the pin rule in its spec | small fix | S | low |
| 10 | Drone aims furthest, Cutter aims biggest, turret planted by dash | four autos feel alike | needs the user's choice | S–M | re-measure the three |
| 11 | `weapons/tesla-coil.json` `range` 3.8 → 5 | last of 24, 0.36 [measured, batch 3] | needs the user's choice; measure | S | may lift Coilgun and Tesla Tower builds |
| 12 | Ascension items 8–13 | feeds the ladder | new build work, user picks | S–M | one or two per level |
| 13 | Test Biome 2 Hold without Mender, then without Hive Node | 69 of 103 skilled runs lose it [bots] | measurement | S | none |
