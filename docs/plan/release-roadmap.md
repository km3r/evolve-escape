# Release roadmap: from alpha to 1.0

Status: Approved (user, 2027-01-01) · Owner: game-director · Last updated: 2027-01-01

Follows [`next-phase-roadmap.md`](next-phase-roadmap.md) (N0–N6), which took the game from one biome to a full run. Built on the user's answers of 2027-01-01 (Q-247 to Q-259 in [`open-questions.md`](../open-questions.md)). Lines marked (assumption) are proposals the user hasn't seen as a question.

Phases are named after the version they ship. **The current version is 0.1.1** (user, 2027-01-01). Issues for the first phase: [`issues/0.2-rounded-set.md`](issues/0.2-rounded-set.md).

## 1. Where we're going
**1.0 is a free, finished game on itch.io and GitHub.** It gets there through an open beta. Phases end when their gate is met; there are no dates. After 1.0 come content updates and mod support.

**1.0 is done when:**
- All four fun signs in §3 hold.
- Every weapon, fusion, item, implant and character has a *keep* verdict, and the balance engine finds no easy broken build.
- Every model, animation and sound belongs to one style.
- A first-time player gets through the intro and an Easy run without help.
- The game holds 60 fps on a handheld with 4 players, supports remapping, and can save and resume a run.
- No known crash, stuck run or lost save. Each build has one version number that shows up everywhere.

### Where we are
| Area | Today | Gap |
|---|---|---|
| Content | 3 biomes, 6 bosses, 13 characters, 24 weapons + 24 fusions, 49 item files, 66 mutations, Easy to A5 | weapon, item and ability batches from late December have had no recorded playtest |
| Evidence of fun | every session that names its players is the user alone | no recorded co-op or first-time player session |
| Balance | bot sweeps, item lab, odds tools, win-rate targets per step | bots aim perfectly, don't know the new moves, and say nothing about fun |
| Art | 173 models | three construction styles side by side; 24 weapon files and the last two bosses are marked stand-in |
| Audio | every effect is synthesized; 2 home-made music tracks | Biomes 1 and 3, bosses and menu have no music of their own |
| Builds | version from git tags; each push to `main` keeps its own build (fixed 2027-01-01) | saves, replays and crash reports don't carry the version yet |
| Missing | | remapping, save and resume, credits, playable intro, Endless, data upload |

## 2. Phases
Each phase starts with `/qa-plan` and ends with a tagged beta build, a playtest, `/playtest-debrief` and `/balance-pass`. Sizes: S, M, L, XL.

| Phase | In one line | Size |
|---|---|---|
| **0.2 Rounded set** | every piece of content earns its place | XL |
| **0.3 Fun to play** | combat, arenas, bosses and the long climb are fun with real people | L |
| **0.4 Easy to start** | a new player is never lost, an expert never lacks a number | L |
| **0.5 One look, one sound** | all art rebuilt to one standard; final effects and music | XL |
| **0.6 Online** | only if the 0.3 network test says yes and the user agrees | XL |
| **0.9 Open beta** | features frozen; strangers play; bugs only | L |
| **1.0 Release** | the page, the guide, the trailer, the button | S |

### 0.2 Rounded set
Content goes first (Q-249). Two small pieces of groundwork start with it, because every later phase uses them.

| Work | What | Owner | Size |
|---|---|---|---|
| **Versions and channels** (first; mostly built) | §6 | tech-architect | S |
| **Balance engine v2** | §4; first version before the review, so verdicts have numbers | balance-analyst | L |
| **Roster review** | every weapon, fusion, item, serum, implant and character gets **keep / fix / replace / cut**, from three inputs: the user's feel rating in a themed scenario, engine numbers, and a check that nothing else already does its job | systems-designer, combat-designer | L |
| **Play-style map** | a grid of play styles (aimed, automatic, close-up, drones, each element, healer, tank…) against the steps of the ladder; an empty cell is a gap | systems-designer | S |
| **Replace, then add** | fill gaps up to about **28 weapons, 28 fusions, 15 characters, 55 items** | combat-designer, systems-designer | L |

- Counts are a ceiling, not a target. A replaced piece counts as content work done.
- Tech stays a helper for other builds (Q-243). The review doesn't reopen that.
- New pieces use stand-in models until 0.5.

**Gate:** every piece has a verdict and every *fix* and *replace* is built · each play style has at least two good starts · balance bands pass on every step · the user has played every new or changed piece.

### 0.3 Fun to play
The user marked all four areas as uncertain. Each one is a question to answer, not a list of polish.

| Area | The question | How we test it | Likely work |
|---|---|---|---|
| **Combat** | Is moving, aiming and hitting fun with no upgrades at all? | wave 1 only, each starting weapon, blind A/B on hit feedback | enemy reactions, weapon weight, dash, aimed vs automatic |
| **Builds and shop** | Do two runs feel different? Do you think before you buy? | name your build after each run; count shops with one obvious card | offers, set bonuses, fusion pay-off |
| **Arenas and bosses** | Does each wave type, arena and boss get better on the third try? | fun score per wave and boss; the lowest quarter gets reworked or cut | engine guarding (Q-201), lively Foreman and Retriever, hazards, Long Lift look (Q-199) |
| **Long-term pull** | Why start run 20? | where players stop on the ladder; what they unlock next | step rewards, challenges (4 today), unlock pace |

Also in this phase:
- **Endless** (M): after beating the final boss, keep going with the same build through harder loops until you fall. Needs limits on late power, and a best-loop record per character.
- **Couch tests** (S each): at least two 3–4 player sessions. Co-op has never had a recorded one.
- **Opt-in upload** (M): §6. Friends' runs start arriving here.
- **Network test** (M, time-boxed): two PCs, a 2-player wave, real internet delay. The rules already give identical results on Windows and Linux (Q-180), which is the hard precondition. The result goes to the user as Q-256.

**Gate:** the fun signs in §3 hold for the user and the couch group · no wave type, arena or boss scores under 3 of 5 · Endless is playable.

### 0.4 Easy to start
**Rule: the screen grows with the player** (Q-253). The ladder already opens systems one at a time. The interface should do the same.

| Work | What | Owner | Size |
|---|---|---|---|
| **Playable intro** | about two minutes, skippable: break out of your cell, learn to move, dash, aim and shop. Works with 1–4 players | level-boss-designer, ui-ux-designer | M |
| **Three levels of information** | *Starter* (Easy): what it does, in words. *Regular* (after the first Easy win): numbers and comparisons. *Full* (from A1): tags, damage breakdown, odds. Follows each player's own progress; exact rules with the spec | ui-ux-designer | L |
| **Content budget per screen** | a hard limit on separate pieces of text for each level; the 1P shop once had about 75. Checked automatically | ui-ux-designer, qa-lead | S |
| **Remapping** | per player, controller and keyboard; prompts show the new buttons | tech-architect | M |
| **Save and resume a run** | quit at a break and continue later, 1–4 players (assumption: breaks only, not mid-wave) | tech-architect | M |
| **Handheld pass** | text size, button pictures, 60 fps with 240 enemies; find the remaining 100–120 ms freeze in those waves | tech-architect, ui-ux-designer | M |

- **For a mixed couch:** an expert and a first-timer can sit side by side. Each panel follows its own player; shared screens use the lowest level present (assumption).
- **Wanted, not required:** colorblind modes. Settings promise them as "coming later"; either build them here or remove that line before the beta.

**Gate:** 4 of 5 first-time players finish the intro and an Easy run within three tries without help, and can say what their build does · experienced players find every number they ask for within one button press.

### 0.5 One look, one sound
**Art: rebuild everything as clean solids** (Q-251), matching the five characters approved on 2026-12-30: one flat color per part, no painted textures.

| Batch | Models today | Notes |
|---|---|---|
| A. Standard | — | the written standard, a reference line-up, and automatic checks for it. Specs of this kind already exist for 12 characters, the Guard and the Lunger: confirm which pass, redo the rest |
| B. Characters + menu heroes | 13 + 5 | plus new characters from 0.2. The menu's Baseline still uses the old model |
| C. Enemies | 23 | plus variants; silhouettes checked from the game camera |
| D. Bosses | 8 | Foreman and Retriever are stand-ins |
| E. Weapons and fusions | 48 | 24 files marked stand-in; plus about 8 new |
| F. Implants | 32 | must still fit every body |
| G. Arena kits and effects | 39 + 5 | one kit per biome, with the arena polish from 0.3 |

- **Animation pass** with B–E: idle, move, attack, hit and death for each body, judged in motion at game distance. Flagged before: flamethrower and sledgehammer attacks.
- **Review** (Q-251): the user approves the first of each kind, every character and every boss. Automatic checks and contact sheets cover the rest.
- Batch A may start during 0.3. Nothing is rebuilt before its 0.2 verdict, so no work goes into pieces that get cut.

**Sound** (Q-252): keep the synthesized effects that work, and add AI-generated ones made on our own PC.

| Work | What | Size |
|---|---|---|
| Sound list | every event, its current sound, and *keep / redo*, by ear on the review page | S |
| Effects | generated effects for the ~20 sounds heard most, bosses, fusions and reactions; busy 4-player fights stay clear | M |
| Music | menu, 3 biomes (wave and break), bosses, results: about 8 tracks. Candidate tool: ACE-Step 1.5, listed as MIT and able to run locally; licence and training data to be checked at the official source first | M |
| Mix and settings | separate Effects and Music sliders, loudness, left-right placement (Q-143, Q-144, Q-146) | S |

**Gate:** no stand-ins · every model passes the style check · side by side, nothing looks like another game · the user hears a full run through and wants to change nothing big · every asset has a row in the licence ledger (it has gaps today).

### 0.6 Online (conditional)
Runs only if the 0.3 test works and the user decides it belongs in 1.0. Otherwise 1.0 ships couch co-op with a short guide to free screen-sharing tools, and the number is skipped.

### 0.9 Open beta
**No new features or content from here.** Downloads have been public all along. The beta is when we invite strangers.

| Work | What | Owner | Size |
|---|---|---|---|
| **itch.io page** | builds sent from CI, screenshots, the AI-use disclosure itch asks for, a note on the Windows warning for unsigned apps | tech-architect, art-director | S |
| **Bug hunt** | §5 | qa-lead | L |
| **Test tools out of sight** | scenarios, tuning and debug keys leave the normal menus; the bug report button stays | tech-architect | S |
| **Long runs** | overnight bot runs at 1–4 players on all steps and Endless, on the exported builds | qa-lead | M |
| **Final tuning** | real players' results replace bot guesses; numbers only | balance-analyst | M |
| **Credits and licences** | credits screen, third-party notices, ledger complete | art-director | S |

**Gate:** two beta builds in a row with no new serious bug (S1 or S2) · at least 99.5% of uploaded runs end without a crash (assumption) · fun signs hold for people we don't know · save files from every beta load.

### 1.0 Release
Release build, page, a new trailer with final art, a short modding guide, and a known-issues list. Keep `1.0.x` for fixes while new work goes to `1.1`.

### After 1.0
- **Updates:** Biome 4 (three concepts are on file), more characters and weapons, online play if it wasn't in 1.0.
- **Browser version:** the one-wave web build stays a side project; the user didn't pick it for 1.0. Ask again after the beta.
- **Mods:** content is already data files with an add-on test. Missing: a guide, a mod folder with an on/off list, mods that bring their own models, and permission to mod (Q-260).

## 3. Is it fun?
The user picked all four signs (Q-248). Numbers are starting points (assumption).

| Sign | Measured by | Bar for 1.0 |
|---|---|---|
| **Friends want another run** | a new run started within 5 minutes of the last, unprompted | at least half of sessions |
| **The user keeps playing** | asked at each phase end: did you play for fun, and find a new build? | yes to both, two phases in a row |
| **New players get it** | watched first session, no help given | 4 of 5 finish Easy and explain their build |
| **Scores and run data** | the after-wave question, quit points, retries | median fun 4 of 5; no wave type under 3; no single point where over 15% quit |

**How we test**
- **Watch, don't explain.** With new players, say nothing and write down where they stop.
- **First-timers are scarce.** Each person is new once. Save at least five for 0.4, and don't spend them on earlier builds.
- **One question per session.** Each has a scenario, a question, and a decision that follows from the answer.
- **Bots can't answer this.** They find unfair and broken things. Only people say what is fun.
- **Most sessions will be the user's own**, so friends go where they count most: co-op and first impressions.

## 4. Balance engine v2
The user's brief: *things are both interesting and semi-balanced; an occasional broken build is fine, but should take work and some luck.*

| Question | How the engine answers | Passes when |
|---|---|---|
| **Fair?** | win rate per step, player count and character, with error margins | inside each step's target (`difficulty.md` "The ladder"); characters within ±10 points (assumption) |
| **Worth taking?** | value of each piece in the builds it is meant for, not on average | no piece is best everywhere, none is worst everywhere |
| **Interesting?** | how close the best two shop cards are · how many different builds win · how much a pair beats its parts · how differently two builds play (distance, aiming, damage sources) | most shops have at least two good cards; each play style wins |
| **Broken, and how easily?** | a **build hunter** searches for the strongest builds, then the odds tool works out how often a player would assemble each one, by accident and on purpose | see below |
| **Can we trust the bots?** | recorded human runs are compared with bot runs for the same step | differences are known and written in each report |

**The rule for broken builds** (Q-250): about **1 run in 20**, mostly on Ascension.
- *Broken* means the build still wins against enemies about 1.5 times as tough as its step (assumption; balance-analyst sets the number).
- Across normal play, at most 5% of Ascension runs and 1% of Easy–Hard runs get there (the second number is an assumption).
- It needs at least three matching pieces, one of them rare. Anything that gets there with one or two is a bug.
- Never an endless loop, and never a frame-rate problem.

**To build:** bots that know the new moves and shop sensibly (M) · the build hunter (L) · interest measures (M) · human-vs-bot comparison (M) · one dated report page per run (S) · a quick check on pull requests, the full one overnight on our own PC (S).

## 5. Quality: bugs and bad states
Runs through every phase, and is the main work of 0.9.

| Kind | What we do |
|---|---|
| **Stuck runs** | a watchdog spots a wave that can't end, a shop nobody can leave, or a boss that can't be hurt; it saves the replay and lets the run continue |
| **Impossible states** | checks after every tick in test builds: health, money and positions in range; no dead player still holding an objective |
| **Random play** | bots that press anything in every menu and wave, with pads unplugged and players leaving |
| **Saves** | every old save loads in every new build; a broken save falls back to a backup and never wipes progress |
| **Co-op and input** | 1–4 players × pad, keyboard, mixed × unplug at each moment, in pairs rather than every combination |
| **Combinations** | each new piece against every rule it touches (`interactions.md`) |
| **Speed** | the slowest scenes measured on each beta; a drop over 10% blocks it |
| **Triage** | S1 crash or lost save: stop and fix. S2 broken run: before the next beta. S3 and S4: listed |

First jobs: refresh `known-issues.md` (last updated 2026-12-22, and it still lists finished features as missing), and turn the manual rows of `regression.md` into tests where possible.

## 6. Builds, versions and data
**Fixed 2027-01-01:** CI replaced whatever held the `latest` tag, so the next push to `main` would have deleted "Alpha v0.1.1". It now deletes only its own old `build-*` pre-releases. Script: `game/tools/version.ps1`.

| Topic | Plan |
|---|---|
| **Version source** | **Git tags** (Q-254). Counting commits since the last tag needs no discipline; numbers taken from commit messages would need a strict format that this project doesn't use |
| **Every push** | `0.1.1+57.ab12cd3`: 57 commits after 0.1.1. Kept as a pre-release; the newest 20 stay (assumption) |
| **Beta** | tag a good commit `v0.4.0-beta.1`. CI builds, tests and publishes it with notes. Never deleted |
| **Release** | tag `v1.0.0`. The number in `project.godot` must match the tag, or CI stops |
| **Shown in** | menu corner and playtest sessions (built); saves, replays, crash and bug reports (0.2 Issue 2). CI fails if a build doesn't report its own version |
| **Change notes** | drafted from merged work since the last tag, then edited into player language. A beta may go out with the draft; a full release needs edited notes, or CI stops (user, 2027-01-01) |
| **Updates** | the itch app updates itself; the plain download shows a notice with a link (assumption) |

**Opt-in upload** (Q-255): asked once, off until the player says yes, changeable in Settings.
- **Sent:** version, device type, settings, run results, build, replay, survey answers, crash logs. **Never:** names, file paths, screenshots, or anything typed, unless the player sends a bug report.
- Each install has a random ID. Settings has "delete my data".
- **Free hosting only** (Q-259). Candidate: Cloudflare's free plan. Replays expire after a while; summaries stay. Size limits and rate limits from day one.
- The user creates the account. The design comes back as a short ADR and a privacy note before anything is sent.
- **Without internet or consent** the game behaves exactly the same, and the report can be saved as a file.

**Project upkeep:** watch GitHub's monthly limit for large files, since every CI run and clone uses it · a short release checklist · public bug form on GitHub · re-check tool licences before 0.9 · remove leftover Steam plans from the docs.

## 7. What each phase needs from the user
| Phase | You |
|---|---|
| 0.2 | play the themed scenarios; verdicts on the roster; approve new designs |
| 0.3 | host at least two couch sessions; rate waves and bosses; decide on online; create the upload account |
| 0.4 | find five people who have never played; sit next to them and stay quiet |
| 0.5 | approve first-of-kind models, characters and bosses; listen through the sounds and music |
| 0.9 | create the itch page; invite people; decide when it's ready |

## 8. Risks and what goes first
| Risk | Answer |
|---|---|
| **Content first, tests second:** we may add to something that isn't fun yet | 0.2 starts with verdicts, not additions; the user's feel rating outranks the numbers |
| **Rebuilding 173 models** swallows the project | in batches, each one shippable; weapons and crowds can stop at "passes the check" |
| **Too few testers**, so gates can't be measured | the gates work with 5 new players and one couch group; the open beta adds the rest |
| **Online** doubles the work | time-boxed test, its own phase, and the user's decision |
| **The balance engine** becomes the hobby | built only as far as a question in §4 needs it |
| **No dates** means drift | every phase ends in a public beta build |
| **AI art and music** put people off | say so openly on the page; keep the ledger complete |

**Cut first, in this order:** colorblind modes, then the additions beyond 24 + 24, then the two new characters, then Endless records, then arena kit rebuilds.
**Never cut:** roster verdicts, couch and new-player tests, saves that survive updates, the intro.

## 9. Changes to earlier decisions
| Earlier | Now |
|---|---|
| Q-172, Q-181: Steam features and sign-up | no Steam at 1.0; native Linux build and handheld support stay |
| Q-010: Remote Play Together at launch | test real online play, then decide (Q-256) |
| Q-031, Q-049, Q-141: 20 characters, 30 weapons, 30 fusions at launch | about 15, 28 and 28 (Q-249) |
| Q-047: Endless after launch | in 1.0, as a continuation after a win (Q-257) |
| Q-073: characters use painted textures | flat clean solids for everything (Q-251) |
| Q-145, Q-171: sound sources left open | synthesized plus locally generated AI sound (Q-252) |
| Q-168: hints plus a practice room | short playable intro; existing hints stay, no practice room (Q-253) |
| N5 and N6 of the previous roadmap | replaced by this one |

**Applied on approval (2027-01-01):** the previous roadmap is Superseded; `CLAUDE.md`, `README.md`, `vision.md` and the glossary match this table. §0.2 and §4 stand in for a separate PRD.

## Review notes
