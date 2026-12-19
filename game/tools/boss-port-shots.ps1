# N1 Issue 9: a boss port's screenshot row (ADR-0004 bar row 4): the same 4P demo at 1280x800 per phase, legacy vs pattern, as
# frame series; boss-port-sheet.py pastes them side by side. PowerShell 7 (pwsh). Needs an imported client (godot --import).
#   pwsh game/tools/boss-port-shots.ps1 -Wave wave/lockdown-ai -Pack lockdown-pattern -Phases 4 [-Out game/build/lockdown-ai-shots]
#   -Arms legacy,pattern (default) | -Arms after (one arm from game/content, for after-the-port shots)
param([string]$Wave = "wave/lockdown-ai", [string]$Arena = "arena/lockdown-core", [string]$Pack = "lockdown-pattern", [int]$Phases = 4, [string]$Out = "",
      [string]$Times = "3,4,5,6,7,8,9,10,11,12,13,14,15,16,17", [string[]]$Arms = @("legacy", "pattern"))
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
if (-not $Out) { $Out = Join-Path $PSScriptRoot "../build/$($Wave.Replace('wave/', ''))-shots" }
New-Item -ItemType Directory -Force $Out | Out-Null
$godot = "~\tools\gotdot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
$client = Join-Path $root "game/client"
foreach ($arm in $Arms) {
    $content = if ($arm -eq "pattern") { & (Join-Path $PSScriptRoot "boss-port-content.ps1") -Pack $Pack } else { Join-Path $root "game/content" }
    foreach ($ph in 0..($Phases - 1)) {
        $a = @("--path", $client, "--resolution", "1280x800", "--", "--demo", "--demo-players", "4", "--wave", $Wave, "--arena", $Arena, "--content", $content,
               "--mute", "--screenshot", (Join-Path $Out "$arm-p$($ph + 1).png"), "--screenshot-series", $Times, "--quit")
        if ($ph -gt 0) { $a += @("--console-at", "0.5:boss phase $($ph + 1)") }
        & $godot @a 2>&1 | Out-Null
        Write-Host "  $arm phase $($ph + 1)"
    }
}
