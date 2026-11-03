# game/: the real game

The first-playable plan is in `docs/plan/` (PRD, milestones, issues). The architecture is in ADR-0002 (engine-free sim core) and ADR-0003 (content data). Expandability rules are in `CLAUDE.md`, rule 9.

| Folder | What |
|---|---|
| `sim/Evolve.Core` | Game rules: plain C#, no Godot (ADR-0002) |
| `sim/Evolve.Core.Tests` | xUnit tests for the sim |
| `tools/Evolve.Runner` | Headless runner (`evolve-runner`): `smoke`, `replay <file>`; validate, bot runs, bench later |
| `tools/export.ps1` | Exports the Windows build, copies `content/` next to the exe, runs the exported self-test |
| `content/` | Content packs as JSON (ADR-0003, accepted) |
| `client/` | Godot 4.7 .NET project: presentation, input, UI |
| `build/` | Exported builds (not in git) |

**.NET 10** everywhere (checked in M0 Issue 2). The shared setting is `EvolveTargetFramework` in `Directory.Build.props`. The client `.csproj` has to repeat it **as a literal**, because Godot rewrites a `<TargetFramework>` it can't parse to `net8.0` on import.

## Commands (PowerShell, from the repo root)
```
$godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"

dotnet test game/Evolve.slnx                                   # sim tests
dotnet run --project game/tools/Evolve.Runner -c Release -- smoke            # content round-trip + replay check
dotnet run --project game/tools/Evolve.Runner -c Release -- replay <file>    # verify any replay (exit 0 = all checkpoints match)
dotnet build game/client/Evolve.Client.csproj                  # client C# build
& $godot --headless --path game/client --import                # first run / after adding assets
& $godot --headless --path game/client -- --selftest           # engine smoke test (exit 0 = pass)
& $godot --path game/client -- --screenshot shot.png           # windowed run + one screenshot (add --screenshot-at <s>)
& $godot --path game/client -- --replay <file>                 # watch a replay (verified first)
pwsh game/tools/export.ps1                                     # export + copy content + exported self-test
```

- The client saves a replay of every play session on exit: `%APPDATA%\Godotpp_userdata\Evolveeplays\last.replay.json`.
- A sim crash writes a crash bundle (`crash.log` + `replay.json`): from the client to `...\Evolve\crashes\`, from the runner to `game/build/crashes/`. Exit code 3.
- Content is found next to the exe (exported builds) or in `game/content/` (editor runs, runner).
```
```
