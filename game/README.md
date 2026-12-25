# game/: the real game

The first-playable plan is in `docs/plan/` (PRD, milestones, issues). The architecture is in ADR-0002 (engine-free sim core) and ADR-0003 (content data). Expandability rules are in `CLAUDE.md`, rule 9.

| Folder | What |
|---|---|
| `sim/Evolve.Core` | Game rules: plain C#, no Godot (ADR-0002) |
| `sim/Evolve.Core.Tests` | xUnit tests for the sim |
| `tools/Evolve.Runner` | Headless runner (`evolve-runner`): `validate`, `smoke`, `replay <file>`; bot runs and bench later |
| `tools/export.ps1` | Exports the Windows build, copies `content/` next to the exe, runs the exported self-test |
| `content/` | Content packs as JSON (ADR-0003, accepted) |
| `client/` | Godot 4.7 .NET project: presentation, input, UI |
| `build/` | Exported builds and crash bundles (not in git) |

**.NET 10** everywhere (checked in M0 Issue 2). The shared setting is `EvolveTargetFramework` in `Directory.Build.props`. The client `.csproj` has to repeat it **as a literal**, because Godot rewrites a `<TargetFramework>` it can't parse to `net8.0` on import.

## Commands (PowerShell, from the repo root)
```
$godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"

dotnet test game/Evolve.slnx --blame-hang-timeout 3m                          # sim tests (a hung test fails instead of hanging)
dotnet run --project game/tools/Evolve.Runner -c Release -- validate          # list every content error (exit 1 on errors)
dotnet run --project game/tools/Evolve.Runner -c Release -- smoke             # content round-trip + replay check
dotnet run --project game/tools/Evolve.Runner -c Release -- replay <file>     # verify a replay (exit 0 = all checkpoints match)
dotnet run --project game/tools/Evolve.Runner -c Release -- run --seeds 50 --players 4   # bots play the wave per seed; table + summary
dotnet run --project game/tools/Evolve.Runner -c Release -- run --seeds 10 --players 1 --character character/bulwark   # bots as a character (its starting weapons; --keep-weapons for the default loadout)
dotnet run --project game/tools/Evolve.Runner -c Release -- run --run run/biome-1 --seeds 50 --players 2 --god --hashes   # one "seed hash" line per run: diff before/after a refactor (a pure move changes none); --force-branch N plays branch N at every choice
dotnet run --project game/tools/Evolve.Runner -c Release -- run --run run/biome-1 --seeds 10 --players 4 --unlocks fresh   # bots with a fresh profile's unlock snapshot (default: all; M4 Issue 6)
dotnet run --project game/tools/Evolve.Runner -c Release -- run --run run/biome-1 --seeds 10 --players 4 --profile human-normal   # co-op harness (M5): human-strength bots go down; the table adds downs per slot, revives, charges spent/bought/left and wipes
dotnet run --project game/tools/Evolve.Runner -c Release -- golden            # fixed scenario vs game/tools/golden-hash.txt (--update after intended changes)
dotnet run --project game/tools/Evolve.Runner -c Release -- economy --run run/test-3 --seeds 20 --players 1,4 --csv game/build/economy/run.csv   # economy sim (M2): income vs prices per wave; also prints the shop-odds check (Q-140: on-build share, new-family card, longest dry run)
dotnet run --project game/tools/Evolve.Runner -c Release -- economy --players 1 --set progression.currencyPerThreat=0.4,0.5,0.6   # sweep one rules field (progression.* or shop.*) without editing data
dotnet run --project game/tools/Evolve.Runner -c Release -- run --run run/biome-1 --seeds 10 --players 2 --profile human-normal --tune knob:enemy-hp=1.2 --console "tune budget 1.2" --telemetry game/build/playtests   # playtest tools: tuned bots, each seed a run of a session folder (report.html)
dotnet run --project game/tools/Evolve.Runner -c Release -- playtest-report <session-dir | playtests-root>   # rebuild report.md/.html; a root also gets digest.md
dotnet build game/client/Evolve.Client.csproj                                 # client C# build
& $godot --headless --path game/client --import                               # first run / after adding assets
& $godot --headless --path game/client -- --selftest                          # engine smoke test + frame checks: text fit at 100/115/130% (overflow, overlap, any "…" fails), flash rules (exit 0 = pass)
& $godot --path game/client                                                   # title ("press any button"), then the main menu (ui-ux §18): PLAY → character select (A / Enter joins, A readies, the run starts 3 s after all are ready), PLAYTEST (temporary scenarios), HELP, SETTINGS, QUIT (hold A)
& $godot --path game/client -- --skip-menu                                    # straight to character select (agents; --fake-pads / --select-keys skip the menu too)
& $godot --path game/client -- --menu-keys "A down A down" --screenshot m.png --quit   # scripted presses (keys as --ui-keys; the first one dismisses the title); settings aren't saved unless --profile
& $godot --path game/client -- --profile <file>                              # a scratch profile (settings, discoveries) instead of the player's own
& $godot --path game/client -- --demo --overlay --item item/ballistics-chip   # scripted P1, F3 overlay (stats, damage breakdown, proc log), test item
& $godot --path game/client -- --demo --weapon weapon/flare-pistol --weapon weapon/security-smg   # P1's loadout (repeat --weapon, up to 4)
& $godot --path game/client -- --demo --character character/bulwark --overlay   # P1 plays a character (in joined play it overrides P1's pick)
& $godot --path game/client -- --demo --wave wave/cellblock-survive   # scripted P1 in a real Survive wave (arena Cellblock A unless --arena)
& $godot --path game/client -- --demo --shake 0.5 --mute   # feedback settings: shake 0-1 (Q-043 slider), no sound
& $godot --path game/client -- --demo --arena arena/cellblock-a              # demo in an arena (joined play uses Cellblock A + the placeholder wave)
& $godot --path game/client -- --demo --console "spawn lunger 3 0 4"         # run console lines at session start (repeatable; set up scenes for screenshots)
& $godot --path game/client -- --crowd                                       # render stress scene: 300 enemies, 2,000 projectiles, ground-effect edge rule
& $godot --path game/client -- --demo --screenshot shot.png --screenshot-at 2 # windowed run + one screenshot (add --quit to exit after it)
& $godot --path game/client -- --demo --demo-players 4 --run run/test-3 --console "wave win" --ui-keys "1:RB Y" --screenshot b.png --quit   # 4P break, P1 scripted (keys: up down left right A B X Y LB RB View, hold:A, wait:0.5)
& $godot --path game/client -- --fake-pads 3 --select-keys "1:A" --select-keys "2:right Start" --screenshot s.png --quit                   # character select with 3 virtual pads
& $godot --path game/client -- --fake-pads 2 --select-keys "1:A" --select-keys "2:A" --pause-at 9:2 --screenshot p.png --screenshot-at 10 --quit   # the pause menu, opened by P2 at 9 s (log: "pause: game held at tick N"); 9:2:abandon / :restart opens a confirm card, :abandon-now / :restart-now confirms it (use --profile <scratch>); :builds / :wave / :help / :settings open that page; :tips shows the card with its "tips off" help line. --fake-hitch <s> / --fake-focus-out <s> test the auto-pause
& $godot --path game/client -- --content <dir>                                # use another content folder (e.g. a broken copy)
& $godot --path game/client -- --replay <file>                                # watch a replay (verified first)
pwsh game/tools/export.ps1                                                    # export + copy content + exported self-test
pwsh game/tools/bench.ps1 [-GpuIndex 1 -Resolution 1280x800 -Label igpu]       # bench: Markdown row + CSV in game/build/bench/
pwsh game/tools/bench.ps1 -GpuIndex 1 -Resolution 1280x800 -Run w5-hold      # a real 4P Biome 1 scene (w3-survive w5-hold warden escape lockdown-ai break break-shop break-loadout); add -Overdraw -Census for draw calls and overdraw
pwsh game/tools/bench.ps1 -Smoke                                              # 3 s bench, checks the report columns
```

- The client saves a replay of every play session on exit, to `%APPDATA%/Godot/app_userdata/Evolve/replays/last.replay.json`.
- A sim crash writes a crash bundle (`crash.log` + `replay.json`): the client writes it to `%APPDATA%/Godot/app_userdata/Evolve/crashes/`, the runner to `game/build/crashes/`. Exit code 3.
- Content is found next to the exe (exported builds) or in `game/content/` (editor runs, runner), unless `--content` is given.
- Invalid content: dev builds show the error list and don't start (headless: exit 2); release builds load the last valid content (cached after every good load) and log why.
- Aimed weapons: right stick aims (full rate along the stick); let go and they keep the last direction for a 12-tick grace, RT holds it (focus), then they auto-fire at the nearest enemy at 45% rate (fallback). Mouse aims only while the left button is held. Numbers: `content/base/registries/combat.json`.
- Title and main menu (ui-ux §18, Proposed): any pad or the keyboard drives the menu (Q-105); the device that pressed a button on the title joins select as P1 (Q-104). HELP is built from `content/base/presentation/help.json` plus the registries (wave types, elements, reactions, strains, branch rewards). PLAYTEST (temporary) lists the scenarios in `content/base/presentation/playtest.json`: each goes through select, then starts its run with its console lines. Settings (display mode, window size, volume, mute, screen shake, build strip, boss HP %) apply live and are saved in the profile's `settings` when you leave Settings, quit or close the window; `--mute` and `--shake` override them for one session. F11 / Alt+Enter toggles fullscreen. Screenshot and bench runs keep their own window size.
- Menu scene: the title and home show a live fight behind the menu (`client/src/MenuScene.cs`; cast, weapons, crowd, camera and set in `content/base/presentation/menu-scene.json`). Agents: `--menu-scene-at <s>` jumps the fight and orbit ahead (capture several angles in parallel), a screenshot run prints its cost, `--no-menu-scene` turns it off. Close-up "hero" models: `blender --background --factory-startup --python tools/assetgen/blender/hero.py -- art-src/hero/<name>.json [preview.png]`, then `--import`. Unattended windows are throttled by Windows with vsync on: add `--disable-vsync` before `--` for timings and `--write-movie`. It loops: one orbit = one lap, driven by the tick, ending with the floor clear and him on his start mark; the self-test plays a whole lap (also with reduced motion) and fails if it doesn't. A balance or content change can shift the fight enough for that: raise `wave.lastCallSeconds`.
- Jointed enemies (Lunger, Guard): `blender --background --factory-startup --python tools/assetgen/blender/sculpt.py -- art-src/enemy-mid/<name>/sculpt.json [preview.png]` writes both the game and the hero model; then run the client's `--import`. Feet and hands: `creature.limbs` in `presentation/enemies/*.json`.
- Joined play: character select (ui-ux §6), then Cellblock A with the placeholder wave (or `--run`); at 0 HP (or when the wave ends) A / Enter restarts with a new seed.
- UI (ui-ux.md, Approved 2026-11-06): break screen, in-wave HUD and select are code-drawn in `client/src/Ui/` at 1280×800 design size, scaled to the window. Break: LB/RB sections, A confirm, B back, X lock (hold X sells), Y details, View/C build sheet; keyboard Enter/Backspace/L/Tab/Q/E/C.
- Controls: pad LT dash, RT focus/fire, LB interact, RB reserved; keyboard WASD, Space dash, E interact, mouse aims while the left button is held. An unplugged pad pauses until it reconnects.
- Effects: weapon and item `effects` run through the deferred queue (depth limit 3, 2,000 events per tick, the rest carry over). Verbs are plug-ins registered by ID (`Effects/Plugins.cs`, `CorePlugins`).
- Camera: framing and the hard wall live in the sim (`CameraRules`, numbers in `content/base/registries/camera.json`); the client only eases toward the sim's frame.
- Debug console: press `` ` `` in a play or demo session. `help`, `spawn crawler 20`, `give weapon flare-pistol 2` (adds to a free slot), `drop weapon 1`, `god all on`, `seed`, `tune` (live difficulty knobs: `tune enemyHp 1.2`, `tune reset`), and for runs `run goto 4` (skip to a slot), `wave time 45` (set the wave clock), `wave win`, `vote 1 2`, `branch force 3`, and for co-op (M5) `out 2` (a down, leaves a revive marker at 2P+), `revive 2` (back up now, no charge), `charges 3` (set the team pool), `leave 3` (continue without P3 for the rest of the run). Commands are sim commands: they're recorded in the replay and work headless. Profile lines (`research add 20`, `unlock weapon/auto-shotgun`, `lock <id>`, `challenge complete <id>`, `challenge reset <id>`) change the profile instead: not recorded, applied from the next run, and they mark the run as a debug run (no research).
- Unlocks (M4 Issue 6): content with an `unlock` block (`registries/unlock-types.json`: start / research / challenge) is locked on a fresh profile. Each run gets a snapshot of the available IDs (`WorldSetup.Available`, recorded in the replay); shops, picks, item picks, recipes and hints only use it. Research per run (Issue 5): `registries/meta.json`.
- Challenges (M4 Issue 8): `challenges/<name>.json` names a `challenge/…` plug-in (`use` + `params`; core: `challenge/boss-kill-with-build`) and is evaluated at run end in `ProfileRules.Apply` from the `RunResult` only (scenario and debug runs skip). Completion grants every ID whose `unlock.challenge` names it; select shows the progress, results the challenge line and the NEW UNLOCK card.
- Accessibility (M4 Issue 9, ui-ux §20.7): Settings › ACCESSIBILITY (LB/RB) has screen shake, flash reduction, reduced motion and text size 100/115/130, applied live through `A11y` (client) and `Ui.TextScale`. Player colours are data (`content/base/presentation/palette.json`, Q-116) and `validate` runs the colour-blind palette lint. The self-test's frame checks draw every screen at each text size (fit probe) and check the flash rules; a scratch profile with `"settings": {"ui.textScale": "130"}` previews 130% in screenshots.
- The Lab (M4 Issue 7, ui-ux §20.5): main menu › LAB spends research data (`LabRules`, `ProfileRules.Buy`); hold A or press twice; deduct + unlock + save is one step (a failed save spends nothing). `--menu-keys "A down A"` opens it; `--fake-pads n` shows n virtual pads in the menu; `--profile-save-fails` is the save fault hook. Results show the "Next:" goal; 2P+ X opens the research breakdown.
- M4 Issue 12: characters may carry an `aura` (same shape as a mutation's, plus `selfScaleShare`; Triage); `verb/apply-status` takes `maxActiveTargets` (Spotter Lens); every `when: { aimed }` modifier reads the hit's origin flag set at fire time (G16; zones and mines carry it). Triage unlocks by research (80), Sightline by Steady Hand.
- Playtest tools (`docs/tech/playtest-tools.md`): every joined-play run is logged to `%APPDATA%/Godot/app_userdata/Evolve/playtests/<session>/` (replays and telemetry per run, `log.jsonl`, `report.html`). F2 or Start › NOTE leaves a note (tags, rating, text, screenshot, context); View / F1 drops a quick mark in a wave; F4 live stats; F6 live tuning (`tune <knob> <v>` console lines). The pulse survey runs after each wave. PLAYTEST › TUNING & TOOLS sets start-of-run knobs (`presentation/tuning.json`; content patches, recorded in replays). Scenarios can set a seed, tuning, blind A/B variants and end-of-run questions. Agents' scripted runs don't record unless `--playtest-log`; `--playtest-dir`, `--tune`, `--note-at`, `--tune-at`, `--stats-panel` are for agents.
- Adding content, stats, elements, waves or plug-ins: `docs/tech/extending.md`.
- Exit codes everywhere: 0 ok, 1 check failed, 2 bad content or arguments, 3 sim crash.
