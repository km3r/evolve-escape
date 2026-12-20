# The all-screens mock-up contact sheets (N1 Issue 22, docs/design/ui/mockups.md §13). PowerShell 7+; from Git Bash run it through pwsh.
#   pwsh game/tools/mockup-sheets.ps1              shots + sheets + index (docs/design/ui/mockups/sheets/)
#   pwsh game/tools/mockup-sheets.ps1 -Page mockup/break-shop   only the pages whose ID starts with this (sheets for the rest stay as they are)
# Renders every mock-up page and sub-page (--gallery mockups --gallery-shots) at each player count it lists at 100% text and
# at its largest count at 130%, 1280x800, with the fit probe on; then game/tools/mockup-sheets.py (Python 3 + Pillow) composes
# one sheet per screen. Full-size PNGs, greyscale 4P copies and fit-report.txt: game/build/mockups/ (gitignored); compressed
# JPEG sheets + index.md: docs/design/ui/mockups/sheets/. Exit 0 when every page rendered (fit issues are reported, not fatal:
# the spec expects some at 130%).
param(
    [string]$Godot = $(if ($env:EVOLVE_GODOT) { $env:EVOLVE_GODOT } else { "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" }),
    [string]$Page = "",
    [string]$Python = "python"
)
$ErrorActionPreference = "Continue"
$game = Split-Path $PSScriptRoot -Parent
$repo = Split-Path $game -Parent
$client = Join-Path $game "client"
$out = Join-Path $game "build/mockups"
$shots = Join-Path $out "shots"
New-Item -ItemType Directory -Force $shots | Out-Null

dotnet build (Join-Path $client "Evolve.Client.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "mockup-sheets: client build failed"; exit 2 }
if (-not (Test-Path (Join-Path $client ".godot/imported"))) { & $Godot --headless --path $client --import | Out-Null }

$a = @("--path", $client, "--resolution", "1280x800", "--", "--gallery", "mockups", "--gallery-shots", $shots, "--mute")
if ($Page) { $a += @("--gallery-page", $Page) }
& $Godot @a *> (Join-Path $out "godot.log")
if ($LASTEXITCODE -ne 0) { Write-Host "mockup-sheets: shots failed (see $out/godot.log)"; exit 2 }
Get-Content (Join-Path $out "godot.log") | Select-String "gallery-shots:" | ForEach-Object { Write-Host $_.Line }

$sheets = Join-Path $repo "docs/design/ui/mockups/sheets"
$py = @((Join-Path $PSScriptRoot "mockup-sheets.py"), $shots, (Join-Path $out "sheets"), $sheets)
if (-not $Page) { $py += @("--index", (Join-Path $sheets "index.md")) } # a partial run keeps the index as it is
& $Python @py
if ($LASTEXITCODE -ne 0) { Write-Host "mockup-sheets: sheet composer failed"; exit 2 }
Write-Host "fit report: $out/sheets/fit-report.txt"
exit 0
