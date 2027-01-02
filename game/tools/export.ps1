# Export a release build and ship the content folder next to it (ADR-0003 §1). PowerShell 7+.
#   pwsh game/tools/export.ps1            export to game/build/windows and run the exported self-test
#   pwsh game/tools/export.ps1 -Folder windows-next    export to game/build/windows-next instead
#   pwsh game/tools/export.ps1 -Platform Linux         Linux x86_64 to game/build/linux (N1 Issue 25); the self-test runs
#                                                      in WSL (-Distro, default Ubuntu-24.04) when that distro exists
# Linux needs Godot's Linux export templates (linux_release.x86_64 in the templates folder). Without them the Linux
# export is skipped with a message and exit 0 (check.ps1 shows the step as skipped); exit 4 is reserved for that case
# when -RequireTemplates is given.
param(
    [string]$Godot = $(if ($env:EVOLVE_GODOT) { $env:EVOLVE_GODOT } else { "godot" }),
    [switch]$SkipSelfTest,
    [ValidateSet("Windows", "Linux")]
    [string]$Platform = "Windows",
    # Another folder under game/build (e.g. while the game is running from the default one and locks its files)
    [string]$Folder = "",
    [string]$Distro = "Ubuntu-24.04",
    [switch]$RequireTemplates,
    [string]$Version = "" # default: from git (version.ps1)
)
$ErrorActionPreference = "Stop"
$game = Split-Path $PSScriptRoot -Parent
$client = Join-Path $game "client"
if (-not $Folder) { $Folder = $Platform.ToLowerInvariant() }
$out = Join-Path $game (Join-Path "build" $Folder)
$preset, $binary = if ($Platform -eq "Linux") { "Linux", "Evolve.x86_64" } else { "Windows Desktop", "Evolve.exe" }

if ($Platform -eq "Linux") {
    # Templates live in %APPDATA%\Godot\export_templates\<major.minor.patch.status>.mono (e.g. 4.7.2.stable.mono);
    # on Linux (CI) in ~/.local/share/godot/export_templates.
    $engine = ((& $Godot --version) -split "\.")[0..3] -join "."
    $templates = Join-Path $(if ($IsLinux) { "$HOME/.local/share/godot" } else { "$env:APPDATA/Godot" }) "export_templates/$engine.mono"
    if (-not (Test-Path (Join-Path $templates "linux_release.x86_64"))) {
        Write-Host "SKIPPED: no Linux export templates in $templates (install them from the Godot editor: Editor > Manage Export Templates)"
        exit $(if ($RequireTemplates) { 4 } else { 0 })
    }
}

# Stamped into the client (BuildInfo.cs). CI passes it in; here it comes from git.
$env:EVOLVE_VERSION = if ($Version) { $Version } else { & (Join-Path $PSScriptRoot "version.ps1") }
Write-Host "version: $env:EVOLVE_VERSION"

dotnet build (Join-Path $client "Evolve.Client.csproj") -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "client build failed" }

# Empty the folder rather than delete it: an Explorer window or shell open in it locks the folder itself.
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Force | Remove-Item -Recurse -Force
& $Godot --headless --path $client --import | Out-Null
& $Godot --headless --path $client --export-release $preset (Join-Path $out $binary) 2>&1 |
    Select-String -Pattern "ERROR" | ForEach-Object { Write-Warning $_.Line }
$env:EVOLVE_VERSION = $null # don't stamp later builds in the same shell
if (-not (Test-Path (Join-Path $out $binary))) { throw "export failed" }

# The file details in Explorer (Godot takes the number from config/version; 0.1.1+57.ab12cd3 and 0.1.1-beta.1 show as 0.1.1.0).
# Only Windows can read them: CI, which exports on Linux, checks them in its Windows job.
if ($Platform -eq "Windows" -and -not $IsLinux) {
    $shown = (Get-Item (Join-Path $out $binary)).VersionInfo.ProductVersion
    $number = (Get-Content (Join-Path $client "project.godot") | Select-String '^config/version="([^"]+)"').Matches[0].Groups[1].Value
    if ($shown -ne "$number.0") { throw "the exported program's file details say version '$shown', not $number.0" }
}

Copy-Item (Join-Path $game "content") (Join-Path $out "content") -Recurse
Write-Host "exported: $out (content copied)"

if ($SkipSelfTest) { exit 0 }
if ($IsLinux) {
    if ($Platform -eq "Windows") { Write-Host "exported only: a Windows build can't run its self-test on Linux (CI runs it on Windows)"; exit 0 }
    & (Join-Path $out $binary) --headless -- --selftest
    if ($LASTEXITCODE -ne 0) { throw "exported self-test failed ($LASTEXITCODE)" }
    exit 0
}
if ($Platform -eq "Windows") {
    & (Join-Path $out "Evolve.console.exe") --headless -- --selftest
    if ($LASTEXITCODE -ne 0) { throw "exported self-test failed ($LASTEXITCODE)" }
    exit 0
}
$distros = @(wsl -l -q 2>$null | ForEach-Object { ($_ -replace "`0", "").Trim() } | Where-Object { $_ })
if ($Distro -notin $distros) {
    Write-Host "exported only: no WSL distro '$Distro' to run the Linux self-test in (on Linux: ./$binary --headless -- --selftest)"
    exit 0
}
& wsl -d $Distro --cd $out -e sh -c "chmod +x ./$binary && ./$binary --headless -- --selftest"
if ($LASTEXITCODE -ne 0) { throw "exported Linux self-test failed in WSL $Distro ($LASTEXITCODE)" }
Write-Host "Linux self-test passed in WSL $Distro"
