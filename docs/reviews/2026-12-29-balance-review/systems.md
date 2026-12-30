# Review: characters, playstyles, the ladder of tools

Status: Report · Owner: systems-designer · Last updated: 2026-12-29 (section 3 follows the user's final step table)

## Verdict
- **Characters:** 7 of 13 change how you play (Overclocked, Sightline, Cryo Failure, Meltdown, Carrier, Medic Specimen, Breaker). **Bulwark, Triage, Twin and Swarm Host are too passive**: the rule works while the player does nothing new. The Gambler is close. Baseline is empty on purpose, but could be useful.
- **Playstyles:** weapons and fusions are varied. Items are not: melee always ends in armor, blasts always end in Blast Casing, and summons, elements and support have almost no items.
- **The ladder works, and Hard is its thin step.** Without serums, implants and fusion, a build is nearly finished by Biome 3, and money piles up unspent. Free item picks that get rarer per biome, less money and a few new items fix most of it.
- **Serums should arrive on A1 together with the strain sets.** The sets turn a pile of plain numbers into something you build toward.

How I know: *data* = read in `game/content/base` or `game/sim`. *Measured* = existing reports, the baseline files and the difficulty-designer's output; I ran nothing. The rest is judgment. Bots can't judge feel.

## 1. Characters

| Character | What you do differently | Unique? | See and feel it? | Weapon, strain, role fit | 1 player / 2–4 players | Verdict |
|---|---|---|---|---|---|---|
| Baseline | nothing | no rule | no | fine | same / same | keep as the reference; add a use |
| Bulwark | stand in front | **stat bundle** (+6 armor, Threat, slower) | only when enemies turn to you | good (Bone Saw, Myo, tank) | Threat only gives 15% less damage / really holds the front | **weak alone** as a design |
| Cryo Failure | freeze first, then kill | yes, though its +30% freeze time is also the Cryo 2-set | yes | good | must break its own freezes at −12% damage / sets up friends | good |
| Overclocked | ride the heat, dash to cool | **best rule in the game** | yes: gauge, warning, vent | good | same / same | keep |
| Sightline | aim everything yourself | yes: hands, not stats | yes | good | same / same | keep |
| Triage | stand near friends | close to Medic | **no**: about 0.4 HP a second, the "slivers" problem Medic had | **strain is out of date** (Myo) | a little regen / regen in 6 m | **weak** as a design |
| Medic Specimen | run a loot route | yes, since today | yes: ring every 8th pickup | good | half healing / full | good |
| Meltdown | wade in and stay | yes | yes: ring, burning crowd | good | same / lights targets for friends | good |
| Carrier | corrode, then kill in the pack | the toxic twin of the Pyro 3-set, but from wave 1 | yes: bursts | good | same / weakens for all | good |
| Swarm Host | nothing; the drones do it | yes as a look, **no as play** | yes: drones | the text says "it points, and they go", but nothing points; "control" promises slows, and it has none | covers your back / second front | **half there** |
| Breaker | chain kills in melee | yes | yes: speed | good | dives alone / four brawling win 95% (`characters.md`) | good; too strong |
| The Gambler | hunt bargains, adapt to the roll | yes | the roll shows, but **only once the wave has started**, so you can't plan | weak starting weapon (Tesla Coil), no strain | same / own shop only | close |
| Twin | stay near one friend | yes | line and save, yes; the 10% share, no | **misfit**: SMG is automatic, Neural is about aiming | **5% of its own stats and nothing else** / save once a wave | **weak alone** |

**Overlaps:** Triage and Medic Specimen are both "heal in 6 m". Four of 13 characters start with the Security SMG, and 14 of 24 base weapons never start a run (data).

### Better versions (first numbers are starting points; `characters.md` says how much room each has)
| Character | New rule | Built from | Worst case and limit |
|---|---|---|---|
| **Bulwark** | "Your dash is a shield charge: it shoves enemies back, and you and allies near you take 25% less damage for 2 s (3 s cooldown)." Keeps Threat; armor 6 → 4 | data only: `trigger:on-dash-end` with `verb/area-damage` (knockback) and `verb/buff` on `stat/damage-reduction` with a radius (assumption: works on characters as on implants) | always-on protection with dash cooldown items: the 3 s cooldown and `playerDrCap` 0.65 |
| **Triage** | "Every 4 s your mist heals the most hurt player within 6 m, you included. You revive twice as fast." | `trigger:on-pulse` + `everyNth` + `verb/heal`; new: a "most hurt" option and a revive speed field | endless healing in a huddle: one target per pulse, same total as today |
| **Swarm Host** | "Aim with the right stick: your drones attack what you point at." Drones and the firearm ban stay | `stat/drone-focus` exists, but only reacts to hand-aimed hits. New: also mark the enemy nearest the aim line | six drones on one boss: that is the reward; cap 6 stays |
| **Twin** | "When the link breaks, both of you hit 30% harder for 6 s." Alone, a small drone is your other half, and the save uses it up for that wave. Start with the **Flare Pistol**: aimed, and its marks help allies | new trigger for the break + `verb/buff`; solo needs a small field | breaking it on purpose: once a wave |
| **The Gambler** | show the next wave's bonus **in the break before it**; start with the **Revolver** | move the roll from wave start to break start | none beyond today's |
| **Baseline** | "Pick any starting weapon you've unlocked." | select screen only; bots keep the SMG, so it stays the reference | a strong start (Railgun): the shop offers it to everyone |

## 2. Playstyles and experimentation

| Playstyle | Weapons and fusions | Strain | Items | State |
|---|---|---|---|---|
| Aimed guns and crits | Railgun, Revolver, Cryo Grenade; Sunlance, Stormshot | Neural | 8 or more | rich |
| Bullet hose (auto guns) | SMG, Needle Gun, Shotgun; Viper, Dragon's Breath | none of its own | 1 firearm chip, Auto-Loader | thin |
| Melee tank | 6 weapons; Arc Saw, Siege Ram | Myo | 6 armor or melee items | strong, **always the same: stack armor** |
| Gas and blasts | Spore Pod, Fumigator, Gravity Gun; Vacuum, Backdraft | Toxin, Pyro | Blast Casing, Wide Charge | **always the same: Blast Casings** |
| Fire spread / rot spread | 3 Thermal, 4 Toxic weapons | Pyro / Toxin | **none reads a status** | good, carried by mutations |
| Freeze / chain lightning | 3 Cryo, 3 Shock weapons; Shatter Baton, Coilgun | Cryo / Volt | none | good |
| Swarm | Attack Drone, Leech Swarm; Crop Duster, Leech Nest | Hive | **none** | thin |
| Support | no weapon heals others; Flare Pistol marks | Cardio | Hot Mic, Shared Battery | **thinnest** |

- **Implants that are only numbers:** Synced Cortex (no measurable effect), Stim Injectors, Taunt Gland, Vital Scanner, Reactive Plating. The first three belong to one character each and should be its best moment.
- **What would push players to try something new:** two starting weapons to choose from per character · research the first time a profile brings a fusion or character to a biome boss · one line on the results screen about something close and untried · four items that read what you do (a status, drones, healing others, automatic guns) · the ladder below.

## 3. The ladder of tools
The step table is decided (`brief.md`): Easy 1 biome, Normal 2, Hard 3, all with weapons, items and stat picks only; then A1 + serums, A2 + implants, A3 + fusion, A4 and A5 no new tools.

### The big pick: what every second level gives
One rule for the whole ladder: **odd levels are a stat pick, even levels are the big pick.**

| Step | Before wave 1 | Even levels |
|---|---|---|
| Easy, Normal, Hard | 1 of 3 items that fit your weapon | **1 of 3 items, free** |
| A1 | 1 of 3 serums that fit your weapon | 1 of 3 serums |
| A2 and above | implant, then serum (as today) | 2 serums + 1 implant (as today) |

- Every second level, not every fourth as I wrote before: Easy has about 7 levels, so every fourth would give one free item in the whole run.
- On A1, serums replace the free items. Items stay in the shop, after the mini-boss and as a branch reward.
- Nothing extra to learn, and the break stays as fast as today.

### Are 6, 12 and 18 waves without mutations fun?
**Easy yes, Normal probably, Hard not yet in its last biome.** The difficulty-designer's set `k2` has runs with no mutations and no fusion over all three biomes (Easy, 1 player, average bots, 60 runs). In the 37 runs that cleared all 21 waves:
- about 7 in 10 weapons were tier 4 and most others tier 3, so there was little left to upgrade;
- the bots held a median of about **3,200 unspent money**, where items cost 17 to 100 before the price rise. (Bots buy pickily; people would spend more of it on copies.)

| Biome | What you build there | Free item pick | Already in the game |
|---|---|---|---|
| 1 | four weapons, a first direction | any | two branch votes, the mini-boss item |
| 2 | **elements that react** between your weapons, tier 3 to 4 | at least one of rarity 2 or higher | 13 of the 24 base weapons have an element; Element Mixer, Matched Set, Relay Sight |
| 3 | the **rule-changing items** | at least one of rarity 3 | 7 rare ones, such as Ricochet Rounds, Splinter Rounds, Volatile Samples, Blood Pump |

What Hard needs, in order:
1. **The free item picks above.** The pick already takes a minimum rarity (data).
2. **Less money on Easy to Hard**, so buying is a choice again. Aim: a winner ends with less than one shop's worth. Balance-analyst sets the number.
3. **Two starting weapons per character** and the **four new items** (changes 7 and 8). They matter most here, because items are the whole build. Do them before Hard ships.

**Worst combo:** free items all go into one stack (Blast Casing, armor). Limit: change 13, and a free pick never offers an item you own three of.

### Characters and challenges without mutations
- **Every character rule works** (data): none reads a mutation, a strain or a fusion. Cryo Failure keeps its own Cryo fill.
- **Thin until A1 or A2:** Baseline (its only own thing is a serum) → "any starting weapon" matters more. Swarm Host (no Hive, no guns) → its two starting drones, already proposed in `characters.md`. Triage and Medic Specimen (one Support power card, two items) → the healing item. Twin alone.
- **Select screen:** hide "strain" until A1 and exclusives until A2.
- **Items:** Rejection Meds only from A2, Recipe Scanner only from A3. Bots took or bought one of them in 11 of those 60 runs, where they do little or nothing.
- **Challenges:** Steady Hand and Outbreak need a 2-set, so they would wait until A1. → "Beat the Warden with only aimed weapons" and "… only Toxic weapons" (the plug-in exists, data only). High Roller and Bare Hands work everywhere.
- **Cold Storage goes**, and the 8 trade-off serums lose their locks: A1 opens all serums. Refund the 25 research each.

### Making serums on A1 an event
9 of the 13 simple serums are plain numbers, so the serum alone can't carry it. What can, with existing content:
1. **Strain sets come with them** (recommended over A2). They count serums and repeats (data), and every strain has 2 to 4 serums, so every 3-set is possible without implants. Two of a strain give a number, three give a behaviour: burning enemies explode, jolts set off reactions, frozen enemies turn Brittle. On A2, implants then speed sets up, and stay an event of their own because you can see them.
2. **The first pick always shows one element serum.** Coolant, Galvanic, Kindling and Neurotoxin give plain weapons an element: every shot changes color.
3. **Each card shows its strain's progress:** "Pyro 1 of 3: next, +20% damage to burning enemies".
4. **All 8 trade-offs are there from the start**: the first cards that cost you something.

**Watch out:** sets may come too fast, since all three cards are now serums and `ownedStrainMultiplier` 4 was fitted to the mixed pool. Today 92–100% of runs past Biome 1 hold a 3-set (`builds.md`). Intent: first 3-set around the end of Biome 1, a second one by Biome 3. Balance-analyst measures 2 to 4.

### What the player sees
| Where | Rule |
|---|---|
| Step screen | a vertical ladder. An open step: its name, its length, "New here: serums" and its new dangers. A locked step: its name and "Beat Easy first" |
| Shop, picks, cards, help, codex, loading tips | only what this step has: no greyed buttons, no "partner" hints, no set lines |
| The moment | after the ending: **"ASCENSION 1 IS OPEN. New: serums"**, with "Play Ascension 1" on the same card. Normal and Hard say "New: the Overgrown Labs", "New: the Long Lift". The first break explains the tool in one line per player |

- **Beating a step** = its own run won, last boss killed. A boss that leaves at the time limit doesn't count.
- One profile per install, so the whole couch has the same steps. Same for 1 to 4 players; Remote Play uses the host's profile.
- **Existing profiles:** any old win counts as Easy, because today's default run is Biome 1 only. The open-everything setting covers the rest. Characters and items stay unlocked.

### Smallest build
| Part | Change | Size |
|---|---|---|
| Data | on each row of `registries/difficulties.json`: `run`, `opens`, `evenLevels` (item or mutation, minimum rarity per biome), `startingPicks`; rows A1 to A5; `needsTool` on the two items | S |
| Snapshot | `UnlockRules.Available` also takes the step and leaves out closed serums, implants and items. It is already fixed per run and saved in replays, so shop and offers need no change: an empty implant card fills with a serum | S |
| Sim | three places: `GiveXp` (even levels are hard-coded as mutation picks), `StartRun` (starting picks), `RecipeAvailable` (fusion closed). Plus the element card in the first serum pick | S–M |
| Profile | `stepsBeaten`, the lock in `SelectState`, the setting | S–M |
| Screens | ladder, unlock card, help and codex filter | M |
| Checks | per step: 3 cards for every pick; every challenge possible on Easy; no text names a closed tool. Playtest scenarios carry `"unlocks": "all"` (27 of 36 do) | S |

**Watch out:** closing serums and implants without the `GiveXp` change locks up picks: an empty mutation offer blocks every stat pick after it.

### Running a bot on each step
For the difficulty-designer. Your `kit.py` still has the old steps (serums on Normal, implants on Hard). Your patched `src` runner already turns closed mutation levels into stat picks, so my longer block from before is no longer needed. **Untested (I have no shell).**
```python
KIT={'easy':(0,0,[]),'normal':(0,0,[]),'hard':(0,0,[]),'a1':(3,0,['serum']),'a2':(2,1,['implant','serum']),'a3':(2,1,['implant','serum'])}
BIOMES={'easy':1,'normal':2}
# in the loop, replacing the recipe line; after ed() is defined:
    if s!='a3':
        for f in glob.glob(B+'recipes/*.json'): os.remove(f)
        ed(B+'items/recipe-scanner.json',lambda x:x.update(price=0))
    if im==0: ed(B+'items/rejection-meds.json',lambda x:x.update(price=0))
    ed(B+'runs/three-biomes.json',lambda x:x.update(biomes=x['biomes'][:BIOMES.get(s,3)]))
```
- `par.py` can stay as it is: it already plays unknown steps on `difficulty/hard`. A4 and A5 use the `a3` kit plus their enemy changes.
- Difference from the real thing: even levels give a stat card instead of a free item.
- **First reading of `k2`:** one-biome Easy would be won far too often: 59, 55 and 59 of 60 runs beat the Biome 1 boss with 1, 2 and 4 players. The target is 2 in 3, so Easy can be much closer to Normal than `k2` has it. Normal through Biome 2 was 22, 30 and 31 of 60, but **with** serums; expect less without.

### How long until fusion?
Assumed: 2 wins in 3 on Easy, 1 in 3 on every later step; a won run takes 12, 24 or 35 minutes, a lost one about 7, 14 or 20 (losses come a bit past halfway: solo set `c8e1`, 200 runs, wave 12 of 21), plus 2 between runs.

| Opens | Runs before it | Hours | 1 group in 10 needs more than |
|---|---|---|---|
| Serums (A1) | 7–8 | about 2½ | 12 runs |
| Implants (A2) | 10–11 | about 4 | 16 runs |
| **Fusion (A3)** | **13–14** | **about 5¼** | 20 runs |
| A5 | 19–20 | about 8 | |

I agree with 13 to 14 runs, but get about 5¼ hours, not 4½: lost full runs last 20 minutes, and each run needs a restart. The open-everything setting covers groups who don't want to wait; its line on the step screen should be easy to find.

### Left for the user
1. **Free item on every second level** of Easy to Hard? Recommended: **yes**. The other way is a stat pick on every level: less work, but duller.
2. **Strain sets on A1 with serums**, or on A2 with implants? Recommended: **A1**.

## Changes, by value to players
| # | Change | Why (evidence) | Kind | Size | Risk |
|---|---|---|---|---|---|
| 1 | The ladder of tools: data, snapshot, sim, profile, screens (section 3) | user decision; the snapshot already filters most of it (data) | new build work | L | every step needs its own balance |
| 2 | Free item on even levels and before wave 1 on Easy to Hard, rarer per biome | fills the mutation picks; Hard's last biome has little left to build (measured) | needs the user's choice | S | one-stack builds: with 13 |
| 3 | Less money per kill on Easy to Hard | about 3,200 unspent at the end (measured, bots) | needs the user's choice | S | bots buy less than people |
| 4 | Strain sets open with serums on A1; first pick shows an element serum; cards show set progress | 9 of 13 simple serums are plain numbers (data) | needs the user's choice | S–M | sets too fast: refit `ownedStrainMultiplier` |
| 5 | `challenges/steady-hand.json`, `outbreak.json` → only aimed / only Toxic weapons; remove Cold Storage and the locks on the 8 trade-off serums, with refund | sets start on A1, and A1 opens all serums | new build work (data) | S | easier than today |
| 6 | List all three runs behind the steps; the step picks the run, not `presentation/menu.json` | the menu lists only two runs today (data) | new build work | S | Biome 3 is still being tuned |
| 7 | Two starting weapons to choose from; Baseline any | 14 of 24 weapons never start a run (data); variety on Easy to Hard | new build work | M | one more step in select |
| 8 | Four items: status, drones, healing others, automatic guns | no item supports them (data); items are the whole build on Easy to Hard | new build work | M | more combinations to check |
| 9 | Bulwark: dash is a shield charge; armor 6 → 4 | a stat bundle (data, judgment) | needs the user's choice | S | no room for more strength alone |
| 10 | Swarm Host: right stick points the drones | the text promises it, the rule doesn't (data) | needs the user's choice | S–M | aim line must stay readable |
| 11 | Triage: visible heal for the most hurt player, faster revives | 0.4 HP a second can't be seen; overlaps Medic | needs the user's choice | M | total healing must not rise |
| 12 | Twin: a payoff when the link breaks, a drone when alone; `startingWeapons` SMG → Flare Pistol | alone it is Baseline +5%; an automatic weapon with an aiming strain (data) | needs the user's choice | M | second best in a team already |
| 13 | `items/blast-casing.json`: at most 2 per player | confirmed in `builds.md`; free items make it easier to stack | needs the user's choice | S | weaker blast builds |
| 14 | Gambler: bonus shown in the break before; `startingWeapons` Tesla Coil → Revolver | can't plan for it | needs the user's choice | S–M | Revolver has the higher ceiling |
| 15 | `characters/triage.json` `strainLean`: `strain:myo` → `strain:cardio` | its approved spec says to do this once Cardio exists; it does | obvious number | S | a test may pin it |
| 16 | Real effects for Synced Cortex, Stim Injectors, Taunt Gland | only numbers; they arrive with implants on A2 | new build work | M | do before A2 |
| 17 | `registries/meta.json`: delete the second `none.noFights` line; docs that lag the data (`characters.md`, `meta-unlocks.md`, `breaker.md`) | duplicate key; stale text | obvious | S | none |
