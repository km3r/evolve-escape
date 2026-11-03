# game/: the real game

The first-playable plan is in `docs/plan/` (PRD, milestones, issues). The architecture is in ADR-0002 (engine-free sim core) and ADR-0003 (content data). Expandability rules are in `CLAUDE.md`, rule 9.

| Folder | What |
|---|---|
| `sim/Evolve.Core` | Game rules: plain C#, no Godot (ADR-0002) |
| `sim/Evolve.Core.Tests` | xUnit tests for the sim |
| `tools/Evolve.Runner` | Headless runner (`evolve-runner`): smoke now; validate, bot runs, bench later |
| `content/` | Content packs as JSON (ADR-0003; format pending approval) |
| `client/` | Godot 4.7 .NET project: presentation, input, UI |
| `build/` | Exported builds (not in git) |

**.NET 10** everywhere (checked in M0 Issue 2). The shared setting is `EvolveTargetFramework` in `Directory.Build.props`. The client `.csproj` has to repeat it **as a literal**, because Godot rewrites a `<TargetFramework>` it can't parse to `net8.0` on import.

## Commands (PowerShell, from the repo root)
```
$godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"

dotnet test game/Evolve.slnx                                   # sim tests
dotnet run --project game/tools/Evolve.Runner -c Release -- smoke
dotnet build game/client/Evolve.Client.csproj                  # client C# build
& $godot --headless --path game/client --import                # first run / after adding assets
& $godot --headless --path game/client -- --selftest           # engine smoke test (exit 0 = pass)
& $godot --path game/client -- --screenshot shot.png           # windowed run + one screenshot
& $godot --headless --path game/client --export-release "Windows Desktop" game/build/windows/Evolve.exe
game/build/windows/Evolve.console.exe --headless -- --selftest # exported build smoke test
```
