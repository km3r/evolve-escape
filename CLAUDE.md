# Evolve (working title)

A local co-op action roguelite in the spirit of Brotato: short arena waves, a shop between waves, and builds that grow through a run. What sets it apart:

1. **Second-stick aiming.** Some weapons fire on their own; others are aimed by hand with the right stick. Choosing that mix is a core build decision.
2. **A different take on upgrades.** Character growth and weapon growth are mixed together instead of kept apart (mutations + weapon fusion; see `docs/design/progression.md`).
3. **More depth in levels and bosses.** Arenas have hazards and layouts that matter, and bosses have phases and patterns built for co-op.

> "Evolve" is a placeholder (it is also the name of a 2015 Turtle Rock game). Pick a real title before anything public.

**Current phase: pre-production → first playable.** The engine is chosen and the design has been reviewed. Next: the Biome 1 vertical slice in `docs/plan/first-playable-prd.md` (milestones M0–M6). Throwaway prototype code lives in `spike/`; the real game code goes in a fresh `game/` folder.

### Decided so far (details in `docs/open-questions.md`)
- **Platforms:** PC/Steam + Steam Deck (consoles maybe later). **Players:** 1–4 local, one shared screen.
- **Setting:** sci-fi lab escape: escaped test subjects; mutations are serums and implants. **Story:** light. **Ambition:** passion / learning project.
- **Look:** low-poly 3D, top-down camera. **Language:** C#.
- **Engine:** Godot 4.7.x .NET with C# (ADR-0001). Game rules live in an engine-independent C# sim core (ADR-0002).
- **Aiming:** each weapon is `auto` or `aimed`; aimed weapons auto-fire at a reduced rate when the right stick is idle.
- **Progression:** levels alternate stat pick / mutation pick (~10 mutations per run). Mutations are serums (unlimited) or implants (4 body slots, passive, visible as strain kit pieces); **strains** (mutation families) with 2/3 set bonuses; some trade-offs. Fusion: specific recipe pairs (2–3 partners per weapon, tier 2+, fee) → Evolved top-tier weapon, never re-fused; recipes hinted.
- **Co-op:** medium depth (proximity, support, cross-player element combos, trading). Per-player currency; XP to everyone, with XP and currency per kill scaled by player count; shared pickups. Player count locked at run start. 0 HP = out; revive mid-wave by standing on the marker, spending a run-wide team revive charge (1/2/3/4; solo = automatic second wind), else spectate until wave end; everyone out = run over.
- **Run:** ~35 min, 3 biomes × 6 waves with mixed objectives, 2 choice points per biome (vote), a mini-boss and a biome boss. Shop after every wave; trading only at the Exchange branch (taxed).
- **Combat:** LT dash · RT focus/fire · LB interact · RB reserved; universal dash (short, with i-frames); mouse aims only while fire is held; hard camera wall at max zoom; medium enemy bullet density; 4 base weapon slots; ~30 base weapons at launch in four families; 4 elements with reactions (two on one weapon only via fusion); friendly fire off.
- **Characters:** ~20 at launch; stat modifiers + rules, team roles; ~15+ stats; unlocks by challenges and between-runs currency; no permanent power.
- **Difficulty:** one ladder, Easy/Normal/Hard (1/2/3 biomes; weapons, items and stats only), then Ascension 1–5 (serums, implants, fusion, then threats); beating a step opens the next (Q-230); one team difficulty. Endless mode later.
- **Online:** Remote Play Together at launch; code built so netcode can be added later.

---

### Tech stack and commands
- **Godot 4.7.2 .NET** at `~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\`. Use `Godot_v4.7.2-stable_mono_win64_console.exe` for command-line runs. Windows export templates are installed.
- **.NET 10 everywhere** (verified in M0 Issue 2): modern C# in the sim core and the Godot client. The client `.csproj` needs a **literal** `net10.0` (Godot rewrites anything it can't parse to `net8.0`). The spike's sim stays on `netstandard2.1` / C# 9 because it's throwaway.
- **The real game is in `game/`** (see `game/README.md` for every command): `sim/` (rules), `tools/Evolve.Runner` (headless), `content/` (JSON packs, ADR-0003 accepted), `client/` (Godot). Agents can take screenshots with `-- --screenshot <png>` to check visuals.
- **Agents work without the editor.** Scenes, resources and shaders are text. Build: `dotnet build`. Test: `dotnet test` (sim) and `<godot> --headless --path <project> -- --selftest` (engine, exit code = result). Export: `<godot> --headless --path <project> --export-release "Windows Desktop" <out.exe>`.
- **Godot gotchas:** exporting C# needs a `.sln` next to the project; force referenced projects to build optimized (`AdditionalProperties="Configuration=Release"`); editor runs use the newest installed .NET runtime.
- **AI asset generation:** `tools/assetgen` (Python/uv; see its README). Local models on the desktop GPU; every GPU job is leased from the **gpushare** governor (`~\Documents\code\gpushare`, broker 127.0.0.1:8095). Never run GPU models outside it. Briefs live in `art-src/<class>/<name>/brief.json`.
- **Reference implementation:** `spike/` (see `spike/README.md`). It's throwaway, but it shows the working patterns: instanced rendering, input router, bench mode, self-test.

## How this project is run

A human (the user) is the **creative director**. Specialist subagents in `.claude/agents/` each own one discipline. Workflow skills in `.claude/skills/` run the recurring processes.

### Rules every agent follows

1. **The user decides direction.** Agents draft, analyze and recommend. Only the user moves a doc to `Status: Approved`. Major choices go into `docs/open-questions.md` as an entry with options and a recommendation. Never settle them quietly inside a doc.
2. **Each doc has one owner.** Only the owner edits a doc's body. Other agents add notes under its `## Review notes` section, or report back to the main session. See the ownership table below.
3. **Pillars break ties.** When disciplines conflict, the design pillars in `docs/vision.md` decide, in the order listed. The `game-director` agent arbitrates.
4. **Every mechanic is registered.** New mechanics, items, weapons, statuses and stats must declare their tags and interactions in `docs/design/interactions.md` before they count as designed. This keeps interacting systems under control.
5. **Co-op is the default case.** Every spec says how it behaves with 1, 2, 3 and 4 players, including shared-screen and camera effects.
6. **Numbers live in data, not prose.** Tunable values live in data files (format: ADR-0003, accepted) so the balance tools can read them. Design docs explain intent and give ranges; data files hold the actual values.
7. **Record irreversible choices** as ADRs in `docs/decisions/` (engine, language, data format, architecture).
8. **Keep docs short.** Prefer tables and bullets. Mark guesses with `(assumption)` and unknowns with `TBD:`.
9. **Build for expansion** (user requirement, 2026-11-03). The game will keep growing: more mechanics, stages, weapons, stats, elements and modes.
   - **New content is new data files**, not code edits: weapons, enemies, items, mutations, characters, arenas, biomes and bosses.
   - **Stats, tags, elements, reactions, wave types and branch rewards are registries in data**, never hardcoded enums.
   - **Genuinely new mechanics are plug-ins registered by ID** (effect verbs, objective types, behaviours), so core loops never need editing to add one.
   - If an addition would require changing a core loop, treat that as a design smell and raise it with `tech-architect`.

### Doc status values

`Draft` (being written) → `Proposed` (ready for user review) → `Approved` (user signed off) → `Superseded` (replaced; link to the replacement).

---

## Team (subagents)

| Agent | Owns | Use it for |
|---|---|---|
| `game-director` | `docs/vision.md`, `docs/open-questions.md`, `docs/glossary.md` | Coherence across disciplines, pillar checks, resolving conflicts, keeping scope in check |
| `systems-designer` | `docs/design/progression.md`, `docs/design/interactions.md`, `docs/design/core-loop.md`, `docs/design/characters.md`, `docs/design/coop.md` | The character + weapon upgrade model, synergies, tags, how systems interact, run economy |
| `combat-designer` | `docs/design/combat-and-controls.md`, `docs/design/weapons.md`, `docs/design/enemies.md` | Weapons, enemies, aiming (auto vs. right stick), controls, game feel |
| `level-boss-designer` | `docs/design/levels-and-bosses.md` | Arenas, hazards, biomes, boss phases and patterns |
| `difficulty-designer` | `docs/design/difficulty.md` | Wave pacing, enemy scaling, co-op player-count scaling, difficulty tiers, assists |
| `balance-analyst` | `docs/balance/` | Math models, DPS and TTK curves, economy curves, degenerate-build hunting, simulations |
| `ui-ux-designer` | `docs/design/ui-ux.md` | HUD for 1–4 players, shop and menu flow, controller navigation, readability, accessibility |
| `art-director` | `docs/art/` | Visual style, on-screen readability, VFX language, asset pipeline, performance budgets for art |
| `audio-designer` | `docs/audio/` | Sound and music direction, audio feedback, mixing priorities with lots of on-screen action |
| `tech-architect` | `docs/tech/`, `docs/decisions/` | Engine and library choices, architecture, data pipeline, performance, tooling |
| `qa-lead` | `docs/qa/` | Test plans, bug reports, regression lists, co-op and input edge cases, test automation |

## Workflows (skills)

| Skill | What it does |
|---|---|
| `/design-review <doc>` | Sends a doc to the relevant agents in parallel and merges their notes into one verdict |
| `/new-content <type> <name>` | Specs a weapon, character, item, enemy, boss, arena or mechanic from a template, registers it in the interaction matrix, and gets a balance check |
| `/balance-pass [scope]` | Runs the balance analyst over content data or specs and reports outliers and broken combos |
| `/playtest-debrief <notes>` | Turns raw playtest notes into sorted findings, each with an owner and a priority |
| `/qa-plan <feature>` | Writes a test plan, including the co-op and input matrix, for a feature |
| `/decision-record <topic>` | Writes an ADR with options, trade-offs and a recommendation |

## Repository map

```
CLAUDE.md                 this file
.claude/agents/           discipline subagents
.claude/skills/           workflow skills
docs/vision.md            pitch, pillars, differentiators, non-goals
docs/open-questions.md    decisions waiting on the user
docs/glossary.md          shared vocabulary
docs/design/              design specs (one owner each)
docs/design/content/      individual weapon/character/enemy/boss specs
docs/balance/             balance models and reports
docs/art/  docs/audio/    direction docs
docs/tech/                engine evaluation, architecture
docs/decisions/           ADRs
docs/qa/                  test plans, bugs, regression list
docs/playtests/           raw notes and debriefs
docs/reviews/             design review reports (from /design-review)
docs/plan/                build plans and PRDs (first playable: first-playable-prd.md)
docs/templates/           templates for every doc type
tools/assetgen/           local AI asset pipelines (images, textures, 3D, SFX) under gpushare
art-src/                  asset briefs; raw generation runs in gen/ (gitignored)
```

## Conventions

- Markdown everywhere. File names in kebab-case. Content specs live at `docs/design/content/<type>/<name>.md`.
- Every doc starts with: title, `Status:`, `Owner:`, `Last updated:` (YYYY-MM-DD).
- Platform: Windows dev machine. Scripts should run in both PowerShell and Git Bash, or say which one they need.
- Git: repo on `main`, remote `origin` = https://github.com/km3r/evolveAssault (private). Commit at finished milestones; push only when the user asks.
