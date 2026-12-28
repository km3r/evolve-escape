# Evolve (working title)

**A couch co-op action roguelite for 1–4 players.** You're escaped test subjects fighting your way out of a research facility. Survive short, frantic arena waves, then spend what you earned on weapons, serums and implants, and build a character that's half stats and half skill.

![Four players holding off a Survive wave, with element reactions going off](docs/media/readme/wave4p.jpg)

> "Evolve" is a placeholder name. Built with Godot 4.7 (.NET, C#) for PC/Steam and Steam Deck. A passion and learning project.

**Where it stands:** Biome 1 (Containment) is playable end to end, for 1–4 players on one screen, with its mini-boss, boss, shop, mutations, fusion and co-op revives. Biomes 2 and 3 are being built. The plan is in [docs/plan/next-phase-roadmap.md](docs/plan/next-phase-roadmap.md). Every push to `main` builds Windows and Linux versions on the [Releases page](https://github.com/km3r/evolveAssault/releases/tag/latest).

---

## Contents

- [The game](#the-game)
- [How a run plays](#how-a-run-plays)
- [Screenshots](#screenshots)
- [Architecture](#architecture)
- [Building and running](#building-and-running)
- [How the project is made](#how-the-project-is-made)
- [Repository map](#repository-map)

---

## The game

The genre is the arena roguelite in the spirit of Brotato: waves of a minute or so, a shop after each one, and many weapons firing at once while you focus on moving. Evolve keeps that core loop and adds three things:

| | What it means in play |
|---|---|
| **Second-stick aiming** | Every weapon is either `auto` (it picks its own targets) or `aimed` (it follows your right stick, or the mouse while you hold fire). Let go of the stick and aimed weapons keep firing at a reduced rate. One player can run a relaxed all-auto build next to a friend playing a precise aimed build. |
| **Character and weapon growth feed each other** | Level-ups alternate between stat picks and mutations. Mutations are serums (unlimited) or implants (4 body slots, shown on your character). They belong to strains with set bonuses, and each one boosts every weapon that shares its tag. In the shop, specific weapon pairs fuse into an Evolved weapon that keeps both parents' tags. |
| **Arenas and bosses that fight back** | Waves have different objectives, arenas have hazards and layouts that matter, the team votes on which path to take, and each biome ends in a mini-boss and a boss with phases built for co-op. |

**Co-op is the default case.** Up to four players share one screen and one camera. Each player has their own money and shop; XP goes to everyone. A player who drops to 0 HP leaves a marker: a teammate stands on it to revive them by spending one of the team's revive charges. If everyone is down, the run is over. Solo players get an automatic second wind instead.

| | |
|---|---|
| Players | 1–4 local, one shared screen; Steam Remote Play Together for online |
| Platforms | PC (Steam) and Steam Deck |
| Run length | About 35 minutes: 3 biomes, a shop after every wave |
| Look | Low-poly 3D with a top-down camera; sci-fi lab escape |
| Difficulty | Easy, Normal and Hard for the whole team |

### Controls

| Action | Gamepad | Keyboard and mouse |
|---|---|---|
| Move | Left stick | WASD |
| Aim (aimed weapons) | Right stick; hold RT to keep the current aim | Mouse, while the left button is held |
| Dash (short, with invincibility frames) | LT | Space |
| Interact | LB | E |
| Pause | Start | Esc |

---

## How a run plays

```mermaid
flowchart LR
  W["Wave<br/>~60–90 s"] --> B["Break<br/>level-up picks, shop,<br/>combine and fuse"]
  B --> W
  B --> C{"Choice point<br/>team votes on a path"}
  C --> W
  W --> M["Mini-boss"] --> W
  W --> X["Biome boss"] --> N["Next biome"]
```

**Waves.** Each wave is one of several objective types: *Survive* the clock, *Purge* every enemy, *Hunt* marked targets, *Hold* a zone, *Lockdown* (destroy the spawn vents) or *Escape* (reach the exit ahead of closing gas). Enemies come in through the arena's vents and gates, and elites carry traits such as armored, hasted or explosive. Every enemy attack is telegraphed on the floor before it can hurt you.

**Breaks.** Between waves every player gets a panel of their own at the same time:
- **Level-up picks.** A stat card, or a mutation from one of four strains (Cryo, Myo, Neural, Volt). Two or three pieces of a strain unlock its set bonus.
- **The shop.** Buy, sell, reroll and lock weapons and items, with 4 weapon slots each. Two copies of a weapon combine into the next tier. Specific pairs fuse into an Evolved weapon, and the shop hints at the recipes.
- **Build sheet.** Every stat and where it comes from, so you can see what a pick will change before you take it.

**Elements.** Weapons and mutations deal Thermal, Cryo, Shock or Toxic damage. Two elements on one enemy cause a reaction, such as Shatter, Combust or Overload, and different players' elements can combine.

**Biomes and bosses.**

| Biome | Setting | Mini-boss | Boss |
|---|---|---|---|
| 1. Containment | Cellblocks, checkpoints, a freight dock | Warden Unit (sweep beam, ram charge, shock ring) | Lockdown AI (seals doors, fires turrets, electrifies the floor) |
| 2. Overgrown Labs | Labs overrun by escaped growth | The Brood | Specimen Zero |
| 3. The Long Lift | An abandoned industrial warehouse and a moving lift | *In progress* | *In progress* |

After a run, players earn research data for the Lab, where new characters, weapons and mutations unlock. There's no permanent power: unlocks add options, not strength.

---

## Screenshots

| | |
|---|---|
| ![The title screen with a live fight behind the menu](docs/media/readme/title.jpg) | ![Four players choosing characters](docs/media/readme/select.jpg) |
| Title: a live fight plays behind the menu | Character select: anyone with a pad presses A to join |
| ![The between-wave shop for four players](docs/media/readme/shop.jpg) | ![Four players' builds: implants, weapons and fusion hints](docs/media/readme/build.jpg) |
| The break: every player shops at once | Builds: implants show on the character; "Feed" marks a fusion partner |
| ![The Warden Unit's sweep telegraph](docs/media/readme/warden.jpg) | ![The Lockdown AI boss fight](docs/media/readme/lockdownai.jpg) |
| Warden Unit (Biome 1 mini-boss) telegraphs its sweep | Lockdown AI (Biome 1 boss): hit the lit terminals |
| ![An Escape wave: open the bulkheads ahead of the gas](docs/media/readme/escape.jpg) | ![Specimen Zero, the Biome 2 boss](docs/media/readme/specimen-zero.jpg) |
| Escape: open the bulkheads before the gas catches up | Specimen Zero (Biome 2 boss) |

---

## Architecture

The game is split into a **simulation that knows nothing about Godot** and a **Godot client that only shows it**. All the game's content lives in **JSON data**.

```mermaid
flowchart LR
  subgraph Client["Godot client (game/client)"]
    Input["Input<br/>4 player slots"]
    View["Rendering, VFX,<br/>audio, music"]
    UiC["UI screens<br/>(drawn in code)"]
  end
  subgraph Pure["Plain C#, no Godot"]
    Session["RunSession<br/>records the replay"]
    World["World<br/>fixed-tick deterministic sim"]
    Plugins["Plug-ins by ID<br/>effects, objectives, behaviours,<br/>boss patterns, rewards, bots"]
    Ui["Evolve.Ui<br/>tokens, layout maths,<br/>presentation records"]
  end
  Content[("Content packs<br/>game/content/*.json")]
  Runner["Evolve.Runner<br/>headless: bots, goldens,<br/>balance, validation"]

  Input -->|commands| Session --> World
  World -->|views and events| View
  World --> UiC
  Ui --> UiC
  Plugins --> World
  Content --> World
  Content --> Ui
  Runner --> Session
```

### The simulation core (`game/sim/Evolve.Core`)

Every game rule (movement, combat, damage, statuses, the shop, waves, bosses, the camera's framing) is plain C# with no reference to Godot ([ADR-0002](docs/decisions/0002-simulation-core.md)).

- **Deterministic.** The world advances on a fixed tick with seeded random streams. All maths that could differ between machines goes through `SimMath`, a software implementation that gives bit-identical results on Windows and Linux. The same seed and the same inputs always give the same game.
- **Replays come free.** A session is a seed plus the list of player commands. The client keeps a replay of every session, and any replay can be re-verified checkpoint by checkpoint. This is also what makes online netcode possible later.
- **Guarded.** A state-coverage test fails if a new piece of world state is neither included in the state hash nor marked as not state. A suite of "golden" scenarios pins the hash of every wave type and boss at 1–4 players, so a change in behaviour is never silent.
- **Split by topic.** `World` is a set of partial classes (`World.Shop.cs`, `World.Fusion.cs`, `World.Bosses.cs`, …) under `Simulation/`, with folders for effects, enemies, encounters, runs, stats, bots and profiles.

### Content is data (`game/content`)

Weapons, enemies, characters, items, mutations, strains, fusion recipes, arenas, waves, biomes, runs and challenges are JSON files ([ADR-0003](docs/decisions/0003-content-data-format.md)). Even the things that are usually hardcoded are data registries: stats, tags, elements, reactions, statuses, wave types and branch rewards.

- **Adding content means adding files**, not editing code. A scaffolding command writes a new weapon, enemy, boss or arena with placeholder numbers, a spec stub and a greybox model.
- **Genuinely new mechanics are plug-ins registered by ID**: effect verbs, wave objectives, enemy behaviours, boss patterns ([ADR-0004](docs/decisions/0004-encounter-features-and-boss-patterns.md)), branch rewards, break actions, character mechanics and bot policies. A test pack proves new content can be added without touching the core. How-to: [docs/tech/extending.md](docs/tech/extending.md).
- **Validated up front.** The validator lists every content error (bad IDs, missing models, untagged mechanics, unreadable colour contrast) before the game starts. Development builds refuse to start on bad content.
- **Presentation is data too.** Models, VFX, sounds, music, glyphs, the UI's colours, type and spacing, menus and break sections all live in `content/base/presentation`.

### The client (`game/client`)

A Godot 4.7 .NET project that turns the simulation's views and events into pictures and sound ([ADR-0001](docs/decisions/0001-engine-selection.md)).

- **Rendering** uses instanced meshes so hundreds of enemies and thousands of projectiles stay fast at 4 players. The target is 60 fps on an integrated GPU at 1280×800 (the Steam Deck stand-in).
- **UI** is drawn in code on one canvas, using design tokens and a screen router ([ADR-0006](docs/decisions/0006-ui-canvas-tokens-router.md)). The layout maths is pure C# in `game/ui/Evolve.Ui`, so it's unit-tested. Every screen is checked for fit at three text sizes and four colour-vision modes.
- **Input** supports up to four gamepads plus keyboard and mouse in one session; unplugging a pad pauses the game.

### Tooling

| Tool | What it does |
|---|---|
| `Evolve.Runner` (`game/tools/`) | Headless: validates content, runs bots through whole runs at 1–4 players (with skill profiles and shopping policies), verifies replays, checks goldens, sweeps balance and economy numbers without editing data, scaffolds new content |
| `check.ps1` | The one local check: build, tests, validation, goldens, self-test, Windows and Linux exports, a file-size lint |
| Engine self-test | `--selftest` runs the real client headless: every screen, text fit, flash rules, music loops. Exit code is the result |
| Bench and perf probes | Real 4-player scenes on the integrated GPU, with draw-call and overdraw counts |
| Playtest tools | Every play session is logged with replays, telemetry, notes and an HTML report |
| `tools/assetgen` | Local AI asset generation (images, textures, 3D, sound) on the local GPU, every job leased through a GPU governor |
| CI (`.github/workflows/ci.yml`) | The same checks on Linux for every push and pull request; Windows and Linux builds of `main` on the Releases page |

---

## Building and running

### What you need

- Windows 10/11 (Linux works for the checks and builds)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Godot 4.7.2 .NET](https://godotengine.org/download), plus its export templates if you want to export
- [Git LFS](https://git-lfs.com/): models, textures and audio are stored in LFS. Run `git lfs install` once before cloning.

### Commands

PowerShell, from the repository root:

```powershell
$godot = "C:\path\to\Godot_v4.7.2-stable_mono_win64_console.exe"
```

Build the client:

```powershell
dotnet build game/client/Evolve.Client.csproj
```

Import the assets (needed after cloning or adding new art):

```powershell
& $godot --headless --path game/client --import
```

Play (title, then main menu; A or Enter joins at character select):

```powershell
& $godot --path game/client
```

Run the simulation and UI tests:

```powershell
dotnet test game/Evolve.slnx --blame-hang-timeout 3m
```

Check the content for errors:

```powershell
dotnet run --project game/tools/Evolve.Runner -c Release -- validate
```

Have bots play 20 runs of Biome 1 with 4 players:

```powershell
dotnet run --project game/tools/Evolve.Runner -c Release -- run --run run/biome-1 --seeds 20 --players 4
```

Run every check (what CI runs, plus the exports):

```powershell
pwsh game/tools/check.ps1
```

Export a Windows build to `game/build/` and self-test it:

```powershell
pwsh game/tools/export.ps1
```

Every command, flag and debug option (the debug console, demo scenes, galleries, screenshots, benches) is listed in [game/README.md](game/README.md).

---

## How the project is made

A human creative director sets the direction and signs off on every design doc. Specialist AI agents (in `.claude/agents/`) each own one discipline: systems, combat, levels and bosses, difficulty, balance, UI, art, audio, tech and QA. Each drafts and maintains the docs for its discipline. Workflow skills in `.claude/skills/` run the recurring processes: design reviews, new content specs, balance passes, playtest debriefs and QA plans.

- **Docs before code.** Design specs live in `docs/design/` with one owner each and a `Status:` of Draft, Proposed, Approved or Superseded. Only the creative director approves.
- **Open choices are written down.** Major decisions go to [docs/open-questions.md](docs/open-questions.md) with options and a recommendation; irreversible ones become ADRs in [docs/decisions/](docs/decisions/).
- **Every mechanic is registered** in the interaction matrix ([docs/design/interactions.md](docs/design/interactions.md)), so systems that combine stay under control.
- **Pillars break ties**, in order: chaos you can read; your hands, your build; every shop is a real choice; arenas and bosses fight back; easy to start, quick to restart ([docs/vision.md](docs/vision.md)).

Full rules for contributors and agents: [CLAUDE.md](CLAUDE.md).

---

## Repository map

```
game/                     the game (all commands: game/README.md)
  sim/Evolve.Core         game rules in plain C#, no Godot
  sim/Evolve.Core.Tests   xUnit tests for the sim
  ui/Evolve.Ui            the pure C# half of the UI: tokens, layout maths, presentation records
  ui/Evolve.Ui.Tests      xUnit tests for it
  content/base/           the base content pack (JSON) and its registries
  client/                 Godot 4.7 .NET project: rendering, input, UI, audio
  tools/                  headless runner, check, export, bench and determinism scripts
  fixtures/               frozen packs for goldens, UI mock-ups and stress tests
docs/
  vision.md               pitch, pillars, non-goals
  design/                 design specs (one owner each); content/ has per-item specs
  balance/                balance models, bot sweeps and reports
  art/  audio/            style guide, asset pipeline, sound direction
  tech/                   architecture, extending guide, performance baselines
  decisions/              ADRs
  plan/                   roadmap, PRDs and issue breakdowns
  qa/                     test plans, bugs, regression list
  playtests/  reviews/    playtest notes and debriefs; review reports
tools/                    asset generation (assetgen), music, review apps
art-src/                  asset briefs for the AI pipeline
spike/                    the throwaway prototype, kept for reference
.claude/                  the specialist agents and workflow skills
```
