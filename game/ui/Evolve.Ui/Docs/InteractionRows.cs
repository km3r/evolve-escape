using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>What one generator run produced: the file text, its row count, the Checks list and hard errors.</summary>
public sealed record InteractionRowsResult(string Text, int RowCount, IReadOnlyList<string> Checks, IReadOnlyList<string> Errors);

/// <summary>
/// The per-content rows generator (N1 Issue 12; spec <c>docs/design/interactions.md</c> §12.1). Reads every content
/// file with an <c>id</c> in the packs (in load order), the §12.2 tag → rules table and the §12.3+ hand-note tables
/// (any table in §12 whose first header is <c>ID</c>), and writes <c>docs/design/interactions-rows.md</c>: one table per
/// kind, rows sorted by ID, deterministic (no timestamps, LF, UTF-8), so <c>--check</c> is a plain text compare.
/// </summary>
public static partial class InteractionRows
{
    /// <summary>Bump when the output format changes (it changes every row, so the committed file must be regenerated).</summary>
    public const int Version = 1;
    public const string Command = "evolve-runner interactions-rows";
    public const string FileName = "interactions-rows.md";

    private const string SpecTagsHeader = "Spec tags (+ data)";
    private static readonly string[] SkipFolders = ["registries", "presentation"];
    private static readonly JsonDocumentOptions JsonOptions = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>The kinds §12.1 names, in its order. Any other kind whose items carry own tags gets a table after these.</summary>
    private static readonly (string Prefix, string Title, bool? Evolved)[] Kinds =
    [
        ("weapon", "Weapons", false), ("weapon", "Evolved weapons", true), ("strain", "Strains", null),
        ("mutation", "Mutations", null), ("item", "Items", null), ("character", "Characters", null),
        ("enemy", "Enemies", null), ("elite-trait", "Elite traits", null),
    ];

    /// <summary>Kinds that are joins or plumbing, never rows (recipes feed the Evolved parents).</summary>
    private static readonly HashSet<string> NotRows = new(StringComparer.Ordinal) { "recipe" };

    /// <summary>§12.1 "Data fields shown": JSON path (objects dotted, arrays as <c>[]</c>) → label (null = the path).</summary>
    private static readonly (Regex Path, string? Label)[] KeyFields =
    [
        (new(@"^stats\.procCoefficient$"), "procCoefficient"),
        (new(@"^(stats\.)?statusStacks$"), "statusStacks"),
        (new(@"^(stats\.)?statusEvery$"), "statusEvery"),
        (new(@"(^|\.)cap$"), "cap"),
        (new(@"(^|\.)deployableCap$"), "deployableCap"),
        (new(@"(^|\.)atCap$"), "atCap"),
        (new(@"(^|\.)maxActiveTargets$"), "maxActiveTargets"),
        (new(@"(^|\.)effects\[\]\.cooldownFrames$"), "cooldownFrames"),
        (new(@"(^|\.)effects\[\]\.cooldownPerWeapon$"), "cooldownPerWeapon"),
        (new(@"^canReact$"), "canReact"),
        (new(@"(^|\.)do\[\]\.react$"), "react"),
        (new(@"^(inShop|autoPart|hitElement|elementCycle|fusesWith|exclusive|exclusiveTo|offerWeight|unique|rarity)$"), null),
        (new(@"^resist\.[^.\[]+$"), null),
        (new(@"^stats\.armor$"), "armor"),
        (new(@"^behaviours\[\]\.params\.kind$"), "attack"),
        (new(@"(^|\.)targeted$"), "targeted"),
    ];

    private sealed class Item
    {
        public required string Id;
        public required string Prefix;
        public required JsonElement Root;
        public string Display = "—";
        public readonly List<string> Own = [];
        public readonly List<string> Reads = [];
        public readonly HashSet<string> ReadTags = new(StringComparer.Ordinal);
        public readonly List<(string Label, string Value)> Key = [];
        public readonly HashSet<string> Fields = new(StringComparer.Ordinal);
        public readonly List<string> Effects = []; // verbs, for the Evolved effect:status check
        public string Spec = "—";
        public Item? Part;
        public bool IsPart;
    }

    private sealed record RuleRow(List<(bool Field, string Text)> Patterns, List<string> Refs);

    private sealed class HandNote
    {
        public readonly List<string> Cells = [];
        public readonly HashSet<string> SpecTags = new(StringComparer.Ordinal);
        public bool HasSpecTags;
    }

    /// <summary>Generate the file text. <paramref name="packs"/> in load order (base first); <paramref name="tags"/> = the closed list.</summary>
    public static InteractionRowsResult Generate(string contentRoot, IEnumerable<string> packs, ISet<string> tags, string interactionsMarkdown)
    {
        var errors = new List<string>();
        var checks = new List<string>();
        Dictionary<string, Item> items = LoadItems(contentRoot, packs, tags, errors);

        // Joins: recipes (Evolved parents) and part weapons (autoPart folds into the parent).
        var parents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (Item r in items.Values.Where(i => i.Prefix == "recipe").OrderBy(i => i.Id, StringComparer.Ordinal))
            if (Str(r.Root, "result") is string result)
                parents.TryAdd(result, Strings(r.Root, "parents").ToList());
        foreach (Item i in items.Values.OrderBy(i => i.Id, StringComparer.Ordinal))
            if (Str(i.Root, "autoPart") is string part && items.TryGetValue(part, out Item? p) && p != i)
            {
                i.Part = p;
                p.IsPart = true;
            }

        (List<RuleRow> rules, Dictionary<string, HandNote> notes, List<string> docErrors) = ParseDoc(interactionsMarkdown, tags);
        errors.AddRange(docErrors);

        // Tables: §12.1's kinds in order, then any other kind with own tags, alphabetically.
        var rowItems = items.Values.Where(i => !i.IsPart && !NotRows.Contains(i.Prefix)).ToList();
        bool IsEvolved(Item i) => OwnWithPart(i).Contains("tier:evolved") || parents.ContainsKey(i.Id);
        var tables = new List<(string Title, List<Item> Rows)>();
        foreach (var (prefix, title, evolved) in Kinds)
            tables.Add((title, rowItems.Where(i => i.Prefix == prefix && (evolved == null || IsEvolved(i) == evolved)).ToList()));
        var known = Kinds.Select(k => k.Prefix).ToHashSet(StringComparer.Ordinal);
        foreach (var g in rowItems.Where(i => !known.Contains(i.Prefix)).GroupBy(i => i.Prefix).OrderBy(g => g.Key, StringComparer.Ordinal))
            if (g.Any(i => i.Own.Count > 0))
                tables.Add((Title(g.Key), g.ToList()));

        var body = new StringBuilder();
        var noNote = new List<string>();
        int rowCount = tables.Sum(t => t.Rows.Count);
        body.Append($"{rowCount} rows from pack(s) {string.Join(", ", packs)}. Part weapons (`autoPart`) fold into their parent's row. Cells: tags and IDs in backticks; `—` = none.\n");
        foreach (var (title, rows) in tables)
        {
            if (rows.Count == 0) continue;
            body.Append($"\n## {title} ({rows.Count})\n\n");
            body.Append("| ID | Name | Own tags | Fires on / reads | Key data | Rules that apply | Hand notes | Spec |\n");
            body.Append("|---|---|---|---|---|---|---|---|\n");
            foreach (Item i in rows.OrderBy(i => i.Id, StringComparer.Ordinal))
            {
                List<string> own = OwnWithPart(i);
                var reads = new List<string>(i.Reads);
                var key = new List<(string Label, string Value)>(i.Key);
                var fields = new HashSet<string>(i.Fields, StringComparer.Ordinal);
                var readTags = new HashSet<string>(i.ReadTags, StringComparer.Ordinal);
                var verbs = new List<string>(i.Effects);
                if (i.Part is Item part)
                {
                    reads.AddRange(part.Reads.Select(r => $"part: {r}"));
                    key.AddRange(part.Key.Where(k => !i.Key.Contains(k)).Select(k => ($"part {k.Label}", k.Value)));
                    fields.UnionWith(part.Fields);
                    readTags.UnionWith(part.ReadTags);
                    verbs.AddRange(part.Effects);
                }
                if (IsEvolved(i))
                {
                    var extras = new List<(string, string)>();
                    if (parents.TryGetValue(i.Id, out List<string>? ps)) extras.Add(("parents", string.Join(" + ", ps.Select(Code))));
                    int Count(string ns) => own.Count(t => t.StartsWith(ns + ":", StringComparison.Ordinal));
                    (int f, int d, int e, int m) = (Count("family"), Count("delivery"), Count("element"), Count("mode"));
                    extras.Add(("budget", $"{f}·{d}·{e}·{m}"));
                    key.InsertRange(0, extras);
                    if (f > 2 || d > 2 || e > 2 || m > 1)
                        checks.Add($"`{i.Id}`: tag budget {f}·{d}·{e}·{m} (family·delivery·element·mode) is over §5.2 (max 2·2·2·1)");
                    if (own.Contains("effect:status") && !verbs.Contains("verb/apply-status"))
                        checks.Add($"`{i.Id}`: `effect:status` without a `verb/apply-status` (§5.2)");
                }
                var lookup = new HashSet<string>(own, StringComparer.Ordinal);
                lookup.UnionWith(readTags);
                List<string> refs = Rules(rules, lookup, fields);

                string handCell;
                if (notes.TryGetValue(i.Id, out HandNote? note))
                {
                    handCell = note.Cells.Count > 0 ? string.Join("<br>", note.Cells) : "—";
                    if (note.HasSpecTags)
                    {
                        var dataOnly = own.Where(t => !note.SpecTags.Contains(t)).ToList();
                        var specOnly = note.SpecTags.Where(t => !lookup.Contains(t)).Order(StringComparer.Ordinal).ToList();
                        if (dataOnly.Count + specOnly.Count > 0)
                        {
                            var parts = new List<string>();
                            if (dataOnly.Count > 0) parts.Add("data has " + string.Join(" ", dataOnly.Select(Code)));
                            if (specOnly.Count > 0) parts.Add("spec has " + string.Join(" ", specOnly.Select(Code)));
                            checks.Add($"`{i.Id}`: spec tags differ from data ({string.Join("; ", parts)})");
                        }
                    }
                }
                else
                {
                    handCell = "TBD: no hand note";
                    noNote.Add(i.Id);
                }

                string[] cells =
                [
                    Code(i.Id), Esc(i.Display),
                    own.Count > 0 ? string.Join(" ", own.Select(Code)) : "—",
                    reads.Count > 0 ? string.Join("<br>", reads.Select(Esc)) : "—",
                    key.Count > 0 ? string.Join(" · ", key.Select(k => Esc($"{k.Label} {k.Value}"))) : "—",
                    refs.Count > 0 ? string.Join(", ", refs) : "—",
                    handCell,
                    i.Spec,
                ];
                body.Append("| ").Append(string.Join(" | ", cells)).Append(" |\n");
            }
        }

        // Checks that aren't about one row.
        var dataIds = new HashSet<string>(items.Keys, StringComparer.Ordinal);
        foreach (string id in notes.Keys.Where(id => !dataIds.Contains(id)).Order(StringComparer.Ordinal))
            checks.Add($"hand note `{id}` has no content with that ID");
        foreach (string id in notes.Keys.Where(id => items.TryGetValue(id, out Item? it) && (it.IsPart || NotRows.Contains(it.Prefix))).Order(StringComparer.Ordinal))
            checks.Add($"hand note `{id}` is a part or a join, not a row (part weapons fold into their parent)");
        foreach (string tag in tags.Order(StringComparer.Ordinal))
            if (!rules.Any(r => r.Patterns.Any(p => !p.Field && Matches(p.Text, tag))))
                checks.Add($"tag `{tag}` has no row in §12.2 (tag → rules)");
        if (noNote.Count > 0)
            checks.Insert(0, $"no hand note ({noNote.Count}; TBD: systems-designer): {string.Join(", ", noNote.Select(Code))}");

        body.Append("\n## Checks\n\n");
        if (checks.Count == 0) body.Append("None.\n");
        foreach (string c in checks) body.Append("- ").Append(c).Append('\n');

        string bodyText = body.ToString();
        var text = new StringBuilder();
        text.Append("# Interactions: per-content rows (GENERATED)\n\n");
        text.Append($"Status: Generated · Owner: systems-designer (through the generator) · Generator: `{Command}` v{Version} · Content hash: `{Hash(bodyText)}`\n\n");
        text.Append($"> **Do not edit:** generated from `game/content/*/` and `docs/design/interactions.md` §12 by `{Command}`; edit the data or the hand notes instead, then regenerate. `{Command} --check` (a `check.ps1` step) fails while this file is out of date.\n");
        text.Append("> Spec (inputs, columns, checks): `interactions.md` §12.1. Tag → rules lookup: §12.2. Hand notes: the `ID` tables in §12.\n\n");
        text.Append(bodyText);
        return new InteractionRowsResult(text.ToString(), rowCount, checks, errors);
    }

    /// <summary>Generate from a loaded content set and the doc on disk.</summary>
    public static InteractionRowsResult Generate(string contentRoot, ContentSet content, string interactionsMarkdown) =>
        Generate(contentRoot, content.Packs, TagSet(content.Tags), interactionsMarkdown);

    public static HashSet<string> TagSet(TagRegistry tags)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (string ns in tags.Namespaces)
            foreach (string v in tags.Values(ns)) set.Add($"{ns}:{v}");
        return set;
    }

    /// <summary>True when the file on disk equals the generated text (line endings ignored: git may check out CRLF).</summary>
    public static bool IsCurrent(string path, string generated) =>
        File.Exists(path) && File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n") == generated;

    /// <summary>Write UTF-8 without a BOM, LF line endings.</summary>
    public static void Write(string path, string generated) =>
        File.WriteAllText(path, generated.Replace("\r\n", "\n"), new UTF8Encoding(false));

    // ------------------------------------------------------------------ content

    private static Dictionary<string, Item> LoadItems(string root, IEnumerable<string> packs, ISet<string> tags, List<string> errors)
    {
        var items = new Dictionary<string, Item>(StringComparer.Ordinal);
        foreach (string pack in packs)
        {
            string packDir = Path.Combine(root, pack);
            if (!Directory.Exists(packDir)) continue;
            foreach (string folder in Directory.GetDirectories(packDir).OrderBy(d => d, StringComparer.Ordinal))
            {
                if (SkipFolders.Contains(Path.GetFileName(folder))) continue;
                foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                {
                    JsonElement rootEl;
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(file), JsonOptions);
                        rootEl = doc.RootElement.Clone();
                    }
                    catch (JsonException ex)
                    {
                        errors.Add($"{Path.GetRelativePath(root, file).Replace('\\', '/')}: {ex.Message}");
                        continue;
                    }
                    if (rootEl.ValueKind != JsonValueKind.Object || Str(rootEl, "id") is not string id || !id.Contains('/')) continue;
                    var item = new Item { Id = id, Prefix = id[..id.IndexOf('/')], Root = rootEl };
                    Read(item, tags);
                    items[id] = item; // a later pack replaces an earlier one's item
                }
            }
        }
        return items;
    }

    private static void Read(Item i, ISet<string> tags)
    {
        JsonElement r = i.Root;
        if (Str(r, "display") is string display) i.Display = display;

        // Own tags (§12.1): tags[], the strain `tag`, the mutation `kind`/`strain`/`slot` fields, implied enemy:elite.
        void Own(string t) { if (!i.Own.Contains(t)) i.Own.Add(t); }
        foreach (string t in Strings(r, "tags")) Own(t);
        if (i.Prefix == "mutation" && Str(r, "kind") is string kind && tags.Contains($"mutation:{kind}")) Own($"mutation:{kind}");
        foreach (string f in new[] { "tag", "strain", "slot" })
            if (Str(r, f) is string t && tags.Contains(t)) Own(t);
        if (i.Prefix == "elite-trait" && tags.Contains("enemy:elite")) Own("enemy:elite");

        // Fires on / reads.
        foreach (JsonElement e in Arr(r, "effects")) i.Reads.Add(Effect(e, i));
        foreach (JsonElement m in Arr(r, "modifiers")) i.Reads.Add(Modifier(m));
        foreach (JsonElement m in Arr(r, "countModifiers")) i.Reads.Add(Modifier(m));
        if (r.TryGetProperty("aura", out JsonElement aura) && aura.ValueKind == JsonValueKind.Object) i.Reads.Add("aura " + Value(aura));
        if (Str(r, "role") is string role) i.Reads.Add("role " + Code(role));
        if (Strings(r, "startingWeapons").ToList() is { Count: > 0 } starts) i.Reads.Add("starts " + string.Join(", ", starts.Select(Code)));
        if (Str(r, "elementFill") is string fill) i.Reads.Add("fills " + Code(fill));
        if (r.TryGetProperty("mechanic", out JsonElement mech) && Str(mech, "use") is string use) i.Reads.Add("mechanic " + Code(use));
        if (Strings(r, "strainLean").ToList() is { Count: > 0 } lean) i.Reads.Add("leans " + string.Join(", ", lean.Select(Code)));
        foreach (JsonElement set in Arr(r, "sets"))
        {
            var parts = Arr(set, "modifiers").Select(Modifier).Concat(Arr(set, "effects").Select(e => Effect(e, i))).ToList();
            string count = set.TryGetProperty("count", out JsonElement c) ? c.GetRawText() : "?";
            i.Reads.Add($"{count}-set: {(parts.Count > 0 ? string.Join("; ", parts) : "—")}");
        }
        foreach (string f in new[] { "effects", "modifiers", "countModifiers", "aura", "sets", "strainLean", "elementFill" })
            if (r.TryGetProperty(f, out JsonElement sub)) CollectTags(sub, tags, i.ReadTags);

        // Key data.
        foreach ((string path, JsonElement leaf) in Leaves(r, ""))
        {
            string? label = null;
            foreach ((Regex rx, string? l) in KeyFields)
                if (rx.IsMatch(path)) { label = l ?? path; break; }
            if (label == null && i.Prefix == "elite-trait" && leaf.ValueKind == JsonValueKind.Number) label = path.Replace("[]", "");
            if (label == null) continue;
            var entry = (label, Value(leaf));
            if (!i.Key.Contains(entry)) i.Key.Add(entry);
            i.Fields.Add(label);
        }

        i.Spec = SpecPath(Str(r, "notes"));
    }

    private static string Effect(JsonElement e, Item owner)
    {
        var sb = new StringBuilder(Code(Str(e, "on") ?? "?"));
        if (e.TryGetProperty("if", out JsonElement cond) && cond.ValueKind == JsonValueKind.Object) sb.Append(" if ").Append(Value(cond));
        var dos = Arr(e, "do").Select(d =>
        {
            string verb = Str(d, "verb") ?? "?";
            owner.Effects.Add(verb);
            var parts = new List<string> { Code(verb) };
            foreach (JsonProperty p in d.EnumerateObject())
            {
                if (p.Name == "verb") continue;
                if (p.Value.ValueKind == JsonValueKind.String && IdLike(p.Value.GetString()!)) parts.Add(Code(p.Value.GetString()!));
                else if (p.Value.ValueKind == JsonValueKind.Array && p.Value.EnumerateArray().All(v => v.ValueKind == JsonValueKind.String && IdLike(v.GetString()!)))
                    parts.AddRange(p.Value.EnumerateArray().Select(v => Code(v.GetString()!)));
            }
            return string.Join(" ", parts);
        }).ToList();
        if (dos.Count > 0) sb.Append(" → ").Append(string.Join(", ", dos));
        return sb.ToString();
    }

    private static string Modifier(JsonElement m)
    {
        var sb = new StringBuilder(Code(Str(m, "stat") ?? "?"));
        if (Str(m, "op") is string op) sb.Append(' ').Append(op);
        if (Str(m, "count") is string count) sb.Append(" per ").Append(Code(count));
        if (m.TryGetProperty("filter", out JsonElement filter)) sb.Append(" filter ").Append(Value(filter));
        if (m.TryGetProperty("when", out JsonElement when)) sb.Append(" when ").Append(Value(when));
        return sb.ToString();
    }

    /// <summary>A compact, deterministic rendering of a JSON value for a table cell.</summary>
    private static string Value(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => IdLike(v.GetString()!) ? Code(v.GetString()!) : v.GetString()!,
        JsonValueKind.Number => v.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Array => string.Join(", ", v.EnumerateArray().Select(Value)),
        JsonValueKind.Object => string.Join(", ", v.EnumerateObject().Select(p => p.Name switch
        {
            "all" => Value(p.Value),
            "any" => "any of " + Value(p.Value),
            "none" => "none of " + Value(p.Value),
            _ when p.Value.ValueKind == JsonValueKind.True => p.Name,
            _ when p.Value.ValueKind == JsonValueKind.False => "not " + p.Name,
            _ => $"{p.Name} {Value(p.Value)}",
        })),
        _ => "—",
    };

    /// <summary>Leaf values by path; an array of primitives is one leaf (fusesWith, elementCycle).</summary>
    private static IEnumerable<(string Path, JsonElement Leaf)> Leaves(JsonElement e, string path)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty p in e.EnumerateObject())
                foreach (var leaf in Leaves(p.Value, path.Length == 0 ? p.Name : $"{path}.{p.Name}"))
                    yield return leaf;
        }
        else if (e.ValueKind == JsonValueKind.Array && e.EnumerateArray().Any(x => x.ValueKind is JsonValueKind.Object or JsonValueKind.Array))
        {
            foreach (JsonElement x in e.EnumerateArray())
                foreach (var leaf in Leaves(x, path + "[]"))
                    yield return leaf;
        }
        else yield return (path, e);
    }

    private static void CollectTags(JsonElement e, ISet<string> tags, HashSet<string> into)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String when tags.Contains(e.GetString()!): into.Add(e.GetString()!); break;
            case JsonValueKind.Array: foreach (JsonElement x in e.EnumerateArray()) CollectTags(x, tags, into); break;
            case JsonValueKind.Object: foreach (JsonProperty p in e.EnumerateObject()) CollectTags(p.Value, tags, into); break;
        }
    }

    // ------------------------------------------------------------------ the doc

    private static (List<RuleRow>, Dictionary<string, HandNote>, List<string>) ParseDoc(string markdown, ISet<string> tags)
    {
        var rules = new List<RuleRow>();
        var notes = new Dictionary<string, HandNote>(StringComparer.Ordinal);
        var errors = new List<string>();
        string[] lines = markdown.Replace("\r\n", "\n").Split('\n');
        int start = Array.FindIndex(lines, l => SectionRx().IsMatch(l));
        if (start < 0)
        {
            errors.Add("interactions.md: no \"## 12. Per-content rows\" section");
            return (rules, notes, errors);
        }
        int end = Array.FindIndex(lines, start + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        if (end < 0) end = lines.Length;
        bool sawRules = false;
        for (int i = start + 1; i < end; i++)
        {
            if (!lines[i].TrimStart().StartsWith('|')) continue;
            var table = new List<string[]>();
            for (; i < end && lines[i].TrimStart().StartsWith('|'); i++)
            {
                string[] cells = Cells(lines[i]);
                if (cells.All(c => c.Length == 0 || c.Trim(':', '-').Length == 0)) continue; // separator row
                table.Add(cells);
            }
            if (table.Count == 0) continue;
            string[] header = table[0];
            if (header[0] == "Tag or field")
            {
                sawRules = true;
                foreach (string[] row in table.Skip(1).Where(r => r.Length >= 2)) rules.Add(RuleRowFrom(row[0], row[1]));
            }
            else if (header[0] == "ID")
            {
                foreach (string[] row in table.Skip(1))
                {
                    var ids = BacktickRx().Matches(row[0]).Select(m => m.Groups[1].Value).ToList();
                    foreach (string id in ids)
                    {
                        HandNote note = notes.TryGetValue(id, out HandNote? n) ? n : notes[id] = new HandNote();
                        for (int c = 1; c < header.Length && c < row.Length; c++)
                        {
                            if (header[c] == SpecTagsHeader)
                            {
                                note.HasSpecTags = true;
                                foreach (Match m in BacktickRx().Matches(row[c]))
                                    if (tags.Contains(m.Groups[1].Value) && !NegatedRx().IsMatch(row[c][..m.Index]))
                                        note.SpecTags.Add(m.Groups[1].Value); // "no `effect:support`" names a tag it doesn't have
                            }
                            else if (row[c].Length > 0) note.Cells.Add($"**{header[c]}:** {row[c]}");
                        }
                    }
                }
            }
        }
        if (!sawRules) errors.Add("interactions.md §12: no \"Tag or field\" table (§12.2, tag → rules)");
        return (rules, notes, errors);
    }

    private static RuleRow RuleRowFrom(string first, string rulesCell)
    {
        bool field = first.TrimStart().StartsWith("field", StringComparison.OrdinalIgnoreCase);
        var patterns = new List<(bool, string)>();
        // `tier:1`–`tier:4` = every number between.
        foreach (Match m in RangeRx().Matches(first))
            for (int n = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); n <= int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture); n++)
                patterns.Add((field, $"{m.Groups[1].Value}:{n}"));
        foreach (Match m in BacktickRx().Matches(first)) patterns.Add((field, m.Groups[1].Value));
        var refs = SectionRefRx().Matches(rulesCell).Select(m => m.Value).Distinct().ToList();
        return new RuleRow(patterns, refs);
    }

    private static List<string> Rules(List<RuleRow> rules, HashSet<string> tags, HashSet<string> fields)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);
        foreach (RuleRow r in rules)
            if (r.Patterns.Any(p => p.Field ? fields.Any(f => Matches(p.Text, f)) : tags.Any(t => Matches(p.Text, t))))
                refs.UnionWith(r.Refs);
        return refs.OrderBy(s => s, Comparer<string>.Create(CompareKeys)).ThenBy(s => s, StringComparer.Ordinal).ToList();
    }

    private static bool Matches(string pattern, string value) =>
        pattern.EndsWith('*') ? value.StartsWith(pattern[..^1], StringComparison.Ordinal) : pattern == value;

    private static int CompareKeys(string a, string b)
    {
        int[] Nums(string s) => SectionNumRx().Match(s).Groups[1].Value.Split('.').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        int[] x = Nums(a), y = Nums(b);
        for (int k = 0; k < Math.Min(x.Length, y.Length); k++)
            if (x[k] != y[k]) return x[k].CompareTo(y[k]);
        return x.Length.CompareTo(y.Length);
    }

    /// <summary>Split a markdown table row on unescaped pipes; cells trimmed, escapes kept (they go back into a table).</summary>
    private static string[] Cells(string line)
    {
        string s = line.Trim();
        if (s.StartsWith('|')) s = s[1..];
        if (s.EndsWith('|') && !s.EndsWith("\\|", StringComparison.Ordinal)) s = s[..^1];
        var cells = new List<string>();
        var cur = new StringBuilder();
        for (int k = 0; k < s.Length; k++)
        {
            if (s[k] == '\\' && k + 1 < s.Length && s[k + 1] == '|') { cur.Append("\\|"); k++; }
            else if (s[k] == '|') { cells.Add(cur.ToString().Trim()); cur.Clear(); }
            else cur.Append(s[k]);
        }
        cells.Add(cur.ToString().Trim());
        return cells.ToArray();
    }

    // ------------------------------------------------------------------ helpers

    private static List<string> OwnWithPart(Item i) =>
        i.Part == null ? i.Own : i.Own.Concat(i.Part.Own.Where(t => !i.Own.Contains(t))).ToList();

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static IEnumerable<JsonElement> Arr(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

    private static IEnumerable<string> Strings(JsonElement e, string name) =>
        Arr(e, name).Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!);

    private static bool IdLike(string s) => s.Length > 0 && !s.Contains(' ') && (s.Contains('/') || s.Contains(':'));

    private static string Code(string s) => $"`{s}`";

    private static string Esc(string s) => s.Replace("\r", "").Replace("\n", " ").Replace("|", "\\|");

    private static string Title(string prefix) =>
        char.ToUpperInvariant(prefix[0]) + prefix[1..].Replace('-', ' ') + "s";

    private static string SpecPath(string? notes)
    {
        if (notes == null) return "—";
        Match m = SpecRx().Match(notes);
        if (!m.Success) m = SpecFallbackRx().Match(notes);
        return m.Success ? Code(m.Groups[1].Value) : "—";
    }

    /// <summary>FNV-1a 64 of the generated body: changes exactly when a row or a check changes.</summary>
    private static string Hash(string text)
    {
        ulong h = 14695981039346656037UL;
        foreach (byte b in Encoding.UTF8.GetBytes(text))
            unchecked { h = (h ^ b) * 1099511628211UL; }
        return h.ToString("X16", CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"^##\s+(12\.|.*per-content rows)", RegexOptions.IgnoreCase)]
    private static partial Regex SectionRx();

    [GeneratedRegex(@"\b(no|not)\s+$")]
    private static partial Regex NegatedRx();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex BacktickRx();

    [GeneratedRegex(@"`([a-z][a-z0-9-]*):(\d+)`\s*[–-]\s*`\1:(\d+)`")]
    private static partial Regex RangeRx();

    [GeneratedRegex(@"§\d+(\.\d+)*( step \d+)?")]
    private static partial Regex SectionRefRx();

    [GeneratedRegex(@"^§(\d+(?:\.\d+)*)")]
    private static partial Regex SectionNumRx();

    [GeneratedRegex(@"Spec:\s*(docs/[^\s,;()]+?\.md)")]
    private static partial Regex SpecRx();

    [GeneratedRegex(@"(docs/design/content/[^\s,;()]+?\.md)")]
    private static partial Regex SpecFallbackRx();
}
