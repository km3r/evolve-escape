# Cross-platform determinism check (N1 Issue 25). PowerShell 7+; needs a WSL distro (no .NET inside it: the Linux runner
# is a self-contained linux-x64 publish).
#   pwsh game/tools/determinism.ps1                        Windows vs Linux (WSL Ubuntu-24.04), 4 seeds per sweep
#   pwsh game/tools/determinism.ps1 -Distro Debian -Seeds 8
# What it compares: the golden scenario, the golden suite, the smoke replay check, and "run --hashes" sweeps of
# run/biome-1 at 1P and 4P. Then every replay the Windows sweeps recorded (run --replay-out) is verified by the Linux
# runner. Any mismatch is drift: log the first differing case against N1 Issue 4 (SimMath is where a deterministic
# implementation goes). Exit 0 = identical, 1 = drift, 2 = no Linux environment (the manual steps are printed).
# Output: game/build/determinism/{windows,linux}/*.txt and replays/; the Linux runner: game/build/determinism/runner-linux-x64.
param(
    [string]$Distro = "Ubuntu-24.04",
    [int]$Seeds = 4,
    [switch]$SkipPublish
)
$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$game = Split-Path $PSScriptRoot -Parent
$repo = Split-Path $game -Parent
$out = Join-Path $game "build/determinism"
$linuxRunner = Join-Path $out "runner-linux-x64"
$project = Join-Path $game "tools/Evolve.Runner"

if (-not $SkipPublish) {
    dotnet publish $project -c Release -r linux-x64 --self-contained -o $linuxRunner -nologo -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "linux-x64 publish failed" }
}
dotnet build $project -c Release -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "runner build failed" }

$distros = @(wsl -l -q 2>$null | ForEach-Object { ($_ -replace "`0", "").Trim() } | Where-Object { $_ })
if ($Distro -notin $distros) {
    Write-Host "no WSL distro '$Distro' (have: $($distros -join ', ')). The linux-x64 runner is published at $linuxRunner."
    Write-Host "Manual check on any x86-64 Linux (no .NET needed):"
    Write-Host "  1. copy the repo's game/content, game/fixtures and game/tools/golden-hash.txt, keeping the game/ layout, plus $linuxRunner"
    Write-Host "  2. from the folder that holds game/:  chmod +x runner-linux-x64/evolve-runner"
    Write-Host "  3. runner-linux-x64/evolve-runner golden; ... goldens; ... smoke (each must PASS)"
    Write-Host "  4. ... run --run run/biome-1 --seeds $Seeds --players 1 --hashes, and --players 4 --profile human-normal: compare with Windows"
    Write-Host "  5. ... replay <file> for each game/build/determinism/replays/**/*.replay.json recorded on Windows (each must say 'replay OK')"
    exit 2
}

$sweeps = [ordered]@{
    "golden"  = @("golden")
    "goldens" = @("goldens")
    "smoke"   = @("smoke")
    "run-1p"  = @("run", "--run", "run/biome-1", "--seeds", "$Seeds", "--players", "1", "--jobs", "4", "--hashes")
    "run-4p"  = @("run", "--run", "run/biome-1", "--seeds", "$Seeds", "--players", "4", "--profile", "human-normal", "--jobs", "4", "--hashes")
}
# The runtime line names the OS and the wall time differs; neither is sim output.
function Get-Comparable([string[]]$lines) { @($lines | Where-Object { $_ -notmatch "^runtime:" } | ForEach-Object { $_ -replace "\(\d+ cases, [\d.]+ s\)", "(cases)" }) }

$winDir = Join-Path $out "windows"; $linDir = Join-Path $out "linux"; $replays = Join-Path $out "replays"
foreach ($d in $winDir, $linDir, $replays) { New-Item -ItemType Directory -Force $d | Out-Null; Get-ChildItem $d -Force | Remove-Item -Recurse -Force }

$drift = @()
foreach ($name in $sweeps.Keys) {
    [string[]]$a = $sweeps[$name]
    [string[]]$winArgs = if ($name -like "run-*") { $a + @("--replay-out", (Join-Path $replays $name)) } else { $a }
    Push-Location $repo
    try {
        $win = & dotnet run --project $project -c Release --no-build -- @winArgs 2>&1 | ForEach-Object { "$_" }
        $winCode = $LASTEXITCODE
        $lin = & wsl -d $Distro --cd $repo -e "game/build/determinism/runner-linux-x64/evolve-runner" @a 2>&1 | ForEach-Object { "$_" }
        $linCode = $LASTEXITCODE
    } finally { Pop-Location }
    $win | Out-File (Join-Path $winDir "$name.txt") -Encoding utf8
    $lin | Out-File (Join-Path $linDir "$name.txt") -Encoding utf8
    $diff = Compare-Object (Get-Comparable $win) (Get-Comparable $lin) -SyncWindow 0
    $same = -not $diff -and $winCode -eq $linCode
    Write-Host ("{0,-9} {1}  (exit windows {2}, linux {3})" -f $name, $(if ($same) { "same" } else { "DIFFERS" }), $winCode, $linCode)
    if (-not $same) {
        $first = $diff | Select-Object -First 2 | ForEach-Object { "      $($_.SideIndicator) $($_.InputObject)" }
        $first | ForEach-Object { Write-Host $_ }
        $drift += $name
    }
}

# Windows-recorded replays, verified on Linux.
$files = @(Get-ChildItem $replays -Recurse -Filter *.replay.json | Sort-Object FullName)
$bad = 0
foreach ($f in $files) {
    $rel = [System.IO.Path]::GetRelativePath($repo, $f.FullName) -replace "\\", "/"
    Push-Location $repo
    try { $line = (& wsl -d $Distro --cd $repo -e "game/build/determinism/runner-linux-x64/evolve-runner" replay $rel 2>&1 | ForEach-Object { "$_" }) -join " " } finally { Pop-Location }
    $ok = $LASTEXITCODE -eq 0
    if (-not $ok) { $bad++ }
    "$rel  $line" | Out-File (Join-Path $linDir "replays.txt") -Append -Encoding utf8
    Write-Host ("replay    {0}  {1}" -f $(if ($ok) { "ok" } else { "MISMATCH" }), "$rel  $line")
}
if ($bad -gt 0) { $drift += "replays ($bad of $($files.Count))" }

Write-Host ""
if ($drift) {
    Write-Host "DETERMINISM DRIFT: $($drift -join ', ') (log the first differing case against N1 Issue 4; outputs in $out)"
    exit 1
}
Write-Host "DETERMINISM MATCH: Windows and Linux ($Distro) agree on $($sweeps.Count) sweeps and $($files.Count) Windows-recorded replays"
exit 0
