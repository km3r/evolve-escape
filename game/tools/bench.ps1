# Bench mode (M0 Issue 13). PowerShell 7+.
#   pwsh game/tools/bench.ps1                                   20 s on the default GPU at 1920x1080
#   pwsh game/tools/bench.ps1 -GpuIndex 1 -Resolution 1280x800 -Label igpu-800p
#   pwsh game/tools/bench.ps1 -Art -Label art                 the crowd with the first models (Bulwark, Brute)
#   pwsh game/tools/bench.ps1 -GpuIndex 1 -Resolution 1280x800 -Vfx base -Label vfx    the §16 VFX scene (also powercut, boss)
#   pwsh game/tools/bench.ps1 -GpuIndex 1 -Resolution 1280x800 -Run warden -Label warden   a real 4P Biome 1 scene (M6 step 7: w3-survive w5-hold warden escape lockdown-ai break break-shop break-loadout)
#   add -Overdraw to any of these to sample Godot's overdraw view while recording (layers per pixel; prints an OVERDRAW line)
#   pwsh game/tools/bench.ps1 -GpuIndex 1 -Resolution 1280x800 -Run lockdown-ai -Cold -Label cold   a first launch on a new machine (BUG-0012): an empty
#      shader cache, recorded from the first frame; prints the frames over 25 ms after the first 5 s. Add -Trace to list first-use materials instead
#      (tracing itself costs frames: don't time a -Trace run)
#   pwsh game/tools/bench.ps1 -Smoke                            3 s run; checks the report and CSV columns (exit 1 on failure)
# Results append to game/build/bench/bench.md (one Markdown row per run) plus one CSV of frame timings per run.
param(
    [string]$Godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [int]$Seconds = 20,
    [int]$Warmup = 5,
    [int]$GpuIndex = -1,
    [string]$Resolution = "1920x1080",
    [string]$Label = "bench",
    [string]$Out = "",
    [switch]$Smoke,
    [switch]$Art,
    [string]$Vfx = "",
    [string]$Run = "",
    [switch]$Overdraw,
    [switch]$Census,
    [switch]$Cold,
    [switch]$Trace
)
$ErrorActionPreference = "Stop"
$game = Split-Path $PSScriptRoot -Parent
$project = Join-Path $game "client"
if ($Smoke) {
    $Seconds = 3; $Warmup = 1; $Label = "smoke"
    $Out = Join-Path ([System.IO.Path]::GetTempPath()) "evolve-bench-smoke-$PID.md"
    Remove-Item $Out -ErrorAction SilentlyContinue
}
if ($Cold) { $Warmup = 0 }
if (-not $Out) { $Out = Join-Path $game "build/bench/bench.md" }

dotnet build (Join-Path $project "Evolve.Client.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "client build failed" }

$engineArgs = @("--path", $project, "--resolution", $Resolution)
if ($GpuIndex -ge 0) { $engineArgs += @("--gpu-index", "$GpuIndex") }
$gameArgs = @("--", "--bench", "--bench-seconds", "$Seconds", "--bench-warmup", "$Warmup", "--bench-label", $Label, "--bench-out", $Out)
if ($Art) { $gameArgs += "--bench-art" }
if ($Census) { $gameArgs += "--bench-census" }  # M6 step 7: prints the top visible mesh groups (where draw calls come from)
if ($Overdraw) { $gameArgs += "--bench-overdraw" }  # M6 step 7: samples the overdraw view (prints OVERDRAW lines, saves a PNG)
if ($Run) { $gameArgs += @("--bench-run", $Run) }  # M6 step 7: a real-run scene (Main.BenchRun.cs)
if ($Vfx) { $gameArgs += @("--bench-vfx", $Vfx) }  # M6 B5 lock: the style guide §16 VFX scene (base | powercut | boss)  # Bulwarks + Brutes: the first models on screen (M1 Issue 24)
if ($Trace) { $gameArgs += "--trace-first-use" }
$saved = $env:APPDATA, $env:LOCALAPPDATA
if ($Cold) {
    # Godot's shader and pipeline caches live under the user folders: a new empty pair is a new machine.
    $fresh = Join-Path ([System.IO.Path]::GetTempPath()) "evolve-bench-cold-$PID"
    New-Item -ItemType Directory -Force (Join-Path $fresh "roaming"), (Join-Path $fresh "local") | Out-Null
    $env:APPDATA = Join-Path $fresh "roaming"; $env:LOCALAPPDATA = Join-Path $fresh "local"
}
try {
    & $Godot @engineArgs @gameArgs 2>&1 | Select-String -Pattern "^BENCH|^OVERDRAW|^\| $Label |bench report|ERROR|^warm-up:|^FIRST-USE|^    new: " | ForEach-Object { $_.Line }
}
finally {
    $env:APPDATA, $env:LOCALAPPDATA = $saved
    if ($Cold) { Remove-Item $fresh -Recurse -Force -ErrorAction SilentlyContinue }
}
if ($LASTEXITCODE -ne 0) { Write-Error "bench exited with $LASTEXITCODE"; exit 1 }
if ($Cold) {
    $at = 0.0; $slow = @()
    foreach ($row in Import-Csv ([System.IO.Path]::ChangeExtension($Out, $null).TrimEnd('.') + "-$Label.csv")) {
        $ms = [double]::Parse($row.frame_ms, [cultureinfo]::InvariantCulture); $at += $ms / 1000
        if ($at -gt 5 -and $ms -gt 25) { $slow += "{0:0.0}s: {1:0} ms" -f $at, $ms }
    }
    "BENCH COLD: $($slow.Count) frames over 25 ms after the first 5 s$(if ($slow) { ' (' + ($slow -join ', ') + ')' })"
}

if ($Smoke) {
    $csv = [System.IO.Path]::ChangeExtension($Out, $null).TrimEnd('.') + "-$Label.csv"
    $ok = (Test-Path $Out) -and (Test-Path $csv)
    if ($ok) {
        $md = Get-Content $Out
        $ok = ($md[0] -match "Avg FPS") -and ($md[0] -match "1% low FPS") -and ($md[0] -match "Frame p50 / p99 ms") -and
              ($md[0] -match "Main-thread CPU") -and ($md[0] -match "GPU avg / p99 ms") -and ($md[0] -match "Sim ms/tick") -and
              ($md | Where-Object { $_ -match "^\| smoke \|" }).Count -eq 1
        $ok = $ok -and ((Get-Content $csv -TotalCount 1) -eq "frame_ms,process_ms,upload_ms,render_cpu_ms,gpu_ms") -and ((Get-Content $csv).Count -gt 10)
    }
    Remove-Item $Out, $csv -ErrorAction SilentlyContinue
    if ($ok) { "BENCH SMOKE PASS" } else { "BENCH SMOKE FAIL"; exit 1 }
}
