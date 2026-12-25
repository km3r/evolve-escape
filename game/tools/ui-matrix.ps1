# The ui-matrix (design-system §11, ADR-0006 §9, N1 Issue 21). PowerShell 7+; from Git Bash run it through pwsh.
#   pwsh game/tools/ui-matrix.ps1                       fit pass + colour contact sheets; exit 0 = no fit issue
#   pwsh game/tools/ui-matrix.ps1 -FitOnly              headless, fit pass only (what check.ps1's self-test also covers)
#   pwsh game/tools/ui-matrix.ps1 -Resolutions 1280x800,1920x1080
#   pwsh game/tools/ui-matrix.ps1 -Gallery mockups -FitOnly    the fit pass over the N1 Issue 22 mock-up pages (1280x800 unless -Resolutions; each page at the counts it lists; sheets come from mockup-sheets.ps1)
# Axes: players 1-4 x 1280x800 (Steam Deck, the binding case) / 1280x720 / 1920x1080 / 3840x2160 (+ 2560x1080 and
# 1024x768 smoke: 4P, 100% only) x text 100/115/130% (3-4P: 100/115 only, Q-182) x every gallery page and sub-page (from Issue 22, every screen
# mock-up, as gallery pages). The fit probe fails on text off the screen, overlapping text, any "…", trimmed numbers and
# text under the 22 px floor. Colour pass: the 1920x1080 / 100% shots at 1P and 4P post-processed into normal +
# deuteranopia / protanopia / tritanopia / greyscale, one contact sheet per gallery page (no extra renders).
# Output: game/build/ui-matrix/ (gitignored): report.txt and <page>-<n>of<m>-<1|4>p.png contact sheets.
param(
    [string]$Godot = $(if ($env:EVOLVE_GODOT) { $env:EVOLVE_GODOT } else { "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" }),
    [string]$Out = "",
    [string[]]$Resolutions = @(),
    [string]$Gallery = "ui",
    [switch]$FitOnly
)
$ErrorActionPreference = "Continue"
$game = Split-Path $PSScriptRoot -Parent
$client = Join-Path $game "client"
if (-not $Out) { $Out = Join-Path $game "build/ui-matrix" }
New-Item -ItemType Directory -Force $Out | Out-Null
$Resolutions = @($Resolutions | ForEach-Object { $_ -split "," } | Where-Object { $_ })

dotnet build (Join-Path $client "Evolve.Client.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "ui-matrix: client build failed"; exit 2 }
if (-not (Test-Path (Join-Path $client ".godot/imported"))) { & $Godot --headless --path $client --import | Out-Null }

$args_ = @()
if ($FitOnly) { $args_ += "--headless" }
$args_ += @("--path", $client, "--resolution", "1280x800", "--", "--ui-matrix", $Out, "--mute")
if ($Resolutions) { $args_ += @("--ui-matrix-res", ($Resolutions -join ",")) }
if ($FitOnly) { $args_ += "--ui-matrix-fit-only" }
if ($Gallery -ne "ui") { $args_ += @("--ui-matrix-gallery", $Gallery) }
$log = Join-Path $Out "godot.log"
& $Godot @args_ *> $log
$code = $LASTEXITCODE
$report = Join-Path $Out "report.txt"
if (Test-Path $report) { Get-Content $report | Select-Object -First 30 | ForEach-Object { Write-Host $_ } }
else { Write-Host "ui-matrix: no report (see $log)"; exit 2 }
$sheets = @(Get-ChildItem $Out -Filter "*.png" -ErrorAction SilentlyContinue).Count
Write-Host "contact sheets: $sheets in $Out"
if ($code -eq 0) { Write-Host "UI-MATRIX PASS" } else { Write-Host "UI-MATRIX FAIL" }
exit $code
