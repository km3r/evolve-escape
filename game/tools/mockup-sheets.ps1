# The all-screens mock-up contact sheets (N1 Issue 22, docs/design/ui/mockups.md §13). PowerShell 7+; from Git Bash run it through pwsh.
#   pwsh game/tools/mockup-sheets.ps1              shots + sheets + index (docs/design/ui/mockups/sheets/)
#   pwsh game/tools/mockup-sheets.ps1 -Page mockup/break-shop   only the pages whose ID starts with this (sheets for the rest stay as they are)
# Renders every mock-up page and sub-page (--gallery mockups --gallery-shots) at each player count it lists at 100% text, at its
# largest count at 115% and (a second run) at 1-2P at 130% (Q-182), 1280x800, with the fit probe on; then game/tools/mockup-sheets.py (Python 3 + Pillow) composes
# one sheet per screen. Full-size PNGs, greyscale 4P copies and fit-report.txt: game/build/mockups/ (gitignored); compressed
# JPEG sheets + index.md: docs/design/ui/mockups/sheets/. Exit 0 when every page rendered (fit issues are reported, not fatal:
# the spec expects some at 130% on Settings, Help and the Lab).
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
$big = Join-Path $out "shots-130"
New-Item -ItemType Directory -Force $shots, $big | Out-Null

dotnet build (Join-Path $client "Evolve.Client.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "mockup-sheets: client build failed"; exit 2 }
if (-not (Test-Path (Join-Path $client ".godot/imported"))) { & $Godot --headless --path $client --import | Out-Null }

foreach ($run in @(@{ Dir = $shots; Text = "100,115"; Log = "godot.log" }, @{ Dir = $big; Text = "130"; Log = "godot-130.log" })) {
    Remove-Item (Join-Path $run.Dir "*.png"), (Join-Path $run.Dir "manifest.json") -ErrorAction Ignore
    $a = @("--path", $client, "--resolution", "1280x800", "--", "--gallery", "mockups", "--gallery-shots", $run.Dir, "--gallery-shots-text", $run.Text, "--mute")
    if ($Page) { $a += @("--gallery-page", $Page) }
    $log = Join-Path $out $run.Log
    & $Godot @a *> $log
    if ($LASTEXITCODE -ne 0) { Write-Host "mockup-sheets: shots failed (see $log)"; exit 2 }
    Get-Content $log | Select-String "gallery-shots:" | ForEach-Object { Write-Host $_.Line }
}

$sheets = Join-Path $repo "docs/design/ui/mockups/sheets"
$py = @((Join-Path $PSScriptRoot "mockup-sheets.py"), $shots, $big, (Join-Path $out "sheets"), $sheets)
if (-not $Page) { $py += @("--index", (Join-Path $sheets "index.md")) } # a partial run keeps the index as it is
& $Python @py
if ($LASTEXITCODE -ne 0) { Write-Host "mockup-sheets: sheet composer failed"; exit 2 }
Write-Host "fit report: $out/sheets/fit-report.txt"
exit 0
