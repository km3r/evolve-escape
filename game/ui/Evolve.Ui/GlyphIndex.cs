using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Core.Content;

namespace Evolve.Ui;

/// <summary>One layer of a glyph: an SVG file and what tints it (<c>main</c> = the draw call's colour, <c>a</c> / <c>b</c> = a reaction's two element colours, <c>@token</c> = a theme colour).</summary>
public sealed record GlyphLayer(string File, string Tint);

/// <summary>A named vector glyph (design-system §6.1): its family, design size (units of its SVG square) and layers.</summary>
public sealed record GlyphDef(string Name, string Family, double Size, IReadOnlyList<GlyphLayer> Layers);

/// <summary>
/// The glyph atlas index, <c>presentation/glyphs.json</c> + <c>presentation/glyphs/*.svg</c> (ADR-0006 §5,
/// design-system §6.1, N1 Issue 20). Replaces the client's <c>Icon</c> enum and <c>Glyphs</c> map: content names glyphs
/// (<c>elements.json</c>, strains, reactions, <c>tags.json</c>, help and playtest icons), so a new strain or element
/// glyph is one SVG and one entry here, in any pack. The client rasterizes the SVGs at runtime.
/// </summary>
public sealed class GlyphIndex
{
    private readonly Dictionary<string, GlyphDef> _glyphs;

    public IReadOnlyDictionary<string, GlyphDef> Glyphs => _glyphs;
    public string[] Families { get; }
    /// <summary>The player shape glyphs, P1 first (ui-ux §2: shape is the primary player identity).</summary>
    public string[] Players { get; }
    /// <summary>The characters text may use as symbols, and the glyph each one is drawn with (the symbol font is built from these: tools/symbol-font.py).</summary>
    public IReadOnlyDictionary<string, string> Symbols { get; }
    public List<string> Errors { get; } = [];

    public bool Has(string? name) => name != null && _glyphs.ContainsKey(name);

    public GlyphDef? Get(string? name) => name != null && _glyphs.TryGetValue(name, out GlyphDef? g) ? g : null;

    /// <summary>The glyph a text symbol is drawn with ("⧗" → "wave-survive"), or "": for showing one large.</summary>
    public string Symbol(string? text) => text != null && Symbols.TryGetValue(text, out string? name) ? name : "";

    /// <summary>The player shape for a slot (0–3).</summary>
    public string Player(int slot) => Players.Length == 0 ? "" : Players[Math.Clamp(slot, 0, Players.Length - 1)];

    /// <summary>Load the index from every pack (later packs add or replace glyphs) and check it against <paramref name="theme"/>'s tokens.</summary>
    public static GlyphIndex Load(string contentRoot, UiTheme? theme = null)
    {
        var merged = UiData.Merged(contentRoot, "glyphs.json");
        var index = new GlyphIndex(merged, theme);
        if (merged == null) index.Errors.Insert(0, "presentation/glyphs.json: missing");
        return index;
    }

    private GlyphIndex((JsonObject Json, List<(string PackDir, JsonObject Part)> Parts)? merged, UiTheme? theme)
    {
        _glyphs = new Dictionary<string, GlyphDef>(StringComparer.Ordinal);
        JsonObject json = merged?.Json ?? [];
        Families = UiData.Strs(json["families"]);
        Players = UiData.Strs(json["players"]);
        Symbols = (json["symbols"] as JsonObject ?? []).ToDictionary(s => s.Key, s => UiData.Str(s.Value), StringComparer.Ordinal);
        // Each glyph's files are relative to the presentation folder of the pack that defined it last.
        var origin = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string dir, JsonObject part) in merged?.Parts ?? [])
            if (part["glyphs"] is JsonObject g)
                foreach ((string name, _) in g) origin[name] = Path.Combine(dir, "presentation");
        if (json["glyphs"] is JsonObject glyphs)
            foreach ((string name, JsonNode? node) in glyphs)
            {
                string where = $"presentation/glyphs.json [{name}]";
                if (node is not JsonObject o) { Errors.Add($"{where}: not an object"); continue; }
                string family = UiData.Str(o["family"]);
                if (Array.IndexOf(Families, family) < 0) Errors.Add($"{where}.family: '{family}' is not one of {string.Join(", ", Families)}");
                var layers = new List<GlyphLayer>();
                string root = origin.TryGetValue(name, out string? r) ? r : "";
                if (o["layers"] is JsonArray ls)
                {
                    foreach (JsonNode? l in ls)
                        if (l is JsonObject lo) layers.Add(new GlyphLayer(Path.GetFullPath(Path.Combine(root, UiData.Str(lo["file"]))), UiData.Str(lo["tint"], "main")));
                }
                else if (UiData.Str(o["file"]) is { Length: > 0 } file) layers.Add(new GlyphLayer(Path.GetFullPath(Path.Combine(root, file)), "main"));
                if (layers.Count == 0) Errors.Add($"{where}: needs a file or layers");
                foreach (GlyphLayer l in layers)
                {
                    if (!File.Exists(l.File)) { Errors.Add($"{where}: file not found: {Path.GetFileName(l.File)}"); continue; }
                    string svg = File.ReadAllText(l.File);
                    if (!svg.Contains("<svg", StringComparison.Ordinal) || !svg.Contains("viewBox", StringComparison.Ordinal))
                        Errors.Add($"{where}: {Path.GetFileName(l.File)} is not an SVG with a viewBox");
                    if (l.Tint is not ("main" or "a" or "b") && !(l.Tint.StartsWith('@') && (theme == null || theme.RawColors.ContainsKey(l.Tint[1..]))))
                        Errors.Add($"{where}: tint '{l.Tint}' is not main, a, b or a known @token");
                }
                _glyphs[name] = new GlyphDef(name, family, UiData.Num(o["size"], 24), layers);
            }
        foreach (string p in Players)
            if (!_glyphs.ContainsKey(p)) Errors.Add($"presentation/glyphs.json [players]: unknown glyph '{p}'");
        foreach ((string symbol, string name) in Symbols)
            if (!_glyphs.ContainsKey(name)) Errors.Add($"presentation/glyphs.json [symbols]: '{symbol}' names an unknown glyph '{name}'");
        if (Players.Length < 4) Errors.Add("presentation/glyphs.json [players]: needs a shape for each of P1–P4");
    }

    /// <summary>
    /// Every glyph name in content the index doesn't have (each falls back to a letter or a spark on screen), in words.
    /// <c>validate</c> prints them as warnings so a fallback never ships silently (ui-ux §21.1).
    /// </summary>
    public List<string> MissingFrom(ContentSet c)
    {
        var list = new List<string>();
        foreach (ElementDef e in c.Elements)
            if (e.Glyph != null && !Has(e.Glyph)) list.Add($"registries/elements.json [{e.Id}.glyph]: '{e.Glyph}' is not in presentation/glyphs.json; shows the letter {e.Display[0]}");
        foreach (StrainDef s in c.StrainList)
            if (s.Glyph != null && !Has(s.Glyph)) list.Add($"strains [{s.Id}.glyph]: '{s.Glyph}' is not in presentation/glyphs.json; shows the letter {s.Display[0]}");
        foreach (ReactionDef r in c.Reactions)
            if (r.Glyph != null && !Has(r.Glyph)) list.Add($"registries/reactions.json [{r.Id}.glyph]: '{r.Glyph}' is not in presentation/glyphs.json; shows a spark");
        foreach (StatDef s in c.Stats.All)
            if (s.Glyph != null && !Has(s.Glyph)) list.Add($"registries/stats.json [{s.Id}.glyph]: '{s.Glyph}' is not in presentation/glyphs.json; shows a plus");
        foreach (WaveTypeDef t in c.WaveTypes)
            if (Symbol(t.Icon).Length == 0) list.Add($"registries/wave-types.json [{t.Id}.icon]: '{t.Icon}' is not one of presentation/glyphs.json's symbols");
        foreach (string ns in c.Tags.Namespaces)
            foreach (string v in c.Tags.Values(ns))
                if (c.Tags.Def($"{ns}:{v}") is TagValueDef d && d.Glyph != null && !Has(d.Glyph))
                    list.Add($"registries/tags.json [{ns}:{v}.glyph]: '{d.Glyph}' is not in presentation/glyphs.json; shows a letter");
        return list;
    }

    /// <summary>Every glyph name, sorted.</summary>
    public IEnumerable<string> Names => _glyphs.Keys.OrderBy(k => k, StringComparer.Ordinal);
}
