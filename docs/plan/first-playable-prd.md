# PRD: First playable (Biome 1 vertical slice)

Status: Proposed · Owner: game-director (with tech-architect) · Last updated: 2026-11-03
Source: user interview 2026-11-03. Design: `docs/design/`, decisions: `docs/open-questions.md`, architecture: ADR-0001, ADR-0002.

## Problem Statement
Evolve exists only as design documents and a throwaway engine spike. Nobody has played it, so the big bets are unproven:
- whether mixing auto and aimed weapons with a dash feels good moment to moment;
- whether mutations, strains and fusion make builds worth naming;
- whether mixed wave objectives, choice points and bosses hold up across a whole biome;
- whether 2–4 people on one couch can read and enjoy the chaos.

Every further design decision and every hour of art risks being wasted until a playable build answers those questions. The design is also too large to build all at once (~20 characters, ~30 weapons, 3 biomes, 6 bosses, ~280 art assets), so there has to be a deliberate first slice.

## Solution
A complete, replayable **Biome 1** that a couch group of 1–4 players can pick up and finish in about 12 minutes on Easy, Normal or Hard:
- 6 waves using all six wave types, 2 choice points with every branch reward (Exchange included when 2+ players are present), the Warden Unit mini-boss and the Lockdown AI biome boss.
- 4 characters (2 available from the start, 2 unlockable), 12 weapons with 6 fusion recipes, 4 strains with about 20 mutations, about 10 shop items, 8 enemy types plus elite traits, all 4 elements and all 6 reactions.
- A real (small) unlock flow with research data and a challenge, saved to a profile.
- A first AI art pass on the content in the slice, running at 60 fps on the integrated GPU at 800p with 4 players.

It is built in milestones, with a playtest at the end of each: combat feel first, then build-craft, run structure, meta and difficulty, co-op features, and finally art and polish. The code supports four player slots from day one, so co-op arrives as features, not a rewrite. AI agents can build, test, replay and debug it without the creative director in the loop.

## User Stories

### Players: combat and controls
1. As a player, I want to move with the left stick and dash with LT, so that I can dodge telegraphed attacks.
2. As a player, I want my auto weapons to fire on their own at the nearest valid target, so that I can focus on movement.
3. As a player, I want my aimed weapons to fire where I point the right stick, so that skill is rewarded with burst and unique effects.
4. As a player, I want aimed weapons to keep firing at a reduced rate when I let go of the stick, so that they're never dead weight.
5. As a player, I want aiming to beat idling even when my aim is mediocre, so that aiming never feels like a trap.
6. As a keyboard-and-mouse player, I want aimed weapons to fire at the cursor only while I hold the mouse button, so that I play by the same rules as pad players.
7. As a player, I want every enemy attack to show a telegraph of at least 24 frames, so that being hit always feels fair.
8. As a player, I want friendly ground effects to look clearly different from enemy hazards, so that I never dodge my own spores or walk into enemy acid.
9. As a player, I want to see which element an enemy carries and when a reaction triggers, so that I can aim for combos.
10. As a player, I want the camera never to lose me, so that I always know where I am (hard wall at max zoom).
11. As a player, I want hit feedback (flash, small hit-stop on heavy hits), so that weapons feel impactful.
12. As a player, I want basic placeholder sounds for hits, telegraphs, level-ups and pickups, so that important events are audible.

### Players: build-craft
13. As a player, I want odd levels to offer 3 stat picks and even levels 3 mutation picks, so that I grow in both small and big steps.
14. As a player, I want to reroll a pick for currency at a rising price, so that bad offers aren't final.
15. As a player, I want serums to stack without limit and implants to fill one of 4 body slots, so that implants feel like big commitments.
16. As a player, I want a confirm step that shows what I'll lose (including a strain set bonus) before replacing an implant, so that I never lose one by accident.
17. As a player, I want strain set bonuses at 2 and 3 mutations, so that builds have a direction.
18. As a player, I want a shop after every wave where I can buy, sell, reroll, lock, combine and fuse, so that every break has real decisions.
19. As a player, I want to see which weapons fuse with what (hints until discovered, exact once discovered), so that I can plan toward Evolved weapons without a wiki.
20. As a player, I want fusing two tier-2+ weapons (for a fee) to give me an Evolved weapon and free a slot, so that fusion is a payoff moment.
21. As a player, I want two copies of the same weapon to combine into one tier higher, so that duplicates are useful.
22. As a player, I want a compact before → after stat preview with a detail toggle, so that 15+ stats stay readable on a TV.
23. As a player, I want shop items (plain stat items and rule-changing items), so that the shop offers more than weapons.
24. As a player who picks a character that can't use a weapon family, I want those offers blocked or clearly marked, so that I never buy something I can't equip.

### Players: run structure
25. As a player, I want each of the 6 waves to have a clear objective shown at the top (Survive, Purge, Hunt, Hold, Lockdown, Escape), so that I know what to do.
26. As a player, I want untimed waves to shrink their rewards past a soft limit and fail (without losing the run) at a hard limit, so that waves never drag on.
27. As a player, I want 2 choice points in the biome showing each branch's wave type and reward, so that I steer my run.
28. As a player, I want a mini-boss after W3 and a biome boss at the end, with readable phases and patterns, so that the biome builds to a climax.
29. As a player, I want a partial heal and a clear wave-end order (currency pull-in, returns, heal, picks), so that breaks feel consistent.
30. As a solo player, I want my single revive charge to trigger an automatic second wind, so that solo has a safety net.
31. As a player, I want to choose Easy, Normal or Hard before a run, so that the challenge fits my group.
32. As a player, I want a results screen (time, build, research data earned), so that a run feels concluded, win or lose.

### Players: meta and unlocks
33. As a new player, I want 2 characters available at the start, so that I'm not overwhelmed.
34. As a returning player, I want to earn research data each run and unlock the other 2 characters (one by a challenge, one by research data) plus some locked weapons, mutations and items, so that I have goals between runs.
35. As a player, I want my unlocks, research data, settings and recipe discoveries saved, so that progress persists.
36. As a player whose save is corrupted, I want the game to back it up, load the last good save (or start fresh) and tell me, so that I never get stuck.

### Couch co-op (milestone M5)
37. As a couch group, I want any controller to join by pressing A at character select, with up to 4 players, so that starting is instant.
38. As a co-op player, I want to revive a downed teammate by standing on their marker, spending a team revive charge (1/2/3/4), so that saving friends is a team decision.
39. As a co-op player, I want everyone to get the full XP of each kill, with XP and currency per kill scaled by player count, so that nobody falls behind and 4P doesn't level faster than solo.
40. As a co-op player, I want my shop, picks and fusion in my own panel at the same time as everyone else, so that breaks don't take four times as long.
41. As a slow co-op player, I want a nudge countdown once everyone else is ready, never a forced timeout by default, so that I'm reminded but not punished.
42. As a co-op group, I want to vote on branches with a timer, majority wins and ties are random (random if nobody votes), so that choices are quick and fair.
43. As a co-op group at the Exchange, I want to gift currency, pool for a buy or pass a weapon with a clear tax or fee and a send/accept handshake, so that we can support each other at a cost.
44. As a co-op group, I want to split the cost of a bought revive charge, with a short player paying what they can, so that nobody's poverty blocks a revive.
45. As a co-op player, I want my element to set up reactions that a teammate triggers, with fair kill credit, so that teamwork pays off.
46. As a co-op group, I want boss mechanics to adapt to the players still up, so that a phase never becomes impossible because someone is down.
47. As a co-op group whose member must leave for good, I want "continue without Pn", so that the run isn't lost.
48. As a co-op player whose controller disconnects, I want the game to pause until it reconnects, so that a dead battery doesn't kill me.
49. As a co-op player, I want my color and shape marker on my character, bullets (trail) and HUD panel, so that I can find myself in the chaos.

### Creative director (the user)
50. As the creative director, I want a playtest build at the end of every milestone, so that I steer direction with real play, not documents.
51. As the creative director, I want exported Windows builds (and an handheld-ready build), so that I can play on the couch and the handheld.
52. As the creative director, I want the AI art pipeline proven on 1 character, 1 enemy and 1 weapon early (M1), so that pipeline problems surface before bulk art.

### Agents and tooling
53. As an agent, I want every content file validated against a schema, with unknown tags, broken recipe graphs and bad references failing with a list of errors, so that bad data never reaches a playtest.
54. As an agent, I want bot players to play whole runs headlessly with a fixed seed, so that I can test balance, budgets and crashes without a human.
55. As an agent, I want a replay (seed + command log) and state hashes, so that I can reproduce any bug exactly.
56. As an agent, I want a debug console: spawn weapon/mutation/implant/item, grant XP or level, set wave/type/modifier, force branch or vote, set currency and revive charges, force out or revive, god mode, spawn enemy groups and elite traits, skip boss phases, simulate unplug, so that I can reach any state quickly.
57. As an agent, I want overlays for the per-hit damage breakdown, tag and element inspector, and the reaction/proc-chain log (who applied, who triggered, who got credit), so that I can verify rules visually.
58. As an agent, I want a crash to write a log, seed and replay file, so that a crash is a reproducible bug report.
59. As the balance analyst, I want headless batch runs that report XP, currency, levels, eDPS and pick rates per character and build, so that tuning is evidence-based.
60. As an agent, I want a performance bench mode (like the spike's) that reports frame times on the integrated GPU at 800p, so that the 60 fps bar is checked every milestone.

### Failure cases
61. As a player, if a choice point has fewer valid branches than expected (e.g. Exchange in solo), I want only valid branches shown, so that I never pick something that can't happen.
62. As a player, if a cascade of reactions or spreads would exceed the per-tick budget, I want it to finish over the next ticks instead of freezing the game, so that big combos never stall.
63. As a player, if content fails validation in a release build, I want the game to fall back to the last valid content set and log it, so that players never see a broken build.

### Expandability (added 2026-11-03 at the user's request)
64. As a designer agent, I want to add a weapon, enemy, item, mutation, character, arena, biome or boss by adding data files only, so that content grows without code changes.
65. As a designer agent, I want to add a new stat, tag, element or reaction by adding it to a registry, so that the rules vocabulary can grow.
66. As a developer agent, I want to add a new mechanic (an effect verb, a wave objective type, a bespoke behaviour) as a plug-in registered by ID, so that core loops never need editing.
67. As a player with an old save, I want content that no longer exists to be skipped with a notice, so that updates never break my profile.
68. As the creative director, I want a short "how to add X" guide for every kind of extension, so that agents extend the game consistently.

## Implementation Decisions
- **Fresh game folder.** The real game lives in a new top-level folder: a sim-core C# solution plus a Godot 4.7 .NET project. The spike stays frozen as a reference, and its proven patterns (instanced rendering with buffer upload, input router, bench mode, headless self-test, golden hashes) are ported, not copied wholesale.
- **Modern C#** (Q-020). The sim core targets the same .NET version as the Godot project. In M0, check whether the Godot project and its export work on .NET 10 (LTS); if so, use it, otherwise .NET 8.
- **Content data: JSON + schema (ADR-0003, to be written in M0).**
  - Every piece of content is a JSON file with a stable string ID.
  - A schema plus a C# validator enforce the closed, namespaced tag list in `interactions.md`.
  - Effects are composed from a fixed library of parameterised trigger → action verbs.
  - Truly bespoke implants and Evolved weapons reference a named C# behaviour by ID.
  - The sim core loads the content; Godot never parses gameplay data itself.
- **Sim core is engine-free and deterministic** (ADR-0002).
  - Fixed 60 Hz tick.
  - Player inputs and between-wave actions (picks, purchases, fusion, votes, trades) are all commands.
  - Seeded random streams per system and per player.
  - The full state hashes for replay.
- **Four player slots from M0.** Co-op features land in M5, but every module handles 1–4 players from the start, and bots can fill any slot.
- **Cascade safety in the Effects module:**
  - Every follow-up effect goes through a deferred event queue.
  - A chain stops after 3 nested follow-ups.
  - Each tick processes a fixed budget of follow-up events, and the rest carry over to the next tick.
  - Statuses use per-element slots; reactions consume them; reaction cooldowns are per reaction type.
- **Scaling rules:**
  - XP and currency per kill scale by player count.
  - Spawn and HP numbers use the run's player count.
  - Mechanic requirements use the number of players still up.
- **Profile persistence:**
  - One versioned JSON profile holds unlocks, research data, challenges, settings and recipe discoveries.
  - Writes go to a temp file, then are swapped in.
  - A corrupt file is backed up, the last good copy is restored, and the player is told.
- **Failure defaults:**
  - Dev builds refuse to start on invalid content and list every error.
  - Release builds fall back to the last valid content set.
  - Crashes write a log, the seed and a replay file.
- **Art:** greybox that follows `docs/art/style-guide.md` (camera, readability, element colors and shapes, friendly-vs-hostile edge rule) until M6. In M1, the AI pipeline (Rodin/Hyper3D with a worldwide license only, Q-068) is proven on 1 character, 1 enemy and 1 weapon. Every asset is logged in `docs/art/licenses.md`.
- **Milestones** (a playtest and `/playtest-debrief` at the end of each):

| # | Milestone | Players | Contents |
|---|---|---|---|
| M0 | Foundation | bots 1–4 | game folder, ADR-0003, .NET check, Content + validator, Stats, the skeleton of Effects, Replay, headless runner, debug console skeleton, engine smoke test, bench mode |
| M1 | Combat feel | solo | Combat world, aiming states, dash, telegraphs, 4 characters' base kits, 12 weapons, 8 enemies + elites, all elements and reactions, Survive waves, AI art pipeline proof |
| M2 | Build-craft | solo | Progression: stat/mutation picks, serums and implants, 4 strains, ~20 mutations, shop (buy/sell/reroll/lock/combine/fuse), ~10 items, 6 recipes, hints and discovery |
| M3 | Run structure | solo | Encounters: all 6 wave types, soft and hard limits, 2 choice points with every branch reward (Exchange hidden in solo), Warden Unit mini-boss, Lockdown AI boss, results screen |
| M4 | Meta + difficulty | solo | Profile, research data, a challenge, 2 locked characters plus locked content, Easy/Normal/Hard |
| M5 | Co-op | 1–4 | join at character select, revives and charges, per-kill scaling, simultaneous break panels and nudge, vote, Exchange with handshake, cross-player combos and credit, adaptive boss mechanics, continue without Pn, unplug pause, player identity |
| M6 | Art + polish | 1–4 | AI art pass on all slice content (~55 assets), VFX, placeholder SFX pass, 60 fps on the integrated GPU at 800p with 4 players, done-criteria playtest |

### Extensibility (user requirement, added 2026-11-03)
The architecture must make the game easy to grow: new mechanics, stages, weapons, stats, elements and modes.

| Kind of addition | How it's added | Core code changes |
|---|---|---|
| Weapon, enemy, item, mutation, strain, character, recipe | new data file(s) | none |
| Arena, biome (stage), wave table, choice-point layout, run structure (biome sequence) | new data file(s) | none |
| Boss | data (phases, attack patterns built from verbs) + optional bespoke behaviour by ID | none (a plug-in at most) |
| Stat | stat registry entry (ID, default, clamp, stacking rule, display name and format) | none |
| Tag | tag registry entry (namespace, value, description) | none |
| Element or reaction | element registry + reaction table entries (+ visuals by ID) | none |
| New mechanic | a plug-in class implementing a stable interface (effect verb, objective type, enemy behaviour, character mechanic), registered by ID, then used from data | the plug-in only |
| Wave type, branch reward, wave modifier, difficulty level | registry entry + plug-in if its logic is new | the plug-in only |
| Visuals and sounds | presentation data keyed by content ID; a greybox fallback when an asset is missing | none |

Rules:
- No hardcoded lists of stats, tags, elements, reactions, wave types or rewards anywhere in sim or client code.
- UI renders stats, tags, offers and objectives generically from registry data (display names, formats, icons by ID).
- Every plug-in type has an interface, a registry, and a **contract test** that every implementation must pass.
- An **add-on fixture test** adds a brand-new stat, tag, element, effect verb, enemy and wave type from a separate fixture folder and plays a wave with them, proving no core change is needed.
- Content and saves are **versioned**; unknown or removed IDs in a profile are skipped and reported, never a crash.
- `docs/tech/extending.md` holds the "how to add X" guide; `/new-content` follows it.

## Module Design

| # | Module | Responsibility | Interface (what callers need) | Tested |
|---|---|---|---|---|
| 1 | **Content** | Load and validate all JSON content into immutable typed definitions | `Load(folder) → ContentSet or ValidationReport` (every error with file, field and reason); lookups by ID; recipe graph | yes |
| 2 | **Stats** | Final stats from base values + modifiers filtered by tags; the damage formula | `Evaluate(entity) → StatBlock`; `ResolveDamage(source, target, hit) → DamageResult` with a step-by-step breakdown | yes |
| 3 | **Effects** | Triggers, verb library, deferred event queue, statuses, reactions, cascade budget, kill credit | `Raise(event)`, `Process(budget)`; emits events for presentation; plugin point for bespoke behaviours by ID | yes |
| 4 | **Combat world** | Entities, movement, collision, flow field (with dynamic obstacles), weapons firing (aiming states, hybrids), enemy AI, projectiles, hazards | `Step(commands)` → state views + events; spawn/despawn API for Encounters | yes |
| 5 | **Encounters** | Wave types and objectives, spawn budget, soft/hard limits, modifiers, boss phases and mechanics | `StartWave(def, context)`, `Tick()` → objective state; wave result (success / failed / wipe) | yes |
| 6 | **Progression** | XP and levels, stat/mutation offers, strains and set bonuses, implant slots, shop offers and prices, rerolls, combine/fuse, items, revive-charge purchases | commands in (pick, buy, sell, reroll, lock, fuse, trade) → validated results with failure reasons (can't afford, can't equip, no slot) | yes |
| 7 | **Run** | The run state machine: character select → waves → breaks → choice points/votes → bosses → results; wave-end order; RNG streams; player count | `NewRun(settings, seed)`, `Submit(command)`, `Step()`; the current phase and what each player can do | yes |
| 8 | **Profile** | Unlocks, research data, challenges, settings, recipe discoveries; versioned saves with corruption recovery | `Load() → Profile + notice`, `Apply(runResult)`, `Save()` | yes |
| 9 | **Replay** | Command log + periodic state hashes; deterministic playback; crash bundles | `Record`, `Play(replay) → hashes`, `Verify(replay)` | yes |
| 10 | **Presentation** (Godot) | Instanced rendering, VFX, HUD, camera with a hard wall | reads state views + events; never changes the sim | smoke |
| 11 | **Input** (Godot) | Devices → commands; join, unplug pause, continue without Pn; pad/KBM parity | `Gather() → commands per slot` | smoke |
| 12 | **UI flow** (Godot) | Menus, character select, per-player break panels, vote, Exchange handshake, results, settings | submits commands to Run; shows its available actions | smoke |
| 13 | **Debug tools** (Godot + sim) | Console commands and overlays from the QA list | console commands map to sim commands, so they also work headless | smoke |
| 14 | **Headless runner** (tool) | Content validator CLI, bot runs, batch balance sims, bench mode, golden-hash checks | CLI: validate / run N seeds / bench; exit code + report | yes |

Interface stability: **Content schemas** and the **Effects verb library** will change the most (they grow with content). **Run** commands and the **Combat world** step contract should stay stable once M1 is done. **Profile** needs versioned migrations from M4 on.

## Testing Decisions
- **Test external behaviour, not internals:** given content, a seed and commands, assert on events, state and hashes. The spike's tests are the model: rule tests through the world API, determinism by hash, zero allocations per tick, golden hashes across runtimes.
- **Sim unit tests (modules 1–9):** the damage formula steps, stacking and caps, status refresh/stack/consume, all 6 reactions, cascade depth and budget, kill credit, fusion and combine rules, fill order, implant replacement, shop and economy, per-kill scaling, revive rules, wave limits, save migration and corruption recovery.
- **Headless run sims (module 14):** bots finish Biome 1 across many seeds and every difficulty with no exceptions. Budgets hold: sim tick ms, event-queue depth, alive caps. Replays reproduce hashes. Balance reports go to `docs/balance/`.
- **Data validation:** runs on every build and in tests; it fails on unknown tags, missing references, recipe-graph rule violations (2–3 partners at full scale; 1 in this slice; no Evolved weapon as a parent), and element and family coverage rules.
- **Engine smoke tests (modules 10–13):** Godot headless self-test per build (loads content, runs a scripted wave with bots, checks hashes); the bench mode for frame times.
- **Per milestone:** `/qa-plan` before building, `/balance-pass` and `/playtest-debrief` after.

## Out of Scope
- Biomes 2 and 3, their enemies and bosses, the final boss, the Director.
- Characters beyond the 4 starters; weapons beyond 12; strains beyond 4.
- Ascension levels (including friendly fire) and Endless mode.
- Online play, Steam integration and achievements; console ports; localization.
- Music and an audio mix beyond placeholder sounds for key events.
- A full controller-remapping UI (see Open Questions for the accessibility subset).
- Production-quality art beyond the slice's ~55 assets; marketing material.

## Open Questions
| Question | Owner | Suggested resolution |
|---|---|---|
| .NET 10 vs .NET 8 for the Godot project and its export | tech-architect | Test in M0; use .NET 10 if the export works |
| Exact content lists (which 12 weapons, 6 recipes, ~20 mutations, ~10 items, 8 enemies, 3 elite traits) | combat-designer, systems-designer | Pick from the drafts in `weapons.md`, `progression.md` and `enemies.md` via `/new-content` during M0–M1 |
| Which 2 characters start unlocked, which challenge unlocks the third, and which content is locked | systems-designer | Proposal: damage and tank start; control via a challenge; support via research data; lock ~3 weapons, ~4 mutations and ~2 items |
| Accessibility subset in the slice | ui-ux-designer | Proposal: shake/flash reduction, colorblind-safe default palette and text size; defer the remapping UI |
| Rodin/Hyper3D plan terms (commercial rights, costs) | art-director + user | Check before the M1 pipeline proof |
| Playtest group and cadence | user | A couch session at the end of each milestone; solo for M1–M4 |

## Further Notes
- **Scale:** this slice is about a third of the game's systems and a sixth of its content. The art estimate for the slice is about 55 assets (4 characters, 16 implant kit pieces, 12 weapons, 6 Evolved weapons, 8 enemies with elite variants, 2 bosses, 1 arena kit).
- **Co-op comes late** by the user's choice. Because the sim has 4 slots from M0 and bots fill them in tests, the M5 risk is mostly UI and feel, not architecture.
- **Each milestone is broken into issues** with `/prd-to-issues` (or `/issue-to-tasks` per issue). The agents own their areas as in `CLAUDE.md`.
- **Release builds** are exported with the command-line export proven in the spike. The handheld kit pattern from the spike is reused for handheld checks.

## Review notes
- **2026-11-17 (build-legibility session, Q-141 decided (a)):** each base weapon gets **2 fusion partners** at launch, so recipes ≈ base weapons: **~30 Evolved** with Q-049's ~30 base weapons (up to ~40 if the base pool grows; TBD in `progression.md` Content math), not ~35–45. The validator rule "2–3 partners at full scale" should read "2 partners at full scale". Owner to update the body.
