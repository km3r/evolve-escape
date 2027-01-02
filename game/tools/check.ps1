# One check for every change (N1 Issue 3). PowerShell 7+; from Git Bash run it through pwsh.
#   pwsh game/tools/check.ps1                     every step; exit 0 only if all pass
#   pwsh game/tools/check.ps1 -Skip export        skip steps (names below); -Only goldens,size runs just those
# Steps, in order: build, test, validate, rows, notes, golden, goldens, selftest, probes, export, export-linux, size.
#   build     sim + runner (slnx, Release: what the later steps run) and the Godot client C# build
#   test      dotnet test in Release, as the game ships (half the time of Debug; a hung test fails after 3 min)
#   validate  evolve-runner validate (content errors)
#   rows      evolve-runner interactions-rows --check: docs/design/interactions-rows.md matches the content and
#             interactions.md §12 (N1 Issue 12); after a tag or hand-note edit, run `evolve-runner interactions-rows` and commit
#   notes     change-notes.ps1 on a small made-up repository (change-notes.test.ps1)
#   golden    the original fixed-scenario hash (game/tools/golden-hash.txt)
#   goldens   the golden suite on the frozen fixture pack (game/fixtures/m6/goldens.json)
#   selftest  the engine self-test, headless (imports assets first if this checkout never has)
#   probes    the running game, headless: pads unplugged at awkward moments, real key events from title to select (qa-probes.ps1)
#   export    Windows export to game/build/check and the exported game's self-test (export.ps1)
#   export-linux  Linux x86_64 export to game/build/check-linux, headless (export.ps1 -Platform Linux; N1 Issue 25).
#             Skipped, with the reason, when Godot's Linux export templates aren't installed. Export only: the Linux
#             self-test (export.ps1 -Platform Linux, in WSL) fails text fit until Issue 20 bundles the UI font, because
#             Linux has no Bahnschrift and falls back to the wider DejaVu Sans.
#   size      file-size lint: no tracked file over 10 MB (ADR-0005 tripwire)
# Godot: -Godot, else the EVOLVE_GODOT environment variable, else `godot` on the PATH.
# Every step runs even after a failure, so one run lists every problem; logs go to game/build/check-logs/.
param(
    [string]$Godot = $(if ($env:EVOLVE_GODOT) { $env:EVOLVE_GODOT } else { "godot" }),
    [string[]]$Skip = @(),
    [string[]]$Only = @(),
    [int]$MaxFileMB = 10
)
$ErrorActionPreference = "Continue"
$game = Split-Path $PSScriptRoot -Parent
$repo = Split-Path $game -Parent
$client = Join-Path $game "client"
$logs = Join-Path $game "build/check-logs"
New-Item -ItemType Directory -Force $logs | Out-Null
$runner = @("run", "--project", (Join-Path $game "tools/Evolve.Runner"), "-c", "Release", "--")

# -Skip a,b and -Skip a -Skip b both work (pwsh passes "a,b" as one string from Git Bash).
$Skip = @($Skip | ForEach-Object { $_ -split "," } | Where-Object { $_ })
$Only = @($Only | ForEach-Object { $_ -split "," } | Where-Object { $_ })

function Invoke-Logged([string]$name, [scriptblock]$body) {
    $log = Join-Path $logs "$name.log"
    $global:LASTEXITCODE = 1 # a command that can't start (no Godot, say) leaves this alone: it must not read as a pass
    $output = & $body 2>&1
    $code = $LASTEXITCODE
    $output | Out-File -FilePath $log -Encoding utf8
    return @{ Code = $code; Log = $log; Output = $output }
}

$steps = [ordered]@{
    build = {
        $a = Invoke-Logged "build-sim" { dotnet build (Join-Path $game "Evolve.slnx") -c Release -nologo -v q }
        if ($a.Code -ne 0) { return $a }
        Invoke-Logged "build-client" { dotnet build (Join-Path $client "Evolve.Client.csproj") -nologo -v q }
    }
    test = { Invoke-Logged "test" { dotnet test (Join-Path $game "Evolve.slnx") -c Release --blame-hang-timeout 3m --nologo } }
    validate = { Invoke-Logged "validate" { dotnet @runner validate } }
    rows = { Invoke-Logged "rows" { dotnet @runner interactions-rows --check } }
    notes = { Invoke-Logged "notes" { pwsh -NoProfile -File (Join-Path $PSScriptRoot "change-notes.test.ps1") } }
    golden = { Invoke-Logged "golden" { dotnet @runner golden } }
    goldens = { Invoke-Logged "goldens" { dotnet @runner goldens } }
    selftest = {
        if (-not (Test-Path (Join-Path $client ".godot/imported"))) {
            Invoke-Logged "import" { & $Godot --headless --path $client --import } | Out-Null
        }
        $r = Invoke-Logged "selftest" { & $Godot --headless --path $client -- --selftest }
        # An exception while drawing doesn't stop Godot, so the self-test can say PASS over it: any one fails the step.
        if ($r.Code -eq 0 -and ($r.Output | Select-String -Pattern "^ERROR: System\.|Unhandled exception" -Quiet)) { $r.Code = 1 }
        $r
    }
    probes = { Invoke-Logged "probes" { pwsh -NoProfile -File (Join-Path $PSScriptRoot "qa-probes.ps1") -Godot $Godot } }
    export = { Invoke-Logged "export" { pwsh -NoProfile -File (Join-Path $PSScriptRoot "export.ps1") -Godot $Godot -Folder "check" } }
    "export-linux" = {
        $r = Invoke-Logged "export-linux" { pwsh -NoProfile -File (Join-Path $PSScriptRoot "export.ps1") -Godot $Godot -Platform Linux -Folder "check-linux" -SkipSelfTest }
        $skip = @($r.Output | ForEach-Object { "$_" } | Where-Object { $_ -like "SKIPPED:*" })
        if ($skip -and $r.Code -eq 0) { $r.Skipped = $skip[0].Substring(8).Trim() }
        $r
    }
    size = {
        $limit = $MaxFileMB * 1MB
        Push-Location $repo
        try {
            $big = git ls-files -z | ForEach-Object { $_ -split "`0" } | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } |
                ForEach-Object { Get-Item -Force -LiteralPath $_ } | Where-Object { $_.Length -gt $limit } |
                ForEach-Object { "{0}  {1:N1} MB" -f (Resolve-Path -Relative $_.FullName), ($_.Length / 1MB) }
        } finally { Pop-Location }
        $text = if ($big) { @("files over $MaxFileMB MB (ADR-0005: keep masters outside the repo):") + $big } else { @("no tracked file over $MaxFileMB MB") }
        $text | Out-File -FilePath (Join-Path $logs "size.log") -Encoding utf8
        @{ Code = $(if ($big) { 1 } else { 0 }); Log = (Join-Path $logs "size.log"); Output = $text }
    }
}

$unknown = @($Skip + $Only | Where-Object { -not $steps.Contains($_) })
if ($unknown) { Write-Host "unknown step(s): $($unknown -join ', '). Steps: $($steps.Keys -join ', ')"; exit 2 }

$results = @()
$watch = [System.Diagnostics.Stopwatch]::StartNew()
foreach ($name in $steps.Keys) {
    if ($Only -and $name -notin $Only) { continue }
    if ($name -in $Skip) { $results += [pscustomobject]@{ Step = $name; Result = "skipped"; Seconds = ""; Log = "" }; continue }
    $t = [System.Diagnostics.Stopwatch]::StartNew()
    Write-Host -NoNewline ("{0,-12} " -f $name)
    $r = & $steps[$name]
    $ok = $r.Code -eq 0
    $secs = [math]::Round($t.Elapsed.TotalSeconds, 1)
    if ($ok -and $r.Skipped) {
        Write-Host "skipped  ($($r.Skipped))"
        $results += [pscustomobject]@{ Step = $name; Result = "skipped"; Seconds = $secs; Log = $r.Log }
        continue
    }
    Write-Host ($(if ($ok) { "PASS" } else { "FAIL" }) + "  ($secs s)")
    if (-not $ok) {
        $r.Output | Select-Object -Last 15 | ForEach-Object { Write-Host "    $_" }
        Write-Host "    log: $($r.Log)"
    }
    $results += [pscustomobject]@{ Step = $name; Result = $(if ($ok) { "pass" } else { "FAIL" }); Seconds = $secs; Log = $r.Log }
}

$failed = @($results | Where-Object { $_.Result -eq "FAIL" })
Write-Host ""
if ($failed) {
    Write-Host "CHECK FAIL: $($failed.Step -join ', ') ($([math]::Round($watch.Elapsed.TotalSeconds)) s)"
    exit 1
}
Write-Host "CHECK PASS ($($results.Count) steps, $([math]::Round($watch.Elapsed.TotalSeconds)) s)"
exit 0
