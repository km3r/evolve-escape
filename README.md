# Evolve (working title)

A couch co-op action roguelite for 1–4 players. You play escaped test subjects fighting your way out of a research facility: survive short arena waves, then spend what you earned on weapons, serums and implants between them.

[![Watch the trailer](marketing/trailer/stills/still-hook.png)](marketing/trailer/evolve-trailer.mp4)

[Watch the trailer](marketing/trailer/evolve-trailer.mp4) (76 seconds, 720p, 9.4 MB).

Built with Godot 4.7 and C# for PC and Steam Deck.

**Status:** in development, and playable from start to finish: three biomes, six bosses, 13 characters, 24 weapons plus 24 fused ones, and up to four players on one screen. Balance, art and sound are still being worked on; the plan is in [docs/plan/next-phase-roadmap.md](docs/plan/next-phase-roadmap.md). Each push to `main` publishes Windows and Linux builds on the [Releases page](https://github.com/km3r/evolveAssault/releases/tag/latest).

---

## Contents

- [Features](#features)
- [How a run plays](#how-a-run-plays)
- [Screenshots](#screenshots)
- [Architecture](#architecture)
- [Building and running](#building-and-running)
- [How the project is made](#how-the-project-is-made)
- [Repository map](#repository-map)
- [License and credits](#license-and-credits)

---

## Features

- **Auto and aimed weapons.** Some weapons pick their own targets. Others follow your right stick (or the mouse while you hold fire), and keep shooting at a lower rate when you let go. How many of each you carry is part of your build, so one player can play hands-off while a friend aims every shot.
- **Mutations that touch everything.** Level-ups alternate between a stat pick and a mutation. Serums stack without limit; implants fill four body slots and show up on your character. Each mutation belongs to a strain with set bonuses, and it boosts every weapon that shares its tag.
- **Weapon fusion.** Two copies of a weapon combine into the next tier. Certain pairs fuse into an Evolved weapon that keeps both parents' tags, so it benefits from more of your mutations.
- **Elements and reactions.** Thermal, Cryo, Shock and Toxic. Put two on the same enemy for a reaction like Shatter or Overload, including when the two elements come from different players.
- **Arenas and bosses with something to learn.** Six wave objectives, hazards and layouts that change how you move, team votes on which path to take, and a mini-boss and boss in every biome with phases built around co-op.
- **A ladder that adds to the game.** Easy, Normal and Hard play one, two and three biomes with weapons, items and stats. Ascension 1 to 5 then bring in serums, implants, fusion and new enemy threats. Beating a step opens the next.
- **Co-op on one screen.** Everyone shares the camera. Money and shops are per player; XP goes to the whole team. When you drop, you leave a marker, and a teammate standing on it brings you back by spending one of the team's revive charges. Playing solo, you get one second wind instead.

### Controls

| Action | Gamepad | Keyboard and mouse |
|---|---|---|
| Move | Left stick | WASD |
| Aim (aimed weapons) | Right stick; hold RT to keep the current aim | Mouse, while the left button is held |
| Dash | LT | Space |
| Interact | LB | E |
| Pause | Start | Esc |

---

## How a run plays

A run is a string of short waves, each a minute or so, with a break after every one.

**Waves** each have an objective: survive the timer, clear every enemy, hunt marked targets, hold a zone, destroy the spawn vents, or reach the exit before the gas does. Every enemy attack is marked on the floor before it lands, so watch the ground.

**Breaks** are where you build. Every player gets their own panel at the same time: take your level-up picks, then shop for weapons and items. You can reroll the shop, lock a card to buy later, sell weapons, and combine them. Once fusion is open, the shop hints at which weapons fuse.

Twice per biome the team votes on which path to take next, each with its own reward. Each biome has a mini-boss partway through and a boss at the end.

| Biome | Mini-boss | Boss |
|---|---|---|
| Containment | Warden Unit | Lockdown AI |
| Overgrown Labs | The Brood | Specimen Zero |
| The Long Lift | The Foreman | The Retriever |

Every run earns research data, which you spend in the Lab to unlock new characters, weapons and mutations.

---

## Screenshots

![Four players holding off a Survive wave, with element reactions going off](docs/media/readme/wave4p.jpg)

| | |
|---|---|
| ![The title screen with a live fight behind the menu](docs/media/readme/title.jpg) | ![Four players choosing characters](docs/media/readme/select.jpg) |
| Title screen | Character select |
| ![The between-wave shop for four players](docs/media/readme/shop.jpg) | ![Four players' builds: implants, weapons and fusion hints](docs/media/readme/build.jpg) |
| Shopping between waves | Builds, with implants on each character |
| ![The Warden Unit's sweep telegraph](docs/media/readme/warden.jpg) | ![The Lockdown AI boss fight](docs/media/readme/lockdownai.jpg) |
| The Warden Unit winds up a sweep | The Lockdown AI |
| ![An Escape wave: open the bulkheads ahead of the gas](docs/media/readme/escape.jpg) | ![Specimen Zero, the Biome 2 boss](docs/media/readme/specimen-zero.jpg) |
| An Escape wave | Specimen Zero |

---

## Architecture

The game rules run in a simulation written in plain C# with no Godot code. The Godot client sends it player input and draws what it reports. Content is JSON.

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

### Simulation (`game/sim/Evolve.Core`)

Movement, combat, damage, statuses, the shop, waves, bosses and even the camera's framing all live here ([ADR-0002](docs/decisions/0002-simulation-core.md)).

- It's deterministic: a fixed tick, seeded random streams, and a software maths library (`SimMath`) that gives bit-identical results on Windows and Linux. The same seed and inputs always produce the same game.
- A session is just a seed plus the player commands, so every session is saved as a replay that can be verified checkpoint by checkpoint. The same property is what will make online play possible later.
- Golden tests pin the state hash of every wave type and boss at 1–4 players. A coverage test fails if new world state is added without being hashed.
- `World` is split into partial classes by topic (`World.Shop.cs`, `World.Fusion.cs`, `World.Bosses.cs`, …) under `Simulation/`.

### Content (`game/content`)

Weapons, enemies, characters, items, mutations, strains, fusion recipes, arenas, waves, biomes and runs are JSON files ([ADR-0003](docs/decisions/0003-content-data-format.md)). So are stats, tags, elements, reactions, statuses and wave types, which are registries rather than enums.

- New content is new files. `evolve-runner new weapon <name>` (or enemy, boss, arena, …) scaffolds the data, a spec stub and a greybox model.
- New mechanics are plug-ins registered by ID: effect verbs, wave objectives, enemy behaviours, boss patterns ([ADR-0004](docs/decisions/0004-encounter-features-and-boss-patterns.md)), rewards, character mechanics and bot policies. See [docs/tech/extending.md](docs/tech/extending.md).
- The validator reports every content error (bad IDs, missing models, unregistered tags, low colour contrast) before the game starts, and development builds won't start with errors.
- Models, VFX, sounds, music, icons, menus and the UI's colours and type scale are data too, in `content/base/presentation`.

### Client (`game/client`)

A Godot 4.7 .NET project ([ADR-0001](docs/decisions/0001-engine-selection.md)).

- Enemies and projectiles are drawn with instanced meshes to handle hundreds of enemies and thousands of projectiles with four players. The target is 60 fps on a Steam Deck.
- The UI is drawn in code on one canvas with design tokens and a screen router ([ADR-0006](docs/decisions/0006-ui-canvas-tokens-router.md)). Its layout maths lives in `game/ui/Evolve.Ui` and is unit-tested, and every screen is checked at three text sizes and in colour-blind modes.
- Up to four gamepads plus keyboard and mouse can play in one session. Unplugging a pad pauses the game.

### Tooling

| Tool | What it does |
|---|---|
| `Evolve.Runner` | Headless runner: validates content, has bots play whole runs at 1–4 players, verifies replays, checks goldens, sweeps balance numbers without editing data, scaffolds content |
| `check.ps1` | Runs everything: build, tests, validation, goldens, self-test, Windows and Linux exports |
| `--selftest` | Runs the real client headless through every screen; the exit code is the result |
| `bench.ps1` | Frame times, draw calls and overdraw in real 4-player scenes |
| Playtest tools | Logs each play session with replays, telemetry, notes and an HTML report |
| `tools/assetgen` | Generates images, textures, models and sound with local AI models, and lints the results. Generating needs a GPU broker that isn't published; linting doesn't |
| CI | Runs the checks on Linux for every push and pull request, and publishes builds of `main` |

---

## Building and running

### Requirements

- Windows 10/11 or Linux
- [PowerShell 7](https://github.com/PowerShell/PowerShell) for the scripts (`pwsh`)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Godot 4.7.2 .NET](https://godotengine.org/download), plus export templates to export
- [Git LFS](https://git-lfs.com/) for models, textures and audio. Run `git lfs install` once before cloning.

### Commands

PowerShell, from the repository root. Point `EVOLVE_GODOT` at your Godot console executable first; the scripts read it too, and use `godot` from the PATH if it isn't set:

```powershell
$env:EVOLVE_GODOT = "C:\path\to\Godot_v4.7.2-stable_mono_win64_console.exe"
```

Build the client:

```powershell
dotnet build game/client/Evolve.Client.csproj
```

Import the assets (after cloning or adding art):

```powershell
& $env:EVOLVE_GODOT --headless --path game/client --import
```

Play:

```powershell
& $env:EVOLVE_GODOT --path game/client
```

Run the tests:

```powershell
dotnet test game/Evolve.slnx --blame-hang-timeout 3m
```

Validate the content:

```powershell
dotnet run --project game/tools/Evolve.Runner -c Release -- validate
```

Have bots play 20 runs of Biome 1 with 4 players:

```powershell
dotnet run --project game/tools/Evolve.Runner -c Release -- run --run run/biome-1 --seeds 20 --players 4
```

Run every check:

```powershell
pwsh game/tools/check.ps1
```

Export a Windows build to `game/build/`:

```powershell
pwsh game/tools/export.ps1
```

[game/README.md](game/README.md) lists every other command and flag, including the debug console, demo scenes and benches.

---

## How the project is made

A human creative director sets the direction and approves every design doc. AI agents in `.claude/agents/` each own one discipline (systems, combat, levels and bosses, difficulty, balance, UI, art, audio, tech, QA) and write and maintain its docs. Skills in `.claude/skills/` run the recurring work: design reviews, new content specs, balance passes, playtest debriefs and QA plans.

- Design specs live in `docs/design/`, one owner each, marked Draft, Proposed, Approved or Superseded.
- Open decisions go in [docs/open-questions.md](docs/open-questions.md) with options and a recommendation. Hard-to-reverse ones become ADRs in [docs/decisions/](docs/decisions/).
- Every mechanic's tags and interactions are listed in [docs/design/interactions.md](docs/design/interactions.md) before it counts as designed.
- When disciplines disagree, the pillars in [docs/vision.md](docs/vision.md) decide.

The full rules are in [CLAUDE.md](CLAUDE.md).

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
  design/                 design specs; content/ has per-item specs
  balance/                balance models, bot sweeps and reports
  art/  audio/            style guide, asset pipeline, sound direction
  tech/                   architecture, extending guide, performance baselines
  decisions/              ADRs
  plan/                   roadmap, PRDs and issue breakdowns
  qa/                     test plans, bugs, regression list
  playtests/  reviews/    playtest notes and debriefs; review reports
tools/                    asset generation, music, review apps
marketing/trailer/        the trailer and the scripts that rebuild it
art-src/                  asset briefs for the AI pipeline
.claude/                  the specialist agents and workflow skills
```

---

## License and credits

No license has been chosen yet, so all rights are reserved: you're welcome to read the code and to build and play the game for yourself, but please ask before reusing or redistributing any of it.

- **AI-generated content:** most 3D models, icons and concept art started as output from local AI models and were then cleaned up and restyled. The code and documents were written largely by AI agents under human direction. Tools, prompts and terms for each asset are in [docs/art/licenses.md](docs/art/licenses.md).
- **Fonts:** Barlow and Barlow Semi Condensed, under the [SIL Open Font License](game/client/assets/fonts/barlow/OFL.txt).
- **Engine:** [Godot](https://godotengine.org/license/), under the MIT license.
- "Evolve" is a placeholder title. This project isn't connected to the 2015 game of the same name.
