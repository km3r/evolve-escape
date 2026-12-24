using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Evolve.Ui.Router;

/// <summary>
/// One run the team can pick in select's run setup. <see cref="Label"/>: its short name there (empty = the run file's
/// <c>display</c>); <see cref="Badge"/>: a mark on a run that isn't finished ("TEST").
/// </summary>
public sealed record RunChoice(string Id, int Order, string Label, string Help, string Badge);

/// <summary>
/// The runs select offers: the <c>runs</c> object of <c>presentation/menu.json</c>, keyed by run ID and merged across packs.
/// A run that isn't listed (test runs) never shows; an ID no pack has a run file for is an error and is left out.
/// </summary>
public sealed class RunBook
{
    private readonly List<RunChoice> _runs = [];

    public IReadOnlyList<RunChoice> All => _runs;
    public List<string> Errors { get; } = [];

    public static RunBook Load(string contentRoot)
    {
        var book = new RunBook();
        if (UiData.Merged(contentRoot, "menu.json")?.Json["runs"] is not JsonObject runs) return book; // no list: the default run only
        HashSet<string> files = RunFiles(contentRoot);
        foreach ((string id, JsonNode? node) in runs)
        {
            string where = $"presentation/menu.json [runs.{id}]";
            if (node is not JsonObject o) { book.Errors.Add($"{where}: must be an object"); continue; }
            foreach ((string key, _) in o)
                if (key is not ("order" or "label" or "help" or "badge" or "notes")) book.Errors.Add($"{where}.{key}: unknown field");
            if (!files.Contains(id)) { book.Errors.Add($"{where}: no run file has this ID"); continue; }
            book._runs.Add(new RunChoice(id, (int)UiData.Num(o["order"]), UiData.Str(o["label"]), UiData.Str(o["help"]), UiData.Str(o["badge"])));
        }
        book._runs.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        return book;
    }

    private static HashSet<string> RunFiles(string contentRoot)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string dir in UiData.PackDirs(contentRoot).Select(d => Path.Combine(d, "runs")).Where(Directory.Exists))
            foreach (string file in Directory.EnumerateFiles(dir, "*.json"))
                if (JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }) is JsonObject o && UiData.Str(o["id"]) is { Length: > 0 } id)
                    ids.Add(id);
        return ids;
    }
}
