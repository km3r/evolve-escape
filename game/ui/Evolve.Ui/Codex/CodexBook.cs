using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Core.Content;
using Evolve.Core.Profile;

namespace Evolve.Ui;

/// <summary>
/// <c>presentation/codex.json</c> (ui-ux §25), merged across packs: the codex's categories, what a locked entry looks
/// like, and a line or two for content with no player-facing text of its own (enemies, bosses, biomes).
/// </summary>
public sealed class CodexBook
{
    public const string File = "codex.json", Unknown = "unknown", Hidden = "hidden";

    private readonly Dictionary<string, string> _text = new(StringComparer.Ordinal);

    public List<CodexCategoryDef> Categories { get; } = [];
    /// <summary>Locked entries are left out of the grid (<c>"locked": "hidden"</c>) instead of shown as "???".</summary>
    public bool HideLocked { get; private set; }
    public List<string> Errors { get; } = [];

    /// <summary>The line for a content ID, or "".</summary>
    public string Text(string id) => _text.GetValueOrDefault(id, "");

    public static CodexBook Load(string contentRoot)
    {
        var book = new CodexBook();
        if (UiData.Merged(contentRoot, File) is not { } merged) { book.Errors.Add($"presentation/{File}: missing"); return book; }
        string locked = UiData.Str(merged.Json["locked"], Unknown);
        if (locked is not (Unknown or Hidden)) book.Errors.Add($"presentation/{File}.locked: '{locked}' is not {Unknown} or {Hidden}");
        book.HideLocked = locked == Hidden;
        if (merged.Json["categories"] is not JsonObject categories) { book.Errors.Add($"presentation/{File}: no 'categories' object"); return book; }
        foreach ((string id, JsonNode? node) in categories)
        {
            string where = $"presentation/{File} [{id}]";
            if (node is not JsonObject o) { book.Errors.Add($"{where}: must be an object"); continue; }
            foreach ((string key, _) in o)
                if (key is not ("order" or "label" or "one" or "source" or "lockedText" or "notes")) book.Errors.Add($"{where}.{key}: unknown field");
            var def = new CodexCategoryDef(id, (int)UiData.Num(o["order"]), UiData.Str(o["label"]), UiData.Str(o["one"]), UiData.Str(o["source"]), UiData.Str(o["lockedText"]));
            if (def.Label.Length == 0) book.Errors.Add($"{where}.label: missing");
            if (!Codex.Sources.ContainsKey(def.Source)) { book.Errors.Add($"{where}.source: no codex source '{def.Source}'"); continue; }
            book.Categories.Add(def);
        }
        if (merged.Json["text"] is JsonObject text)
            foreach ((string id, JsonNode? line) in text) book._text[id] = UiData.Str(line);
        return book;
    }

    /// <summary>Lines that are missing (a listed biome, enemy or boss) or that name nothing: <c>validate</c>'s warnings.</summary>
    public IEnumerable<string> Gaps(ContentSet content, IEnumerable<string> runs)
    {
        var codex = new Codex(content, runs);
        foreach (string id in codex.Biomes.Concat(codex.Biomes.SelectMany(codex.FoesIn)).Distinct())
            if (Text(id).Length == 0) yield return $"presentation/{File}.text: no line for {id}";
        foreach (string id in _text.Keys.Where(id => !content.Contains(id)))
            yield return $"presentation/{File}.text: '{id}' isn't in the content";
    }
}
