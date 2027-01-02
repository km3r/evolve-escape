# Prints this build's version, from git tags (Q-254). PowerShell 7+.
#   on a tag v0.1.1          0.1.1
#   57 commits after it      0.1.1+57.ab12cd3
#   no v* tag in reach       <config/version in project.godot>+ab12cd3
# With -Tag v0.1.1 (CI, for a tag build) it uses that tag, and fails if project.godot says another number: runs
# that aren't exported show that one, as 0.1.1+dev.
param([string]$Tag = "")
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $root "game/client/project.godot"
if ((Get-Content $project -Raw) -notmatch '(?m)^config/version="([^"]+)"') { throw "no config/version in $project" }
$base = $Matches[1]

if ($Tag) {
    if ($Tag -notmatch '^v(\d+\.\d+\.\d+)(-[0-9A-Za-z.-]+)?$') { throw "tag '$Tag' is not v<major>.<minor>.<patch>, or that plus -beta.<n>" }
    if ($Matches[1] -ne $base) { throw "tag $Tag, but config/version in project.godot is $base" }
    Write-Output $Tag.Substring(1)
    exit 0
}
$described = git -C $root describe --tags --long --abbrev=7 --match "v[0-9]*" 2>$null
if ($LASTEXITCODE -eq 0 -and $described -match '^v(.+)-(\d+)-g([0-9a-f]+)$') {
    Write-Output $(if ($Matches[2] -eq "0") { $Matches[1] } else { "$($Matches[1])+$($Matches[2]).$($Matches[3])" })
    exit 0
}
$commit = git -C $root rev-parse --short=7 HEAD
if ($LASTEXITCODE -ne 0) { throw "not a git checkout: pass the version in EVOLVE_VERSION" }
Write-Output "$base+$commit"
exit 0
