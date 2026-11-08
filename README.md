# Evolve (working title)

A local co-op action roguelite for 1–4 players, in the spirit of Brotato: short arena waves, a shop after every wave, and builds that grow through a run.

> "Evolve" is a placeholder name (it is also a 2015 Turtle Rock game). A real title comes before anything public.

## What the project is

You play escaped test subjects fighting out of a research facility. You survive short waves, then spend what you earned on weapons, stat picks and mutations (stolen serums and implants). Three things set it apart:

1. **Second-stick aiming.** Each weapon is `auto` or `aimed`. Aimed weapons follow the right stick (or the mouse while the fire button is held) and auto-fire at a reduced rate when the stick is idle. The auto/aimed mix is a build choice.
2. **Character and weapon growth mixed together.** Level-ups alternate stat picks and mutation picks. Mutations belong to strains (families) with set bonuses, and they boost every weapon that shares their tag. In the shop, specific weapon pairs fuse into an Evolved weapon.
3. **Levels and bosses with depth.** Waves have mixed objectives, the team votes at choice points, and each biome has a mini-boss and a biome boss with phases and co-op mechanics.

| | |
|---|---|
| Setting | Sci-fi lab escape; enemies are security forces and failed experiments. Light story |
| Players | 1–4 local, one shared screen (hard camera wall at max zoom-out). Player count is locked at run start |
| Platforms | PC (Steam) + Steam Deck; consoles maybe later. Online: Steam Remote Play Together at launch |
| Run | ~35 min: 3 biomes × 6 waves, 2 choice points per biome, a mini-boss and a biome boss |
| Look | Low-poly 3D, top-down camera; assets mostly AI-generated under a style guide |
| Engine | Godot 4.7 .NET, C# (.NET 10), with an engine-free C# sim core |
| Ambition | Passion / learning project |

More: [docs/vision.md](docs/vision.md) (pitch, pillars, non-goals) and the Decided table in [docs/open-questions.md](docs/open-questions.md).

## Status and roadmap

The project is building the **first playable**: a Biome 1 vertical slice, planned in [docs/plan/first-playable-prd.md](docs/plan/first-playable-prd.md) as milestones M0–M6 ([milestones](docs/plan/milestones.md), [issues](docs/plan/issues/)).

**Now:** M0–M3 are built. The M3 playtest build is exported and waits on the creative director's playtest ([guide](docs/playtests/2026-11-07-m3-playtest-guide.md)). That playtest also runs the M2 checklist, which was folded into it.

| Milestone | Players | Status | What it covers |
|---|---|---|---|
| M0 Foundation | bots 1–4 | Done (14/14 issues) | Content data + validator, stats and damage formula, effects queue, replays, 4-slot input, camera, instanced rendering, bot runner, debug console, bench mode, expandability proof |
| M1 Combat feel | solo | Built; playtested 2026-11-04 | Aiming states, dash with i-frames, telegraphs, 4 elements + 6 reactions, 12 weapons, 8 enemies + 3 elite traits, 4 characters, Survive waves, hit feedback, AI art pipeline proof. Some M1 content specs are still `Proposed` |
| M2 Build-craft | solo | Done (playtest folded into M3's) | XP and levels, stat picks, mutations (serums + implants), 4 strains, shop (buy/sell/reroll/lock), combine, fusion with 6 Evolved weapons, recipe hints, 10 items, stat preview, economy simulator |
| M3 Run structure | solo | Built; playtest (Issue 18) waiting on the user | Biome 1 Containment, 6 wave types, soft/hard limits, 2 choice points with branch rewards, special shop, solo second wind, Warden Unit mini-boss, Lockdown AI boss, results screen |
| M4 Meta + difficulty | solo | Planned | Profile save/load with versioning, research data per run, 2 locked characters + locked weapons/mutations/items, one challenge, Easy/Normal/Hard, settings + accessibility subset |
| M5 Co-op | 1–4 | Planned | Join flow, revives with team charges, simultaneous break panels, choice-point vote, the Exchange (trading), cross-player reactions, adaptive boss mechanics, unplug pause, player identity |
| M6 Art + polish | 1–4 | Planned | AI art for all slice content, VFX and SFX passes, 60 fps on an integrated GPU at 800p with 4 players, done-criteria playtest |

**Architecture debt (Q-101):** the post-M3 architecture review's refactors become prerequisite issues of the milestone that needs them. R1 (state-coverage guard) is done; R2 (spawning out of `World`) and the quick wins open M4; R3 (generic arena features) and R4 (run controller) come before the M5 co-op and boss work.

**Decided, but after the first playable:** Biomes 2–3 (Overgrown Labs, Core: placeholder names) with their bosses, ~20 characters and ~30 base weapons at launch, ascension levels, wave modifiers, endless mode, and online netcode (the code is built so it can be added later).

## Feature breakdown

✅ built · 🟡 built with gaps · ⬜ planned. Gaps come from [docs/qa/known-issues.md](docs/qa/known-issues.md) and the "Left:" notes in the [issue files](docs/plan/issues/).

### Combat and aiming
| Feature | State |
|---|---|
| Auto vs aimed weapons; right-stick aim, 12-tick grace, RT focus, 45% fallback auto-fire | ✅ |
| Mouse aims only while the fire button is held | ✅ |
| Universal dash with i-frames; hit damage vs zone damage | ✅ |
| Telegraphs (line, circle, arc, fan) gate all enemy attack damage; 24-frame floor | ✅ |
| Hit feedback: hit-stop, merged damage numbers, hurt flash, capped shake, placeholder sound cues | ✅ |
| Shared camera with framing and hard wall in the sim | ✅ |
| Attack audio and VFX beyond telegraphs; final art | ⬜ M6 |

### Weapons and elements
| Feature | State |
|---|---|
| 13 base weapons in four families (firearm, melee, bio, tech), from `game/content/base/weapons` | ✅ |
| 6 Evolved weapons (Coilgun, Napalm Lance, Rot Grinder, Gunship Drone, Shatter Baton, Cryoflare Beacon) plus 3 hybrid parts | 🟡 a few listed gaps (e.g. Rot Grinder cloud timing) |
| 4 weapon slots per player; tiers 1–4 with a shared damage curve | ✅ |
| 4 elements (Thermal, Cryo, Shock, Toxic) and 6 reactions (Shatter, Combust, Thermal shock, Conduct, Overload, Frostbite) | ✅ |
| Cross-player reactions and kill credit | ⬜ M5 |

### Enemies
| Feature | State |
|---|---|
| 8 enemies: Crawler, Lunger, Bloater, Brute, Guard, Sniper drone, Shield projector, Sentry | ✅ |
| 3 elite traits: armored, hasted, explosive | ✅ |
| Spawn budget, alive cap, co-op multipliers; spawns from arena vents and gates | ✅ |
| Objective targets as enemies (vents, terminals, the Lockdown AI core) | ✅ |

### Characters
| Feature | State |
|---|---|
| 4 characters: Baseline, Bulwark, Overclocked (heat-gauge plug-in), Cryo Failure (element fill) | ✅ |
| Character restrictions (banned weapon families) in shop and offers | ✅ |
| ~20 characters, unlocks by challenges and research data | ⬜ M4 starts it (2 locked characters) |

### Progression and shop
| Feature | State |
|---|---|
| XP to every player, per-kill scaling by player count; levels alternate stat pick / mutation pick | ✅ |
| Stat picks (20 cards, tiers I–III) with reroll | ✅ |
| 20 mutations: 10 serums, 10 implants in 4 body slots with a replace confirm | ✅ |
| 4 strains (Cryo, Myo, Neural, Volt) with 2/3 set bonuses | ✅ |
| Shop: buy, sell (weapons only), reroll, lock; tier odds by wave; inflation | ✅ |
| Combine (two copies → next tier) and fusion (6 recipes, tier-2 gate, fee) | ✅ |
| Recipe hints and discovery, saved in the profile | ✅ |
| 11 items (10 approved shop items + a test item) | ✅ |
| Stat preview for picks, mutations and items | 🟡 no weapon, combine or fusion preview yet |
| +max HP stat cards don't raise current HP | 🟡 open issue |

### Run structure (Biome 1: Containment)
| Slot | Content |
|---|---|
| 1 | Survive |
| 2 | Purge |
| 3 | **Choice 1:** Hunt + Bonus item · Lockdown + Extra money · Survive + Normal (default) |
| 4 | **Warden Unit** mini-boss (sweep beam, ram charge, shock ring, sentry pods; 3 phases) |
| 5 | Hold |
| 6 | **Choice 2:** Escape + Extra XP (default) · hardened Lockdown + Special shop · Hunt + Exchange (2P+ only) |
| 7 | **Lockdown AI** biome boss (doors, terminals, core windows, sweep laser, turrets, live floor) |

| Feature | State |
|---|---|
| Wave types as plug-ins: Survive, Purge, Hunt, Hold, Lockdown (vents), Escape (closing gas), plus boss objectives | 🟡 Hunt pays no per-target reward; some spawn extras missing |
| 5 arenas (Cellblock A, Checkpoint, Freight Dock, Exercise Yard, Lockdown Core); world switches arena between waves | 🟡 pillars and crates don't break |
| Choice points with a vote; branch rewards as plug-ins (normal, extra money, extra XP, bonus item, special shop) | ✅ |
| Exchange branch (trading) | ⬜ stub, M5 |
| Soft limit (rewards fade, spawns ramp) and hard limit (wave fails, run goes on); quick-clear bonus | ✅ |
| Wave-end order (currency pull-in, partial heal, dash reset) | ✅ |
| Solo second wind | ✅ |
| Results screen | 🟡 research data is a placeholder (M4) |
| Easy/Normal/Hard, ascension, wave modifiers, Biomes 2–3 | ⬜ |

### Co-op (1–4 local)
| Feature | State |
|---|---|
| Input for 4 slots, join at character select (pads + keyboard) | ✅ |
| Per-player wallets, offers and break panels; ready-up nudge | ✅ |
| Shared choice-point vote board | ✅ |
| Revives on a marker with team charges (1/2/3/4) | ⬜ M5 (out players return at wave end for now) |
| Exchange, adaptive boss mechanics, continue without a player, player identity | ⬜ M5 |

### UI screens
Code-drawn at 1280×800, scaled to the window ([ui-ux.md](docs/design/ui-ux.md), Approved): character select, in-wave HUD with objective and boss blocks, break screen (picks, mutations, shop, build sheet, vote), results screen, debug overlay (F3) and console (`` ` ``). Not yet: first-time "how to" lines, build details on results.

### Tooling
| Tool | State |
|---|---|
| Headless runner: validate, smoke, replay, bot runs, golden hash, economy sweeps | 🟡 no `--bot-vote` / `--force-branch` yet |
| Replays of every session; crash bundles | ✅ |
| Engine self-test, bench mode, render stress scene | ✅ |
| Debug console (commands are recorded sim commands) | ✅ |
| Local AI asset pipeline under the GPU governor ([tools/assetgen](tools/assetgen/README.md)) | ✅ |

## Repository structure

```
CLAUDE.md               project rules, decisions so far, team and workflows
docs/
  vision.md             pitch, pillars, non-goals
  open-questions.md     decisions waiting on the user, and the Decided table
  glossary.md           shared vocabulary
  design/               design specs, one owner each; content/ holds per-item specs
  balance/              balance models, reports and bot sweeps
  art/  audio/          direction docs (style guide, asset pipeline, licenses)
  tech/                 engine evaluation, architecture review, extending guide, perf baselines
  decisions/            ADRs (engine, sim core, content format)
  plan/                 first-playable PRD, milestones, issues per milestone
  qa/                   test plans, bugs, regression list, known issues
  playtests/  reviews/  playtest notes and debriefs; design and code review reports
  templates/            templates for every doc type
game/                   the real game (commands: game/README.md)
  sim/Evolve.Core       game rules in plain C#, no Godot
  sim/Evolve.Core.Tests xUnit tests for the sim
  tools/Evolve.Runner   headless runner (evolve-runner)
  tools/*.ps1           export and bench scripts; golden-hash.txt
  content/              content packs as JSON (base/ pack)
  client/               Godot 4.7 .NET project: presentation, input, UI
  build/                exported builds, reports, crash bundles (not in git)
spike/                  throwaway prototype; reference for patterns only
tools/assetgen/         local AI asset generation (Python/uv) under gpushare
art-src/                asset briefs; raw generation runs are gitignored
.claude/agents/         specialist subagents, one per discipline
.claude/skills/         workflow skills (design review, new content, balance pass, …)
```

## Architecture

```mermaid
flowchart LR
  Client["Godot client<br/>game/client<br/>input, rendering, UI, audio"] -->|commands| Session["RunSession<br/>records replays"]
  Session --> World["World<br/>deterministic sim tick"]
  World -->|views + events| Client
  Content["ContentSet<br/>JSON packs, validated"] --> World
  Plugins["Plug-ins by ID<br/>effects, objectives, behaviours,<br/>branch rewards, break actions,<br/>status logic, mechanics"] --> World
  Runner["Evolve.Runner<br/>bots, golden, economy"] --> Session
```

- **Engine-free sim core** ([ADR-0002](docs/decisions/0002-simulation-core.md)). `game/sim/Evolve.Core` holds every game rule in plain C# with no Godot reference. It runs on a fixed tick with seeded RNG streams, so the same commands give the same result. The Godot client ([ADR-0001](docs/decisions/0001-engine-selection.md)) only sends player commands and draws what the sim reports; even camera framing lives in the sim.
- **Content is data** ([ADR-0003](docs/decisions/0003-content-data-format.md)). Weapons, enemies, items, mutations, strains, recipes, characters, arenas, waves, biomes and runs are JSON files in `game/content/base`. Stats, tags, elements, reactions, statuses, wave types and branch rewards are registries in `content/base/registries`. A validator lists every content error before anything starts.
- **New mechanics are plug-ins registered by ID**: effect verbs, objectives, enemy behaviours, weapon deliveries, branch rewards and conditions, break actions, status logic and character mechanics. Each kind has a contract test, and an add-on fixture pack proves content can be added without core edits. How-to: [docs/tech/extending.md](docs/tech/extending.md).
- **`World` is split into partial classes** by topic (`World.Shop.cs`, `World.Fusion.cs`, `World.Bosses.cs`, `World.Objectives.cs`, …) under `game/sim/Evolve.Core/Simulation`.
- **Determinism checks.** Every session saves a replay that can be re-verified checkpoint by checkpoint. A fixed scenario's state hash is pinned in `game/tools/golden-hash.txt`. The state-coverage guard (`StateCoverageTests`) fails when a new `World` field is neither hashed nor marked as not-state. This keeps the door open for netcode.
- **Headless runner** (`game/tools/Evolve.Runner`): content validation, smoke and replay checks, bots playing whole runs for 1–4 players, the golden hash, and an economy simulator that sweeps data values without editing files.
- **Tests:** xUnit tests for the sim (`game/sim/Evolve.Core.Tests`, 463 test methods at the M3 review) and an engine self-test in Godot (`--selftest`, exit code = result).

Depth: [docs/decisions/](docs/decisions/) and the [post-M3 architecture review](docs/tech/2026-11-07-architecture-review-m3.md).

## Getting started

Needs Windows, the .NET 10 SDK and Godot 4.7.2 .NET. Every command, flag and debug option is in [game/README.md](game/README.md). The most common ones (PowerShell, from the repo root, with `$godot` pointing at the Godot console exe):

```powershell
dotnet test game/Evolve.slnx --blame-hang-timeout 3m   # sim tests
dotnet build game/client/Evolve.Client.csproj          # client build
& $godot --path game/client                            # play: character select, A / Enter joins
pwsh game/tools/export.ps1                             # Windows export + exported self-test
```

## How the project is run

The user is the creative director and makes every direction call; only they move a doc to `Approved`. Specialist subagents in `.claude/agents/` each own one discipline and its docs (design, combat, levels, difficulty, balance, UI, art, audio, tech, QA), and workflow skills in `.claude/skills/` run recurring processes such as design reviews, new content specs, balance passes and playtest debriefs. Docs are short Markdown with a `Status:` / `Owner:` / `Last updated:` header, open choices go to [docs/open-questions.md](docs/open-questions.md), and irreversible ones become ADRs. Full rules: [CLAUDE.md](CLAUDE.md).
