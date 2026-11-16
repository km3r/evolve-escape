# Export the Windows release build and ship the content folder next to it (ADR-0003 §1). PowerShell 7+.
#   pwsh game/tools/export.ps1            export to game/build/windows and run the exported self-test
#   pwsh game/tools/export.ps1 -Folder windows-next    export to game/build/windows-next instead
param(
    [string]$Godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [switch]$SkipSelfTest,
    # Another folder under game/build (e.g. while the game is running from the default one and locks its files)
    [string]$Folder = "windows"
)
$ErrorActionPreference = "Stop"
$game = Split-Path $PSScriptRoot -Parent
$client = Join-Path $game "client"
$out = Join-Path $game (Join-Path "build" $Folder)

dotnet build (Join-Path $client "Evolve.Client.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "client build failed" }

# Empty the folder rather than delete it: an Explorer window or shell open in it locks the folder itself.
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Force | Remove-Item -Recurse -Force
& $Godot --headless --path $client --import | Out-Null
& $Godot --headless --path $client --export-release "Windows Desktop" (Join-Path $out "Evolve.exe") 2>&1 |
    Select-String -Pattern "ERROR" | ForEach-Object { Write-Warning $_.Line }
if (-not (Test-Path (Join-Path $out "Evolve.exe"))) { throw "export failed" }

Copy-Item (Join-Path $game "content") (Join-Path $out "content") -Recurse
Write-Host "exported: $out (content copied)"

if (-not $SkipSelfTest) {
    & (Join-Path $out "Evolve.console.exe") --headless -- --selftest
    if ($LASTEXITCODE -ne 0) { throw "exported self-test failed ($LASTEXITCODE)" }
}
