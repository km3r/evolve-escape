using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>
/// Every <c>presentation/&lt;kind&gt;/&lt;name&gt;.json</c> record (ADR-0003 §8) by content ID, from each pack in
/// <c>manifest.json</c> order; a later pack's entry replaces an earlier one (an add-on override). Parsing is strict
/// (N1 Issue 11): an unknown field, a wrong type or bad JSON is an <see cref="Issues"/> error in the content loader's
/// <c>file › field › message</c> form, and that file is skipped, so the client still draws greybox for it.
/// </summary>
public sealed class PresentationBook
{
    /// <summary>The records' JSON rules: camelCase names, unknown fields rejected (a typo must not silently do nothing).</summary>
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly Dictionary<string, PresentationEntry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    /// <summary>Parse problems (errors), one per bad file.</summary>
    public List<ValidationIssue> Issues { get; } = [];

    /// <summary>Read every <c>presentation/*/*.json</c> under each pack of the content folder.</summary>
    public static PresentationBook Load(string contentRoot)
    {
        var book = new PresentationBook();
        if (!Directory.Exists(contentRoot)) return book;
        string root = Path.GetFullPath(contentRoot);
        foreach (string pack in UiData.PackDirs(root))
        {
            string dir = Path.Combine(pack, "presentation");
            if (!Directory.Exists(dir)) continue;
            var seenInPack = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string kind in Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.Ordinal))
                foreach (string file in Directory.GetFiles(kind, "*.json").OrderBy(f => f, StringComparer.Ordinal))
                {
                    string rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                    PresentationEntry? e;
                    try { e = JsonSerializer.Deserialize<PresentationEntry>(File.ReadAllText(file), Json); }
                    catch (JsonException ex)
                    {
                        book.Issues.Add(new(Severity.Error, rel, ex.Path ?? "$", Clean(ex.Message)));
                        continue;
                    }
                    if (e == null) { book.Issues.Add(new(Severity.Error, rel, "$", "file is empty or null")); continue; }
                    if (seenInPack.TryGetValue(e.Id, out string? first))
                        book.Issues.Add(new(Severity.Error, rel, "id", $"'{e.Id}' is already defined in {first} (same pack; an override belongs in a later pack)"));
                    seenInPack[e.Id] = rel;
                    book.Add(e, rel);
                }
        }
        // Looks borrowed from another entry, once every pack is in (so a pack that restyles the Guard restyles its variant).
        foreach (PresentationEntry e in book.Entries.Where(e => e.Like != null).ToArray())
            if (book.Entry(e.Like!) is not { Like: null } of) book.Issues.Add(new(Severity.Error, book.FileOf(e.Id)!, "like", $"'{e.Like}' has no look of its own to borrow"));
            else book._entries[e.Id] = of with { Id = e.Id, Like = e.Like, Parts = e.Parts, Notes = e.Notes };
        foreach (PresentationEntry e in book.Entries)
            foreach (ModelPartDef p in e.Parts ?? [])
                if (p.At.Length != 3 || p.Size.Length != 3 || p.Turn.Length != 3 || p.Model == null && p.Shape is not ("box" or "cone" or "tube" or "ball"))
                    book.Issues.Add(new(Severity.Error, book.FileOf(e.Id)!, "parts", "shape box, cone, tube or ball (or a model); at, size and turn are [x, y, z]"));
        return book;
    }

    /// <summary>Add or replace an entry (<paramref name="file"/> is where it came from, for lint messages).</summary>
    public void Add(PresentationEntry entry, string file = "(code)")
    {
        _entries[entry.Id] = entry;
        _files[entry.Id] = file;
    }

    public PresentationEntry? Entry(string id) => _entries.GetValueOrDefault(id);

    /// <summary>The file an entry was read from (the last pack's, after overrides).</summary>
    public string? FileOf(string id) => _files.GetValueOrDefault(id);

    /// <summary>Every entry, by ID order.</summary>
    public IEnumerable<PresentationEntry> Entries => _entries.Values.OrderBy(e => e.Id, StringComparer.Ordinal);

    // System.Text.Json appends "Path: ... | LineNumber: ..."; the path is already in the field column (as ContentLoader does).
    private static string Clean(string message)
    {
        int cut = message.IndexOf(" Path:", StringComparison.Ordinal);
        return cut > 0 ? message[..cut] : message;
    }
}
