# Extending the game: how to add X

Status: Draft · Owner: tech-architect · Last updated: 2026-12-19

One recipe per row of the PRD's Extensibility table (`docs/plan/first-playable-prd.md`). Content format: ADR-0003. Rules: CLAUDE.md rule 9.

**The loop for every recipe:**
1. Design first. Spec it (`/new-content`) and register its tags and interactions in `docs/design/interactions.md` (rule 4).
2. Add the files. For a weapon, enemy, character, item, mutation, arena or boss, start with the scaffolder (N1 Issue 13, below): `evolve-runner new <kind> <name>`.
3. Run `dotnet run --project game/tools/Evolve.Runner -c Release -- validate`. It lists every error as `file › field › message`.
4. Play it:
   - `evolve-runner run --seeds 5 --players 4` (add `--wave <id>` for a new wave);
   - or in Godot, with the debug console (`` ` ``) and `spawn` / `give`.
5. If the sim's behavior changed on purpose, run `evolve-runner golden --update`.

**Scaffolding and preview (N1 Issue 13):**
- `evolve-runner new <kind> <name> [--display "Name"] [--pack <dir|name>] [--docs <dir>] [--dry-run]` writes, into the pack (default: the last pack in `manifest.json`): the data file(s) (placeholder numbers and tags, a `SCAFFOLD` line in `notes`), a presentation stub with `"greybox": true` (the presentation lint passes, no waiver), and the spec stub from `docs/templates/` (`Status: Draft`, today's date). Then it regenerates `interactions-rows.md` and runs `validate`. It refuses to overwrite anything (or reuse a loaded ID) and prints every file it wrote; `--remove` deletes the ones still carrying the marker.
- Kinds and templates are data: `game/tools/scaffold/scaffold.json` + its template files (`{{id}}`, `{{name}}`, `{{display}}`, `{{date}}`, `{{pack}}`, `{{marker}}`). A new kind is one entry and its templates, no code. A boss is an enemy with a `boss` block plus its own `wave-type/boss` wave (placeholder: the Warden's yard).
- Client: `--gallery weapons|enemies|bosses|characters|implants` shows every ID of the kind as its model (or a grey box) with its name, 24 per page (`--gallery-page n`, LB/RB); `--screenshot` works. `--boss <id> --phase n` starts the boss's own wave in its arena and enters phase n once it is in (the recorded `boss phase n`, `Evolve.Core.Runs.BossStart`); add `--demo` for a scripted P1.

Proof that this works without core edits: the add-on fixture `game/sim/Evolve.Core.Tests/Fixtures/addon-sonic/` adds a tag, stat, element, status, verb, enemy, weapon, item, wave type, sim cue, and an arena feature kind placed by an arena layout. `AddonTests` and `FeatureTests` play bot waves with all of them.

## Content (data files only, no code)

| Add | Where | Minimum fields | Notes |
|---|---|---|---|
| **Weapon** | `content/<pack>/weapons/<name>.json` | `id` (= `weapon/<name>`), `display`, `tags` (1 `mode:`, 1 `tier:`, 1–2 `delivery:`, 1 `family:`, 0–1 `element:`), `stats` (`damage`, `attacksPerSecond`, `range`) | `effects` for on-hit and so on (see Effects below). `fusesWith` lists partners; Evolved weapons (`tier:evolved`) never list any. The element color comes from the element registry. Evolved only (M2): `autoPart` (a weapon with `part: true`, `inShop: false`) fires on its own cadence in the same slot and a `mode:hybrid` main becomes the by-hand part (a `mode:auto` main keeps firing next to it, as Rot Grinder); `hitElement` picks the element of a two-element weapon; `elementCycle` alternates elements per fired cycle by hand (fallback: the first) |
| **Enemy** | `enemies/<name>.json` | `id`, `display`, `stats` (`hp`, `radius`) | `resist.displace: immune` (knockback never moves it; bosses never move, elites half), `armor`, `moveSpeed`, `contactDamage`, `threatCost`, `maxAlive` (4 values, per-type cap; waves may lower it with `spawns.maxAliveByType`). `behaviours` are plug-ins by ID; each entry may set `heavy` (lint: recovery ≥ `heavyRecoveryMinFrames`) and `tokensPerTarget` |
| **Item** | `items/<name>.json` | `id`, `display` | `modifiers` (`stat`, `op`: flat / increased / more / set, `value`, optional tag `filter`), and `effects` |
| **Wave** | `waves/<name>.json` | `id`, `display`, `type` (a `wave-type/…`), `spawns` (`pool`, plus `budget` {`threat`, `seconds`, `curve`, per-player-count `playerMultiplier` / `maxAlive` / `enemyHpMultiplier` / `eliteChanceMultiplier`, `eliteChance`, `eliteThreatMultiplier`}, or the simple `perSecond` + `maxAlive`) | `params` are the wave type's objective parameters; `hardLimitSeconds`. *Placeholder kind: biomes hold waves from M3* |
| **Character** | `characters/<name>.json` | `id` (= `character/<name>`), `display`, `role`, `startingWeapons` | `rule` (select-screen text), `modifiers` (as items), `weaponSlots` (default 4), `cannotUse` (tags it can't hold, §5.2), `mechanic` (`use` + `params`, a character-mechanic plug-in), `elementFill` (an `element:` tag), `unlocked` (default true). Appears in character select with no code change; `--character <id>` in the client and runner |
| **Elite trait** | `elite-traits/<name>.json` | `id` (= `elite-trait/<name>`), `display` | `armor` + `armorCap`, `moveSpeedBonus` (walking only), `deathBurst` (`fuseTicks` ≥ 24, `damage`, `radius`, `radiusByTag`), `excludeEnemies`, `requiresMovement`, `color` (overlay). The elite base package (HP, size, tag) is in `registries/combat.json`. Console: `spawn <enemy> [n] elite <trait>` |
| Mutation, strain, recipe | `mutations/`, `strains/`, `recipes/` | ADR-0003 worked examples | TBD: loader support lands in M2. Until then the loader warns "not a supported kind yet" and skips the folder |
| **Arena** | `arenas/<name>.json` | `id`, `display`, `width`, `depth`, `playerSpawns`; `obstacles` (centre `x`/`y`, `width`, `depth`, `blocksShots` default true) | Fit the max-zoom frame with HUD margins (≤ 90% × 80%; the loader warns). Obstacles block movement and the enemy flow field; walls with `blocksShots` stop projectiles and auto targeting. Use it with `WorldSetup.Arena` or `--arena <id>` |
| **Arena feature kind** (N1 Issue 6) | `features/<name>.json` | `id` (= `feature/<name>`) | ADR-0004 §5. `blocksBodies` (+ `blocksFlow`, `onSolid` {`pushOut`, `damage`}: rects only; shots always pass, `blocksShots` is TBD), `hurts` (exactly one of `damagePerTick`: a hostile ground zone, or `maxHpSharePerSecond`: 4 ticks a second, ignores armor) + `hurtsEnemies`, `warningFrames` (≥ 24 when it hurts or blocks), `warningTelegraph` (the warning is an attack telegraph), `noFloor` (with `blocksBodies`: a pit; pushes bodies out from all sides, and markers, pickups, heals and spawns are kept off it), `presentation`. An arena's instance may have a `schedule` {`startFrames` (the moment it is on; its warning runs before that), `onFrames` (absent = it stays), `everyFrames` (repeat)} (Biome 2). Instances come from an arena's `features`, `verb/feature-add` / `verb/feature-set`, enemy attacks (`IEnemyContext.AddFeature`) and directors (`IObjectiveWorld.SetFeatures`); one store, cap `combat.json` › `encounters.maxFeatures`. Engine kinds (`feature/gas`, `feature/door`, `feature/live-floor`) live in `EngineFeatures`; a pack set without them gets them built in. Look: `presentation/features/<name>.json` › `renderer` (`renderer/wall-segment`, `renderer/stripes`, `renderer/volume`, `renderer/spores`, `renderer/pit`) + `feature` parameters; sounds `<kind>/warning`, `<kind>/on`, `<kind>/off` |
| **Arena layout** (N1 Issue 6) | `arenas/<name>.json` › `layouts` | a named set: `points` [[x, y]…], `zones` and/or `segments` ({`id`, `rect` [minX, minY, maxX, maxY] or `circle` [x, y, r]}) | Wave params typed `PointsRef` / `PointRef` / `AreasRef` (and `spawns.points`) take inline values or `{ "layout": "<name>" }`; the wave must name its `arena`, and the set must hold what the field needs (validated). `features`: static features (`kind` + `rect`, `circle` or `layout`, optional `with`), on for every wave in the arena |
| **Run** (M2) | `runs/<name>.json` | `id`, `display`, `waves` (IDs, in order) | `arena`, `returnHpFraction` (0.5), `waveEndHealFraction` (0.25), `breakNudgeSeconds` (20, Q-051). A break follows every wave but the last. `WorldSetup.Run`, `--run <id>` in the client and runner; console `wave win|lose`. M3 replaces flat runs with biomes |
| **Mutation** (M2) | `mutations/<name>.json` | `id`, `display`, `kind` (`serum`/`implant`), `strain` (a `strain:` tag) | `description` (card text), `slot` (implants: a `slot:` tag), `modifiers` (as items; percent player stats use `flat`, `increased` is the damage pool), `effects` (as items), `fill` (`element` + `filter`, ranked after the character's fill in pick order), `exclusive` (a character ID), `weight`, `tags`, `aura` (`stat`, `radius`, `ally`, `self`, `max`, `scaleStat`: allies near the holder get the stat, strongest per stat, off while the holder is out). Modifiers take `when` (`aimed`, `hpAbove`, `hpAtOrBelow`: re-checked every tick; `triggerAimed`: reaction damage only). Characters lean via `strainLean`. Console: `give mutation <id>` |
| **Count modifier** (M2) | `countModifiers` on items and mutations: `stat`, `op`, `valuePer`, `count` (a count source ID), `max`, `filter` | A new count source is one entry in `World.CountSources` (`count/empty-weapon-slots`, `count/strains-held`); values recompute when the count can change |
| **Item aura, rising price, live counts** (item lab) | items: `aura` (the same shape as a mutation's; same-stat auras don't add up), `priceRisePerCopy` (0.5 = each copy owned makes the next ×1.5); counts `count/implants-held`, `count/currency-held` (re-checked during a wave), `count/matched-weapons` (weapons of the most common family), `count/elements-held`; weapons: `whileHeld` (stat changes for the holder) | Data only | 
| **Weapon knockback** | `delivery/strike`: `knockback`, `knockbackEveryTicks`; `delivery/cone`: `knockback`, `fallbackKnockback` (units; 0.5 or more interrupts wind-ups) | Data only: Riot Shield and Sledge use them |
| **Weapon pull** | `delivery/beam`: `pull`, `pullTo` (units; hand-aimed only; 0.5 or more interrupts wind-ups) | Data only: Frost Harpoon and Trapline use them. Same rules as knockback |
| **Planted gun** | `delivery/turret`: `leash`, `setUpTicks`, `arcs` (0 = it shoots; more = it zaps that many), `pierce`, `hatch` (it sends leeches instead), `kind` | Data only: Auto-Turret, Tesla Tower and Leech Nest use them |
| **Gathering lob** | `delivery/lob`: `gatherRadius`, `gather` (units; hand-aimed only) | Data only: Gravity Gun, Storm Well and Vacuum use them. Same rules as knockback |
| **Leeches** | `delivery/leech`: `biteTicks`, `damageScale`, `lifeSeconds`, `hopRange`, `speed`, `cap`, `kind`; the same object as `hatch` on a turret and `leech` in `verb/hatch-leeches` | Data only |
| **Trail** | `delivery/trail`: `radius`, `seconds`, `damagePerTick`, `cap`; or `burstAfterTicks` for charges | Data only: Fumigator, Vacuum and Backdraft use them |
| **Combo theme** | a row in `registries/links.json` (`weaponTags`, `mutations`, `implants`) and the theme's ID in each item's `links` | Data only: the shop nudge and the "combo with your …" mark pick it up. `short` on an item is its few-word card text |
| **Enemy that leaves others behind** (Biome 2) | `behaviour/split-on-death`: `enemyId`, `count`, `ringRadius`, `markerTicks`; on the child `countsForQuota: false`, `threatCost: 0`, `xp: 0`, `currency: 0` | Data only. Children wait for an explosive elite's burst, and appear on the nearest free floor |
| **Strain** (M2) | `strains/<name>.json` | `id`, `display`, `tag` (its `strain:` tag) | `sets`: `count` (2, 3), `description`, `modifiers`, `effects`, `pending` (described but inactive). Bonuses turn on and off with the player's count |
| **Recipe** (M2) | `recipes/<name>.json` | `id`, `parents` (two weapon IDs), `result` (a weapon tagged `tier:evolved`) | The loader checks the recipe graph; parents should list each other in `fusesWith` (hints read it). Fee, gate and refund live in `registries/shop.json` |
| **Biome** (M3) | `biomes/<name>.json` | `id`, `display`, `slots` (each a `wave`, or `branches`: `wave` + `reward`; optional `role` like `mini-boss`/`boss`) | `arena`. A run lists `biomes` instead of `waves`. Choice voting and branch rewards: M3 Issues 9–10 |
| **Boss** | `enemies/<name>.json` with a `boss` block (ADR-0004 boss pattern: `phases`, `attacks`, `fragments`, `channels`), plus `waves/<name>.json` of type `wave-type/boss` (`params.boss`, `at`, `gates`, its `arena`) | `id`, `display`, `stats`, `boss.phases` (`fromHp`, `attacks`) | `evolve-runner new boss <name>` scaffolds both; `--boss <id> --phase n` in the client fights it from any phase; the golden suite adds per-phase cases for each boss wave in its fixture. **Several bosses in one fight:** `params.partners` (more bosses and where they start) + `params.link` (kill window, rage, pauses, big attacks at once; `BossLink.cs`); mark an attack `"big": true` to count it; `boss kill <n>` in the console kills one. Logic that pieces and verbs can't express is a `piece/…` or director plug-in |

Overriding base content from another pack: the same `id` plus `"override": true`, in a pack that loads later (`manifest.json` order, `dependsOn`).

Playtest tuning (`docs/tech/playtest-tools.md`): new weapons and enemies get per-item knobs automatically (`presentation/tuning.json` `each`); a new numeric field of `DifficultyDef` is a live `tune` knob with no code. A new global knob is one entry in `tuning.json` (files, path, op).

## Registries (data files, no code)

| Add | File | Entry | Notes |
|---|---|---|---|
| **Tag** | `registries/tags.json` | `{ "namespace": "element", "values": [ { "id": "sonic", "description": "…" } ] }` | A later pack may add values to an existing namespace. Tags are closed: content can't use a tag that isn't registered |
| **Stat** | `registries/stats.json` | `id`, `display`, `format`, `default`, `min`, `max`, `stacking`, `group`, `order` | The UI lists stats from the registry, so a new stat shows up in the F3 overlay by itself. `role` only when the engine itself must find it (damage, crit, …): one stat per role |
| **Status** | `registries/statuses.json` | `id`, `display`, `element` (tag), `maxStacks`, `durationSeconds`; optional `ticksPerSecond` (divides 60) + `damagePerSecond`, `stacksPerHit`, `slowPerStack` + `slowCaps` by tag, `armorShredPerStack`, `logic` (`{ "use": "status-logic/…", …params }`) | Follows the shared rules: one slot per enemy, refresh plus stack up to the cap, per-stack owner and snapshot, DoT kill credit. `ContractTests.EveryStatus_…` checks each one |
| **Element** | `registries/elements.json` | `id` (`element/<name>`), `tag` (`element:<name>`), `display`, `status`, `color` | Every hit with that element tag and proc coefficient > 0 applies its `status` (interactions.md §4.3); weapons tune it with `stats.statusStacks` / `stats.statusEvery`, never an explicit effect (that's a load error). The color drives projectile cores and status tints. Reactions: TBD in M1 (`registries/reactions.json`) |
| **Wave type** | `registries/wave-types.json` | `id`, `display`, `objective` (plug-in ID) | Needs an objective plug-in if no existing one fits (below) |
| **Sim cue** (N1 Issue 5) | `registries/cues.json` | `id` (`cue/<name>`), `description` (subject and value) | A closed vocabulary: `verb/play-cue` (`cue`, `value`) with an unlisted ID fails validation. Fired as a `Cue` event (subject = the event's target, owner = its player). Sound: a `presentation/feedback.json` cue `on` the cue ID, or `<cue ID>/<subject enemy ID>`. Engine cues (`cue/boss-phase`, `cue/cover-broke`) live in `EngineCues` |
| Branch reward, wave modifier, difficulty | `registries/branch-rewards.json` etc. | ADR-0003 §2 | TBD: M3–M4 |
| Team role, slot role (N1 Issue 10) | `registries/roles.json` | `roles`: `id` (`role/…`), `display`, `blurb`, `accent`, `standInWidth`; `slotRoles`: `id` (`slot-role/…`), `display`, `boss` (clearing it counts as a boss kill) | Characters and biome slots name one by ID; the client shows `display` and reads the flags, never the ID. Packs with no `slotRoles` get the legacy bare `boss` / `mini-boss` rows |
| Default and bench IDs (N1 Issue 10) | `presentation/defaults.json` | `weapon`, `run`, `wave`, `arena`, `demoEnemy`, `botWeapons`, `economyRun`; `crowd`, `aimSheet`, `lineup`, `bench` sections | What the client, runner and tools use when nothing names an ID. Later packs replace top-level fields; the loader checks every ID exists as its kind |
| **Deployable kind** (N1 Issue 7) | `registries/deployables.json` | `id` (`deployable/<name>`), `use` (behaviour plug-in: `deploy/lob`, `deploy/mine`, `deploy/drone`, `deploy/turret`, `deploy/leech`, `deploy/fuse`), `presentation` (client renderer key: `lob`, `mine`, `drone`, `turret`, `leech`, `fuse`), optional `lifetimeSeconds` (0 = until it lands, triggers or the wave ends) | Weapons pick one with `"kind"` in their lob / mine / summon delivery params (each defaults to the base kind). Kinds run, hash and draw in registry order, so add-on kinds go after the base three; an unknown `presentation` draws as a plain marker until the client gets a renderer for it (`WorldView.Looks.cs`, `DeployRendererFor`). Packs with no file get the legacy three |
| Camera rules | `registries/camera.json` | pitch, min/max size, margin, wall inset | One per game; a later pack replaces it |
| Aiming rules | `registries/combat.json` | `aimFallbackRate`, `aimGraceTicks`, `aimDeadzone` | One per game; a later pack replaces it. Effects that are unique to hand-aiming use `"if": { "aimed": true }` |
| Progression rules (M2) | `registries/progression.json` | `xpPerThreat`, `currencyPerThreat`, `xpMultiplier`/`currencyMultiplier` (1–4P), `levelXpBase`/`levelXpStep`, pickup radii, `rerolls` (base, perWave, step, shop/stat/mutation factors) | One per game; a later pack replaces it. Enemies may set `xp`/`currency` to override the per-threat rate |
| Stat-pick pool (M2) | `registries/stat-picks.json` | `cards` (`stat`, `values` I–III, `op`, `weight`, `lean` character IDs), `tierOdds` (by `fromLevel`), `leanMultiplier`, `cardsPerOffer` | A new stat card is one line; a later pack replaces the pool |
| Shop rules (M2) | `registries/shop.json` | `offersPerBreak`, `itemChance`, `weaponPrice` (T1–T4), `inflation`, `sellFraction`, `tierOdds` (by `fromWave`) | One per game; a later pack replaces it. Items with a `price` > 0 are stocked; weapons unless `inShop: false` |
| Shop steering (Q-183) | `registries/shop.json` `steer.rules` | `when` (a plug-in ID: `steer/no-room`, `steer/helps-nothing`, `steer/fuses-now`), `weight` (0.01–10, multiplies the card's chance) | A new reason is one `OfferSteer.Register(id, (world, slot, card) => bool)` plus a line here; `RollShop` doesn't change |

## New mechanics (one plug-in class + data)

Plug-ins live in C# and are registered by ID through an `IPluginModule`. Content then uses them by ID. Every plug-in must pass `PluginContracts`, and the contract tests run it automatically once it's registered:
- an ID like `verb/<kebab-name>`;
- no mutable static or instance state;
- parameters reject unknown fields;
- validation never throws;
- execution is deterministic and goes only through the context.

| Add | Implement | Register | Use from data |
|---|---|---|---|
| **Effect verb** | `EffectVerb<TParams>`: `Id`, a parameter record, `Validate` (check IDs with `ParamValidation.HasStatus` / `HasStat` / `HasTag`), `Execute(params, IEffectContext)` | `registry.AddVerb(new MyVerb())` in your module | `"effects": [ { "on": "trigger:on-hit", "if": { "chance": 0.25 }, "do": [ { "verb": "verb/my-verb", "param": 1 } ] } ]` |
| **Objective type** | `ObjectiveType<TParams>`: a pure `Evaluate(params, ObjectiveContext) → (status, HUD text)` | `registry.AddObjective(...)` | a `wave-types.json` entry pointing at it, then waves of that type |
| **Status logic** | `StatusLogic<TParams>`: `OnStacksAdded(params, IStatusContext)` (freeze, chain jumps via `ChainHit`) | `registry.AddStatusLogic(...)` | `"logic": { "use": "status-logic/my-rule", ... }` on a status |
| **Enemy behaviour** | `EnemyBehaviour<TParams>`: `Tick(params, ref BehaviourState, IEnemyContext)`; every wind-up goes through a telegraph (24-frame floor). Check `ctx.CanStartAttack` (on screen + free token) before each telegraph and `ctx.OnScreen` before a death fuse; override `RecoveryTicks` so `heavy` can be linted. The contract check fails a behaviour that attacks with the gate closed | `registry.AddBehaviour(...)` | `"behaviours": [ { "use": "behaviour/my-move", "params": { ... } } ]` on an enemy |
| **Weapon delivery** | `WeaponDelivery<TParams>`: `Fire` (return false when nothing to fire at) and `Tick` (continuous parts; call `ctx.Cycle()` for a continuous cycle that hit) | `registry.AddDelivery(...)` | `"delivery": { "use": "delivery/my-shape", "params": { ... } }` on a weapon |
| **Deployable behaviour** (N1 Issue 7) | `DeployableBehaviour`: `Update(ref DeployableState, IDeployableContext)` (false = done: removed, then `End`), optional `End`, `Detonate`, `MakeExtra` (Hydra copies), flags `UsesIds` / `KeptBetweenWaves` / `CopiedByExtraShots` / `Detonates`, and `MixHash` for the fields that matter | `registry.AddDeployable(...)` | a `deployables.json` kind with `"use": "deploy/my-thing"`; a delivery places it through the weapon context |
| **Character mechanic** | `CharacterMechanic<TParams>`: `Tick`, `OnCycle` (each weapon cycle), `OnDash`, plus `AttackSpeedBonus`, `MoveSpeedScale`, `WeaponsStopped`, `View` (HUD gauge); all state in `MechanicState` | `registry.AddMechanic(...)` | `"mechanic": { "use": "mechanic/my-rule", "params": { ... } }` on a character |
| **Break action** (M2) | `IBreakAction`: `Run(World, in BreakCommand)` → `ActionResult` (ok, or a reason). Deterministic; a rejected command must leave the state hash unchanged (checked for every registered action) | `registry.AddBreakAction(...)` | sent with `RunSession.Act(new BreakCommand(slot, "action/my-action", target, index))`, recorded in replays; the client adds a `BreakSection` to `BreakPanels` to show it |
| Branch reward, `IBehaviour` (bosses) | ADR-0003 §5 interfaces | — | TBD: M3, same pattern |

**Effect fields and verbs added in M2** (pending pieces, 2026-11-06):
- Effect: `cooldownFrames` (per owner per effect; `cooldownPerWeapon`), `if.crit`, `if.targetState: frozen`.
- Triggers: `on-hurt`, `on-dash`, `on-dash-end`, `on-self-disable` (vent start), `on-freeze` (incl. a boss turning Frosted), `on-fire` (hand-aimed shots; raised only for players with an on-fire effect). On-kill events carry the killing hit's amount.
- Verbs: `area-damage` (`perLevel`, `perStat`, `share`, `excludeTarget`, `status` + `statusStacks`, `knockback`, `proc`, `react`), `spawn-zone` (owned friendly zone; `key` shares a tick timer and the `cap`; on a weapon's own effects, `scalesWithWeapon` on either verb makes `damage` grow with its tier or fusion level), `seek-hits`, `extra-shots` (rotated copies of the shot, no weapon effects), `detonate-deployables`, `hatch-leeches` (leeches of the event's weapon from where it happened), `buff`, `grant-currency`, `bounce-hit` (`jumps`: a chain from enemy to enemy; `drag`: pulls them toward the first).
- Status field `holdWhileFrozen` (Brittle); stat roles `chainJumps/Radius/Damage/CanReact`, `reactionDamage`, `damageReduction`, `focusTarget`.

**Rules for verbs:**
- Never change the world directly; use the context (`ApplyStatus`, `Raise` for follow-ups, `PlayerStat`, `Random`).
- Follow-ups always go through the deferred queue: depth limit 3, 2,000 events per tick, the rest carry over.
- Use `ctx.Random` (the seeded combat stream), never `System.Random`.

**Registering the module:**
- Core plug-ins: `CorePlugins.Register`.
- An add-on's plug-ins: `ContentLoader.Load(root, PluginRegistry.CreateDefault().Add(new MyModule()))`.
- Loading add-on assemblies from a pack folder is later work (ADR-0003 §5).

**Engine-owned tags:** if the engine itself must implement a rule for a tag (like hybrid weapons at half strength), add the tag to `Content/EngineTags.cs` (engine-raised cues: `EngineCues`; engine feature kinds: `EngineFeatures`; same file).
- That file is the only place code may name a tag or registry value.
- `RegistryLintTests` fails the build on any other hardcoded registry value, and on enums such as `enum Element`.

## Visuals and sounds
- Presentation files (`presentation/<kind>/<name>.json`, ADR-0003 §8) map an ID to its model and looks. The sim never reads them; the records live in `game/ui/Evolve.Ui/Presentation/` (N1 Issue 11) and `validate` lints them: an unknown field fails, every weapon, enemy, character, arena (`kit`) and worn implant piece (`implant/<strain>-<slot>`) needs a `model` or `"greybox": true` (playtest G9: no more silent orbiting cubes), `kit` / `dirtSet` / look styles must resolve, and every `res://` file must exist under `game/client`.
- At run time a missing model or file still draws greybox, never a crash; dev builds refuse to start on presentation lint errors, like content errors.
- Sounds: `presentation/feedback.json`; an event nothing answers fails `validate`. Icons: elements, strains, reactions and `mode:` / `family:` / `mutation:` tags name a glyph in `presentation/glyphs.json` (a gap is a warning: the UI falls back to a letter).
- A new tag goes into `docs/design/interactions.md` §1 first: `validate` fails a `tags.json` tag that §1 doesn't list (reasoned exceptions: `game/tools/lint-allow.json` › `tagsDoc`).
- Element colors come from the element registry.

## Saves
- The profile stores IDs only (`ProfileStore`).
- When content is removed (for example an uninstalled add-on), its IDs are skipped and listed in a notice on load, and the rest of the profile loads normally.
- Don't reuse a removed content ID for something different.

## Review notes
