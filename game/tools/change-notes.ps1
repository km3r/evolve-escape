# Drafts a version's change notes from the work since the last version (0.2 Issue 2). PowerShell 7+.
#   pwsh game/tools/change-notes.ps1 -Tag v0.2.0-beta.1    before or after tagging: writes docs/release-notes/v0.2.0-beta.1.md
#   ... -Out <file>    write there instead ("-" prints it) · -Force    replace a file that is already there
#   ... -From <ref>    compare with this instead of the last version
# A beta is compared with the last v* tag, a full release with the last full release.
# The content files say what is new, changed or gone, in the words the game itself shows. Everything else comes from commit
# titles, which are written for developers: rewrite those, cut what players can't notice, and delete the "Draft" line.
# CI publishes docs/release-notes/<tag>.md when the tagged commit has it, and this draft when it doesn't (ci.yml).
param(
    [Parameter(Mandatory)][string]$Tag,
    [string]$Out = "",
    [string]$From = "",
    [switch]$Force,
    [string]$Repo = "" # tests: another repository
)
$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8 # git writes UTF-8
if (-not $Repo) { $Repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent }
if ($Tag -notmatch '^v\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "tag '$Tag' is not v<major>.<minor>.<patch>, or that plus -beta.<n>" }
$beta = $Tag.Contains("-")
if (-not $Out) { $Out = Join-Path $Repo "docs/release-notes/$Tag.md" }
if ($Out -ne "-" -and (Test-Path -LiteralPath $Out) -and -not $Force) { throw "$Out is already there (edited, perhaps): -Force replaces it" }

function Invoke-Git { # write '--' in quotes: PowerShell swallows a bare one
    $output = & git -C $Repo @args
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed" }
    $output
}

git -C $Repo rev-parse -q --verify "refs/tags/$Tag" | Out-Null
$to = if ($LASTEXITCODE -eq 0) { "refs/tags/$Tag" } else { "HEAD" }
if (-not $From) {
    $exclude = if ($beta) { @("--exclude", $Tag) } else { @("--exclude", $Tag, "--exclude", "v*-*") }
    $From = git -C $Repo describe --tags --abbrev=0 --match "v[0-9]*" @exclude $to 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $From) { throw "no earlier version tag to compare with: pass -From" }
}

# ---- content: what the game's own files say

$base = "game/content/base"
$kinds = [ordered]@{
    weapons = "Weapons"; fusions = "Fusions"; items = "Items"; serums = "Serums"; implants = "Implants"; characters = "Characters"
    enemies = "Enemies and bosses"; "elite-traits" = "Elite traits"; waves = "Waves"; arenas = "Arenas"; biomes = "Biomes"
    features = "Arena features"; strains = "Strains"; challenges = "Challenges"; difficulties = "Difficulty steps"
}
$folders = @("weapons", "items", "mutations", "characters", "enemies", "elite-traits", "waves", "arenas", "biomes", "features", "strains", "challenges")
$paths = @($folders | ForEach-Object { "$base/$_" }) + "$base/registries/difficulties.json"
# Words for developers, or that say nothing about play.
$ignored = @("notes", "tags", "glyph", "id", "display", "description", "short", "rule", "order", "fusesWith")
# Their numbers mean nothing to a player: the draft only names them.
$namesOnly = @("waves", "arenas", "biomes", "features", "strains")

function Read-Json([string]$ref, [string]$path) {
    $text = (git -C $Repo show "${ref}:$path" 2>$null) -join "`n"
    if ($LASTEXITCODE -ne 0 -or -not $text) { return $null }
    try { $text | ConvertFrom-Json -AsHashtable -Depth 64 } catch { $null }
}

# Every piece in a file, by ID (a registry holds several).
function Get-Pieces([string]$ref, [string]$path) {
    $pieces = @{}
    $json = Read-Json $ref $path
    if ($json -isnot [System.Collections.IDictionary]) { return $pieces }
    $list = if ($path.EndsWith("/difficulties.json")) { $json["difficulties"] } else { @(, $json) }
    foreach ($p in $list) { if ($p["id"] -and $p["display"] -and -not $p["part"]) { $pieces[$p["id"]] = $p } } # part: half of another weapon
    $pieces
}

# "stats.attacksPerSecond" -> "attacks per second"; a modifier's number is named after its stat.
function Get-Label([string]$key) { ($key -creplace '([a-z0-9])([A-Z])', '$1 $2' -replace '-', ' ').ToLowerInvariant() }
function Get-Leaves($node, [string]$path, [string]$label, $into) {
    if ($node -is [System.Collections.IDictionary]) {
        foreach ($k in $node.Keys) {
            if ($k -in $ignored) { continue }
            $name = if ($k -eq "value" -and $node["stat"]) { Get-Label ($node["stat"] -replace '^stat/', '') } else { Get-Label $k }
            Get-Leaves $node[$k] "$path.$k" $name $into
        }
    }
    elseif ($node -is [System.Collections.IList] -and $node.Count -and -not @($node | Where-Object { -not (Test-Number $_) })) {
        $into[$path] = @{ Label = $label; Value = @($node | ForEach-Object { Format-Number $_ }) -join "/" } # one number per player count, say
    }
    elseif ($node -is [System.Collections.IList]) { for ($i = 0; $i -lt $node.Count; $i++) { Get-Leaves $node[$i] "$path.$i" $label $into } }
    elseif (Test-Number $node) { $into[$path] = @{ Label = $label; Value = Format-Number $node } }
    else { $into[$path] = @{ Label = ""; Value = $node } } # words: IDs and switches, nothing to quote
}
function Get-Text($piece) { foreach ($k in "rule", "description", "short") { if ($piece[$k]) { return [string]$piece[$k] } }; "" }
function Format-Number($n) { ([double]$n).ToString("0.###", [cultureinfo]::InvariantCulture) }
function Test-Number($n) { $n -is [ValueType] -and $n -isnot [bool] }

# What changed in a piece: $null = nothing a player could notice, "" = something, but no text or number to quote.
function Get-Change($old, $new) {
    $parts = @()
    if ($old["display"] -cne $new["display"]) { $parts += "was called $($old["display"])" }
    if ((Get-Text $old) -cne (Get-Text $new)) { $parts += "$(Get-Text $new) (was: $(Get-Text $old))" }
    $a = [ordered]@{}; $b = [ordered]@{}
    Get-Leaves $old "" "" $a; Get-Leaves $new "" "" $b
    $numbers = @(); $other = $false
    foreach ($k in @(@($a.Keys) + @($b.Keys) | Select-Object -Unique)) {
        $x = $a[$k]?.Value; $y = $b[$k]?.Value
        if ($x -ceq $y) { continue }
        if ($a[$k]?.Label -and $b[$k]?.Label) { $numbers += "$($b[$k].Label) $x → $y" } else { $other = $true }
    }
    if ($numbers.Count -gt 6) { $numbers = @($numbers[0..5]) + "and $($numbers.Count - 6) more" }
    if ($numbers) { $parts += $numbers -join ", " }
    if ($parts) { $parts -join "; " } elseif ($other) { "" } else { $null }
}

$changed = @(Invoke-Git diff --no-renames --name-only $From $to '--' @paths | Where-Object { $_ -like "*.json" })
# CI's checkout has no old file contents: this one diff fetches them together instead of one by one.
if ($changed) { Invoke-Git diff --no-renames $From $to '--' @paths | Out-Null }
$results = @(Invoke-Git ls-tree -r --name-only $to '--' "$base/recipes" | ForEach-Object { (Read-Json $to $_)?["result"] })
$new = @(); $edits = @(); $gone = @()
foreach ($path in $changed) {
    $before = Get-Pieces $From $path; $after = Get-Pieces $to $path
    $folder = ($path.Substring($base.Length + 1) -split "/")[0]
    foreach ($id in @(@($before.Keys) + @($after.Keys) | Sort-Object -Unique)) {
        $o = $before[$id]; $n = $after[$id]; $piece = $n ?? $o
        $kind = switch ($folder) {
            "registries" { "difficulties" }
            "mutations" { $piece["kind"] -eq "implant" ? "implants" : "serums" }
            "weapons" { ($id -in $results -or "tier:evolved" -in $piece["tags"]) ? "fusions" : "weapons" }
            default { $folder }
        }
        $name = $piece["display"]
        if (-not $o) { $text = Get-Text $n; $new += @{ Kind = $kind; Name = $name; Line = "- **$name**" + $(if ($text) { ": $text" }) } }
        elseif (-not $n) { $gone += @{ Kind = $kind; Name = $name; Line = "- **$name**" } }
        elseif ($null -ne ($what = Get-Change $o $n)) {
            $edits += @{ Kind = $kind; Name = $name; Line = $(if ($what -and $kind -notin $namesOnly) { "- **$name**: $what" }) }
        }
    }
}

# ---- everything else: commit titles, without the ones a player can't notice

$played = @("game/content", "game/client", "game/ui", "game/sim/Evolve.Core")
$unseen = @("Bots", "Balance", "Telemetry", "Replay", "Debug") | ForEach-Object { ":(exclude)game/sim/Evolve.Core/$_" }
$titles = @(Invoke-Git log --no-merges --reverse "--format=%s" "$From..$to" '--' @played @unseen |
    Where-Object { $_ -notmatch '^(Docs?|Reports?|Briefs?|Design|Trailer|Tests?|CI)\b.*:' } |
    ForEach-Object { ($_ -replace '\s*\([^()]*\b(Q-\d+|Issue \d+|batch \d+)[^()]*\)', '' -replace '[,;:]?\s*\bQ-\d+( to Q-\d+)?( decided)?', '').Trim() } |
    Where-Object { $_ } | Select-Object -Unique)

# ---- the draft

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add("*Draft: everything since $From. Edit it, then delete this line.*")
function Add-Section([string]$title, $entries) {
    if (-not $entries) { return }
    $lines.Add(""); $lines.Add("## $title")
    foreach ($kind in $kinds.Keys) {
        $of = @($entries | Where-Object { $_.Kind -eq $kind } | Sort-Object { $_.Name })
        if ($of) {
            $lines.Add(""); $lines.Add("**$($kinds[$kind])**"); $lines.Add(""); 
            $of | Where-Object { $_.Line } | ForEach-Object { $lines.Add($_.Line) }
            $named = @($of | Where-Object { -not $_.Line } | ForEach-Object { $_.Name } | Select-Object -Unique)
            if ($named) { $lines.Add("- Adjusted (say how, or cut): $($named -join ', ')") }
        }
    }
}
Add-Section "New" $new
Add-Section "Changed" $edits
Add-Section "Removed" $gone
if ($titles) {
    $lines.Add(""); $lines.Add("## Also in this version"); $lines.Add("")
    $titles | ForEach-Object { $lines.Add("- $_") }
}
if ($lines.Count -eq 1) { $lines.Add(""); $lines.Add("Nothing a player would notice.") }

if ($Out -eq "-") { $lines; exit 0 }
New-Item -ItemType Directory -Force (Split-Path ([System.IO.Path]::GetFullPath($Out, $PWD.Path)) -Parent) | Out-Null
$lines | Out-File -LiteralPath $Out -Encoding utf8
Write-Host "draft since ${From}: $Out ($($new.Count) new, $($edits.Count) changed, $($gone.Count) removed, $($titles.Count) other)"
exit 0
