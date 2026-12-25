using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>
/// <c>registries/tags.json</c> ↔ <c>docs/design/interactions.md</c> §1 (N1 Issue 11; CLAUDE.md rule 4: every tag is
/// registered in the doc before content uses it). A tag in the data that the doc's closed list doesn't have is an error;
/// a documented tag the data lacks is a warning. Known gaps waiting on the doc's owner go in
/// <c>game/tools/lint-allow.json</c> (<c>tagsDoc</c>, each with a reason) and print as warnings instead.
/// </summary>
public static partial class TagDocLint
{
    public const string DocName = "docs/design/interactions.md";
    private const string TagsFile = "registries/tags.json";

    /// <summary>
    /// The <c>namespace:value</c> tags in the first table under the "Tag registry" heading (§1). A row whose first cell is
    /// <c>`ns:`</c> starts a namespace; rows with an empty first cell continue it; values are the backticked words of the
    /// second cell.
    /// </summary>
    public static HashSet<string> DocumentedTags(string markdown)
    {
        var tags = new HashSet<string>(StringComparer.Ordinal);
        string[] lines = markdown.Replace("\r\n", "\n").Split('\n');
        int i = Array.FindIndex(lines, l => HeadingRx().IsMatch(l));
        if (i < 0) return tags;
        while (++i < lines.Length && !lines[i].TrimStart().StartsWith('|'))
            if (lines[i].StartsWith("## ", StringComparison.Ordinal)) return tags; // next section, no table
        string? ns = null;
        for (; i < lines.Length && lines[i].TrimStart().StartsWith('|'); i++)
        {
            string[] cells = lines[i].Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length < 2 || cells[0].StartsWith("---", StringComparison.Ordinal)) continue;
            if (NamespaceRx().Match(cells[0]) is { Success: true } m) ns = m.Groups[1].Value;
            else if (cells[0].Length > 0) { ns = null; continue; } // the header row, or a row that isn't a namespace
            if (ns == null) continue;
            foreach (Match v in ValueRx().Matches(cells[1])) tags.Add($"{ns}:{v.Groups[1].Value}");
        }
        return tags;
    }

    /// <summary>Allowed gaps: tag → reason, from <c>lint-allow.json</c> › <c>tagsDoc</c> (missing file = none).</summary>
    public static Dictionary<string, string> LoadAllowList(string? path, List<ValidationIssue> issues)
    {
        var allow = new Dictionary<string, string>(StringComparer.Ordinal);
        if (path == null || !File.Exists(path)) return allow;
        string name = Path.GetFileName(path);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("tagsDoc", out JsonElement list)) return allow;
            int i = 0;
            foreach (JsonElement row in list.EnumerateArray())
            {
                string? tag = row.TryGetProperty("tag", out JsonElement t) ? t.GetString() : null;
                string? reason = row.TryGetProperty("reason", out JsonElement r) ? r.GetString() : null;
                if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(reason))
                    issues.Add(new(Severity.Error, name, $"tagsDoc[{i}]", "each entry needs a \"tag\" and a \"reason\""));
                else allow[tag] = reason;
                i++;
            }
        }
        catch (JsonException ex) { issues.Add(new(Severity.Error, name, "$", ex.Message)); }
        return allow;
    }

    /// <summary>Compare the data's tags with the doc's closed list.</summary>
    public static List<ValidationIssue> Check(TagRegistry tags, string markdown, IReadOnlyDictionary<string, string> allow)
    {
        var issues = new List<ValidationIssue>();
        HashSet<string> documented = DocumentedTags(markdown);
        if (documented.Count == 0)
        {
            issues.Add(new(Severity.Error, DocName, "§1", "no tag table found under a \"Tag registry\" heading"));
            return issues;
        }
        var data = new HashSet<string>(StringComparer.Ordinal);
        foreach (string ns in tags.Namespaces)
            foreach (string v in tags.Values(ns)) data.Add($"{ns}:{v}");
        foreach (string tag in data.OrderBy(t => t, StringComparer.Ordinal))
        {
            if (documented.Contains(tag)) continue;
            if (allow.TryGetValue(tag, out string? reason))
                issues.Add(new(Severity.Warning, TagsFile, tag, $"not in {DocName} §1 (allowed in lint-allow.json: {reason})"));
            else
                issues.Add(new(Severity.Error, TagsFile, tag, $"not documented in {DocName} §1, the closed tag list (rule 4); the doc's owner adds it there first"));
        }
        foreach (string tag in documented.Where(t => !data.Contains(t)).OrderBy(t => t, StringComparer.Ordinal))
            issues.Add(new(Severity.Warning, DocName, tag, $"in §1 but not in {TagsFile}"));
        foreach (string tag in allow.Keys.Where(t => documented.Contains(t) || !data.Contains(t)).OrderBy(t => t, StringComparer.Ordinal))
            issues.Add(new(Severity.Warning, "lint-allow.json", $"tagsDoc.{tag}", "no longer needed; remove the entry"));
        return issues;
    }

    [GeneratedRegex(@"^##\s+.*tag registry", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingRx();

    [GeneratedRegex(@"^`([a-z][a-z0-9-]*):`$")]
    private static partial Regex NamespaceRx();

    [GeneratedRegex(@"`([a-z0-9][a-z0-9-]*)`")]
    private static partial Regex ValueRx();
}
