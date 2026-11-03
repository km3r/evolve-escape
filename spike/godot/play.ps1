# Launch the Godot spike in play mode for the controller test (spike plan T1). PowerShell 7+.
# Every join / leave / disconnect is logged to spike/results/raw/godot-input-log.txt.
param(
    [string]$Godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
)
$ErrorActionPreference = "Stop"
$project = $PSScriptRoot
$log = Join-Path $project "..\results\raw\godot-input-log.txt"

dotnet build (Join-Path $project "Evolve.Godot.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "build failed" }

"=== play session $(Get-Date -Format s) ===" | Out-File -FilePath $log -Append -Encoding utf8
& $Godot --path $project 2>&1 | Tee-Object -FilePath $log -Append
