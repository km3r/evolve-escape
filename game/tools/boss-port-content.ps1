# N1 Issue 9 (boss ports): builds a content root with base + one boss's pattern test pack (sim/Evolve.Core.Tests/Fixtures/<pack>),
# for `evolve-runner --content` and the client's `--content`.
#   pwsh game/tools/boss-port-content.ps1 -Pack lockdown-pattern [-Out game/build/lockdown-pattern-content]
# Prints the folder. PowerShell 7 (pwsh).
param([string]$Pack = "lockdown-pattern", [string]$Out = "")
$ErrorActionPreference = "Stop"
$game = Resolve-Path (Join-Path $PSScriptRoot "..")
if (-not $Out) { $Out = Join-Path $PSScriptRoot "../build/$Pack-content" }
if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
Copy-Item -Recurse (Join-Path $game "content/base") (Join-Path $Out "base")
Copy-Item -Recurse (Join-Path $game "sim/Evolve.Core.Tests/Fixtures/$Pack") (Join-Path $Out $Pack)
Set-Content -Path (Join-Path $Out "manifest.json") -Value "{`"format`":1,`"packs`":[`"base`",`"$Pack`"]}" -Encoding utf8NoBOM
(Resolve-Path $Out).Path
