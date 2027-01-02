# Checks of the running game that were manual rows in docs/qa/regression.md (0.2 Issue 3): the real client, headless, a few at a time.
#   pwsh game/tools/qa-probes.ps1 [-Only vote]      exit 0 = all pass; logs in game/build/qa-probes/
# A case is one launch with --qa-probe (client/src/Main.QaProbe.cs). Nothing touches the player's own profile.
param(
    [string]$Godot = $(if ($env:EVOLVE_GODOT) { $env:EVOLVE_GODOT } else { "godot" }),
    [string]$Only = "",
    [int]$Jobs = 3,
    [int]$TimeoutSeconds = 120
)
$game = Split-Path $PSScriptRoot -Parent
$client = Join-Path $game "client"
$logs = Join-Path $game "build/qa-probes"
New-Item -ItemType Directory -Force $logs | Out-Null

function Unplug([int]$players, [string]$drop, [string[]]$console) {
    $a = @("--qa-probe", "unplug", "--qa-drop", $drop, "--fake-pads", "$players", "--run", "run/biome-1")
    1..$players | ForEach-Object { $a += @("--select-keys", "$($_):A") }
    foreach ($line in (@("god all on") + $console)) { $a += @("--console", $line) }
    $a
}
$cases = [ordered]@{
    "front-end"           = @("--qa-probe", "front-end")
    "unplug-wave-1p"      = Unplug 1 "1" @("run goto 2")
    "unplug-second-wind"  = Unplug 1 "1" @("run goto 2", "god all off", "out 1")
    "unplug-shop-2p"      = Unplug 2 "2" @("wave win")
    "unplug-two-pads-4p"  = Unplug 4 "2,4" @("wave win")
    "unplug-vote-tie-4p"  = Unplug 4 "3" @("run goto 2", "wave win", "vote 1 1", "vote 2 1", "vote 3 2", "vote 4 2")
    "unplug-lockdown-2p"  = Unplug 2 "2" @("run goto 7")
    "unplug-wave-3p"      = Unplug 3 "1,3" @("run goto 5")
}
$names = @($cases.Keys | Where-Object { $_ -like "*$Only*" })
if (-not $names) { Write-Host "no case matches '$Only' (have: $($cases.Keys -join ', '))"; exit 2 }

$results = $names | ForEach-Object -ThrottleLimit $Jobs -Parallel {
    $name = $_
    $log = Join-Path $using:logs "$name.log"
    $profile_ = Join-Path $using:logs "$name.profile.json"
    Remove-Item $profile_ -ErrorAction SilentlyContinue
    $all = $using:cases
    # The probe's own 60 s limit starts once the game is up: a launch that never gets there (content errors) is ended from here.
    $start = [System.Diagnostics.ProcessStartInfo]::new($using:Godot)
    $start.RedirectStandardOutput = $start.RedirectStandardError = $true
    $start.StandardOutputEncoding = $start.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    foreach ($a in @("--headless", "--path", $using:client, "--resolution", "1280x800", "--", "--mute", "--no-playtest-log", "--profile", $profile_) + $all[$name]) { $start.ArgumentList.Add($a) }
    $game_ = [System.Diagnostics.Process]::Start($start)
    $texts = $game_.StandardOutput.ReadToEndAsync(), $game_.StandardError.ReadToEndAsync()
    $late = -not $game_.WaitForExit($using:TimeoutSeconds * 1000)
    if ($late) { $game_.Kill($true) }
    $game_.WaitForExit()
    $code = if ($late) { 124 } else { $game_.ExitCode }
    $out = @($texts | ForEach-Object { $_.Result -split "`r?`n" })
    if ($late) { $out += "FAIL  no result after $($using:TimeoutSeconds) s: the game was ended" }
    $out | Out-File $log -Encoding utf8
    $ok = $code -eq 0 -and ($out | Select-String -SimpleMatch "QA-PROBE PASS" -Quiet) -and -not ($out | Select-String -Pattern "^ERROR: System\.|Unhandled exception" -Quiet)
    [pscustomobject]@{ Name = $name; Ok = $ok; Lines = @($out | ForEach-Object { "$_" } | Where-Object { $_ -match "^(PASS|FAIL) |ERROR: System" }) }
}
foreach ($r in $results) {
    Write-Host ("{0}  {1}" -f $(if ($r.Ok) { "PASS" } else { "FAIL" }), $r.Name)
    if (-not $r.Ok) { $r.Lines | ForEach-Object { Write-Host "      $_" }; Write-Host "      log: $(Join-Path $logs "$($r.Name).log")" }
}
$bad = @($results | Where-Object { -not $_.Ok })
Write-Host $(if ($bad) { "QA PROBES FAIL: $($bad.Name -join ', ')" } else { "QA PROBES PASS ($($results.Count))" })
exit $(if ($bad) { 1 } else { 0 })
