# N1 Issue 8: the Warden spike bar (ADR-0004 "Warden spike bar", rows 0-2). PowerShell 7 (pwsh).
#   pwsh game/tools/warden-spike.ps1 [-Seeds 50] [-Jobs 16] [-Out game/build/warden-spike]
# One build, both arms: legacy = game/content, pattern = base + the warden-pattern test pack (warden-spike-content.ps1).
# Writes one JSONL per arm/target/players/god into -Out; summarize with warden-spike-report.py.
param([int]$Seeds = 50, [int]$Jobs = 16, [string]$Out = (Join-Path $PSScriptRoot "../build/warden-spike"))
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
$pattern = & (Join-Path $PSScriptRoot "warden-spike-content.ps1")
$legacy = Join-Path $root "game/content"
New-Item -ItemType Directory -Force $Out | Out-Null
dotnet build (Join-Path $root "game/tools/Evolve.Runner") -c Release | Out-Null
$runner = Join-Path $root "game/tools/Evolve.Runner/bin/Release/net10.0/evolve-runner.dll"

function Sweep([string]$arm, [string]$content, [string]$target, [int]$players, [int]$first, [int]$count, [bool]$god) {
    $kind = if ($target.StartsWith("run/")) { "--run" } else { "--wave" }
    $name = "$arm-$($target.Replace('/', '_'))-$($players)p-s$first-$(if ($god) { 'god' } else { 'human' }).jsonl"
    $file = Join-Path $Out $name
    $a = @($runner, "run", $kind, $target, "--seeds", $count, "--first-seed", $first, "--players", $players, "--jobs", $Jobs, "--content", $content, "--jsonl", $file)
    if ($god) { $a += "--god" } else { $a += @("--profile", "human-normal") }
    $log = & dotnet @a 2>&1
    if (-not (Test-Path $file)) { $log | Write-Host; throw "sweep failed: $name" }
    Write-Host "  $name"
}

foreach ($p in 1..4) {
    Sweep legacy $legacy "wave/warden-unit" $p 1 $Seeds $false            # row 0 A + row 1 legacy
    Sweep legacy $legacy "wave/warden-unit" $p ($Seeds + 1) $Seeds $false # row 0 B
    Sweep pattern $pattern "wave/warden-unit" $p 1 $Seeds $false          # row 1 pattern
    Sweep legacy $legacy "wave/warden-unit" $p 1 $Seeds $true             # row 2
    Sweep legacy $legacy "wave/warden-unit" $p ($Seeds + 1) $Seeds $true  # row 0: kill-time noise
    Sweep pattern $pattern "wave/warden-unit" $p 1 $Seeds $true
}
foreach ($p in 1, 4) {
    Sweep legacy $legacy "run/biome-1" $p 1 $Seeds $false
    Sweep legacy $legacy "run/biome-1" $p ($Seeds + 1) $Seeds $false
    Sweep pattern $pattern "run/biome-1" $p 1 $Seeds $false
}
