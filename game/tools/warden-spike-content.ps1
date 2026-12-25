# N1 Issue 8 (Warden spike): builds a content root with base + the warden-pattern test pack, for `evolve-runner --content` and
# the client's `--content`. Usage: pwsh game/tools/warden-spike-content.ps1 [-Out game/build/warden-pattern-content]
# Prints the folder. PowerShell 7 (pwsh).
param([string]$Out = (Join-Path $PSScriptRoot "../build/warden-pattern-content"))
$ErrorActionPreference = "Stop"
$game = Resolve-Path (Join-Path $PSScriptRoot "..")
if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
Copy-Item -Recurse (Join-Path $game "content/base") (Join-Path $Out "base")
Copy-Item -Recurse (Join-Path $game "sim/Evolve.Core.Tests/Fixtures/warden-pattern") (Join-Path $Out "warden-pattern")
Set-Content -Path (Join-Path $Out "manifest.json") -Value '{"format":1,"packs":["base","warden-pattern"]}' -Encoding utf8NoBOM
(Resolve-Path $Out).Path
