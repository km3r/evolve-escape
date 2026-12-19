# N1 Issue 9: a boss port's bar (ADR-0004 "Warden spike bar" rows 0-2, and the "Lockdown AI port bar"). PowerShell 7 (pwsh).
#   pwsh game/tools/boss-port.ps1 -Wave wave/lockdown-ai -Pack lockdown-pattern [-Seeds 50] [-Jobs 16] [-Out game/build/lockdown-port]
# One build, both arms: legacy = game/content, pattern = base + the boss's test pack (boss-port-content.ps1). Writes one JSONL
# per arm/target/players/god into -Out; summarize with boss-port-report.py. (warden-spike.ps1 is the same for Issue 8.)
param([string]$Wave = "wave/lockdown-ai", [string]$Pack = "lockdown-pattern", [int]$Seeds = 50, [int]$Jobs = 16, [string]$Out = "",
      [string]$Legacy = "")
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
if (-not $Out) { $Out = Join-Path $PSScriptRoot "../build/$($Wave.Replace('wave/', ''))-port" }
$pattern = & (Join-Path $PSScriptRoot "boss-port-content.ps1") -Pack $Pack
if (-not $Legacy) { $Legacy = Join-Path $root "game/content" }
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
    Sweep legacy $Legacy $Wave $p 1 $Seeds $false            # row 0 A + row 1 legacy
    Sweep legacy $Legacy $Wave $p ($Seeds + 1) $Seeds $false # row 0 B
    Sweep pattern $pattern $Wave $p 1 $Seeds $false          # row 1 pattern
    Sweep legacy $Legacy $Wave $p 1 $Seeds $true             # row 2
    Sweep legacy $Legacy $Wave $p ($Seeds + 1) $Seeds $true  # row 0: kill-time noise
    Sweep pattern $pattern $Wave $p 1 $Seeds $true
}
foreach ($p in 1, 4) {
    Sweep legacy $Legacy "run/biome-1" $p 1 $Seeds $false
    Sweep legacy $Legacy "run/biome-1" $p ($Seeds + 1) $Seeds $false
    Sweep pattern $pattern "run/biome-1" $p 1 $Seeds $false
}
