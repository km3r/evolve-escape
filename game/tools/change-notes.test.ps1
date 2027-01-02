# Checks change-notes.ps1 on a small made-up repository in the temp folder (check.ps1 step "notes"). PowerShell 7+.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "change-notes.ps1"
$repo = Join-Path ([System.IO.Path]::GetTempPath()) "evolve-notes-$([guid]::NewGuid().ToString('N'))"
$base = "game/content/base"
$failed = 0

function Save-File([string]$path, [string]$text) {
    $full = Join-Path $repo $path
    New-Item -ItemType Directory -Force (Split-Path $full -Parent) | Out-Null
    Set-Content -LiteralPath $full -Value $text -Encoding utf8
}
function Invoke-TestGit {
    git -C $repo -c user.name=test -c user.email=test@example.invalid -c commit.gpgsign=false -c tag.gpgsign=false -c core.autocrlf=false -c core.hooksPath=none @args | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed" }
}
function Save-Commit([string]$title) { Invoke-TestGit add -A; Invoke-TestGit commit -q -m $title }
function Test-Notes([string]$what, [string]$text, [string[]]$has, [string[]]$hasNot = @()) {
    $bad = @($has | Where-Object { -not $text.Contains($_) } | ForEach-Object { "missing: $_" }) + @($hasNot | Where-Object { $text.Contains($_) } | ForEach-Object { "should not be there: $_" })
    if ($bad) { $script:failed++; Write-Host "FAIL  $what"; $bad | ForEach-Object { Write-Host "      $_" }; Write-Host $text } else { Write-Host "PASS  $what" }
}
function Get-Notes { (& $script -Repo $repo -Out "-" @args) -join "`n" }

try {
    New-Item -ItemType Directory -Force $repo | Out-Null
    Invoke-TestGit init -q
    Save-File "$base/weapons/zapper.json" '{"id":"weapon/zapper","display":"Zapper","description":"Zaps.","stats":{"damage":5,"attacksPerSecond":2},"notes":"a"}'
    Save-File "$base/items/old.json" '{"id":"item/old","display":"Old Thing","description":"Gone soon."}'
    Save-File "$base/recipes/x.json" '{"id":"recipe/x","result":"weapon/storm"}'
    Save-Commit "First"
    Invoke-TestGit tag v0.1.0

    Save-File "$base/weapons/zapper.json" '{"id":"weapon/zapper","display":"Zapper","description":"Zaps.","stats":{"damage":6.5,"attacksPerSecond":2},"notes":"b"}'
    Save-File "$base/weapons/storm.json" '{"id":"weapon/storm","display":"Storm","description":"A storm – in a gun."}'
    Save-File "$base/weapons/storm-part.json" '{"id":"weapon/storm-part","display":"Storm part","part":true}'
    Save-File "$base/mutations/gills.json" '{"id":"mutation/gills","display":"Gills","description":"Breathe.","kind":"implant"}'
    Remove-Item (Join-Path $repo "$base/items/old.json")
    Save-Commit "New storm weapon (Q-210)"
    Save-File "game/client/src/Menu.cs" "// menu"
    Save-Commit "Mouse works in every menu (0.2 Issue 9)"
    Save-File "docs/plan.md" "plan"
    Save-Commit "Plan for the next phase"

    $beta = Get-Notes -Tag v0.2.0-beta.1
    Test-Notes "a beta, before it is tagged: content in the game's words, the rest from commit titles" $beta @(
        "everything since v0.1.0", "**Fusions**`n`n- **Storm**: A storm – in a gun.", "**Implants**`n`n- **Gills**: Breathe.", "- **Zapper**: damage 5 → 6.5",
        "## Removed`n`n**Items**`n`n- **Old Thing**", "- New storm weapon`n- Mouse works in every menu"
    ) @("Storm part", "Q-210", "Issue 9", "Plan for the next phase", "attacks per second")

    Invoke-TestGit tag v0.2.0-beta.1
    if ((Get-Notes -Tag v0.2.0-beta.1) -ne $beta) { $failed++; Write-Host "FAIL  the draft changes once the tag exists" } else { Write-Host "PASS  the same draft once the tag exists" }

    Save-File "$base/weapons/zapper.json" '{"id":"weapon/zapper","display":"Zapper","description":"Zaps.","stats":{"damage":7,"attacksPerSecond":2},"notes":"b"}'
    Save-Commit "Zapper retuned"
    Test-Notes "a second beta: only what is new since the first" (Get-Notes -Tag v0.2.0-beta.2) @("everything since v0.2.0-beta.1", "damage 6.5 → 7") @("Storm", "Gills")
    Test-Notes "the full release: everything since the last full release" (Get-Notes -Tag v0.2.0) @("everything since v0.1.0", "damage 5 → 7", "**Storm**")

    & $script -Repo $repo -Tag v0.2.0-beta.2 | Out-Null
    $file = Join-Path $repo "docs/release-notes/v0.2.0-beta.2.md"
    Set-Content -LiteralPath $file -Value "edited by hand"
    $refused = $false
    try { & $script -Repo $repo -Tag v0.2.0-beta.2 | Out-Null } catch { $refused = $true }
    if ($refused -and (Get-Content -LiteralPath $file -Raw).Trim() -eq "edited by hand") { Write-Host "PASS  edited notes are never overwritten" } else { $failed++; Write-Host "FAIL  edited notes were overwritten" }
}
finally { if (Test-Path -LiteralPath $repo) { Remove-Item -LiteralPath $repo -Recurse -Force } }
if ($failed) { Write-Host "$failed check(s) failed"; exit 1 }
exit 0
