using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Evolve.Ui;

/// <summary>
/// Where the UI's presentation files live: <c>&lt;pack&gt;/presentation/&lt;name&gt;</c> for every pack in
/// <c>manifest.json</c> order (ADR-0003 §1). Files from later packs merge over earlier ones (objects merge key by key,
/// anything else replaces), so an add-on pack can override a token or add a glyph with a data edit only.
/// </summary>
public static class UiData
{
    /// <summary>The pack folders under <paramref name="contentRoot"/>, in manifest order (just <c>base</c> without a manifest).</summary>
    public static List<string> PackDirs(string contentRoot)
    {
        var dirs = new List<string>();
        string manifest = Path.Combine(contentRoot, "manifest.json");
        if (File.Exists(manifest))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
            if (doc.RootElement.TryGetProperty("packs", out JsonElement packs))
                foreach (JsonElement p in packs.EnumerateArray())
                    if (p.GetString() is string name) dirs.Add(Path.Combine(contentRoot, name));
        }
        if (dirs.Count == 0) dirs.Add(Path.Combine(contentRoot, "base"));
        return dirs;
    }

    /// <summary>
    /// <c>presentation/<paramref name="file"/></c> from every pack, merged in pack order, with the folder each top-level
    /// key last came from (for relative paths such as glyph files). Null when no pack has the file.
    /// </summary>
    public static (JsonObject Json, List<(string PackDir, JsonObject Part)> Parts)? Merged(string contentRoot, string file)
    {
        JsonObject? merged = null;
        var parts = new List<(string, JsonObject)>();
        foreach (string dir in PackDirs(contentRoot))
        {
            string path = Path.Combine(dir, "presentation", file);
            if (!File.Exists(path)) continue;
            if (JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }) is not JsonObject part)
                throw new JsonException($"{path}: the top level must be an object");
            parts.Add((dir, part));
            merged = merged == null ? (JsonObject)part.DeepClone() : Merge(merged, part);
        }
        return merged == null ? null : (merged, parts);
    }

    private static JsonObject Merge(JsonObject into, JsonObject from)
    {
        foreach ((string key, JsonNode? value) in from)
        {
            if (value is JsonObject o && into[key] is JsonObject existing) Merge(existing, o);
            else into[key] = value?.DeepClone();
        }
        return into;
    }

    internal static string Str(JsonNode? n, string fallback = "") => n is JsonValue v && v.TryGetValue(out string? s) ? s : fallback;

    internal static double Num(JsonNode? n, double fallback = 0) =>
        n is JsonValue v && (v.TryGetValue(out double d) || (v.TryGetValue(out string? s) && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))) ? d : fallback;

    internal static string[] Strs(JsonNode? n)
    {
        if (n is not JsonArray a) return [];
        var list = new List<string>();
        foreach (JsonNode? x in a) if (x is JsonValue v && v.TryGetValue(out string? s)) list.Add(s);
        return [.. list];
    }

    internal static StringComparer Ord => StringComparer.Ordinal;
}
