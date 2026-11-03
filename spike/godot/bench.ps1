# Godot spike benchmark suite (spike plan P2, P3, P4). PowerShell 7+.
#   ./bench.ps1                     full suite on the default GPU, then the integrated GPU
#   ./bench.ps1 -Quick              shorter runs for a smoke check
# Results are appended to spike/results/raw/godot-bench.md (+ one CSV per run).
param(
    [string]$Godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [switch]$Quick,
    [int]$IntegratedGpuIndex = 1
)
$ErrorActionPreference = "Stop"
$project = $PSScriptRoot
$out = Join-Path $project "..\results\raw\godot-bench.md" | Resolve-Path -ErrorAction SilentlyContinue
if (-not $out) { $out = Join-Path $project "..\results\raw\godot-bench.md" }
$warmup = if ($Quick) { 3 } else { 8 }
$seconds = if ($Quick) { 5 } else { 20 }

dotnet build (Join-Path $project "Evolve.Godot.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "build failed" }

function Run([string]$label, [int]$enemies, [int]$projectiles, [string]$resolution, [string]$shadows, [string[]]$engineArgs = @()) {
    $args = @("--path", $project, "--resolution", $resolution) + $engineArgs + @("--", "--bench",
        "--enemies", $enemies, "--projectiles", $projectiles, "--warmup", $warmup, "--seconds", $seconds,
        "--shadows", $shadows, "--label", $label, "--out", $out)
    & $Godot @args 2>&1 | Select-String -Pattern "Using Device|^\| $label " | ForEach-Object { $_.Line }
}

# Dedicated GPU, 1080p
Run "dgpu-300"       300  2000 "1920x1080" "on"
Run "dgpu-300-noshd" 300  2000 "1920x1080" "off"
Run "dgpu-600"       600  2000 "1920x1080" "on"
Run "dgpu-1000"      1000 2000 "1920x1080" "on"
Run "dgpu-1000-4k"   1000 4000 "1920x1080" "on"
Run "dgpu-2000-4k"   2000 4000 "1920x1080" "on"

# Integrated GPU (weaker than a Steam Deck), Deck resolution: pessimistic handheld proxy (P3)
$igpu = @("--gpu-index", "$IntegratedGpuIndex")
Run "igpu-300"       300  2000 "1280x800" "on"  $igpu
Run "igpu-300-noshd" 300  2000 "1280x800" "off" $igpu
Run "igpu-600"       600  2000 "1280x800" "on"  $igpu
Run "igpu-1000"      1000 2000 "1280x800" "on"  $igpu
